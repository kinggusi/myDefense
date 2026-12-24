package com.denfense.server.service;

import com.denfense.server.domain.BattleEntryStatus;
import com.denfense.server.domain.BattleResult;
import com.denfense.server.domain.PlanetUnlockSource;
import com.denfense.server.domain.SettlementStatus;
import com.denfense.server.domain.UserPlanetUnlock;
import com.denfense.server.dto.battle.BattleSettlementDtos.Receipt;
import com.denfense.server.dto.battle.BattleSettlementDtos.Reward;
import com.denfense.server.exception.BusinessException;
import com.denfense.server.exception.ErrorCode;
import com.denfense.server.repository.BattleEntryReservationRepository;
import com.denfense.server.repository.BattleRewardClaimRepository;
import com.denfense.server.repository.BattleSettlementRepository;
import com.denfense.server.repository.UserPlanetUnlockRepository;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.util.List;

@Service
@RequiredArgsConstructor
public class BattleReceiptService {
    private final BattleEntryReservationRepository entries;
    private final BattleSettlementRepository settlements;
    private final BattleRewardClaimRepository claims;
    private final UserPlanetUnlockRepository unlocks;

    @Transactional(readOnly = true)
    public Receipt get(long userId, String battleSessionId) {
        var entry = entries.findByBattleSessionId(battleSessionId)
                .filter(r -> r.getPlayerOne().getId() == userId || r.getPlayerTwo().getId() == userId)
                .orElseThrow(() -> new BusinessException(ErrorCode.RESOURCE_NOT_FOUND));
        // ACCEPTED is written before rewards. Only COMPLETED means the grant committed.
        if (entry.getStatus() != BattleEntryStatus.COMPLETED) {
            String status = entry.getStatus() == BattleEntryStatus.REFUNDED ? "REFUNDED" : "PENDING";
            return new Receipt(battleSessionId, userId, status, entry.getMapId(), null, 0, List.of(), null);
        }
        var settlement = settlements.findByBattleSessionId(battleSessionId)
                .orElseThrow(() -> new BusinessException(ErrorCode.RESOURCE_NOT_FOUND));
        var rewards = claims.findByBattleSessionIdAndUserIdOrderByIdAsc(battleSessionId, userId).stream()
                .filter(c -> c.getGold() != 0 || c.getUniversalPiece() != 0 || c.getDiamond() != 0)
                .map(c -> new Reward(userId, c.getRewardKey(), c.getRewardType(),
                        c.getGold(), c.getUniversalPiece(), c.getDiamond()))
                .toList();
        String unlockedMapId = null;
        if (settlement.getStatus() == SettlementStatus.ACCEPTED && settlement.getResult() == BattleResult.VICTORY) {
            unlockedMapId = unlocks.findByUserIdAndSourceBattleSessionIdAndUnlockSource(
                    userId, battleSessionId, PlanetUnlockSource.PREVIOUS_PLANET_CLEAR)
                    .map(UserPlanetUnlock::getMapId).orElse(null);
        }
        return new Receipt(battleSessionId, userId, settlement.getStatus().name(), settlement.getMapId(),
                settlement.getResult().name(), settlement.getFinalWave(), rewards, unlockedMapId);
    }
}
