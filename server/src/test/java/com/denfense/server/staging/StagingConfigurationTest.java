package com.denfense.server.staging;

import com.denfense.server.test.DataInit;
import java.util.Base64;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.boot.availability.ApplicationAvailability;
import org.springframework.boot.availability.ReadinessState;
import org.springframework.boot.test.context.ConfigDataApplicationContextInitializer;
import org.springframework.boot.test.context.runner.ApplicationContextRunner;
import org.springframework.dao.DataAccessResourceFailureException;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;

import static org.assertj.core.api.Assertions.assertThat;
import static org.mockito.Mockito.*;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.*;

class StagingConfigurationTest {
    private final ApplicationContextRunner runner = new ApplicationContextRunner()
            .withInitializer(new ConfigDataApplicationContextInitializer())
            .withUserConfiguration(StagingConfiguration.class);
    private final ApplicationContextRunner staging = runner.withPropertyValues(
            "spring.profiles.active=staging",
            "DB_URL=jdbc:mysql://127.0.0.1:3306/mydefense_staging", "DB_USERNAME=mydefense_app",
            "DB_PASSWORD=test-only", "JWT_SECRET=" + Base64.getEncoder().encodeToString(new byte[32]));

    @Test
    void loadsStagingWithoutLocalFixtureOrPublicDocs() {
        staging.withUserConfiguration(DataInit.class).run(context -> {
            assertThat(context).hasNotFailed().hasSingleBean(StagingConfiguration.class).doesNotHaveBean(DataInit.class);
            var env = context.getEnvironment();
            assertThat(env.getProperty("spring.datasource.hikari.maximum-pool-size")).isEqualTo("5");
            assertThat(env.getProperty("spring.jpa.show-sql")).isEqualTo("false");
            assertThat(env.getProperty("springdoc.api-docs.enabled")).isEqualTo("false");
            assertThat(env.getProperty("springdoc.swagger-ui.enabled")).isEqualTo("false");
            assertThat(env.getProperty("spring.h2.console.enabled")).isEqualTo("false");
            assertThat(env.getProperty("balance.alien-spec.seed-enabled")).isEqualTo("true");
            assertThat(env.getProperty("mydefense.battle.allow-anonymous-entry-snapshots")).isEqualTo("false");
        });
    }

    @ParameterizedTest
    @ValueSource(strings = {"spring.profiles.active=staging,local", "spring.profiles.active=dev,staging",
            "spring.profiles.active=staging,prod", "DB_URL=jdbc:h2:mem:unsafe", "DB_USERNAME=root",
            "DB_PASSWORD=", "JWT_SECRET=", "JWT_SECRET=invalid!", "JWT_SECRET=YQ==",
            "spring.jpa.hibernate.ddl-auto=create-drop", "spring.sql.init.mode=always", "server.address=0.0.0.0"})
    void rejectsUnsafeOverrides(String override) {
        staging.withPropertyValues(override).run(context -> {
            assertThat(context).hasFailed();
            assertThat(context.getStartupFailure()).isInstanceOf(IllegalStateException.class)
                    .hasMessageMatching("(?i).*staging.*");
        });
    }

    @Test
    void defaultProfileKeepsH2WithoutStagingEndpoints() {
        runner.withUserConfiguration(StagingReadinessController.class).run(context -> {
            assertThat(context).hasNotFailed().doesNotHaveBean(StagingConfiguration.class)
                    .doesNotHaveBean(StagingReadinessController.class);
            assertThat(context.getEnvironment().getProperty("spring.datasource.url")).startsWith("jdbc:h2:");
        });
    }

    @Test
    void readinessRequiresRunnersAndDatabaseAndNeverReturnsExceptionDetails() throws Exception {
        var availability = mock(ApplicationAvailability.class);
        var jdbc = mock(JdbcTemplate.class);
        var mvc = MockMvcBuilders.standaloneSetup(new StagingReadinessController(availability, jdbc)).build();
        mvc.perform(get("/internal/tester-gate")).andExpect(status().isNoContent())
                .andExpect(header().string("Cache-Control", "no-store"));
        when(availability.getReadinessState()).thenReturn(ReadinessState.REFUSING_TRAFFIC, ReadinessState.ACCEPTING_TRAFFIC);
        mvc.perform(get("/internal/ready")).andExpect(status().isServiceUnavailable());
        verifyNoInteractions(jdbc);
        when(jdbc.queryForObject("SELECT 1", Integer.class)).thenReturn(1)
                .thenThrow(new DataAccessResourceFailureException("private details"));
        mvc.perform(get("/internal/ready")).andExpect(status().isOk())
                .andExpect(header().string("Cache-Control", "no-store"));
        mvc.perform(get("/internal/ready")).andExpect(status().isServiceUnavailable())
                .andExpect(content().string(""));
    }
}
