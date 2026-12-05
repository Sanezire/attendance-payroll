-- Migration: BCrypt password hashing for system_users.
-- Run ONCE as a MySQL admin (e.g. root). The restricted app user (ttp_app / ttp) has no
-- ALTER privilege, so this cannot be done by the applications themselves.
--
-- 1. Widen the column: a BCrypt hash is 60 characters, the old column was VARCHAR(50).
-- 2. Nothing else is needed for existing accounts: both apps hash a legacy plain-text
--    password automatically the first time that user logs in successfully
--    (Attendance_Payroll login, or the administrator password prompt in Attendance_System).
--
-- Do this BEFORE (or right after) deploying the new application versions. Until the column
-- is widened, new registrations fail and legacy passwords simply stay plain text
-- (login still works; the upgrade is skipped).

USE `final_attendancepayrollsystem`;

ALTER TABLE `system_users`
    MODIFY COLUMN `password` VARCHAR(100) NOT NULL;

-- Check progress: accounts that still have a plain-text password
-- (BCrypt hashes are 60 characters and start with $2).
-- SELECT user_id, username, user_role
-- FROM   system_users
-- WHERE  password NOT LIKE '$2_$%' OR CHAR_LENGTH(password) <> 60;
