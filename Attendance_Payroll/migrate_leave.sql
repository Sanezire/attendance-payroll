-- Leave management (Leave page).
-- Adds the decision columns to leave_applications and two new tables: leave_types
-- (the leave types and their default yearly allowance) and leave_balances
-- (an optional per-employee yearly allowance that overrides the default).
-- Run once as a database administrator, because the app user ('ttp') only has
-- SELECT/INSERT/UPDATE/DELETE. Safe to run more than once.
-- Until it is run, the Leave page still works with built-in leave types and default
-- allowances; rejection reasons and per-employee allowances need this script.

USE `final_attendancepayrollsystem`;

SET @db = DATABASE();

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'leave_applications'
                 AND column_name = 'decision_reason') = 0,
    'ALTER TABLE leave_applications ADD COLUMN decision_reason VARCHAR(255) NULL AFTER approved_by',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = IF((SELECT COUNT(*) FROM information_schema.columns
               WHERE table_schema = @db AND table_name = 'leave_applications'
                 AND column_name = 'decided_at') = 0,
    'ALTER TABLE leave_applications ADD COLUMN decided_at DATETIME NULL AFTER decision_reason',
    'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

CREATE TABLE IF NOT EXISTS leave_types (
  leave_name   VARCHAR(50)  NOT NULL,
  is_paid      TINYINT(1)   NOT NULL DEFAULT 1,
  annual_days  DECIMAL(5,2) NULL,
  sort_order   INT          NOT NULL DEFAULT 0,
  PRIMARY KEY (leave_name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

INSERT IGNORE INTO leave_types (leave_name, is_paid, annual_days, sort_order) VALUES
  ('Vacation',  1, 10.00, 1),
  ('Sick',      1, 10.00, 2),
  ('Emergency', 1,  5.00, 3),
  ('Unpaid',    0,  NULL, 4);

CREATE TABLE IF NOT EXISTS leave_balances (
  employee_id    VARCHAR(10)  NOT NULL,
  leave_name     VARCHAR(50)  NOT NULL,
  leave_year     SMALLINT     NOT NULL,
  allowance_days DECIMAL(5,2) NOT NULL,
  PRIMARY KEY (employee_id, leave_name, leave_year),
  CONSTRAINT leave_balances_ibfk_1 FOREIGN KEY (employee_id) REFERENCES employee_infos (employee_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
