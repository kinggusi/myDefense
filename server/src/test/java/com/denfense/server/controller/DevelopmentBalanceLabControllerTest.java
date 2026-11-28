package com.denfense.server.controller;

import com.denfense.server.auth.AuthEnvironment;
import com.denfense.server.auth.AuthException;
import com.denfense.server.balance.AlienSpecBalance;
import com.denfense.server.service.AlienCurrentStat;
import com.denfense.server.service.AlienStatCalculator;
import com.denfense.server.service.balance.*;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.boot.test.context.runner.ApplicationContextRunner;
import org.springframework.mock.env.MockEnvironment;
import org.springframework.mock.web.MockHttpServletRequest;
import org.springframework.mock.web.MockHttpServletResponse;
import com.denfense.server.exception.BusinessException;
import com.denfense.server.exception.GlobalExceptionHandler;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;
import java.math.BigDecimal;
import java.util.List;
import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.Mockito.*;

class DevelopmentBalanceLabControllerTest {
    private final BalanceRegistry balance = mock(BalanceRegistry.class);
    private final BalanceVersionRegistry version = mock(BalanceVersionRegistry.class);
    private final AlienUpgradeBalanceRegistry upgrades = mock(AlienUpgradeBalanceRegistry.class);
    private final AlienStatCalculator calculator = mock(AlienStatCalculator.class);
    private DevelopmentBalanceLabController controller(String... profiles) {
        var env = new MockEnvironment(); env.setActiveProfiles(profiles);
        return new DevelopmentBalanceLabController(new AuthEnvironment(env), balance, version, upgrades, calculator);
    }
    private MockHttpServletRequest request(String address) {
        var request = new MockHttpServletRequest(); request.setRemoteAddr(address); return request;
    }
    @Test void delegatesExactLevelToCanonicalCalculatorAndReturnsManifest() {
        var spec = new AlienSpecBalance(7, "Unit", "", "NORMAL", 10, 0, 1, 4, null, false);
        when(upgrades.getMaxLevel()).thenReturn(50);
        when(balance.getAllAlienSpecs()).thenReturn(List.of(spec));
        when(version.getBalanceVersion()).thenReturn("version");
        when(version.getContentHash()).thenReturn("hash");
        when(calculator.calculate(spec, 5)).thenReturn(new AlienCurrentStat(
                new BigDecimal("42.25"), BigDecimal.ZERO, new BigDecimal("1.05"), new BigDecimal("4.0")));
        var response = new MockHttpServletResponse();
        var result = controller("local").preview(5, request("127.0.0.1"), response);
        assertEquals(new BigDecimal("42.25"), result.aliens().get(0).damage());
        assertEquals(5, result.aliens().get(0).level());
        assertEquals("hash", result.contentHash());
        assertEquals("no-store", response.getHeader("Cache-Control"));
        verify(calculator).calculate(spec, 5);
    }
    @ParameterizedTest @ValueSource(strings = {"192.168.1.1", "8.8.8.8", "localhost", "127.0.0.1.evil"})
    void rejectsNonLoopback(String address) {
        assertThrows(AuthException.class, () -> controller("dev").preview(1, request(address), new MockHttpServletResponse()));
        verifyNoInteractions(balance, calculator);
    }
    @Test void rejectsLevelOutOfRange() {
        when(upgrades.getMaxLevel()).thenReturn(50);
        for (int level : new int[]{0, -1, 51, Integer.MAX_VALUE})
            assertThrows(BusinessException.class, () -> controller("dev").preview(level, request("::1"), new MockHttpServletResponse()));
        verifyNoInteractions(balance, calculator);
    }
    @Test void mvcInvalidLevelUses400WithActualGlobalAdvice() throws Exception {
        when(upgrades.getMaxLevel()).thenReturn(50);
        var mvc = MockMvcBuilders.standaloneSetup(controller("local")).setControllerAdvice(new GlobalExceptionHandler()).build();
        for (String value : new String[]{"0", "51", "abc"})
            mvc.perform(get("/api/dev/balance-lab/aliens").param("level", value)
                    .with(req -> { req.setRemoteAddr("127.0.0.1"); return req; })).andExpect(status().isBadRequest());
        mvc.perform(get("/api/dev/balance-lab/aliens").with(req -> { req.setRemoteAddr("192.168.1.1"); return req; }))
                .andExpect(status().isForbidden());
    }
    @ParameterizedTest @ValueSource(strings = {"production", "prod", "local,production", "dev,prod", "test"})
    void profileExcludesControllerAndRuntimeDefenseRejects(String profiles) {
        new ApplicationContextRunner().withPropertyValues("spring.profiles.active=" + profiles)
                .withUserConfiguration(DevelopmentBalanceLabController.class)
                .run(context -> assertEquals(0, context.getBeansOfType(DevelopmentBalanceLabController.class).size()));
        assertThrows(AuthException.class, () -> controller(profiles.split(","))
                .preview(1, request("127.0.0.1"), new MockHttpServletResponse()));
    }
}
