-- Day-type pay: rest-day (Sunday) pay and overtime, and holiday overtime, per employee and pay period.
-- Also adds the "Rest day, worked x" multiplier to the payroll rules.
-- Run once as a database administrator, because the app user ('ttp') only has
-- SELECT/INSERT/UPDATE/DELETE. Safe to run more than once.
-- Also adds the holiday pay and night differential columns first if they are missing,
-- so it does not matter whether migrate_attendance_summary_pay.sql was run before.
-- Run this BEFORE processing payroll with the new version of the application.

USE `final_attendancepayrollsystem`;

SET @db = DATABASE();

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_rules'
                 AND column_name = 'rest_day_worked_multiplier') = 0,
    'ALTER TABLE payroll_rules ADD COLUMN rest_day_worked_multiplier DECIMAL(6,4) NOT NULL DEFAULT 1.3000 AFTER ot_special_holiday_multiplier',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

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

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'attendance_summary'
                 AND column_name = 'rest_day_pay') = 0,
    'ALTER TABLE attendance_summary ADD COLUMN rest_day_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00 AFTER night_differential',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'attendance_summary'
                 AND column_name = 'rest_day_ot_pay') = 0,
    'ALTER TABLE attendance_summary ADD COLUMN rest_day_ot_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00 AFTER rest_day_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'attendance_summary'
                 AND column_name = 'regular_holiday_ot_pay') = 0,
    'ALTER TABLE attendance_summary ADD COLUMN regular_holiday_ot_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00 AFTER rest_day_ot_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'attendance_summary'
                 AND column_name = 'special_holiday_ot_pay') = 0,
    'ALTER TABLE attendance_summary ADD COLUMN special_holiday_ot_pay DECIMAL(12,2) NOT NULL DEFAULT 0.00 AFTER regular_holiday_ot_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_calculations'
                 AND column_name = 'rest_day_pay') = 0,
    'ALTER TABLE payroll_calculations ADD COLUMN rest_day_pay DECIMAL(10,2) NOT NULL DEFAULT 0.00 AFTER special_holiday_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_calculations'
                 AND column_name = 'rest_day_ot_pay') = 0,
    'ALTER TABLE payroll_calculations ADD COLUMN rest_day_ot_pay DECIMAL(10,2) NOT NULL DEFAULT 0.00 AFTER rest_day_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_calculations'
                 AND column_name = 'regular_holiday_ot_pay') = 0,
    'ALTER TABLE payroll_calculations ADD COLUMN regular_holiday_ot_pay DECIMAL(10,2) NOT NULL DEFAULT 0.00 AFTER rest_day_ot_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_calculations'
                 AND column_name = 'special_holiday_ot_pay') = 0,
    'ALTER TABLE payroll_calculations ADD COLUMN special_holiday_ot_pay DECIMAL(10,2) NOT NULL DEFAULT 0.00 AFTER regular_holiday_ot_pay',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;
