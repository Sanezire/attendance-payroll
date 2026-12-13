using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  PayrollWorkflow — Draft → Approved → Locked for a payroll period.
    //
    //  Uses the existing payroll_periods.status enum, so no migration:
    //    'Draft' / 'Processing'  → Draft     (payroll can be (re)processed)
    //    'Completed'             → Approved  (read-only, payslips are final)
    //    'Locked'                → Locked    (final; cannot be reopened)
    //
    //  Who can do what:
    //    Approve / Return to draft → Admin or Payroll
    //    Lock                      → Admin only
    // ─────────────────────────────────────────────────────────────────
    public static class PayrollWorkflow
    {
        public const string Draft = "Draft";
        public const string Approved = "Approved";
        public const string Locked = "Locked";

        /// <summary>Maps the stored status to Draft / Approved / Locked.</summary>
        public static string ToStage(string dbStatus)
        {
            if (string.Equals(dbStatus, "Locked", StringComparison.OrdinalIgnoreCase)) return Locked;
            if (string.Equals(dbStatus, "Completed", StringComparison.OrdinalIgnoreCase)) return Approved;
            return Draft;
        }

        public static bool CanApprove()
            => DatabaseHelper.IsCurrentUserAdmin()
               || string.Equals(DatabaseHelper.CurrentUserRole, "Payroll", StringComparison.OrdinalIgnoreCase);

        public static bool CanLock() => DatabaseHelper.IsCurrentUserAdmin();

        public static PeriodSummary GetSummary(int periodId)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT pp.status,
                           COUNT(pc.payroll_id)           AS processed,
                           COALESCE(SUM(pc.gross_pay), 0) AS gross,
                           COALESCE(SUM(pc.net_pay), 0)   AS net
                    FROM   payroll_periods pp
                    LEFT JOIN payroll_calculations pc ON pc.period_id = pp.period_id
                    WHERE  pp.period_id = @pid
                    GROUP  BY pp.period_id, pp.status";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@pid", periodId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return null;
                        int statusOrdinal = r.GetOrdinal("status");
                        return new PeriodSummary
                        {
                            PeriodId = periodId,
                            Stage = ToStage(r.IsDBNull(statusOrdinal) ? null : r.GetString(statusOrdinal)),
                            EmployeesProcessed = Convert.ToInt32(r["processed"]),
                            TotalGross = Convert.ToDecimal(r["gross"]),
                            TotalNet = Convert.ToDecimal(r["net"])
                        };
                    }
                }
            }
        }

        /// <summary>Employee ids that already have saved payroll for the period.</summary>
        public static HashSet<string> GetProcessedEmployeeIds(int periodId)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var cmd = new MySqlCommand(
                    "SELECT employee_id FROM payroll_calculations WHERE period_id = @pid AND employee_id IS NOT NULL", conn))
                {
                    cmd.Parameters.AddWithValue("@pid", periodId);
                    using (var r = cmd.ExecuteReader())
                        while (r.Read()) ids.Add(r.GetString(0));
                }
            }
            return ids;
        }

        /// <summary>Throws unless the period is still a draft. Call before any payroll write.</summary>
        public static void EnsureEditable(int periodId)
        {
            var s = GetSummary(periodId)
                ?? throw new InvalidOperationException($"Payroll period {periodId} not found.");
            if (s.Stage != Draft)
                throw new InvalidOperationException(
                    $"This pay period is {s.Stage.ToLowerInvariant()}, so its payroll can't be changed." +
                    (s.Stage == Approved ? " Return it to draft first." : ""));
        }

        public static void Approve(int periodId)
        {
            if (!CanApprove())
                throw new UnauthorizedAccessException("Only Admin and Payroll users can approve payroll.");
            var s = GetSummary(periodId)
                ?? throw new InvalidOperationException($"Payroll period {periodId} not found.");
            if (s.EmployeesProcessed == 0)
                throw new InvalidOperationException("Process payroll for at least one employee before approving.");

            Transition(periodId, new[] { "Draft", "Processing" }, "Completed",
                "Only a draft period can be approved.");
            DatabaseHelper.LogActivity("Payroll Approved",
                $"Period {periodId} approved | {s.EmployeesProcessed} employee(s) | Net: ₱{s.TotalNet:N2}");
        }

        public static void ReturnToDraft(int periodId)
        {
            if (!CanApprove())
                throw new UnauthorizedAccessException("Only Admin and Payroll users can reopen payroll.");
            Transition(periodId, new[] { "Completed" }, "Draft",
                "Only an approved period can be returned to draft. Locked periods stay locked.");
            DatabaseHelper.LogActivity("Payroll Reopened", $"Period {periodId} returned to draft.");
        }

        public static void Lock(int periodId)
        {
            if (!CanLock())
                throw new UnauthorizedAccessException("Only administrators can lock payroll.");
            Transition(periodId, new[] { "Completed" }, "Locked",
                "Only an approved period can be locked.");
            DatabaseHelper.LogActivity("Payroll Locked", $"Period {periodId} locked.");
        }

        // Status change guarded by the current status in the same statement,
        // so two users clicking at once can't skip a step.
        private static void Transition(int periodId, string[] from, string to, string notAllowedMessage)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                var sql = "UPDATE payroll_periods SET status = @to WHERE period_id = @pid AND status IN (";
                using (var cmd = new MySqlCommand { Connection = conn })
                {
                    for (int i = 0; i < from.Length; i++)
                    {
                        sql += (i == 0 ? "" : ",") + "@f" + i;
                        cmd.Parameters.AddWithValue("@f" + i, from[i]);
                    }
                    cmd.CommandText = sql + ")";
                    cmd.Parameters.AddWithValue("@to", to);
                    cmd.Parameters.AddWithValue("@pid", periodId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException(notAllowedMessage);
                }
            }
        }

        /// <summary>Saved payroll rows for a period (optionally one employee), with employee details.</summary>
        public static List<PayslipData> GetPayslips(int periodId, string employeeId = null)
        {
            var list = new List<PayslipData>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT pc.*,
                           ei.first_name, ei.last_name, ei.position,
                           ei.sss_num, ei.tin_num, ei.philhealth_num, ei.hdmf_num,
                           pp.period_name, pp.status,
                           CAST(pp.start_date AS CHAR) AS start_txt,
                           CAST(pp.end_date   AS CHAR) AS end_txt,
                           CAST(pp.pay_date   AS CHAR) AS pay_txt
                    FROM   payroll_calculations pc
                    JOIN   payroll_periods pp ON pp.period_id = pc.period_id
                    LEFT JOIN employee_infos ei ON ei.employee_id = pc.employee_id
                    WHERE  pc.period_id = @pid
                      AND  (@eid IS NULL OR pc.employee_id = @eid)
                    ORDER  BY ei.last_name, ei.first_name, pc.employee_id";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@pid", periodId);
                    cmd.Parameters.AddWithValue("@eid",
                        string.IsNullOrWhiteSpace(employeeId) ? (object)DBNull.Value : employeeId.Trim());
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new PayslipData
                            {
                                EmployeeId = Str(r, "employee_id"),
                                EmployeeName = (Str(r, "first_name") + " " + Str(r, "last_name")).Trim(),
                                Position = Str(r, "position"),
                                SssNo = Str(r, "sss_num"),
                                TinNo = Str(r, "tin_num"),
                                PhilHealthNo = Str(r, "philhealth_num"),
                                HdmfNo = Str(r, "hdmf_num"),
                                PeriodName = Str(r, "period_name"),
                                StartDate = Date(r, "start_txt") ?? DateTime.MinValue,
                                EndDate = Date(r, "end_txt") ?? DateTime.MinValue,
                                PayDate = Date(r, "pay_txt"),
                                Stage = ToStage(Str(r, "status")),
                                ProcessedBy = Str(r, "processed_by"),
                                DaysPresent = Int(r, "days_present"),
                                DaysAbsent = Int(r, "days_absent"),
                                HoursWorked = Dec(r, "hours_worked"),
                                OvertimeHours = Dec(r, "overtime_hours"),
                                MonthlyRate = Dec(r, "monthly_rate"),
                                DailyRate = Dec(r, "daily_rate"),
                                BasicSalary = Dec(r, "basic_salary"),
                                OvertimePay = Dec(r, "overtime_pay"),
                                RegularHolidayPay = Dec(r, "regular_holiday_pay"),
                                SpecialHolidayPay = Dec(r, "special_holiday_pay"),
                                RestDayPay = Dec(r, "rest_day_pay"),
                                RestDayOvertimePay = Dec(r, "rest_day_ot_pay"),
                                RegularHolidayOvertimePay = Dec(r, "regular_holiday_ot_pay"),
                                SpecialHolidayOvertimePay = Dec(r, "special_holiday_ot_pay"),
                                NightDifferential = Dec(r, "night_differential"),
                                Allowance = Dec(r, "allowance"),
                                Bonus = Dec(r, "bonus"),
                                GrossPay = Dec(r, "gross_pay"),
                                LateDeductions = Dec(r, "late_deductions"),
                                UndertimeDeductions = Dec(r, "undertime_deductions"),
                                AbsenceDeductions = Dec(r, "absence_deductions"),
                                SSSDeduction = Dec(r, "sss_deduction"),
                                PhicDeduction = Dec(r, "phic_deduction"),
                                HDMFDeduction = Dec(r, "hdmf_deduction"),
                                TaxDeduction = Dec(r, "tax_deduction"),
                                CashAdvance = Dec(r, "cash_advance"),
                                LoanDeductions = Dec(r, "loan_deductions"),
                                OtherDeductions = Dec(r, "other_deductions"),
                                TotalDeductions = Dec(r, "total_deductions"),
                                NetPay = Dec(r, "net_pay")
                            });
                        }
                    }
                }
            }
            return list;
        }

        // Dates are selected as text (CAST(... AS CHAR)) and parsed here, so MySQL's zero date
        // (0000-00-00, e.g. from periods inserted by hand) can't make Connector/NET throw
        // "Unable to convert MySQL date/time value to System.DateTime". Zero/NULL → null.
        private static DateTime? Date(MySqlDataReader r, string col)
        {
            int o = r.GetOrdinal(col);
            if (r.IsDBNull(o)) return null;
            object v = r.GetValue(o);
            string text = v is byte[] bytes ? Encoding.UTF8.GetString(bytes) : Convert.ToString(v);
            return ParseSqlDate(text);
        }

        /// <summary>Parses a MySQL DATE as text ("yyyy-MM-dd"); returns null for NULL, empty or zero dates.</summary>
        public static DateTime? ParseSqlDate(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            DateTime d;
            return DateTime.TryParseExact(text.Trim().Substring(0, Math.Min(10, text.Trim().Length)), "yyyy-MM-dd",
                       CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                ? d : (DateTime?)null;
        }

        private static string Str(MySqlDataReader r, string col)
        {
            int o = r.GetOrdinal(col);
            return r.IsDBNull(o) ? "" : Convert.ToString(r.GetValue(o));
        }

        private static decimal Dec(MySqlDataReader r, string col)
        {
            int o = r.GetOrdinal(col);
            return r.IsDBNull(o) ? 0m : Convert.ToDecimal(r.GetValue(o));
        }

        private static int Int(MySqlDataReader r, string col)
        {
            int o = r.GetOrdinal(col);
            return r.IsDBNull(o) ? 0 : Convert.ToInt32(r.GetValue(o));
        }
    }

    public class PeriodSummary
    {
        public int PeriodId { get; set; }
        public string Stage { get; set; }
        public int EmployeesProcessed { get; set; }
        public decimal TotalGross { get; set; }
        public decimal TotalNet { get; set; }
    }

    public class PayslipData
    {
        public string EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string Initials
        {
            get
            {
                var parts = (EmployeeName ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return "?";
                string first = parts[0].Substring(0, 1);
                string last = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1) : "";
                return (first + last).ToUpperInvariant();
            }
        }
        public string Position { get; set; }
        public string SssNo { get; set; }
        public string TinNo { get; set; }
        public string PhilHealthNo { get; set; }
        public string HdmfNo { get; set; }
        public string PeriodName { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public DateTime? PayDate { get; set; }   // null when the period has no valid pay date set
        public string Stage { get; set; }
        public string ProcessedBy { get; set; }
        public int DaysPresent { get; set; }
        public int DaysAbsent { get; set; }
        public decimal HoursWorked { get; set; }
        public decimal OvertimeHours { get; set; }
        public decimal MonthlyRate { get; set; }
        public decimal DailyRate { get; set; }
        public decimal BasicSalary { get; set; }
        public decimal OvertimePay { get; set; }
        public decimal RegularHolidayPay { get; set; }
        public decimal SpecialHolidayPay { get; set; }
        public decimal RestDayPay { get; set; }
        public decimal RestDayOvertimePay { get; set; }
        public decimal RegularHolidayOvertimePay { get; set; }
        public decimal SpecialHolidayOvertimePay { get; set; }
        public decimal NightDifferential { get; set; }
        public decimal Allowance { get; set; }
        public decimal Bonus { get; set; }
        public decimal GrossPay { get; set; }
        public decimal LateDeductions { get; set; }
        public decimal UndertimeDeductions { get; set; }
        public decimal AbsenceDeductions { get; set; }
        public decimal SSSDeduction { get; set; }
        public decimal PhicDeduction { get; set; }
        public decimal HDMFDeduction { get; set; }
        public decimal TaxDeduction { get; set; }
        public decimal CashAdvance { get; set; }
        public decimal LoanDeductions { get; set; }
        public decimal OtherDeductions { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal NetPay { get; set; }
    }
}
