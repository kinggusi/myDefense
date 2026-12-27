package com.denfense.server.staging;

import java.util.Base64;
import org.springframework.beans.factory.config.BeanFactoryPostProcessor;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.Profile;
import org.springframework.core.env.Environment;

@Configuration(proxyBeanMethods = false)
@Profile("staging")
class StagingConfiguration {
    // Fail before Hibernate or the local/dev data initializers can touch the database.
    @Bean
    static BeanFactoryPostProcessor stagingGuard(Environment env) {
        return factory -> {
            if (env.getActiveProfiles().length != 1) {
                throw new IllegalStateException("Staging must be the only active profile");
            }
            require(env, "server.address", "127.0.0.1");
            require(env, "server.port", "8080");
            require(env, "spring.datasource.driver-class-name", "com.mysql.cj.jdbc.Driver");
            require(env, "spring.datasource.url", "jdbc:mysql://127.0.0.1:3306/mydefense_staging");
            require(env, "spring.datasource.username", "mydefense_app");
            require(env, "spring.jpa.hibernate.ddl-auto", "validate");
            require(env, "spring.sql.init.mode", "never");
            if (env.getProperty("spring.datasource.password", "").isBlank()) {
                throw new IllegalStateException("Staging requires DB_PASSWORD");
            }
            if (!validKey(env.getProperty("mydefense.auth.signing-key-base64", ""))) {
                throw new IllegalStateException("Staging requires JWT_SECRET: Base64 of at least 32 bytes");
            }
        };
    }

    private static void require(Environment env, String name, String expected) {
        if (!expected.equals(env.getProperty(name))) {
            throw new IllegalStateException("Unsafe staging setting: " + name);
        }
    }

    private static boolean validKey(String key) {
        try {
            return Base64.getDecoder().decode(key).length >= 32;
        } catch (IllegalArgumentException invalid) {
            return false;
        }
    }
}
