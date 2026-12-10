-- Payroll rules: effective-dated rates used by the payroll engine
-- (Settings -> Payroll Rules). Run once as a database administrator,
-- because the app user ('ttp') only has SELECT/INSERT/UPDATE/DELETE.
-- Safe to run more than once.

USE `final_attendancepayrollsystem`;

CREATE TABLE IF NOT EXISTS payroll_rules (
  rule_id                             int NOT NULL AUTO_INCREMENT,
  effective_date                      date NOT NULL,
  ot_regular_multiplier               decimal(6,4) NOT NULL DEFAULT 1.2500,
  ot_rest_day_multiplier              decimal(6,4) NOT NULL DEFAULT 1.6900,
  ot_regular_holiday_multiplier       decimal(6,4) NOT NULL DEFAULT 2.6000,
  ot_special_holiday_multiplier       decimal(6,4) NOT NULL DEFAULT 1.6900,
  rest_day_worked_multiplier          decimal(6,4) NOT NULL DEFAULT 1.3000,
  regular_holiday_worked_multiplier   decimal(6,4) NOT NULL DEFAULT 2.0000,
  regular_holiday_unworked_multiplier decimal(6,4) NOT NULL DEFAULT 1.0000,
  special_holiday_worked_multiplier   decimal(6,4) NOT NULL DEFAULT 1.3000,
  regular_holiday_rest_day_multiplier decimal(6,4) NOT NULL DEFAULT 2.6000,
  special_holiday_rest_day_multiplier decimal(6,4) NOT NULL DEFAULT 1.5000,
  ot_regular_holiday_rest_day_multiplier decimal(6,4) NOT NULL DEFAULT 3.3800,
  ot_special_holiday_rest_day_multiplier decimal(6,4) NOT NULL DEFAULT 1.9500,
  night_diff_rate                     decimal(6,4) NOT NULL DEFAULT 0.1000,
  sss_employee_rate                   decimal(6,4) NOT NULL DEFAULT 0.0500,
  sss_msc_floor                       decimal(12,2) NOT NULL DEFAULT 5000.00,
  sss_msc_ceiling                     decimal(12,2) NOT NULL DEFAULT 35000.00,
  sss_msc_step                        decimal(12,2) NOT NULL DEFAULT 500.00,
  philhealth_employee_rate            decimal(6,4) NOT NULL DEFAULT 0.0250,
  philhealth_min_share                decimal(12,2) NOT NULL DEFAULT 250.00,
  philhealth_max_share                decimal(12,2) NOT NULL DEFAULT 2500.00,
  hdmf_low_rate                       decimal(6,4) NOT NULL DEFAULT 0.0100,
  hdmf_low_threshold                  decimal(12,2) NOT NULL DEFAULT 1500.00,
  hdmf_rate                           decimal(6,4) NOT NULL DEFAULT 0.0200,
  hdmf_max_fund_salary                decimal(12,2) NOT NULL DEFAULT 10000.00,
  notes                               varchar(255) DEFAULT NULL,
  created_by                          varchar(100) DEFAULT NULL,
  created_at                          timestamp NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at                          timestamp NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (rule_id),
  UNIQUE KEY uq_rules_effective (effective_date)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS payroll_tax_brackets (
  bracket_id    int NOT NULL AUTO_INCREMENT,
  rule_id       int NOT NULL,
  annual_over   decimal(14,2) NOT NULL,
  base_tax      decimal(14,2) NOT NULL DEFAULT 0.00,
  rate          decimal(6,4) NOT NULL DEFAULT 0.0000,
  PRIMARY KEY (bracket_id),
  UNIQUE KEY uq_rule_bracket (rule_id, annual_over),
  CONSTRAINT payroll_tax_brackets_ibfk_1 FOREIGN KEY (rule_id)
    REFERENCES payroll_rules (rule_id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

-- No rows are needed: until a version is saved, payroll uses the built-in
-- defaults in PayrollRules.cs (same values as the column defaults above).
