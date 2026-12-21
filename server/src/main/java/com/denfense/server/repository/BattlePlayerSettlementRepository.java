package com.denfense.server.repository;

import com.denfense.server.domain.BattlePlayerSettlement;
import com.denfense.server.domain.SessionSource;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;

import java.util.List;

public interface BattlePlayerSettlementRepository extends JpaRepository<BattlePlayerSettlement, Long> {
    List<BattlePlayerSettlement> findByBattleSettlementId(Long battleSettlementId);

    interface PlanetBest {
        String getMapId();
        int getBestWave();
    }

    @Query("""
            select s.mapId as mapId, max(s.finalWave) as bestWave
            from BattlePlayerSettlement p join p.battleSettlement s
            where p.user.id = :userId and p.abandoned = false
              and s.sessionSource in :sources and s.status = com.denfense.server.domain.SettlementStatus.ACCEPTED
              and s.result in (com.denfense.server.domain.BattleResult.VICTORY, com.denfense.server.domain.BattleResult.DEFEAT)
              and exists (select r.id from BattleEntryReservation r where r.battleSessionId = s.battleSessionId
                          and r.status = com.denfense.server.domain.BattleEntryStatus.COMPLETED)
            group by s.mapId
            """)
    List<PlanetBest> findPlanetBests(@Param("userId") Long userId, @Param("sources") List<SessionSource> sources);
}
