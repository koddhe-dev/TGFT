-- 0001_initial_schema.sql
-- Initial TGFT schema: users, Data Dragon cache, compos, spotcheck.
-- Engine InnoDB, charset utf8mb4 (see CLAUDE.md). Scope = charter model only.

-- ---------------------------------------------------------------------------
-- Users
-- ---------------------------------------------------------------------------
CREATE TABLE `user` (
    `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `discord_id` BIGINT UNSIGNED NOT NULL,
    `username`   VARCHAR(64)     NOT NULL,
    `role`       ENUM('Admin', 'Contributeur', 'Membre') NOT NULL DEFAULT 'Membre',
    `joined_at`  DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_user_discord_id` (`discord_id`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ---------------------------------------------------------------------------
-- Data Dragon cache (versioned). New Set = new game_version row (ADR 0001).
-- ---------------------------------------------------------------------------
CREATE TABLE `game_version` (
    `id`               BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `ddragon_version`  VARCHAR(100)    NOT NULL,   -- CommunityDragon content marker, e.g. '16.13.7915903+branch.releases-16-13.content.release'
    `set_label`        VARCHAR(64)     NOT NULL,   -- e.g. 'Set 17 - Space Gods'
    `is_current`       TINYINT(1)      NOT NULL DEFAULT 0,
    `synced_at`        DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_game_version_ddragon` (`ddragon_version`),
    KEY `ix_game_version_is_current` (`is_current`)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `unit` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `ddragon_id`      VARCHAR(64)     NOT NULL,   -- e.g. 'TFT17_Xayah'
    `name`            VARCHAR(200)    NOT NULL,
    `cost`            TINYINT UNSIGNED NULL,       -- champion tier 1..5
    `image_path`      VARCHAR(500)    NULL,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_unit_version_ddragon` (`game_version_id`, `ddragon_id`),
    KEY `ix_unit_ddragon_id` (`ddragon_id`),
    CONSTRAINT `fk_unit_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `trait` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `ddragon_id`      VARCHAR(64)     NOT NULL,
    `name`            VARCHAR(200)    NOT NULL,
    `image_path`      VARCHAR(500)    NULL,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_trait_version_ddragon` (`game_version_id`, `ddragon_id`),
    KEY `ix_trait_ddragon_id` (`ddragon_id`),
    CONSTRAINT `fk_trait_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `item` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `ddragon_id`      VARCHAR(64)     NOT NULL,
    `name`            VARCHAR(200)    NOT NULL,
    `image_path`      VARCHAR(500)    NULL,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_item_version_ddragon` (`game_version_id`, `ddragon_id`),
    KEY `ix_item_ddragon_id` (`ddragon_id`),
    CONSTRAINT `fk_item_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `augment` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `ddragon_id`      VARCHAR(64)     NOT NULL,
    `name`            VARCHAR(200)    NOT NULL,
    `image_path`      VARCHAR(500)    NULL,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_augment_version_ddragon` (`game_version_id`, `ddragon_id`),
    KEY `ix_augment_ddragon_id` (`ddragon_id`),
    CONSTRAINT `fk_augment_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `unit_trait` (
    `unit_id`  BIGINT UNSIGNED NOT NULL,
    `trait_id` BIGINT UNSIGNED NOT NULL,
    PRIMARY KEY (`unit_id`, `trait_id`),
    KEY `ix_unit_trait_trait` (`trait_id`),
    CONSTRAINT `fk_unit_trait_unit` FOREIGN KEY (`unit_id`)
        REFERENCES `unit` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_unit_trait_trait` FOREIGN KEY (`trait_id`)
        REFERENCES `trait` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ---------------------------------------------------------------------------
-- Compos
-- ---------------------------------------------------------------------------
CREATE TABLE `comp` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `name`            VARCHAR(128)    NOT NULL,
    `tier`            VARCHAR(2)      NULL,        -- e.g. 'S', 'A', 'B'
    `description`     TEXT            NULL,
    `created_by`      BIGINT UNSIGNED NULL,
    `created_at`      DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `ix_comp_game_version` (`game_version_id`),
    KEY `ix_comp_created_by` (`created_by`),
    CONSTRAINT `fk_comp_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_comp_created_by` FOREIGN KEY (`created_by`)
        REFERENCES `user` (`id`) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `comp_unit` (
    `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `comp_id`    BIGINT UNSIGNED NOT NULL,
    `unit_id`    BIGINT UNSIGNED NOT NULL,
    `star_level` TINYINT UNSIGNED NOT NULL DEFAULT 1,   -- 1..3
    `is_carry`   TINYINT(1)      NOT NULL DEFAULT 0,
    `board_pos`  VARCHAR(4)      NULL,                  -- optional positioning, e.g. 'A1'
    PRIMARY KEY (`id`),
    KEY `ix_comp_unit_comp` (`comp_id`),
    KEY `ix_comp_unit_unit` (`unit_id`),
    CONSTRAINT `fk_comp_unit_comp` FOREIGN KEY (`comp_id`)
        REFERENCES `comp` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_comp_unit_unit` FOREIGN KEY (`unit_id`)
        REFERENCES `unit` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `comp_unit_item` (
    `id`           BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `comp_unit_id` BIGINT UNSIGNED NOT NULL,
    `item_id`      BIGINT UNSIGNED NOT NULL,
    `priority`     TINYINT UNSIGNED NOT NULL DEFAULT 0,
    PRIMARY KEY (`id`),
    KEY `ix_comp_unit_item_comp_unit` (`comp_unit_id`),
    KEY `ix_comp_unit_item_item` (`item_id`),
    CONSTRAINT `fk_comp_unit_item_comp_unit` FOREIGN KEY (`comp_unit_id`)
        REFERENCES `comp_unit` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_comp_unit_item_item` FOREIGN KEY (`item_id`)
        REFERENCES `item` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `comp_augment` (
    `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `comp_id`    BIGINT UNSIGNED NOT NULL,
    `augment_id` BIGINT UNSIGNED NOT NULL,
    `priority`   TINYINT UNSIGNED NOT NULL DEFAULT 0,
    PRIMARY KEY (`id`),
    KEY `ix_comp_augment_comp` (`comp_id`),
    KEY `ix_comp_augment_augment` (`augment_id`),
    CONSTRAINT `fk_comp_augment_comp` FOREIGN KEY (`comp_id`)
        REFERENCES `comp` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_comp_augment_augment` FOREIGN KEY (`augment_id`)
        REFERENCES `augment` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ---------------------------------------------------------------------------
-- Spotcheck
-- ---------------------------------------------------------------------------
CREATE TABLE `spotcheck` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `title`           VARCHAR(128)    NOT NULL,
    `prompt`          TEXT            NOT NULL,
    `explanation`     TEXT            NULL,
    `created_by`      BIGINT UNSIGNED NULL,
    `created_at`      DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `ix_spotcheck_game_version` (`game_version_id`),
    KEY `ix_spotcheck_created_by` (`created_by`),
    CONSTRAINT `fk_spotcheck_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_created_by` FOREIGN KEY (`created_by`)
        REFERENCES `user` (`id`) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `spotcheck_image` (
    `id`           BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `spotcheck_id` BIGINT UNSIGNED NOT NULL,
    `image_path`   VARCHAR(255)    NOT NULL,
    `ordering`     TINYINT UNSIGNED NOT NULL DEFAULT 0,
    PRIMARY KEY (`id`),
    KEY `ix_spotcheck_image_spotcheck` (`spotcheck_id`),
    CONSTRAINT `fk_spotcheck_image_spotcheck` FOREIGN KEY (`spotcheck_id`)
        REFERENCES `spotcheck` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `spotcheck_answer` (
    `id`           BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `spotcheck_id` BIGINT UNSIGNED NOT NULL,
    `text`         VARCHAR(255)    NOT NULL,
    `is_correct`   TINYINT(1)      NOT NULL DEFAULT 0,
    `ordering`     TINYINT UNSIGNED NOT NULL DEFAULT 0,
    PRIMARY KEY (`id`),
    KEY `ix_spotcheck_answer_spotcheck` (`spotcheck_id`),
    CONSTRAINT `fk_spotcheck_answer_spotcheck` FOREIGN KEY (`spotcheck_id`)
        REFERENCES `spotcheck` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `spotcheck_attempt` (
    `id`               BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `spotcheck_id`     BIGINT UNSIGNED NOT NULL,
    `user_id`          BIGINT UNSIGNED NOT NULL,
    `chosen_answer_id` BIGINT UNSIGNED NOT NULL,
    `is_correct`       TINYINT(1)      NOT NULL DEFAULT 0,
    `answered_at`      DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `ix_spotcheck_attempt_spotcheck` (`spotcheck_id`),
    KEY `ix_spotcheck_attempt_user` (`user_id`),
    KEY `ix_spotcheck_attempt_answer` (`chosen_answer_id`),
    CONSTRAINT `fk_spotcheck_attempt_spotcheck` FOREIGN KEY (`spotcheck_id`)
        REFERENCES `spotcheck` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_attempt_user` FOREIGN KEY (`user_id`)
        REFERENCES `user` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_attempt_answer` FOREIGN KEY (`chosen_answer_id`)
        REFERENCES `spotcheck_answer` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
