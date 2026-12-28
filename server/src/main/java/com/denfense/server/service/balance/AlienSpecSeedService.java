package com.denfense.server.service.balance;

import com.denfense.server.balance.AlienSpecBalance;
import com.denfense.server.domain.AlienSpec;
import com.denfense.server.repository.AlienSpecRepository;
import jakarta.persistence.EntityManager;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.util.Comparator;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.Set;
import java.util.function.Function;
import java.util.stream.Collectors;

@Service
@RequiredArgsConstructor
public class AlienSpecSeedService {

    private final AlienSpecConsistencyProperties properties;
    private final AlienSpecRepository alienSpecRepository;
    private final BalanceRegistry balanceRegistry;
    private final EntityManager entityManager;

    @Transactional
    public AlienSpecSeedResult seed() {
        if (!properties.isSeedEnabled()) {
            return AlienSpecSeedResult.disabled();
        }

        Set<Long> existingIds = new HashSet<>(alienSpecRepository.findAllIds());
        Map<Long, AlienSpec> normalRoster = alienSpecRepository.findAllById(existingIds.stream()
                        .filter(id -> id >= 1 && id <= 28).toList()).stream()
                .collect(Collectors.toMap(AlienSpec::getId, Function.identity()));

        List<AlienSpecBalance> balances = balanceRegistry.getAllAlienSpecs().stream()
                .sorted(Comparator.comparingLong(AlienSpecBalance::alienId))
                .toList();

        int inserted = 0;
        int skipped = 0;

        for (AlienSpecBalance balance : balances) {
            long id = balance.alienId();

            if (existingIds.contains(id)) {
                migrateOriginalAttack(normalRoster.get(id), balance);
                // Preserve account foreign keys and customized records when upgrading the original four Mythics.
                if (id >= 29 && id <= 32 && "MYTHIC".equals(balance.grade())) {
                    alienSpecRepository.renameReleasedPlaceholder(id, AlienSpec.Grade.MYTHIC,
                            "MYTHIC " + (id - 28), "MYTHIC 등급의 강력한 왹져입니다.",
                            balance.name(), balance.description());
                }
                skipped++;
                continue;
            }

            AlienSpec entity = mapToEntity(balance);
            entityManager.persist(entity);
            inserted++;
        }

        if (inserted > 0) {
            entityManager.flush();
        }

        return new AlienSpecSeedResult(true, inserted, skipped);
    }

    // Only the original, uniform attack profiles qualify. Managed rows retain
    // their identity and account references; edited rows stay with the checker.
    private static void migrateOriginalAttack(AlienSpec spec, AlienSpecBalance balance) {
        if (spec == null || spec.getAtkSpeed() != 1.0 || spec.getRange() != 3.5
                || spec.getGrade() != AlienSpec.Grade.valueOf(balance.grade())
                || spec.getGrade() == AlienSpec.Grade.MYTHIC
                || spec.getBaseAtk() != balance.baseAttack() || spec.getBaseMp() != balance.baseMp()
                || spec.isLocked() != balance.isLocked()
                || !Objects.equals(spec.getName(), balance.name())
                || !Objects.equals(spec.getDescription(), balance.description())
                || !Objects.equals(spec.getEvolutionTargetId(), balance.evolutionTargetId())) return;
        spec.setAtkSpeed(balance.attackSpeed());
        spec.setRange(balance.attackRange());
    }

    private AlienSpec mapToEntity(AlienSpecBalance balance) {
        AlienSpec entity = new AlienSpec();
        entity.setId(balance.alienId());
        entity.setName(balance.name());
        entity.setDescription(balance.description());
        entity.setGrade(AlienSpec.Grade.valueOf(balance.grade()));
        entity.setBaseAtk(balance.baseAttack());
        entity.setBaseMp(balance.baseMp());
        entity.setAtkSpeed(balance.attackSpeed());
        entity.setRange(balance.attackRange());
        entity.setEvolutionTargetId(balance.evolutionTargetId());
        entity.setLocked(balance.isLocked());
        return entity;
    }
}
