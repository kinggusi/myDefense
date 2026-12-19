package com.denfense.server.game.object;

import com.denfense.server.domain.AlienSpec;
import com.denfense.server.domain.BoardObjectType;
import com.denfense.server.domain.MutationType;
import lombok.Getter;
import lombok.Setter;

/**
 * 인게임 메모리 상에서만 존재하는 유닛 객체 (POJO)
 * DB에 저장되지 않음.
 */
@Getter
@Setter
public class InGameAlien extends BoardObject {

    private AlienSpec alienSpec; // 유닛 스펙 정보
    @Setter(lombok.AccessLevel.NONE)
    private MutationType pendingMutationType; // legacy DTO 호환 필드. 새 상태에서는 NONE.
    
    @Setter(lombok.AccessLevel.NONE)
    private MutationType activeMutationType;  // 전 등급 즉시 적용되는 DNA
    
    private int mutationRerollCount;    // 재변이 리롤 횟수 카운터

    public InGameAlien(Long id, AlienSpec alienSpec, MutationType pendingMutationType, MutationType activeMutationType, int mutationRerollCount, int gridX, int gridY) {
        super(id, gridX, gridY);
        this.alienSpec = alienSpec;
        this.pendingMutationType = MutationType.NONE;
        this.mutationRerollCount = mutationRerollCount;

        MutationType targetActive = activeMutationType != null ? activeMutationType : MutationType.NONE;
        this.activeMutationType = targetActive != MutationType.NONE ? targetActive
                : pendingMutationType != null ? pendingMutationType : MutationType.NONE;
    }

    public void setActiveMutationType(MutationType activeMutationType) {
        this.activeMutationType = activeMutationType != null ? activeMutationType : MutationType.NONE;
        this.pendingMutationType = MutationType.NONE;
    }

    /** Legacy pending-only state is normalized without overwriting an existing active DNA. */
    public void setPendingMutationType(MutationType pendingMutationType) {
        if (this.activeMutationType == null || this.activeMutationType == MutationType.NONE)
            this.activeMutationType = pendingMutationType != null ? pendingMutationType : MutationType.NONE;
        this.pendingMutationType = MutationType.NONE;
    }

    @Override
    public BoardObjectType getObjectType() {
        return BoardObjectType.ALIEN;
    }
}
