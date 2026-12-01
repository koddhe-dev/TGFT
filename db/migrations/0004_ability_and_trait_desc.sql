-- 0004_ability_and_trait_desc.sql
-- Hover tooltips: champion spell (name + cleaned description) and trait effect text.
-- Descriptions are cleaned at sync (tags/icons stripped, @vars@ resolved). Nullable.

ALTER TABLE `unit`
    ADD COLUMN `ability_name` VARCHAR(120) NULL AFTER `cost`,
    ADD COLUMN `ability_desc` TEXT         NULL AFTER `ability_name`;

ALTER TABLE `trait`
    ADD COLUMN `description` TEXT NULL AFTER `name`;
