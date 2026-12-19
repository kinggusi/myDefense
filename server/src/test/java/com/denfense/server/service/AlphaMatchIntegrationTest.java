package com.denfense.server.service;

import com.denfense.server.auth.AuthDtos.SessionResponse;
import com.denfense.server.auth.AuthService;
import com.denfense.server.dto.battle.AlphaMatchDtos.*;
import com.denfense.server.dto.battle.BattleSessionRosterDtos.*;
import com.denfense.server.dto.battle.BattleSettlementDtos;
import com.denfense.server.repository.UserRepository;
import com.denfense.server.service.balance.BalanceVersionRegistry;
import com.denfense.server.service.balance.MonsterBalanceRegistry;
import com.denfense.server.service.balance.WaveBalanceRegistry;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.AutoConfigureMockMvc;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.test.context.ActiveProfiles;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.ResultActions;

import java.time.LocalDateTime;
import java.util.*;

import static org.assertj.core.api.Assertions.assertThat;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.*;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.*;

@SpringBootTest(properties = "spring.datasource.url=jdbc:h2:mem:alpha-loop;MODE=MySQL")
@AutoConfigureMockMvc
@ActiveProfiles("dev")
class AlphaMatchIntegrationTest {
    private static final String ROOT = "/api/alpha/matches";
    private static final String RECEIPT = "/api/battle/settlements/me";
    @Autowired AuthService auth;
    @Autowired MockMvc mvc;
    @Autowired ObjectMapper json;
    @Autowired AlphaMatchService matches;
    @Autowired UserRepository users;
    @Autowired BalanceVersionRegistry versions;
    @Autowired WaveBalanceRegistry waves;
    @Autowired MonsterBalanceRegistry monsters;

    @Test
    void localAuthenticatedTicketsAreExclusiveCancellableAndExpireBeforeCharging() throws Exception {
        var one = guest();
        var two = guest();
        var create = request(Mode.CREATE, "");
        mvc.perform(post(ROOT).contentType("application/json").content(json.writeValueAsBytes(create)))
                .andExpect(status().isUnauthorized());
        mvc.perform(post(ROOT).header("Authorization", bearer(one)).contentType("application/json")
                        .content(json.writeValueAsBytes(create)).with(r -> { r.setRemoteAddr("192.0.2.1"); return r; }))
                .andExpect(status().isForbidden());
        send(one, ROOT, new Request(UUID.randomUUID(), Mode.AUTO, "URANUS", ""))
                .andExpect(status().isForbidden());
        Response host = start(one, create);
        assertThat(host.code()).matches("[0-9]{6}");
        assertThat(start(one, create)).isEqualTo(host);
        send(one, ROOT, request(Mode.JOIN, host.code())).andExpect(status().isConflict());
        send(one, ROOT, new Request(host.requestId(), Mode.AUTO, "NEPTUNE", "")).andExpect(status().isConflict());
        mvc.perform(get(path(host)).header("Authorization", bearer(two))).andExpect(status().isNotFound());
        Response client = start(two, request(Mode.JOIN, host.code()));
        assertThat(client.battleSessionId()).isEqualTo(host.battleSessionId());
        send(one, path(host) + "/ready", roster(client)).andExpect(status().isOk());
        send(two, path(client) + "/cancel", Map.of()).andExpect(jsonPath("$.status").value("CANCELLED"));
        send(one, path(host) + "/cancel", Map.of()).andExpect(jsonPath("$.status").value("CANCELLED"));
        send(two, path(client) + "/ready", roster(client)).andExpect(status().isConflict());
        var later = start(one, request(Mode.AUTO, ""));
        matches.purge(System.currentTimeMillis() + 181_000);
        mvc.perform(get(path(later)).header("Authorization", bearer(one)))
                .andExpect(jsonPath("$.status").value("EXPIRED"));
        assertThat(hearts(one)).isEqualTo(100);
        assertThat(hearts(two)).isEqualTo(100);
    }

