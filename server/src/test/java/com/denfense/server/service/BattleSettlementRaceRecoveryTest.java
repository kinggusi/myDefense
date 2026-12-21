package com.denfense.server.service;

import com.denfense.server.balance.BattleRewardBalance;
import com.denfense.server.domain.BattleResult;
import com.denfense.server.domain.BattleSettlement;
import com.denfense.server.domain.SessionSource;
import com.denfense.server.domain.User;
import com.denfense.server.dto.battle.BattleSettlementDtos;
import com.denfense.server.exception.BusinessException;
import com.denfense.server.exception.ErrorCode;
import com.denfense.server.repository.BattleSettlementRepository;
import com.denfense.server.repository.UserRepository;
import com.denfense.server.service.balance.*;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;
import org.springframework.dao.DataIntegrityViolationException;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Optional;

import static org.assertj.core.api.Assertions.*;
import static org.mockito.Mockito.*;

/** Deterministic race recovery coverage: no threads, database or HTTP writes. */
@ExtendWith(MockitoExtension.class)
class BattleSettlementRaceRecoveryTest {
    @Mock BattleSettlementRepository settlements;
    @Mock UserRepository users;
    @Mock MonsterBalanceRegistry monsters;
    @Mock BalanceVersionRegistry versions;
    @Mock BalanceRegistry balances;
    @Mock BattleSettlementLookup lookup;
    @Mock BattleSettlementWriter writer;
    @Mock PlanetBattleBalanceRegistry planetBattles;
    @Mock BattleRewardGrantService rewardGrantService;
    @Mock BattleSessionRosterRegistry battleSessionRosters;
    @Mock WaveBalanceRegistry waveBalances;
    @Mock BattlePlanetEntryService battleEntries;
    @Mock QuestSettlementProcessor questSettlementProcessor;
    @InjectMocks BattleSettlementService service;
    BattleSettlementDtos.Request request;

    @BeforeEach void request() {
        LocalDateTime now = LocalDateTime.of(2026, 1, 1, 12, 0);
        var unsigned = new BattleSettlementDtos.Request("request", "session", "version", "content", "DEFEAT", 0,
                "EARTH", now.minusMinutes(1), now,
                List.of(player("a", 1), player("b", 2)), List.of(), "");
        request = new BattleSettlementDtos.Request(unsigned.requestId(), unsigned.battleSessionId(), unsigned.balanceVersion(),
                unsigned.contentHash(), unsigned.result(), unsigned.finalWave(), unsigned.mapId(), unsigned.startedAt(),
                unsigned.finishedAt(), unsigned.players(), unsigned.monsterKills(), BattleSettlementSummaryHasher.compute(unsigned));
    }

    private BattleSettlementDtos.Player player(String name, int slot) {
        return new BattleSettlementDtos.Player(name, slot, false, null, 0, 0, 0, 100, 0, 0, 100);
    }

    private void allowNewSettlement() {
        when(versions.getBalanceVersion()).thenReturn(request.balanceVersion());
        when(versions.getContentHash()).thenReturn(request.contentHash());
        when(balances.getBattleRewardBalance()).thenReturn(new BattleRewardBalance(80, 10, 0, 0, List.of(), List.of()));
        when(users.findByUsername("a")).thenReturn(Optional.of(new User()));
        when(users.findByUsername("b")).thenReturn(Optional.of(new User()));
        when(battleSessionRosters.requireComplete(request.battleSessionId())).thenReturn(
                new BattleSessionRosterRegistry.Roster(request.mapId(), request.balanceVersion(), request.contentHash(),
                        SessionSource.LOCAL_DEVELOPMENT,
                        List.of(new BattleSessionRosterRegistry.Player(1, "a"), new BattleSessionRosterRegistry.Player(2, "b"))));
    }

    private BattleSettlement stored(String mismatch, boolean differentRequest) {
        return new BattleSettlement("session".equals(mismatch) ? "other-session" : request.battleSessionId(),
                differentRequest ? "other-request" : request.requestId(),
                "hash".equals(mismatch) ? "other-hash" : request.summaryHash(), request.balanceVersion(), request.contentHash(),
                BattleResult.DEFEAT, 0, "map".equals(mismatch) ? "MARS" : request.mapId(),
                SessionSource.LOCAL_DEVELOPMENT, request.startedAt(), request.finishedAt());
    }

