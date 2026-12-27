package com.denfense.migration;

import org.flywaydb.core.Flyway;

public final class MigrateStaging {
    public static void main(String[] args) {
        String password = System.getenv("MIGRATION_PASSWORD");
        if (password == null || password.isBlank()) {
            throw new IllegalStateException("Missing MIGRATION_PASSWORD");
        }
        Flyway.configure()
                .dataSource("jdbc:mysql://127.0.0.1:3306/mydefense_staging", "mydefense_migrator", password)
                .cleanDisabled(true)
                .baselineOnMigrate(false)
                .validateMigrationNaming(true)
                .load().migrate();
    }
}
