package com.denfense.server.staging;

import lombok.RequiredArgsConstructor;
import org.springframework.boot.availability.ApplicationAvailability;
import org.springframework.boot.availability.ReadinessState;
import org.springframework.context.annotation.Profile;
import org.springframework.dao.DataAccessException;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@Profile("staging")
@RequiredArgsConstructor
class StagingReadinessController {
    private final ApplicationAvailability availability;
    private final JdbcTemplate jdbc;

    // Loopback-only Nginx auth_request probe. Builds without the tester gate have no such route.
    @GetMapping("/internal/tester-gate")
    ResponseEntity<Void> testerGate() {
        return ResponseEntity.noContent().cacheControl(CacheControl.noStore())
                .header("X-MyDefense-Game-Api", "1").build();
    }

    @GetMapping("/internal/ready")
    ResponseEntity<Void> ready() {
        boolean up = availability.getReadinessState() == ReadinessState.ACCEPTING_TRAFFIC && databaseReady();
        return ResponseEntity.status(up ? HttpStatus.OK : HttpStatus.SERVICE_UNAVAILABLE)
                .cacheControl(CacheControl.noStore()).build();
    }

    private boolean databaseReady() {
        try {
            return Integer.valueOf(1).equals(jdbc.queryForObject("SELECT 1", Integer.class));
        } catch (DataAccessException unavailable) {
            return false;
        }
    }
}
