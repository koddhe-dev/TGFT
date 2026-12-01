-- 0003_item_category_augment_tier.sql
-- Classify gear so the builder can group the pool:
--   item.category  = component | craftable | radiant | artifact | emblem | support | other
--   augment.tier   = 1 silver, 2 gold, 3 prismatic
-- Derived at sync from CommunityDragon (composition/tags/apiName/icon). Nullable so
-- older rows and edge cases stay valid.

ALTER TABLE `item`    ADD COLUMN `category` VARCHAR(24)      NULL AFTER `name`;
ALTER TABLE `augment` ADD COLUMN `tier`     TINYINT UNSIGNED NULL AFTER `name`;
