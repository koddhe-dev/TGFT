-- 0010_discord_mapping.sql
-- Discord bot mapping (ADR 0010): lets the bot stay idempotent without ever touching the DB directly.
-- The bot reads/writes these two tables only through the API's /api/bot/** endpoints.
--   discord_channel_map       : which Discord channel hosts a tierlist or a comp guide.
--   discord_published_message : the ids of the messages the BOT posted (for targeted update/delete,
--                               so a rebuild never harms the human discussion).
-- Engine InnoDB, charset utf8mb4. Tied to game_version (a new Set = fresh mapping).

CREATE TABLE `discord_channel_map` (
    `id`              BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `game_version_id` BIGINT UNSIGNED NOT NULL,
    `kind`            ENUM('comp', 'tierlist_compos', 'tierlist_augments', 'tierlist_items') NOT NULL,
    `comp_id`         BIGINT UNSIGNED NULL,        -- set only when kind = 'comp'
    -- MySQL ignores NULLs in a UNIQUE index, so a generated key collapses NULL to 0 to keep the
    -- "one channel per (version, kind, comp)" guarantee for tierlist rows too. VIRTUAL (not STORED):
    -- InnoDB forbids ON DELETE CASCADE on the base column of a STORED generated column (error 1215).
    `comp_key`        BIGINT UNSIGNED AS (COALESCE(`comp_id`, 0)) VIRTUAL,
    `channel_id`      BIGINT UNSIGNED NOT NULL,    -- Discord channel snowflake
    `created_at`      DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_channel_map_version_kind_comp` (`game_version_id`, `kind`, `comp_key`),
    KEY `ix_channel_map_comp` (`comp_id`),
    CONSTRAINT `fk_channel_map_game_version` FOREIGN KEY (`game_version_id`)
        REFERENCES `game_version` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_channel_map_comp` FOREIGN KEY (`comp_id`)
        REFERENCES `comp` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;

CREATE TABLE `discord_published_message` (
    `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    `channel_id` BIGINT UNSIGNED NOT NULL,     -- Discord channel snowflake
    `message_id` BIGINT UNSIGNED NOT NULL,     -- message posted BY the bot (targeted delete/update)
    `comp_id`    BIGINT UNSIGNED NULL,         -- the comp this message documents, when applicable
    `posted_at`  DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_published_message` (`message_id`),
    KEY `ix_published_message_channel` (`channel_id`),
    KEY `ix_published_message_comp` (`comp_id`),
    CONSTRAINT `fk_published_message_comp` FOREIGN KEY (`comp_id`)
        REFERENCES `comp` (`id`) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
