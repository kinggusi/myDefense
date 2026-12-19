package com.denfense.server.controller;

import com.denfense.server.auth.AccountAccess;
import com.denfense.server.dto.battle.BattleSettlementDtos;
import com.denfense.server.service.AlphaMatchService;
import com.denfense.server.service.BattleReceiptService;
import com.denfense.server.service.BattleSettlementService;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.*;

@RestController
@RequiredArgsConstructor
@RequestMapping("/api/battle/settlements")
public class BattleSettlementController {
    private final BattleSettlementService service;
    private final BattleReceiptService receipts;
    private final AccountAccess accounts;

    @PostMapping
    public BattleSettlementDtos.Response settle(@RequestBody BattleSettlementDtos.Request request) {
        AlphaMatchService.rejectLegacySession(request.battleSessionId());
        return service.settle(request);
    }

    @GetMapping("/me")
    public BattleSettlementDtos.Receipt receipt(@RequestParam String battleSessionId) {
        return receipts.get(accounts.requirePrincipal().userId(), battleSessionId);
    }
}
