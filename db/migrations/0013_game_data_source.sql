-- 0013_game_data_source.sql
-- ADR 0012: game data now comes from the CommunityDragon teamplanner feed, one config-selected set
-- (PBE preview -> live is config-only). Additive & non-destructive: new columns + a soft-delete flag.
--
-- Rationale for each change:
--  * ddragon_version becomes NULL-able  -> the teamplanner feed carries no per-set version; NULL on PBE.
--  * source/patchline/set_key/status/provisional -> provenance of the current rows (which feed/env).
--  * set_key gets a UNIQUE key          -> the sync upserts a game_version by set_key (ddragon_version
--                                          can't be the key when NULL).
--  * unit.is_active                      -> roster churn (esp. PBE) soft-flags dropped units instead of
--                                          hard-deleting rows that comps may reference.
--
-- Reverse (manual, non-destructive rollback):
--   ALTER TABLE `unit` DROP COLUMN `is_active`;
--   ALTER TABLE `game_version` DROP KEY `uq_game_version_set_key`;
--   ALTER TABLE `game_version`
--     DROP COLUMN `provisional`, DROP COLUMN `status`, DROP COLUMN `set_key`,
--     DROP COLUMN `patchline`, DROP COLUMN `source`;
--   -- (leave ddragon_version NULL-able; re-tightening requires no NULL rows)

ALTER TABLE `game_version`
    MODIFY COLUMN `ddragon_version` VARCHAR(100) NULL,
    ADD COLUMN `source`      VARCHAR(32) NOT NULL DEFAULT 'cdragon' AFTER `ddragon_version`,
    ADD COLUMN `patchline`   VARCHAR(32) NULL                       AFTER `source`,
    ADD COLUMN `set_key`     VARCHAR(32) NULL                       AFTER `patchline`,
    ADD COLUMN `status`      VARCHAR(32) NOT NULL DEFAULT 'live'    AFTER `set_key`,
    ADD COLUMN `provisional` TINYINT(1)  NOT NULL DEFAULT 0         AFTER `status`;

-- Multiple legacy rows may have NULL set_key; MySQL UNIQUE permits multiple NULLs, so this is safe.
ALTER TABLE `game_version`
    ADD UNIQUE KEY `uq_game_version_set_key` (`set_key`);

ALTER TABLE `unit`
    ADD COLUMN `is_active` TINYINT(1) NOT NULL DEFAULT 1 AFTER `image_path`,
    ADD KEY `ix_unit_version_active` (`game_version_id`, `is_active`);