    private void uniqueFailure() {
        allowNewSettlement();
        when(writer.create(request, SessionSource.LOCAL_DEVELOPMENT))
                .thenThrow(new DataIntegrityViolationException("simulated unique constraint race"));
    }

    private void assertRejected(ErrorCode code) {
        assertThatThrownBy(() -> service.settle(request)).isInstanceOfSatisfying(BusinessException.class,
                error -> assertThat(error.getErrorCode()).isEqualTo(code));
        verifyNoInteractions(rewardGrantService, questSettlementProcessor);
        verify(battleEntries, never()).completeIfReserved(anyString());
    }

    private void assertReplay(BattleSettlement winner) {
        when(rewardGrantService.grant(winner, request)).thenReturn(List.of());
        var response = service.settle(request);
        assertThat(response.alreadyProcessed()).isTrue();
        assertThat(response.battleSessionId()).isEqualTo(request.battleSessionId());
        verify(rewardGrantService).grant(winner, request);
        verify(questSettlementProcessor).process(winner.getId());
        verify(battleEntries).completeIfReserved(request.battleSessionId());
    }

    @ParameterizedTest @ValueSource(strings = {"session", "hash", "map"})
    void uniqueRaceRequestWinnerMustMatchEveryReplayField(String mismatch) {
        uniqueFailure();
        when(lookup.byRequest(request.requestId())).thenReturn(stored(mismatch, false));
        assertRejected(ErrorCode.BATTLE_REQUEST_CONFLICT);
        verify(lookup, never()).bySession(anyString());
    }

    @Test void identicalRequestWinnerReplaysAfterUniqueRace() {
        uniqueFailure(); var winner = stored("", false);
        when(lookup.byRequest(request.requestId())).thenReturn(winner);
        assertReplay(winner);
    }

    @ParameterizedTest @ValueSource(strings = {"session", "hash", "map"})
    void completedWriterRecoveryWithSameRequestRejectsMismatch(String mismatch) {
        allowNewSettlement();
        when(writer.create(request, SessionSource.LOCAL_DEVELOPMENT))
                .thenReturn(new BattleSettlementWriter.WriteResult(stored(mismatch, false), false));
        assertRejected(ErrorCode.BATTLE_REQUEST_CONFLICT);
    }

    @ParameterizedTest @ValueSource(strings = {"session", "hash", "map"})
    void completedWriterRecoveryWithDifferentRequestRejectsMismatch(String mismatch) {
        allowNewSettlement();
        when(writer.create(request, SessionSource.LOCAL_DEVELOPMENT))
                .thenReturn(new BattleSettlementWriter.WriteResult(stored(mismatch, true), false));
        assertRejected(ErrorCode.BATTLE_SETTLEMENT_CONFLICT);
    }

    @Test void identicalCompletedWriterRecoveryReplays() {
        allowNewSettlement(); var winner = stored("", false);
        when(writer.create(request, SessionSource.LOCAL_DEVELOPMENT))
                .thenReturn(new BattleSettlementWriter.WriteResult(winner, false));
        assertReplay(winner);
    }

    @Test void sameSessionWinnerWithDifferentRequestReplaysAfterUniqueRace() {
        uniqueFailure(); var winner = stored("", true);
        when(lookup.bySession(request.battleSessionId())).thenReturn(winner);
        assertReplay(winner);
    }

    @ParameterizedTest @ValueSource(strings = {"hash", "map"})
    void sessionWinnerRejectsChangedPayloadAfterUniqueRace(String mismatch) {
        uniqueFailure();
        when(lookup.bySession(request.battleSessionId())).thenReturn(stored(mismatch, true));
        assertRejected(ErrorCode.BATTLE_SETTLEMENT_CONFLICT);
    }

    @Test void ordinaryRequestReplayDoesNotCreateAnotherSettlement() {
        var winner = stored("", false);
        when(settlements.findByRequestId(request.requestId())).thenReturn(Optional.of(winner));
        assertReplay(winner);
        verifyNoInteractions(writer, lookup);
    }
}
