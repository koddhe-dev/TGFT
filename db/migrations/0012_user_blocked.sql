-- 0012_user_blocked.sql
-- Access control for going live: an Admin can block a user who shouldn't be in the group. A blocked
-- user is refused at login (Discord callback) and their existing session is rejected on the next
-- request (JWT validation checks this flag). Unblocking restores access. Mono-tenant, no tenant scope.

ALTER TABLE `user` ADD COLUMN `is_blocked` TINYINT(1) NOT NULL DEFAULT 0 AFTER `role`;
