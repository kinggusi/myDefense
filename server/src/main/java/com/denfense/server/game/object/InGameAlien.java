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
    // Legacy entry data may still carry inherited DNA in pendingMutationType.
    // New board objects expose one active Mutation at every grade.
    private final MutationType pendingMutationType = MutationType.NONE;
    @Setter(lombok.AccessLevel.NONE)
    private MutationType activeMutationType;
    
    private int mutationRerollCount;    // 재변이 리롤 횟수 카운터

    public InGameAlien(Long id, AlienSpec alienSpec, MutationType pendingMutationType, MutationType activeMutationType, int mutationRerollCount, int gridX, int gridY) {
        super(id, gridX, gridY);
        this.alienSpec = alienSpec;
        this.mutationRerollCount = mutationRerollCount;
        MutationType dna = activeMutationType != null && activeMutationType != MutationType.NONE
                ? activeMutationType : pendingMutationType;
        this.activeMutationType = dna != null ? dna : MutationType.NONE;
    }

    public void setActiveMutationType(MutationType activeMutationType) {
        this.activeMutationType = activeMutationType != null ? activeMutationType : MutationType.NONE;
    }

    /** Legacy pending-only state is normalized without overwriting an existing active DNA. */
    public void setPendingMutationType(MutationType pendingMutationType) {
        if (this.activeMutationType == null || this.activeMutationType == MutationType.NONE)
            this.activeMutationType = pendingMutationType != null ? pendingMutationType : MutationType.NONE;
    }

    @Override
    public BoardObjectType getObjectType() {
        return BoardObjectType.ALIEN;
    }
}
