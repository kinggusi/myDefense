package com.denfense.server.auth;

import org.springframework.core.env.Environment;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Component;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.LinkOption;
import java.nio.file.Path;
import java.util.regex.Pattern;

@Component
final class StagingTesterGate {
    private static final Path DEFAULT_FILE = Path.of("/etc/mydefense-testers/approved");
    private static final Pattern CODE = Pattern.compile("[0-9a-f]{20}");
    private final Path approved;
    private final GuestCredentialRepository guests;

    StagingTesterGate(Environment environment, GuestCredentialRepository guests) {
        this.guests = guests;
        approved = environment.matchesProfiles("staging")
                ? Path.of(environment.getProperty("MYDEFENSE_TESTERS_FILE", DEFAULT_FILE.toString())) : null;
    }

    boolean requiresPrincipal(String method, String path) {
        if (approved == null) return false;
        return switch (method) {
            case "GET" -> !path.equals("/internal/ready") && !path.equals("/internal/tester-gate")
                    && !path.equals("/api/auth/providers");
            case "POST" -> !path.equals("/api/auth/guest") && !path.equals("/api/auth/refresh")
                    && !path.equals("/api/auth/logout");
            default -> true;
        };
    }

    void requireUser(long userId) {
        if (approved == null) return;
        requireGuestHash(guests.findUnlinkedGuestHash(userId).orElseThrow(AuthException::forbidden));
    }

    void requireGuestHash(String secretHash) {
        if (approved == null) return;
        String code = AuthSecrets.hash("mydefense-staging-v1:" + secretHash).substring(0, 20);
        if (!isApproved(code)) {
            throw new AuthException(HttpStatus.FORBIDDEN, "STAGING_APPROVAL_REQUIRED", code);
        }
    }

    // Re-open on every check so an atomic replacement revokes live sessions immediately.
    private boolean isApproved(String code) {
        try {
            if (!Files.isRegularFile(approved, LinkOption.NOFOLLOW_LINKS) || Files.size(approved) > 65536) return false;
            if (approved.equals(DEFAULT_FILE) && (!rootManaged(approved.getParent()) || !rootManaged(approved))) {
                return false;
            }
            boolean found = false;
            for (String line : Files.readAllLines(approved)) {
                if (!CODE.matcher(line).matches()) return false;
                if (code.equals(line)) found = true;
            }
            return found;
        } catch (IOException | SecurityException | UnsupportedOperationException unavailable) {
            return false;
        }
    }

    private static boolean rootManaged(Path path) throws IOException {
        var attributes = Files.readAttributes(path, "unix:uid,mode", LinkOption.NOFOLLOW_LINKS);
        return !Files.isSymbolicLink(path) && Integer.valueOf(0).equals(attributes.get("uid"))
                && ((int) attributes.get("mode") & 0022) == 0;
    }
}
