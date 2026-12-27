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
public final class StagingTesterGate {
    private static final Path DEFAULT_FILE = Path.of("/etc/mydefense-testers/approved");
    private static final Pattern CODE = Pattern.compile("[0-9a-f]{20}");
    private final Path approved;
    private final GuestCredentialRepository guests;
    private final AuthSessionFamilyRepository families;

    StagingTesterGate(Environment environment, GuestCredentialRepository guests, AuthSessionFamilyRepository families) {
        this.guests = guests;
        this.families = families;
        approved = environment.matchesProfiles("staging")
                ? Path.of(environment.getProperty("MYDEFENSE_TESTERS_FILE", DEFAULT_FILE.toString())) : null;
    }

    public boolean enabled() { return approved != null; }

    // A peer never receives the other player's approval code.
    public boolean permitsParticipant(AccountPrincipal player) {
        if (!enabled()) return true;
        var family = families.findById(player.sessionFamilyId()).orElse(null);
        if (family == null || !family.activeAt(java.time.Instant.now())
                || family.getUser().getId() != player.userId()
                || !player.username().equals(family.getUser().getUsername())) return false;
        return guests.findUnlinkedGuestHash(player.userId()).map(this::approvalCode).filter(this::isApproved).isPresent();
    }

    private String approvalCode(String hash) {
        return AuthSecrets.hash("mydefense-staging-v1:" + hash).substring(0, 20);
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
        String code = approvalCode(secretHash);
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