    @Test
    void bothVotesChargeOnceAndOnlyHostCanSubmitWithEachPlayerReadingOwnLedger() throws Exception {
        var one = guest();
        var two = guest();
        var other = guest();
        Response host = start(one, request(Mode.AUTO, ""));
        Response client = start(two, request(Mode.AUTO, ""));
        assertThat(host.status()).isEqualTo(Status.WAITING);
        assertThat(client.role()).isEqualTo(Role.CLIENT);
        assertThat(client.battleSessionId()).isEqualTo(host.battleSessionId());
        mvc.perform(get(path(host)).header("Authorization", bearer(one)))
                .andExpect(jsonPath("$.status").value("MATCHED"))
                .andExpect(jsonPath("$.clientPlayerId").value(two.user().username()));
        var roster = roster(client);
        String legacy = "/api/dev/battle/session-rosters";
        mvc.perform(post(legacy).contentType("application/json").content(json.writeValueAsBytes(roster)))
                .andExpect(status().isForbidden());
        var padded = new RegisterRequest(" " + roster.battleSessionId().toUpperCase(Locale.ROOT) + " ",
                roster.mapId(), roster.balanceVersion(), roster.contentHash(), roster.players());
        mvc.perform(post(legacy).contentType("application/json").content(json.writeValueAsBytes(padded)))
                .andExpect(status().isForbidden());
        String snapshots = path(host) + "/snapshots";
        mvc.perform(get(snapshots).param("playerId", two.user().username()).header("Authorization", bearer(one)))
                .andExpect(status().isOk()).andExpect(jsonPath("$.playerId").value(two.user().username()));
        mvc.perform(get(snapshots).param("playerId", other.user().username()).header("Authorization", bearer(one)))
                .andExpect(status().isForbidden());
        mvc.perform(get(path(client) + "/snapshots").param("playerId", one.user().username())
                .header("Authorization", bearer(two))).andExpect(status().isForbidden());

        send(one, path(host) + "/ready", new RegisterRequest(roster.battleSessionId(), roster.mapId(),
                roster.balanceVersion(), roster.contentHash(), List.of(new Player(1, one.user().username()),
                new Player(2, other.user().username())))).andExpect(status().isBadRequest());
        for (int i = 0; i < 2; i++) {
            send(two, path(client) + "/ready", roster).andExpect(jsonPath("$.status").value("WAITING"))
                    .andExpect(jsonPath("$.playerCount").value(1));
        }
        assertThat(hearts(two)).isEqualTo(100);
        send(one, path(host) + "/ready", roster).andExpect(jsonPath("$.status").value("REGISTERED"));
        send(two, path(client) + "/ready", roster).andExpect(jsonPath("$.playerCount").value(2));
        send(two, path(client) + "/cancel", Map.of()).andExpect(status().isConflict());
        assertThat(hearts(one)).isEqualTo(99);
        assertThat(hearts(two)).isEqualTo(99);
        mvc.perform(get(RECEIPT).param("battleSessionId", host.battleSessionId())).andExpect(status().isUnauthorized());
        receipt(other, host).andExpect(status().isNotFound());
        receipt(one, host).andExpect(jsonPath("$.status").value("PENDING"));
        var summary = victory(roster);
        mvc.perform(post(legacy + "/" + host.battleSessionId() + "/refund").contentType("application/json")
                .content("{\"reason\":\"SESSION_FAILED\"}")).andExpect(status().isForbidden());
        mvc.perform(post("/api/battle/settlements").contentType("application/json")
                .content(json.writeValueAsBytes(summary))).andExpect(status().isForbidden());
        send(other, path(host) + "/leave", Map.of()).andExpect(status().isNotFound());
        send(one, ROOT, request(Mode.CREATE, "")).andExpect(status().isConflict());
        send(one, path(host) + "/leave", Map.of()).andExpect(jsonPath("$.status").value("MATCHED"));
        Response next = start(one, request(Mode.CREATE, ""));
        send(one, path(host) + "/leave", Map.of()).andExpect(status().isOk());
        send(one, ROOT, request(Mode.CREATE, "")).andExpect(status().isConflict());
        send(two, ROOT, request(Mode.JOIN, next.code())).andExpect(status().isConflict());
        send(one, path(next) + "/leave", Map.of()).andExpect(jsonPath("$.status").value("CANCELLED"));
        assertThat(hearts(one)).isEqualTo(99);
        assertThat(hearts(two)).isEqualTo(99);
        receipt(two, host).andExpect(jsonPath("$.status").value("PENDING"));
        send(two, path(client) + "/settlement", summary).andExpect(status().isForbidden());
        send(one, path(host) + "/settlement", summary).andExpect(status().isOk())
                .andExpect(jsonPath("$.alreadyProcessed").value(false)).andExpect(jsonPath("$.rewards.length()").value(10));
        send(one, path(host) + "/settlement", summary).andExpect(jsonPath("$.alreadyProcessed").value(true));
        for (var account : List.of(one, two)) {
            var result = receipt(account, host).andExpect(status().isOk()).andExpect(jsonPath("$.status").value("ACCEPTED"))
                    .andExpect(jsonPath("$.finalWave").value(80)).andReturn().getResponse();
            var ledger = json.readValue(result.getContentAsByteArray(), BattleSettlementDtos.Receipt.class);
            assertThat(ledger.userId()).isEqualTo(account.user().userId());
            assertThat(ledger.rewards()).hasSize(10).allMatch(r -> r.userId() == ledger.userId());
            assertThat(users.findById(ledger.userId()).orElseThrow().getGold()).isEqualTo(25_250);
            mvc.perform(get("/api/planet-progressions").param("username", account.user().username())
                            .header("Authorization", bearer(account)))
                    .andExpect(jsonPath("$.maxWave").value(80)).andExpect(jsonPath("$.planets[0].bestWave").value(80))
                    .andExpect(jsonPath("$.planets[1].unlocked").value(true)).andExpect(jsonPath("$.planets[1].bestWave").value(0));
        }
        receipt(other, host).andExpect(status().isNotFound());
        assertThat(start(one, request(Mode.AUTO, "")).battleSessionId()).isNotEqualTo(host.battleSessionId());
    }

