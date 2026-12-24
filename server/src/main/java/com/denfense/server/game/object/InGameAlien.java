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

    private final AlienSpec alienSpec;
    // Keep sealed DNA in the existing pending field. Even a DNA-free locked Mythic
    // must reject injectors, so permission cannot be inferred from the DNA value.
    @Getter(lombok.AccessLevel.NONE)
    private final boolean mutationLocked;
    private final MutationType pendingMutationType;
    @Setter(lombok.AccessLevel.NONE)
    private MutationType activeMutationType;
    
    private int mutationRerollCount;    // 재변이 리롤 횟수 카운터

    public InGameAlien(Long id, AlienSpec alienSpec, MutationType pendingMutationType, MutationType activeMutationType, int mutationRerollCount, int gridX, int gridY) {
        this(id, alienSpec, pendingMutationType, activeMutationType, mutationRerollCount, gridX, gridY, false);
    }

    public InGameAlien(Long id, AlienSpec alienSpec, MutationType pendingMutationType, MutationType activeMutationType,
                       int mutationRerollCount, int gridX, int gridY, boolean mythicOwned) {
        super(id, gridX, gridY);
        this.alienSpec = alienSpec;
        this.mutationLocked = alienSpec.getGrade() == AlienSpec.Grade.MYTHIC && !mythicOwned;
        this.mutationRerollCount = mutationRerollCount;
        MutationType dna = activeMutationType != null && activeMutationType != MutationType.NONE
                ? activeMutationType : pendingMutationType;
        this.pendingMutationType = mutationLocked && dna != null ? dna : MutationType.NONE;
        this.activeMutationType = !mutationLocked && dna != null ? dna : MutationType.NONE;
    }

    public boolean canUseMutation() {
        return !mutationLocked;
    }

    public void setActiveMutationType(MutationType activeMutationType) {
        if (mutationLocked) throw new IllegalStateException("미해금 신화의 변이는 봉인됩니다.");
        this.activeMutationType = activeMutationType != null ? activeMutationType : MutationType.NONE;
    }

    /** Legacy pending-only state is normalized without overwriting an existing active DNA. */
    public void setPendingMutationType(MutationType pendingMutationType) {
        if (this.activeMutationType == MutationType.NONE)
            setActiveMutationType(pendingMutationType);
    }

    @Override
    public BoardObjectType getObjectType() {
        return BoardObjectType.ALIEN;
    }
}
