package com.denfense.server.dto.battle;

import java.util.UUID;

public final class AlphaMatchDtos {
    private AlphaMatchDtos() {}

    public enum Mode { AUTO, CREATE, JOIN }
    public enum Role { HOST, CLIENT }
    public enum Status { WAITING, MATCHED, CANCELLED, EXPIRED }

    public record Request(UUID requestId, Mode mode, String mapId, String code) {
        public Request {
            code = code == null ? "" : code;
        }
    }

    public record Response(UUID requestId, Status status, String mapId, String code, String battleSessionId,
                           Role role, long userId, String hostPlayerId, String clientPlayerId,
                           boolean registered, boolean canReconnect, boolean settled, boolean clientAbandoned) {}
}
