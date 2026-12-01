-- 0006_comps_hub.sql
-- Comps hub (ADR 0007): the "comp" becomes the single source-of-truth guide, surfaced by three
-- views (tierlist / conditions / early game). Extends the existing comp tables (0001) and adds the
-- condition + early-game tables. Engine InnoDB, charset utf8mb4. Everything is tied to game_version.

-- ---------------------------------------------------------------------------
-- comp — enrich into the full guide
-- ---------------------------------------------------------------------------
-- `description` is dropped in favour of `rationale` (table is empty, no data loss).
ALTER TABLE `comp` DROP COLUMN `description`;

-- Tier is required at creation (API-enforced); DEFAULT keeps the ALTER safe.
ALTER TABLE `comp`
    MODIFY COLUMN `tier` ENUM('S', 'A', 'B', 'C', 'X') NOT NULL DEFAULT 'X';

ALTER TABLE `comp`
    ADD COLUMN `icon_unit_id` BIGINT UNSIGNED NULL AFTER `tier`,
    ADD COLUMN `rationale`    TEXT            NULL AFTER `icon_unit_id`,
    ADD COLUMN `notes`        TEXT            NULL AFTER `rationale`,
    ADD COLUMN `sort_order`   INT             NOT NULL DEFAULT 0 AFTER `notes`,
    ADD COLUMN `updated_at`   DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP
                                              ON UPDATE CURRENT_TIMESTAMP AFTER `created_at`,
    ADD KEY `ix_comp_icon_unit` (`icon_unit_id`),
    ADD CONSTRAINT `fk_comp_icon_unit` FOREIGN KEY (`icon_unit_id`)
        REFERENCES `unit` (`id`) ON DELETE SET NULL;

-- comp_unit already carries star_level, is_carry and board_pos (VARCHAR(4), e.g. 'A1'..'G4') — kept.

-- ---------------------------------------------------------------------------
-- Conditions view: "this item makes this comp <contextual tier>"
-- contextual_tier is independent from comp.tier (never written back).
-- ---------------------------------------------------------------------------
CREATE TABLE `comp_condition` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `trigger_type`    ENUM('item')    NOT NULL DEFAULT 'item',  -- extensible: augment/emblem/anomaly later
    `trigger_item_id` BIGINT UNSIGNED NOT NULL,
    `comp_id`         BIGINT UNSIGNED NOT NULL,
    `contextual_tier` ENUM('S', 'A', 'B', 'C', 'X') NOT NULL,
    `note`            TEXT            NULL,
    `sort_order`      INT             NOT NULL DEFAULT 0,
    `created_by`      BIGINT UNSIGNED NULL,
    `created_at`      DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `updated_at`      DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `ix_comp_condition_game_version` (`game_version_id`),
    KEY `ix_comp_condition_trigger_item` (`trigger_item_id`),
    KEY `ix_comp_condition_comp` (`comp_id`),
    KEY `ix_comp_condition_created_by` (`created_by`),
    CONSTRAINT `fk_comp_condition_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_comp_condition_trigger_item` FOREIGN KEY (`trigger_item_id`)
        REFERENCES `item` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_comp_condition_comp` FOREIGN KEY (`comp_id`)
        REFERENCES `comp` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_comp_condition_created_by` FOREIGN KEY (`created_by`)
        REFERENCES `user` (`id`) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ---------------------------------------------------------------------------
-- Early game view
-- ---------------------------------------------------------------------------
-- The early boards themselves are the "early comps" tierlist (each carries a tier).
CREATE TABLE `early_board` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `name`            VARCHAR(128)    NOT NULL,
    `tier`            ENUM('S', 'A', 'B', 'C', 'X') NOT NULL DEFAULT 'X',
    `note`            TEXT            NULL,
    `sort_order`      INT             NOT NULL DEFAULT 0,
    `created_by`      BIGINT UNSIGNED NULL,
    `created_at`      DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `updated_at`      DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `ix_early_board_game_version` (`game_version_id`),
    KEY `ix_early_board_created_by` (`created_by`),
    CONSTRAINT `fk_early_board_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_early_board_created_by` FOREIGN KEY (`created_by`)
        REFERENCES `user` (`id`) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- Hexagonal early board (same board_pos convention as comp_unit).
CREATE TABLE `early_board_unit` (
    `id`             BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `early_board_id` BIGINT UNSIGNED NOT NULL,
    `unit_id`        BIGINT UNSIGNED NOT NULL,
    `star_level`     TINYINT UNSIGNED NOT NULL DEFAULT 1,   -- 1..3
    `board_pos`      VARCHAR(4)      NULL,                  -- 'A1'..'G4'
    PRIMARY KEY (`id`),
    KEY `ix_early_board_unit_board` (`early_board_id`),
    KEY `ix_early_board_unit_unit` (`unit_id`),
    CONSTRAINT `fk_early_board_unit_board` FOREIGN KEY (`early_board_id`)
        REFERENCES `early_board` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_early_board_unit_unit` FOREIGN KEY (`unit_id`)
        REFERENCES `unit` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- n–n: an early board points to the comps it can transition into, ordered by importance.
CREATE TABLE `early_board_comp` (
    `early_board_id`   BIGINT UNSIGNED NOT NULL,
    `comp_id`          BIGINT UNSIGNED NOT NULL,
    `importance_order` INT             NOT NULL DEFAULT 0,
    PRIMARY KEY (`early_board_id`, `comp_id`),
    KEY `ix_early_board_comp_comp` (`comp_id`),
    CONSTRAINT `fk_early_board_comp_board` FOREIGN KEY (`early_board_id`)
        REFERENCES `early_board` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_early_board_comp_comp` FOREIGN KEY (`comp_id`)
        REFERENCES `comp` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- Champion holdings tierlist for the early game (one tier per unit and game version).
CREATE TABLE `unit_holding_tier` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `unit_id`         BIGINT UNSIGNED NOT NULL,
    `tier`            ENUM('S', 'A', 'B', 'C', 'X') NOT NULL DEFAULT 'X',
    `sort_order`      INT             NOT NULL DEFAULT 0,
    `note`            TEXT            NULL,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_holding_version_unit` (`game_version_id`, `unit_id`),
    KEY `ix_holding_unit` (`unit_id`),
    CONSTRAINT `fk_holding_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_holding_unit` FOREIGN KEY (`unit_id`)
        REFERENCES `unit` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
