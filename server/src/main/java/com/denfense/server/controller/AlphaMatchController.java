package com.denfense.server.controller;

import com.denfense.server.auth.AccountAccess;
import com.denfense.server.auth.AccountPrincipal;
import com.denfense.server.auth.AuthEnvironment;
import com.denfense.server.auth.AuthException;
import com.denfense.server.dto.battle.AlphaMatchDtos;
import com.denfense.server.dto.battle.BattleAttackSnapshotDtos;
import com.denfense.server.dto.battle.BattleSessionRosterDtos;
import com.denfense.server.dto.battle.BattleSettlementDtos;
import com.denfense.server.service.AlphaMatchService;
import jakarta.servlet.http.HttpServletRequest;
import lombok.RequiredArgsConstructor;
import org.springframework.context.annotation.Profile;
import org.springframework.web.bind.annotation.*;

import java.util.UUID;

@RestController
@Profile("(local | dev | staging) & !prod & !production")
@RequiredArgsConstructor
@RequestMapping("/api/alpha/matches")
public class AlphaMatchController {
    private final AlphaMatchService matches;
    private final AccountAccess accounts;
    private final AuthEnvironment environment;
    private final com.denfense.server.auth.StagingTesterGate testers;

    private AccountPrincipal caller(HttpServletRequest http) {
        if (!testers.enabled() && !environment.allowsLegacy(http)) throw AuthException.forbidden();
        return accounts.requirePrincipal();
    }

    @PostMapping
    public AlphaMatchDtos.Response start(HttpServletRequest http, @RequestBody AlphaMatchDtos.Request body) {
        return matches.start(caller(http), body);
    }

    @GetMapping("/active")
    public AlphaMatchDtos.Response active(HttpServletRequest http) {
        return matches.active(caller(http));
    }

    @PostMapping("/{requestId}/heartbeat")
    public AlphaMatchDtos.Response heartbeat(HttpServletRequest http, @PathVariable UUID requestId) {
        return matches.heartbeat(caller(http), requestId);
    }

    @PostMapping("/{requestId}/abandon")
    public AlphaMatchDtos.Response abandon(HttpServletRequest http, @PathVariable UUID requestId) {
        return matches.abandon(caller(http), requestId);
    }

    @GetMapping("/{requestId}")
    public AlphaMatchDtos.Response status(HttpServletRequest http, @PathVariable UUID requestId) {
        return matches.status(caller(http), requestId);
    }

    @PostMapping("/{requestId}/cancel")
    public AlphaMatchDtos.Response cancel(HttpServletRequest http, @PathVariable UUID requestId) {
        return matches.cancel(caller(http), requestId);
    }

    @PostMapping("/{requestId}/leave")
    public AlphaMatchDtos.Response leave(HttpServletRequest http, @PathVariable UUID requestId) {
        return matches.leave(caller(http), requestId);
    }

    @PostMapping("/{requestId}/ready")
    public BattleSessionRosterDtos.RegisterResponse ready(HttpServletRequest http, @PathVariable UUID requestId,
            @RequestBody BattleSessionRosterDtos.RegisterRequest body) {
        return matches.ready(caller(http), requestId, body);
    }

    @PostMapping("/{requestId}/settlement")
    public BattleSettlementDtos.Response settlement(HttpServletRequest http, @PathVariable UUID requestId,
            @RequestBody BattleSettlementDtos.Request body) {
        return matches.settle(caller(http), requestId, body);
    }

    @GetMapping("/{requestId}/snapshots")
    public BattleAttackSnapshotDtos.Response snapshots(HttpServletRequest http, @PathVariable UUID requestId,
                                                        @RequestParam String playerId) {
        return matches.snapshots(caller(http), requestId, playerId);
    }
}
