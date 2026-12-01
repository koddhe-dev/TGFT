-- 0009_augment_item_tierlists.sql
-- Top-level "Tier List" tab (ADR 0009): the group's manual S/A/B/C/X theorycraft ranking of
-- augments and items. Only the ranking is stored — the reference data (name, icon, rarity,
-- category) already lives on `augment`/`item` and is reused, never duplicated.
--   augment_tier : one ranked augment per game version (rarity read from augment.tier).
--   item_tier    : one ranked item per game version (category read from item.category; the three
--                  item sub-tabs — craftable / emblem / forged=artifact — are disjoint slices of
--                  this single table, filtered by category).
-- Mirrors unit_holding_tier (0006). Engine InnoDB, charset utf8mb4. Tied to game_version.

CREATE TABLE `augment_tier` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `augment_id`      BIGINT UNSIGNED NOT NULL,
    `tier`            ENUM('S', 'A', 'B', 'C', 'X') NOT NULL DEFAULT 'X',
    `sort_order`      INT             NOT NULL DEFAULT 0,
    `note`            TEXT            NULL,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_augment_tier_version_augment` (`game_version_id`, `augment_id`),
    KEY `ix_augment_tier_game_version` (`game_version_id`),
    KEY `ix_augment_tier_augment` (`augment_id`),
    CONSTRAINT `fk_augment_tier_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_augment_tier_augment` FOREIGN KEY (`augment_id`)
        REFERENCES `augment` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `item_tier` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `item_id`         BIGINT UNSIGNED NOT NULL,
    `tier`            ENUM('S', 'A', 'B', 'C', 'X') NOT NULL DEFAULT 'X',
    `sort_order`      INT             NOT NULL DEFAULT 0,
    `note`            TEXT            NULL,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_item_tier_version_item` (`game_version_id`, `item_id`),
    KEY `ix_item_tier_game_version` (`game_version_id`),
    KEY `ix_item_tier_item` (`item_id`),
    CONSTRAINT `fk_item_tier_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_item_tier_item` FOREIGN KEY (`item_id`)
        REFERENCES `item` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
