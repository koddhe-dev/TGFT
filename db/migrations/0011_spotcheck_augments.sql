-- 0011_spotcheck_augments.sql
-- Spotcheck redesigned around TFT augment choices (ADR 0011). The generic quiz spotcheck from
-- 0001 (title/prompt/answers/is_correct) is replaced: there is NO single right answer here. A spot
-- is an augment-armory situation (a board image + a stage) with 3 proposed augments (each with an
-- optional reroll), the author's own pick + justification, and players' attempts (pick + reasoning).
--
-- The 0001 spotcheck* tables were never wired to any repository/endpoint (greenfield), so they are
-- dropped and rebuilt rather than migrated. Also adds augment.effect_text (CommunityDragon / manual)
-- so cards can show the augment effect — tft-augments.json ships only id/name/image (ADR 0011 §3).
-- Engine InnoDB, charset utf8mb4.

-- ---------------------------------------------------------------------------
-- Augment effect text (nullable; filled by the CommunityDragon sync, manual fallback).
-- ---------------------------------------------------------------------------
ALTER TABLE `augment` ADD COLUMN `effect_text` TEXT NULL AFTER `name`;

-- ---------------------------------------------------------------------------
-- Drop the old generic quiz spotcheck (children first for the FKs).
-- ---------------------------------------------------------------------------
DROP TABLE IF EXISTS `spotcheck_attempt`;
DROP TABLE IF EXISTS `spotcheck_answer`;
DROP TABLE IF EXISTS `spotcheck_image`;
DROP TABLE IF EXISTS `spotcheck`;

-- ---------------------------------------------------------------------------
-- Spotcheck (augment choice). The author's own pick lives here so "author first" needs no attempt.
-- ---------------------------------------------------------------------------
CREATE TABLE `spotcheck` (
    `id`                     BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id`        BIGINT UNSIGNED NOT NULL,
    `stage`                  ENUM('2-1', '3-2', '4-2') NOT NULL,   -- the 3 augment armories
    `title`                  VARCHAR(128)    NULL,                 -- optional
    `prompt`                 TEXT            NULL,                 -- optional extra context
    `author_pick_augment_id` BIGINT UNSIGNED NOT NULL,            -- what the author would take
    `author_justification`   TEXT            NOT NULL,            -- and why (shown first after playing)
    `created_by`             BIGINT UNSIGNED NULL,
    `created_at`             DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `ix_spotcheck_game_version` (`game_version_id`),
    KEY `ix_spotcheck_created_by` (`created_by`),
    KEY `ix_spotcheck_author_pick` (`author_pick_augment_id`),
    CONSTRAINT `fk_spotcheck_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_author_pick` FOREIGN KEY (`author_pick_augment_id`)
        REFERENCES `augment` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_created_by` FOREIGN KEY (`created_by`)
        REFERENCES `user` (`id`) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ---------------------------------------------------------------------------
-- Spot images (≥1 enforced by the API). image_path is relative to the images volume.
-- ---------------------------------------------------------------------------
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

-- ---------------------------------------------------------------------------
-- The 3 proposed augment slots. first = the initial armory offer; second = the reroll (nullable,
-- the author may not know what was behind the reroll → NULL → client shows "reroll inconnu").
-- ---------------------------------------------------------------------------
CREATE TABLE `spotcheck_slot` (
    `id`                 BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `spotcheck_id`       BIGINT UNSIGNED NOT NULL,
    `slot_index`         TINYINT UNSIGNED NOT NULL,               -- 1..3
    `first_augment_id`   BIGINT UNSIGNED NOT NULL,
    `second_augment_id`  BIGINT UNSIGNED NULL,                    -- reroll (optional)
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_spotcheck_slot_index` (`spotcheck_id`, `slot_index`),
    KEY `ix_spotcheck_slot_first` (`first_augment_id`),
    KEY `ix_spotcheck_slot_second` (`second_augment_id`),
    CONSTRAINT `fk_spotcheck_slot_spotcheck` FOREIGN KEY (`spotcheck_id`)
        REFERENCES `spotcheck` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_slot_first` FOREIGN KEY (`first_augment_id`)
        REFERENCES `augment` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_slot_second` FOREIGN KEY (`second_augment_id`)
        REFERENCES `augment` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

-- ---------------------------------------------------------------------------
-- A player's attempt: their pick + reasoning. One per user (re-submitting updates it). Feeds both
-- the debate ("everyone's justifications after playing") and progress. NO is_correct.
-- ---------------------------------------------------------------------------
CREATE TABLE `spotcheck_attempt` (
    `id`                BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `spotcheck_id`      BIGINT UNSIGNED NOT NULL,
    `user_id`           BIGINT UNSIGNED NOT NULL,
    `chosen_augment_id` BIGINT UNSIGNED NOT NULL,
    `justification`     TEXT            NOT NULL,
    `created_at`        DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_spotcheck_attempt_user` (`spotcheck_id`, `user_id`),
    KEY `ix_spotcheck_attempt_spotcheck` (`spotcheck_id`),
    KEY `ix_spotcheck_attempt_user` (`user_id`),
    KEY `ix_spotcheck_attempt_augment` (`chosen_augment_id`),
    CONSTRAINT `fk_spotcheck_attempt_spotcheck` FOREIGN KEY (`spotcheck_id`)
        REFERENCES `spotcheck` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_attempt_user` FOREIGN KEY (`user_id`)
        REFERENCES `user` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_spotcheck_attempt_augment` FOREIGN KEY (`chosen_augment_id`)
        REFERENCES `augment` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
