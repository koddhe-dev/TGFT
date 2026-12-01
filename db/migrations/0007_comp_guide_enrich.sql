-- 0007_comp_guide_enrich.sql
-- Comps hub pass 2 (ADR 0008): enrich the comp guide with in-guide tierlists (items & augments),
-- playstyle tags and a third free-text zone. Extends the tables from 0001/0006. All new data is
-- optional (nullable / no rows required). Engine InnoDB, charset utf8mb4. Tied to the comp, which is
-- itself tied to game_version.

-- ---------------------------------------------------------------------------
-- comp — third free-text zone
-- ---------------------------------------------------------------------------
-- The guide already has `rationale` and `notes` (0006). Add a third free markdown zone so the
-- contributor has three distinct text areas (all optional, filled however they want).
ALTER TABLE `comp`
    ADD COLUMN `tips` TEXT NULL AFTER `notes`;

-- ---------------------------------------------------------------------------
-- comp_item_tier — the comp's own item tierlist (S/A/B/C/X)
-- ---------------------------------------------------------------------------
-- Independent from `comp_unit_item` (BiS per carry, kept). Scoped to the comp like comp_augment,
-- so no game_version_id (the comp carries it). Optional: a comp may have zero rows.
CREATE TABLE `comp_item_tier` (
    `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `comp_id`    BIGINT UNSIGNED NOT NULL,
    `item_id`    BIGINT UNSIGNED NOT NULL,
    `tier`       ENUM('S', 'A', 'B', 'C', 'X') NOT NULL DEFAULT 'X',
    `sort_order` INT             NOT NULL DEFAULT 0,   -- order within the tier (drag-and-drop)
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_comp_item_tier_comp_item` (`comp_id`, `item_id`),
    KEY `ix_comp_item_tier_comp` (`comp_id`),
    KEY `ix_comp_item_tier_item` (`item_id`),
    CONSTRAINT `fk_comp_item_tier_comp` FOREIGN KEY (`comp_id`)
        REFERENCES `comp` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_comp_item_tier_item` FOREIGN KEY (`item_id`)
        REFERENCES `item` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ---------------------------------------------------------------------------
-- comp_augment — reuse as the comp's augment tierlist (the ONLY augment input, ADR 0008)
-- ---------------------------------------------------------------------------
-- Add tier + sort_order. `priority` is kept (harmless) but `sort_order` within a tier now drives
-- ordering. Table is empty, so the new NOT NULL columns are safe with defaults.
ALTER TABLE `comp_augment`
    ADD COLUMN `tier`       ENUM('S', 'A', 'B', 'C', 'X') NOT NULL DEFAULT 'X' AFTER `augment_id`,
    ADD COLUMN `sort_order` INT NOT NULL DEFAULT 0 AFTER `tier`;

-- ---------------------------------------------------------------------------
-- comp_tag — playstyle tags (multi-select, filterable, extensible)
-- ---------------------------------------------------------------------------
-- Free vocabulary (e.g. 'fast 8', 'reroll', 'tempo', 'flex'…) so the front/bot can filter later.
-- Optional: a comp may have zero tags. Unique per comp to avoid duplicates.
CREATE TABLE `comp_tag` (
    `id`      BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `comp_id` BIGINT UNSIGNED NOT NULL,
    `tag`     VARCHAR(48)     NOT NULL,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_comp_tag_comp_tag` (`comp_id`, `tag`),
    KEY `ix_comp_tag_comp` (`comp_id`),
    KEY `ix_comp_tag_tag` (`tag`),
    CONSTRAINT `fk_comp_tag_comp` FOREIGN KEY (`comp_id`)
        REFERENCES `comp` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
