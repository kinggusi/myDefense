package com.denfense.server.repository;

import com.denfense.server.domain.User;
import org.springframework.data.jpa.repository.JpaRepository;

import java.util.Optional;
import java.util.Collection;
import java.util.List;
import jakarta.persistence.LockModeType;
import org.springframework.data.jpa.repository.Lock;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;

public interface UserRepository extends JpaRepository<User, Long> {

    // "SELECT * FROM game_users WHERE username = ?" 쿼리를 대신해줌
    Optional<User> findByUsername(String username);

    interface ProfileName {
        long getUserId();
        String getUsername();
        boolean getGuest();
    }

    // Match AuthService.isGuest without loading credential entities or multiplying
    // result rows when one player has linked more than one provider.
    @Query("""
            select u.id as userId, u.username as username,
                   case when exists (select e.id from ExternalIdentity e where e.user = u) then false
                        when exists (select c.username from LocalDeveloperCredential c where c.user = u) then false
                        else true end as guest
            from User u where u.id in :ids
            """)
    List<ProfileName> findProfileNames(@Param("ids") Collection<Long> ids);

    @Lock(LockModeType.PESSIMISTIC_WRITE)
    @Query("SELECT u FROM User u WHERE u.username = :username")
    Optional<User> findByUsernameForUpdate(@Param("username") String username);

    @Lock(LockModeType.PESSIMISTIC_WRITE)
    @Query("SELECT u FROM User u WHERE u.id = :id")
    Optional<User> findByIdForUpdate(@Param("id") Long id);

    @Lock(LockModeType.PESSIMISTIC_WRITE)
    @Query("SELECT u FROM User u WHERE u.id IN :ids ORDER BY u.id")
    List<User> findAllByIdInForUpdate(@Param("ids") Collection<Long> ids);
}