    private BattleSettlementDtos.Request victory(RegisterRequest room) {
        Map<String,Integer> counts = new TreeMap<>();
        for (int wave = 1; wave <= 80; wave++) {
            for (var spawn : waves.getSpawns(waves.getWave("COOP_STANDARD", wave).spawnGroupId())) {
                int lanes = spawn.lanePolicy().equals("EACH_FIELD") ? 2 : 1;
                counts.merge(spawn.monsterId(), spawn.spawnCountPerField() * lanes, Integer::sum);
            }
        }
        var kills = counts.entrySet().stream().map(entry -> new BattleSettlementDtos.Monster(entry.getKey(),
                entry.getValue(), entry.getKey().equals("WAVE_BOSS") ? entry.getValue() : 0,
                monsters.getById(entry.getKey()).killGold() * entry.getValue())).toList();
        var players = List.of(new BattleSettlementDtos.Player(room.players().get(0).playerId(), 1, false, null,
                        counts.values().stream().mapToInt(Integer::intValue).sum(), 0, counts.get("WAVE_BOSS"), 100, 0, 0, 100),
                new BattleSettlementDtos.Player(room.players().get(1).playerId(), 2, false, null, 0, 0, 0, 100, 0, 0, 100));
        var time = LocalDateTime.now().withNano(0);
        var unsigned = new BattleSettlementDtos.Request(UUID.randomUUID().toString(), room.battleSessionId(),
                room.balanceVersion(), room.contentHash(), "VICTORY", 80, room.mapId(), time.minusMinutes(20),
                time, players, kills, "");
        return new BattleSettlementDtos.Request(unsigned.requestId(), room.battleSessionId(), room.balanceVersion(),
                room.contentHash(), "VICTORY", 80, room.mapId(), unsigned.startedAt(), time, players, kills,
                BattleSettlementSummaryHasher.compute(unsigned));
    }

    private RegisterRequest roster(Response match) {
        return new RegisterRequest(match.battleSessionId(), match.mapId(), versions.getBalanceVersion(),
                versions.getContentHash(), List.of(new Player(1, match.hostPlayerId()), new Player(2, match.clientPlayerId())));
    }

    private ResultActions receipt(SessionResponse account, Response match) throws Exception {
        return mvc.perform(get(RECEIPT).param("battleSessionId", match.battleSessionId()).header("Authorization", bearer(account)));
    }

    private int hearts(SessionResponse account) {
        return users.findById(account.user().userId()).orElseThrow().getHeart();
    }

    private SessionResponse guest() {
        byte[] bytes = new byte[32];
        new java.security.SecureRandom().nextBytes(bytes);
        return auth.guest(Base64.getUrlEncoder().withoutPadding().encodeToString(bytes));
    }

    private Request request(Mode mode, String code) { return new Request(UUID.randomUUID(), mode, "NEPTUNE", code); }
    private String bearer(SessionResponse account) { return "Bearer " + account.accessToken(); }
    private String path(Response ticket) { return ROOT + "/" + ticket.requestId(); }

    private Response start(SessionResponse account, Request request) throws Exception {
        var response = send(account, ROOT, request).andExpect(status().isOk()).andReturn().getResponse();
        return json.readValue(response.getContentAsByteArray(), Response.class);
    }

    private ResultActions send(SessionResponse account, String path, Object body) throws Exception {
        return mvc.perform(post(path).header("Authorization", bearer(account))
                .contentType("application/json").content(json.writeValueAsBytes(body)));
    }
}
