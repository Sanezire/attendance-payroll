-- Attendance summary: stores holiday pay and night differential per employee and pay period.
-- Run once as a database administrator, because the app user ('ttp') only has
-- SELECT/INSERT/UPDATE/DELETE. Safe to run more than once.
-- Run this BEFORE processing payroll with the new version of the application.

USE `final_attendancepayrollsystem`;

SET @db = DATABASE();

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'attendance_summary'
                 AND column_name = 'regular_holiday_pay') = 0,
    'ALTER TABLE attendance_summary ADD COLUMN regular_holiday_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00 AFTER holidays',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'attendance_summary'
                 AND column_name = 'special_holiday_pay') = 0,
    'ALTER TABLE attendance_summary ADD COLUMN special_holiday_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00 AFTER regular_holiday_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'attendance_summary'
                 AND column_name = 'night_differential') = 0,
    'ALTER TABLE attendance_summary ADD COLUMN night_differential DECIMAL(12,2) NOT NULL DEFAULT 0.00 AFTER special_holiday_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;
