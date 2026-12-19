package com.denfense.server.service;

import com.denfense.server.auth.AccountPrincipal;
import com.denfense.server.auth.AuthException;
import com.denfense.server.dto.battle.AlphaMatchDtos.*;
import com.denfense.server.dto.battle.BattleAttackSnapshotDtos;
import com.denfense.server.dto.battle.BattleSessionRosterDtos.*;
import com.denfense.server.dto.battle.BattleSettlementDtos;
import com.denfense.server.exception.BusinessException;
import com.denfense.server.exception.ErrorCode;
import com.denfense.server.service.balance.BalanceVersionRegistry;
import lombok.RequiredArgsConstructor;
import org.springframework.context.annotation.Profile;
import org.springframework.stereotype.Service;

import java.security.SecureRandom;
import java.time.Duration;
import java.util.*;

/** Single-process alpha only. Serialize pairing, cancellation and both ready votes with the entry charge. */
@Service
@Profile("(local | dev) & !prod & !production")
@RequiredArgsConstructor
public class AlphaMatchService {
    private static final long JOIN_MS = Duration.ofMinutes(3).toMillis();
    private static final long HOST_TIMEOUT_MS = Duration.ofSeconds(120).toMillis();
    private static final long REPLAY_MS = Duration.ofMinutes(10).toMillis();
    private static final int CAPACITY = 2048;
    private final Map<UUID, Ticket> tickets = new LinkedHashMap<>();
    private final SecureRandom random = new SecureRandom();
    private final PlanetProgressionService progression;
    private final BalanceVersionRegistry versions;
    private final BattleSessionRosterAuthorityAdapter rosters;
    private final BattleEntryAttackSnapshotService catalog;
    private final BattleSettlementService settlements;
    private final BattleSettlementLookup ledger;

    // Reserve the entire Alpha namespace even after restart or in-memory ticket expiry.
    public static void rejectLegacySession(String sessionId) {
        if (sessionId != null && sessionId.trim().matches("[Aa][0-9a-fA-F]{32}")) {
            throw new BusinessException(ErrorCode.BATTLE_ROSTER_REGISTRATION_FORBIDDEN);
        }
    }

    public synchronized Response start(AccountPrincipal caller, Request request) {
        if (request == null || request.requestId() == null || request.mode() == null
                || request.mapId() == null || request.mapId().isBlank()
                || (request.mode() == Mode.JOIN ? !request.code().matches("[0-9]{6}") : !request.code().isEmpty())) {
            throw new BusinessException(ErrorCode.INVALID_REQUEST);
        }
        purge(System.currentTimeMillis());
        if (tickets.containsKey(request.requestId())) {
            var previous = owned(caller, request.requestId());
            if (!previous.request.equals(request)) throw new BusinessException(ErrorCode.BATTLE_REQUEST_CONFLICT);
            return previous.response();
        }
        if (tickets.size() >= CAPACITY || tickets.values().stream().anyMatch(t -> t.occupies(caller.userId()))) {
            throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
        }
        var planet = progression.getProgress(caller.username()).planets().stream()
                .filter(p -> p.mapId().equals(request.mapId())).findFirst()
                .orElseThrow(() -> new BusinessException(ErrorCode.PLANET_NOT_FOUND));
        if (!planet.unlocked()) throw new BusinessException(ErrorCode.PLANET_LOCKED);

        long now = System.currentTimeMillis();
        purge(now);
        Room room = tickets.values().stream().map(Ticket::room)
                .filter(r -> r.status == Status.WAITING && r.mapId.equals(request.mapId()))
                .filter(r -> request.mode() != Mode.CREATE && request.code().equals(r.code))
                .findFirst().orElse(null);
        Role role;
        if (room == null) {
            if (request.mode() == Mode.JOIN) throw new BusinessException(ErrorCode.RESOURCE_NOT_FOUND);
            room = new Room(request.mapId(), request.mode() == Mode.CREATE ? invitation() : "", caller.username());
            role = Role.HOST;
        } else {
            room.client = caller.username();
            room.status = Status.MATCHED;
            role = Role.CLIENT;
        }
        room.deadline = now + JOIN_MS;
        var ticket = new Ticket(request, caller.userId(), role, room);
        tickets.put(request.requestId(), ticket);
        return ticket.response();
    }

