-- Minimum-wage earner flag on employees (Task 9).
-- A minimum-wage earner's basic, holiday, overtime and night-differential pay is
-- exempt from withholding tax; allowances and bonuses over the yearly limit are
-- still taxed. The flag is set on the employee form.
-- Run once as a database administrator, because the app user ('ttp') only has
-- SELECT/INSERT/UPDATE/DELETE. Safe to run more than once.
-- Until it is run, every employee is treated as a regular (taxed) employee and
-- ticking the box on the employee form shows a message asking for this script.

USE `final_attendancepayrollsystem`;

SET @db = DATABASE();

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'employee_infos'
                 AND column_name = 'is_minimum_wage_earner') = 0,
    'ALTER TABLE employee_infos ADD COLUMN is_minimum_wage_earner TINYINT(1) NOT NULL DEFAULT 0 AFTER monthly_rate',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;
