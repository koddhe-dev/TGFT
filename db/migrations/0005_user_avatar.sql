-- 0005_user_avatar.sql
-- Discord auth: store the avatar hash so /api/auth/me can return an avatar URL.
-- `role` ENUM and the unique `discord_id` index already exist (0001_initial_schema), so this
-- migration only adds the missing column.
ALTER TABLE `user`
    ADD COLUMN `avatar` VARCHAR(255) NULL AFTER `username`;