    public synchronized Response status(AccountPrincipal caller, UUID id) {
        return owned(caller, id).response();
    }

    public synchronized Response active(AccountPrincipal caller) {
        purge(System.currentTimeMillis());
        return tickets.values().stream().filter(t -> t.occupies(caller.userId())).findFirst()
                .orElseThrow(() -> new BusinessException(ErrorCode.RESOURCE_NOT_FOUND)).response();
    }

    public synchronized Response heartbeat(AccountPrincipal caller, UUID id) {
        Ticket ticket = matched(caller, id);
        if (ticket.role != Role.HOST) throw AuthException.forbidden();
        Room room = ticket.room;
        if (!room.registered || room.released.contains(Role.HOST))
            throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
        if (!room.closed) room.renewHost(System.currentTimeMillis());
        return ticket.response();
    }

    public synchronized Response abandon(AccountPrincipal caller, UUID id) {
        Ticket ticket = matched(caller, id);
        if (ticket.role != Role.CLIENT) throw AuthException.forbidden();
        Room room = ticket.room;
        if (room.clientAbandoned) return ticket.response();
        if (!room.registered || room.closed || room.released.contains(Role.CLIENT))
            throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
        room.clientAbandoned = true;
        room.released.add(Role.CLIENT);
        return ticket.response();
    }

    public synchronized Response cancel(AccountPrincipal caller, UUID id) {
        Ticket ticket = owned(caller, id);
        if (ticket.room.registered) throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
        if (!ticket.room.closed) ticket.room.close(Status.CANCELLED, System.currentTimeMillis());
        return ticket.response();
    }

    public synchronized Response leave(AccountPrincipal caller, UUID id) {
        Ticket ticket = owned(caller, id);
        if (!ticket.room.registered) return cancel(caller, id);
        // A live registration ends via settlement, host expiry or explicit client abandonment.
        // Replaying leave for a closed ticket must never release a newer match.
        if (!ticket.room.closed) throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
        return ticket.response();
    }

    public synchronized RegisterResponse ready(AccountPrincipal caller, UUID id, RegisterRequest body) {
        var ticket = matched(caller, id);
        Room room = ticket.room;
        if (room.closed || room.released.contains(ticket.role))
            throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
        var canonical = new RegisterRequest(room.session, room.mapId, versions.getBalanceVersion(),
                versions.getContentHash(), List.of(new Player(1, room.host), new Player(2, room.client)));
        if (body == null || !room.session.equals(body.battleSessionId()) || !room.mapId.equals(body.mapId())
                || !canonical.balanceVersion().equals(body.balanceVersion())
                || !canonical.contentHash().equalsIgnoreCase(body.contentHash())
                || body.players() == null || body.players().size() != 2
                || !body.players().containsAll(canonical.players())) {
            throw new BusinessException(ErrorCode.BATTLE_ROSTER_REGISTRATION_INVALID);
        }
        if (!room.registered) {
            room.ready.add(ticket.role);
            if (room.ready.size() < 2) return new RegisterResponse(room.session, "WAITING", 1);
            try {
                rosters.register(canonical);
            } catch (RuntimeException failure) {
                room.close(Status.CANCELLED, System.currentTimeMillis());
                throw failure;
            }
            room.registered = true;
            long now = System.currentTimeMillis();
            room.rosterDeadline = now + BattleSessionRosterRegistry.ROSTER_TTL_MILLIS;
            room.renewHost(now);
        }
        return new RegisterResponse(room.session, "REGISTERED", 2);
    }

