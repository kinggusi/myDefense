package com.denfense.server.auth;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;
import java.util.Optional;

public interface GuestCredentialRepository extends JpaRepository<GuestCredential, String> {
    @Query("""
            select g.secretHash from GuestCredential g
            where g.user.id = :userId
              and not exists (select e.id from ExternalIdentity e where e.user = g.user)
              and not exists (select c.username from LocalDeveloperCredential c where c.user = g.user)
            """)
    Optional<String> findUnlinkedGuestHash(@Param("userId") long userId);
}
