package com.denfense.server.controller;

import com.denfense.server.auth.AuthEnvironment;
import com.denfense.server.auth.AuthException;
import com.denfense.server.service.AlienStatCalculator;
import com.denfense.server.service.balance.AlienUpgradeBalanceRegistry;
import com.denfense.server.service.balance.BalanceRegistry;
import com.denfense.server.service.balance.BalanceVersionRegistry;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import lombok.RequiredArgsConstructor;
import org.springframework.context.annotation.Profile;
import com.denfense.server.exception.BusinessException;
import com.denfense.server.exception.ErrorCode;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import java.math.BigDecimal;
import java.util.Comparator;
import java.util.List;

/** Read-only canonical previews; never touches user levels, wallet, roster or settlement. */
@RestController
@RequestMapping("/api/dev/balance-lab")
@Profile("(local | dev) & !prod & !production")
@RequiredArgsConstructor
public class DevelopmentBalanceLabController {
    private final AuthEnvironment environment;
    private final BalanceRegistry balance;
    private final BalanceVersionRegistry version;
    private final AlienUpgradeBalanceRegistry upgrades;
    private final AlienStatCalculator calculator;

    @GetMapping("/aliens")
    public Preview preview(@RequestParam(defaultValue = "1") int level,
                           HttpServletRequest request, HttpServletResponse response) {
        if (!environment.allowsLegacy(request)) throw AuthException.forbidden();
        if (level < 1 || level > upgrades.getMaxLevel())
            throw new BusinessException(ErrorCode.INVALID_REQUEST, "Invalid canonical level.");
        response.setHeader("Cache-Control", "no-store");
        var aliens = balance.getAllAlienSpecs().stream()
                .sorted(Comparator.comparingLong(com.denfense.server.balance.AlienSpecBalance::alienId))
                .map(spec -> {
                    var stats = calculator.calculate(spec, level);
                    return new Alien(spec.alienId(), spec.name(), spec.grade(), level,
                            stats.currentAtk(), stats.currentAtkSpeed(), stats.currentRange());
                }).toList();
        return new Preview(version.getBalanceVersion(), version.getContentHash(), upgrades.getMaxLevel(), aliens);
    }
    public record Preview(String balanceVersion, String contentHash, int maxLevel, List<Alien> aliens) {}
    public record Alien(long alienId, String name, String grade, int level,
                        BigDecimal damage, BigDecimal attackRate, BigDecimal range) {}
}
