using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  PayrollRulesRepository — loads and saves effective-dated payroll
    //  rules. Tables are created on first use, so existing databases do
    //  not need a manual migration (see migrate_payroll_rules.sql too).
    // ─────────────────────────────────────────────────────────────────
    public static class PayrollRulesRepository
    {
        private static bool _tablesEnsured;
        private static bool _restDayHolidayColumnsKnown;

        private const string RestDayHolidayColumns =
            "regular_holiday_rest_day_multiplier, special_holiday_rest_day_multiplier, " +
            "ot_regular_holiday_rest_day_multiplier, ot_special_holiday_rest_day_multiplier";
        private const string RestDayHolidayValues = "@rhrd, @shrd, @otrhrd, @otshrd";
        private const string RestDayHolidayUpdates =
            "regular_holiday_rest_day_multiplier = @rhrd, special_holiday_rest_day_multiplier = @shrd, " +
            "ot_regular_holiday_rest_day_multiplier = @otrhrd, ot_special_holiday_rest_day_multiplier = @otshrd";

        private const string CreateRulesSql = @"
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
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci";

        private const string CreateBracketsSql = @"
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
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci";

        /// <summary>
        /// Makes sure the rules tables exist. Tries to create them; if the app's
        /// database user lacks CREATE permission, throws a message pointing to
        /// migrate_payroll_rules.sql.
        /// </summary>
        public static void EnsureTables()
        {
            if (_tablesEnsured) return;
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                if (!TablesExist(conn))
                {
                    try
                    {
                        using (var cmd = new MySqlCommand(CreateRulesSql, conn)) cmd.ExecuteNonQuery();
                        using (var cmd = new MySqlCommand(CreateBracketsSql, conn)) cmd.ExecuteNonQuery();
                    }
                    catch (MySqlException ex)
                    {
                        throw new InvalidOperationException(
                            "The payroll rules tables are missing and the app's database user cannot create them. " +
                            "Run Attendance_Payroll/migrate_payroll_rules.sql as a database administrator.", ex);
                    }
                }
            }
            _tablesEnsured = true;
        }

        private static bool RestDayHolidayColumnsExist(MySqlConnection conn)
        {
            if (_restDayHolidayColumnsKnown) return true;
            const string sql = @"
                SELECT COUNT(*) FROM information_schema.columns
                WHERE  table_schema = DATABASE()
                  AND  table_name = 'payroll_rules'
                  AND  column_name IN ('regular_holiday_rest_day_multiplier',
                                       'special_holiday_rest_day_multiplier',
                                       'ot_regular_holiday_rest_day_multiplier',
                                       'ot_special_holiday_rest_day_multiplier')";
            using (var cmd = new MySqlCommand(sql, conn))
                _restDayHolidayColumnsKnown = Convert.ToInt32(cmd.ExecuteScalar()) == 4;
            return _restDayHolidayColumnsKnown;
        }

        private static bool RestDayHolidayRatesAreDefault(PayrollRules rules)
        {
            var d = PayrollRules.Defaults();
            return rules.RegularHolidayRestDayWorkedMultiplier == d.RegularHolidayRestDayWorkedMultiplier
                && rules.SpecialHolidayRestDayWorkedMultiplier == d.SpecialHolidayRestDayWorkedMultiplier
                && rules.OtRegularHolidayRestDayMultiplier == d.OtRegularHolidayRestDayMultiplier
                && rules.OtSpecialHolidayRestDayMultiplier == d.OtSpecialHolidayRestDayMultiplier;
        }

        private static decimal OptionalDecimal(MySqlDataReader r, string column, decimal fallback)
        {
            for (int i = 0; i < r.FieldCount; i++)
            {
                if (string.Equals(r.GetName(i), column, StringComparison.OrdinalIgnoreCase))
                    return r.IsDBNull(i) ? fallback : r.GetDecimal(i);
            }
            return fallback;
        }

        private static bool TablesExist(MySqlConnection conn)
        {
            const string sql = @"
                SELECT COUNT(*) FROM information_schema.tables
                WHERE  table_schema = DATABASE()
                  AND  table_name IN ('payroll_rules','payroll_tax_brackets')";
            using (var cmd = new MySqlCommand(sql, conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 2;
        }

        /// <summary>
        /// Rules in effect on <paramref name="asOf"/>: the newest saved version whose
        /// effective date is on or before that day. Falls back to the built-in
        /// defaults when nothing has been saved yet.
        /// </summary>
        public static PayrollRules GetRulesFor(DateTime asOf)
        {
            try { EnsureTables(); }
            catch (InvalidOperationException ex)
            {
                // Not migrated yet: keep payroll working with the built-in rates.
                Logger.Warn("Payroll rules tables missing; using built-in defaults", ex);
                return PayrollRules.Defaults();
            }
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                PayrollRules rules;
                const string sql = @"
                    SELECT * FROM payroll_rules
                    WHERE  effective_date <= @d
                    ORDER  BY effective_date DESC
                    LIMIT  1";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@d", asOf.Date);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return PayrollRules.Defaults();
                        rules = ReadRules(r);
                    }
                }
                rules.TaxBrackets = LoadBrackets(conn, rules.RuleId);
                if (rules.TaxBrackets.Count == 0)
                    rules.TaxBrackets = PayrollRules.DefaultTaxBrackets();
                return rules;
            }
        }

        /// <summary>All saved versions, newest effective date first (brackets not loaded).</summary>
        public static List<PayrollRules> GetVersions()
        {
            EnsureTables();
            var list = new List<PayrollRules>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = "SELECT * FROM payroll_rules ORDER BY effective_date DESC";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) list.Add(ReadRules(r));
            }
            return list;
        }

        /// <summary>
        /// Latest end date of a Completed or Locked payroll period that falls on or
        /// after <paramref name="effectiveDate"/>, or null. Used to warn before
        /// saving rules that would change already-finalised periods if re-run.
        /// </summary>
        public static DateTime? LatestFinalisedPeriodOnOrAfter(DateTime effectiveDate)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT MAX(end_date) FROM payroll_periods
                    WHERE  status IN ('Completed','Locked') AND end_date >= @d";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@d", effectiveDate.Date);
                    var v = cmd.ExecuteScalar();
                    return v == null || v == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(v);
                }
            }
        }

        /// <summary>
        /// Saves a rules version. A version with the same effective date is
        /// replaced; otherwise a new version is added. Returns the rule_id.
        /// </summary>
        public static int Save(PayrollRules rules)
        {
            var errors = rules.Validate();
            if (errors.Count > 0)
                throw new InvalidOperationException(string.Join(Environment.NewLine, errors));

            EnsureTables();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                bool withRestDayHoliday = RestDayHolidayColumnsExist(conn);
                if (!withRestDayHoliday && !RestDayHolidayRatesAreDefault(rules))
                    throw new InvalidOperationException(
                        "The holiday-on-a-rest-day rates cannot be saved yet. " +
                        "Run Attendance_Payroll/migrate_holiday_rest_day_rates.sql as a database administrator, then save again.");
                string extraColumns = withRestDayHoliday ? ", " + RestDayHolidayColumns : "";
                string extraValues = withRestDayHoliday ? ", " + RestDayHolidayValues : "";
                string extraUpdates = withRestDayHoliday ? ", " + RestDayHolidayUpdates : "";

                using (var tx = conn.BeginTransaction())
                {
                    string sql = $@"
                        INSERT INTO payroll_rules
                          (effective_date,
                           ot_regular_multiplier, ot_rest_day_multiplier,
                           ot_regular_holiday_multiplier, ot_special_holiday_multiplier,
                           rest_day_worked_multiplier,
                           regular_holiday_worked_multiplier, regular_holiday_unworked_multiplier,
                           special_holiday_worked_multiplier, night_diff_rate,
                           sss_employee_rate, sss_msc_floor, sss_msc_ceiling, sss_msc_step,
                           philhealth_employee_rate, philhealth_min_share, philhealth_max_share,
                           hdmf_low_rate, hdmf_low_threshold, hdmf_rate, hdmf_max_fund_salary{extraColumns},
                           notes, created_by)
                        VALUES
                          (@ed, @otr, @otrd, @otrh, @otsh, @rdw, @rhw, @rhu, @shw, @nd,
                           @sssr, @sssf, @sssc, @ssss, @phr, @phmin, @phmax,
                           @hlr, @hlt, @hr, @hmax{extraValues}, @notes, @by)
                        ON DUPLICATE KEY UPDATE
                           rule_id = LAST_INSERT_ID(rule_id),
                           ot_regular_multiplier = @otr, ot_rest_day_multiplier = @otrd,
                           ot_regular_holiday_multiplier = @otrh, ot_special_holiday_multiplier = @otsh,
                           rest_day_worked_multiplier = @rdw,
                           regular_holiday_worked_multiplier = @rhw,
                           regular_holiday_unworked_multiplier = @rhu,
                           special_holiday_worked_multiplier = @shw, night_diff_rate = @nd,
                           sss_employee_rate = @sssr, sss_msc_floor = @sssf,
                           sss_msc_ceiling = @sssc, sss_msc_step = @ssss,
                           philhealth_employee_rate = @phr, philhealth_min_share = @phmin,
                           philhealth_max_share = @phmax,
                           hdmf_low_rate = @hlr, hdmf_low_threshold = @hlt,
                           hdmf_rate = @hr, hdmf_max_fund_salary = @hmax{extraUpdates},
                           notes = @notes, created_by = @by";

                    int ruleId;
                    using (var cmd = new MySqlCommand(sql, conn, tx))
                    {
                        var p = cmd.Parameters;
                        p.AddWithValue("@ed", rules.EffectiveDate.Date);
                        p.AddWithValue("@otr", rules.OtRegularMultiplier);
                        p.AddWithValue("@otrd", rules.OtRestDayMultiplier);
                        p.AddWithValue("@otrh", rules.OtRegularHolidayMultiplier);
                        p.AddWithValue("@otsh", rules.OtSpecialHolidayMultiplier);
                        p.AddWithValue("@rdw", rules.RestDayWorkedMultiplier);
                        p.AddWithValue("@rhw", rules.RegularHolidayWorkedMultiplier);
                        p.AddWithValue("@rhu", rules.RegularHolidayUnworkedMultiplier);
                        p.AddWithValue("@shw", rules.SpecialHolidayWorkedMultiplier);
                        p.AddWithValue("@nd", rules.NightDiffRate);
                        p.AddWithValue("@sssr", rules.SssEmployeeRate);
                        p.AddWithValue("@sssf", rules.SssMscFloor);
                        p.AddWithValue("@sssc", rules.SssMscCeiling);
                        p.AddWithValue("@ssss", rules.SssMscStep);
                        p.AddWithValue("@phr", rules.PhilHealthEmployeeRate);
                        p.AddWithValue("@phmin", rules.PhilHealthMinShare);
                        p.AddWithValue("@phmax", rules.PhilHealthMaxShare);
                        p.AddWithValue("@hlr", rules.HdmfLowRate);
                        p.AddWithValue("@hlt", rules.HdmfLowThreshold);
                        p.AddWithValue("@hr", rules.HdmfRate);
                        p.AddWithValue("@hmax", rules.HdmfMaxFundSalary);
                        if (withRestDayHoliday)
                        {
                            p.AddWithValue("@rhrd", rules.RegularHolidayRestDayWorkedMultiplier);
                            p.AddWithValue("@shrd", rules.SpecialHolidayRestDayWorkedMultiplier);
                            p.AddWithValue("@otrhrd", rules.OtRegularHolidayRestDayMultiplier);
                            p.AddWithValue("@otshrd", rules.OtSpecialHolidayRestDayMultiplier);
                        }
                        p.AddWithValue("@notes", string.IsNullOrWhiteSpace(rules.Notes) ? (object)DBNull.Value : rules.Notes.Trim());
                        p.AddWithValue("@by", DatabaseHelper.CurrentFullName ?? DatabaseHelper.CurrentUsername ?? "System");
                        cmd.ExecuteNonQuery();
                        ruleId = (int)cmd.LastInsertedId;
                    }

                    using (var del = new MySqlCommand(
                        "DELETE FROM payroll_tax_brackets WHERE rule_id = @id", conn, tx))
                    {
                        del.Parameters.AddWithValue("@id", ruleId);
                        del.ExecuteNonQuery();
                    }

                    foreach (var b in rules.TaxBrackets.OrderBy(x => x.Over))
                    {
                        using (var ins = new MySqlCommand(@"
                            INSERT INTO payroll_tax_brackets (rule_id, annual_over, base_tax, rate)
                            VALUES (@id, @over, @base, @rate)", conn, tx))
                        {
                            ins.Parameters.AddWithValue("@id", ruleId);
                            ins.Parameters.AddWithValue("@over", b.Over);
                            ins.Parameters.AddWithValue("@base", b.BaseTax);
                            ins.Parameters.AddWithValue("@rate", b.Rate);
                            ins.ExecuteNonQuery();
                        }
                    }

                    tx.Commit();
                    rules.RuleId = ruleId;
                    return ruleId;
                }
            }
        }

        private static List<TaxBracket> LoadBrackets(MySqlConnection conn, int ruleId)
        {
            var list = new List<TaxBracket>();
            const string sql = @"
                SELECT annual_over, base_tax, rate FROM payroll_tax_brackets
                WHERE  rule_id = @id ORDER BY annual_over";
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@id", ruleId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        list.Add(new TaxBracket
                        {
                            Over = r.GetDecimal("annual_over"),
                            BaseTax = r.GetDecimal("base_tax"),
                            Rate = r.GetDecimal("rate")
                        });
            }
            return list;
        }

        private static PayrollRules ReadRules(MySqlDataReader r)
        {
            int notesOrdinal = r.GetOrdinal("notes");
            int byOrdinal = r.GetOrdinal("created_by");
            int atOrdinal = r.GetOrdinal("created_at");
            return new PayrollRules
            {
                RuleId = r.GetInt32("rule_id"),
                EffectiveDate = r.GetDateTime("effective_date"),
                OtRegularMultiplier = r.GetDecimal("ot_regular_multiplier"),
                OtRestDayMultiplier = r.GetDecimal("ot_rest_day_multiplier"),
                OtRegularHolidayMultiplier = r.GetDecimal("ot_regular_holiday_multiplier"),
                OtSpecialHolidayMultiplier = r.GetDecimal("ot_special_holiday_multiplier"),
                RestDayWorkedMultiplier = r.GetDecimal("rest_day_worked_multiplier"),
                RegularHolidayWorkedMultiplier = r.GetDecimal("regular_holiday_worked_multiplier"),
                RegularHolidayUnworkedMultiplier = r.GetDecimal("regular_holiday_unworked_multiplier"),
                SpecialHolidayWorkedMultiplier = r.GetDecimal("special_holiday_worked_multiplier"),
                RegularHolidayRestDayWorkedMultiplier = OptionalDecimal(r, "regular_holiday_rest_day_multiplier", 2.60m),
                SpecialHolidayRestDayWorkedMultiplier = OptionalDecimal(r, "special_holiday_rest_day_multiplier", 1.50m),
                OtRegularHolidayRestDayMultiplier = OptionalDecimal(r, "ot_regular_holiday_rest_day_multiplier", 3.38m),
                OtSpecialHolidayRestDayMultiplier = OptionalDecimal(r, "ot_special_holiday_rest_day_multiplier", 1.95m),
                NightDiffRate = r.GetDecimal("night_diff_rate"),
                SssEmployeeRate = r.GetDecimal("sss_employee_rate"),
                SssMscFloor = r.GetDecimal("sss_msc_floor"),
                SssMscCeiling = r.GetDecimal("sss_msc_ceiling"),
                SssMscStep = r.GetDecimal("sss_msc_step"),
                PhilHealthEmployeeRate = r.GetDecimal("philhealth_employee_rate"),
                PhilHealthMinShare = r.GetDecimal("philhealth_min_share"),
                PhilHealthMaxShare = r.GetDecimal("philhealth_max_share"),
                HdmfLowRate = r.GetDecimal("hdmf_low_rate"),
                HdmfLowThreshold = r.GetDecimal("hdmf_low_threshold"),
                HdmfRate = r.GetDecimal("hdmf_rate"),
                HdmfMaxFundSalary = r.GetDecimal("hdmf_max_fund_salary"),
                Notes = r.IsDBNull(notesOrdinal) ? null : r.GetString(notesOrdinal),
                CreatedBy = r.IsDBNull(byOrdinal) ? null : r.GetString(byOrdinal),
                CreatedAt = r.IsDBNull(atOrdinal) ? (DateTime?)null : r.GetDateTime(atOrdinal),
                TaxBrackets = new List<TaxBracket>()
            };
        }
    }
}
