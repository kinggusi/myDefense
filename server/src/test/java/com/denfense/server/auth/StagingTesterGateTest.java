package com.denfense.server.auth;

import com.denfense.server.domain.User;
import com.denfense.server.repository.UserRepository;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.AutoConfigureMockMvc;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.context.TestConfiguration;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Primary;
import org.springframework.mock.env.MockEnvironment;
import org.springframework.test.context.ActiveProfiles;
import org.springframework.test.web.servlet.MockMvc;

import java.nio.file.Files;
import java.nio.file.Path;
import java.util.UUID;

import static org.assertj.core.api.Assertions.*;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.*;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.*;

@SpringBootTest(properties = "spring.datasource.url=jdbc:h2:mem:tester-gate;MODE=MySQL")
@AutoConfigureMockMvc
@ActiveProfiles("dev")
class StagingTesterGateTest {
    private static final Path FILE = Path.of(System.getProperty("java.io.tmpdir"), "testers-" + UUID.randomUUID());
    private final String secret = AuthSecrets.randomToken();
    private final String code = AuthSecrets.hash("mydefense-staging-v1:" + AuthSecrets.hash(secret)).substring(0, 20);

    // Use the real gate against the dev H2 fixture without relaxing staging's MySQL-only startup checks.
    @TestConfiguration
    static class TestGate {
        @Bean @Primary
        StagingTesterGate stagingTestGate(GuestCredentialRepository guests) {
            var env = new MockEnvironment().withProperty("MYDEFENSE_TESTERS_FILE", FILE.toString());
            env.setActiveProfiles("staging");
            return new StagingTesterGate(env, guests);
        }
    }

    @Autowired AuthService auth;
    @Autowired UserRepository users;
    @Autowired ExternalIdentityRepository identities;
    @Autowired MockMvc mvc;

    @AfterEach void cleanup() throws Exception { Files.deleteIfExists(FILE); }

    @Test void deniesBeforeCreatingUsersAndRechecksLiveTokens() throws Exception {
        long before = users.count();
        mvc.perform(post("/api/auth/guest").contentType("application/json")
                        .content("{\"guestSecret\":\"" + secret + "\"}"))
                .andExpect(status().isForbidden()).andExpect(header().string("Cache-Control", "no-store"))
                .andExpect(jsonPath("$.code").value("STAGING_APPROVAL_REQUIRED"))
                .andExpect(jsonPath("$.message").value(code));
        Files.writeString(FILE, code + "\n*\n");
        assertThatThrownBy(() -> auth.guest(secret)).isInstanceOf(AuthException.class).hasMessage(code);
        assertThat(users.count()).isEqualTo(before);

        Files.writeString(FILE, code + "\n");
        var session = auth.guest(secret);
        String bearer = "Bearer " + session.accessToken();
        mvc.perform(get("/api/auth/me").header("Authorization", bearer)).andExpect(status().isOk());
        assertThatThrownBy(() -> auth.guest(AuthSecrets.randomToken())).isInstanceOf(AuthException.class);
        assertThat(users.count()).isEqualTo(before + 1);

        Files.writeString(FILE, "");
        mvc.perform(get("/api/auth/me").header("Authorization", bearer))
                .andExpect(status().isForbidden()).andExpect(jsonPath("$.message").value(code));
        mvc.perform(post("/api/auth/refresh").contentType("application/json")
                        .content("{\"refreshToken\":\"" + session.refreshToken() + "\"}"))
                .andExpect(status().isForbidden()).andExpect(jsonPath("$.message").value(code));
        assertThatThrownBy(() -> auth.createSession(session.user().userId())).hasMessage(code);
        Files.writeString(FILE, code + "\n");
        assertThat(auth.refresh(session.refreshToken()).user()).isEqualTo(session.user());
    }

    @Test void missingOrdinaryAndLinkedAccountsDoNotQualify() throws Exception {
        Files.writeString(FILE, code + "\n");
        var ordinary = users.saveAndFlush(new User("not-a-tester", null));
        assertThatThrownBy(() -> auth.createSession(ordinary.getId())).isInstanceOf(AuthException.class);
        assertThatThrownBy(() -> auth.createSession(-1)).isInstanceOf(AuthException.class);
        var session = auth.guest(secret);
        var user = users.findById(session.user().userId()).orElseThrow();
        identities.saveAndFlush(new ExternalIdentity("GOOGLE", "test", "test-linked", user));
        assertThatThrownBy(() -> auth.authenticate(session.accessToken())).isInstanceOf(AuthException.class);
        assertThatThrownBy(() -> auth.guest(secret)).isInstanceOf(AuthException.class);
    }

    @Test void loopbackDoesNotBypassAuthenticationAndPublicMethodsAreExact() throws Exception {
        mvc.perform(get("/api/auth/me")).andExpect(status().isUnauthorized());
        mvc.perform(get("/api/users/sh1")).andExpect(status().isUnauthorized());
        mvc.perform(post("/api/auth/external")).andExpect(status().isUnauthorized());
        mvc.perform(post("/api/auth/providers")).andExpect(status().isUnauthorized());
        mvc.perform(get("/api/auth/providers")).andExpect(status().isOk());
        mvc.perform(post("/api/auth/logout").contentType("application/json")
                        .content("{\"refreshToken\":\"" + secret + "\"}"))
                .andExpect(status().isNoContent());
    }
}
