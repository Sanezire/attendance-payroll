-- Holiday that falls on a rest day (Sunday): a worked regular holiday pays 260% of the daily rate
-- (was 200%) and a worked special day 150% (was 130%). Overtime on those days pays 338% and 195%
-- of the hourly rate. Adds the four rates to the payroll rules so they can be changed in
-- Settings -> Payroll Rules.
-- Run once as a database administrator, because the app user ('ttp') only has
-- SELECT/INSERT/UPDATE/DELETE. Safe to run more than once.
-- Until it is run, payroll already uses these rates (the built-in defaults), but they cannot
-- be changed in Settings. Saved rule versions pick up the defaults when the columns are added.

USE `final_attendancepayrollsystem`;

SET @db = DATABASE();

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_rules'
                 AND column_name = 'regular_holiday_rest_day_multiplier') = 0,
    'ALTER TABLE payroll_rules ADD COLUMN regular_holiday_rest_day_multiplier DECIMAL(6,4) NOT NULL DEFAULT 2.6000 AFTER special_holiday_worked_multiplier',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_rules'
                 AND column_name = 'special_holiday_rest_day_multiplier') = 0,
    'ALTER TABLE payroll_rules ADD COLUMN special_holiday_rest_day_multiplier DECIMAL(6,4) NOT NULL DEFAULT 1.5000 AFTER regular_holiday_rest_day_multiplier',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_rules'
                 AND column_name = 'ot_regular_holiday_rest_day_multiplier') = 0,
    'ALTER TABLE payroll_rules ADD COLUMN ot_regular_holiday_rest_day_multiplier DECIMAL(6,4) NOT NULL DEFAULT 3.3800 AFTER special_holiday_rest_day_multiplier',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'payroll_rules'
                 AND column_name = 'ot_special_holiday_rest_day_multiplier') = 0,
    'ALTER TABLE payroll_rules ADD COLUMN ot_special_holiday_rest_day_multiplier DECIMAL(6,4) NOT NULL DEFAULT 1.9500 AFTER ot_regular_holiday_rest_day_multiplier',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;