    public synchronized BattleAttackSnapshotDtos.Response snapshots(AccountPrincipal caller, UUID id, String playerId) {
        Room room = hostRoom(caller, id);
        if (room.closed || (!room.host.equals(playerId) && !room.client.equals(playerId)))
            throw AuthException.forbidden();
        return catalog.getForPlayer(playerId);
    }

    public synchronized BattleSettlementDtos.Response settle(AccountPrincipal caller, UUID id,
                                                              BattleSettlementDtos.Request body) {
        Room room = hostRoom(caller, id);
        if (!room.registered || body == null || !room.session.equals(body.battleSessionId())
                || !room.mapId.equals(body.mapId())) throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
        BattleSettlementDtos.Response result;
        try {
            result = settlements.settle(body, room.clientAbandoned ? Set.of(2) : Set.of());
        } catch (RuntimeException failure) {
            // The writer commits separately from the grant. A persisted result may only be replayed,
            // never re-opened for a new vote, disconnect timeout or a retroactive forfeit.
            if (!room.closed && ledger.bySession(room.session) != null)
                room.close(Status.MATCHED, System.currentTimeMillis());
            throw failure;
        }
        room.settled = true;
        if (!room.closed) room.close(Status.MATCHED, System.currentTimeMillis());
        return new BattleSettlementDtos.Response(result.battleSessionId(), result.status(), result.alreadyProcessed(),
                result.rewards().stream().filter(r -> r.userId() == caller.userId()).toList());
    }

    private Ticket owned(AccountPrincipal caller, UUID id) {
        purge(System.currentTimeMillis());
        Ticket ticket = tickets.get(id);
        if (ticket == null || ticket.userId != caller.userId()) throw new BusinessException(ErrorCode.RESOURCE_NOT_FOUND);
        return ticket;
    }

    private Ticket matched(AccountPrincipal caller, UUID id) {
        Ticket ticket = owned(caller, id);
        if (ticket.room.status != Status.MATCHED) throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
        return ticket;
    }

    private Room hostRoom(AccountPrincipal caller, UUID id) {
        var ticket = matched(caller, id);
        if (ticket.role != Role.HOST) throw AuthException.forbidden();
        return ticket.room;
    }

    private String invitation() {
        for (int attempt = 0; attempt < 32; attempt++) {
            String code = Integer.toString(100000 + random.nextInt(900000));
            if (tickets.values().stream().noneMatch(t -> t.room.code.equals(code))) return code;
        }
        throw new BusinessException(ErrorCode.BATTLE_ENTRY_CONFLICT);
    }

    synchronized void purge(long now) {
        tickets.values().removeIf(ticket -> {
            Room room = ticket.room;
            if (!room.closed && now >= room.deadline) room.close(Status.EXPIRED, room.deadline);
            return room.closed && now >= room.deadline;
        });
    }

    private record Ticket(Request request, long userId, Role role, Room room) {
        boolean occupies(long accountId) {
            return userId == accountId && !room.closed && !room.released.contains(role);
        }

        Response response() {
            return new Response(request.requestId(), room.status, room.mapId, room.code,
                    room.session, role, userId, room.host, room.client, room.registered,
                    room.registered && role == Role.CLIENT && occupies(userId), room.settled, room.clientAbandoned);
        }
    }

    private static final class Room {
        final String session = "A" + UUID.randomUUID().toString().replace("-", "");
        final String mapId;
        final String code;
        final String host;
        final Set<Role> ready = EnumSet.noneOf(Role.class);
        final Set<Role> released = EnumSet.noneOf(Role.class);
        String client = "";
        Status status = Status.WAITING;
        boolean registered;
        boolean clientAbandoned;
        boolean settled;
        boolean closed;
        long rosterDeadline;
        long deadline;

        Room(String mapId, String code, String host) {
            this.mapId = mapId;
            this.code = code;
            this.host = host;
        }

        void renewHost(long now) {
            deadline = Math.min(rosterDeadline, now + HOST_TIMEOUT_MS);
        }

        void close(Status status, long now) {
            this.status = status;
            closed = true;
            deadline = now + REPLAY_MS;
        }
    }
}
