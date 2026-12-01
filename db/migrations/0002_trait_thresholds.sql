-- 0002_trait_thresholds.sql
-- Synergy breakpoints per trait (e.g. 2/4/6 units) with their tier "style"
-- (1 bronze, 3 silver, 4 gold, 5 prismatic, 6 unique) from CommunityDragon trait
-- effects. Lets the builder colour active synergies by tier. Replaced on each sync.

CREATE TABLE `trait_threshold` (
    `id`        BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `trait_id`  BIGINT UNSIGNED NOT NULL,
    `min_units` SMALLINT UNSIGNED NOT NULL,   -- units needed to reach this tier
    `style`     TINYINT UNSIGNED NOT NULL,    -- tier tint: 1 bronze, 3 silver, 4 gold, 5 prismatic, 6 unique
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_trait_threshold` (`trait_id`, `min_units`),
    KEY `ix_trait_threshold_trait` (`trait_id`),
    CONSTRAINT `fk_trait_threshold_trait` FOREIGN KEY (`trait_id`)
        REFERENCES `trait` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
