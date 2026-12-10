using MySql.Data.MySqlClient;
using System;
using System.Globalization;

namespace Attendance_Payroll
{
    public enum PayPeriodPreset
    {
        FirstHalf,   // 1st - 15th
        SecondHalf,  // 16th - end of month
        WholeMonth
    }

    // ─────────────────────────────────────────────────────────────────
    //  PayPeriods — creates payroll periods (payroll_periods rows).
    //
    //  New periods start as 'Draft'. A pay date is required (the payslip
    //  shows it), and a period may not overlap an existing one, because
    //  overlapping periods would pay the same attendance twice.
    //  Who can create: Admin or Payroll (same as approving payroll).
    // ─────────────────────────────────────────────────────────────────
    public static class PayPeriods
    {
        public const int MaxNameLength = 100;

        public static bool CanCreate() => PayrollWorkflow.CanApprove();

        /// <summary>Returns a message describing the first problem, or null if the input is valid.</summary>
        public static string Validate(string name, DateTime? start, DateTime? end, DateTime? payDate)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Enter a name for the pay period.";
            if (name.Trim().Length > MaxNameLength)
                return "The name can be at most " + MaxNameLength + " characters.";
            if (!start.HasValue)
                return "Choose the start date.";
            if (!end.HasValue)
                return "Choose the end date.";
            if (end.Value.Date < start.Value.Date)
                return "The end date can't be before the start date.";
            if (!payDate.HasValue)
                return "Choose the pay date.";
            if (payDate.Value.Date < start.Value.Date)
                return "The pay date can't be before the period starts.";
            return null;
        }

        /// <summary>Start/end for a common period inside the month that contains <paramref name="anyDayInMonth"/>.</summary>
        public static void GetPresetRange(DateTime anyDayInMonth, PayPeriodPreset preset,
                                          out DateTime start, out DateTime end)
        {
            var first = new DateTime(anyDayInMonth.Year, anyDayInMonth.Month, 1);
            var last = first.AddMonths(1).AddDays(-1);
            switch (preset)
            {
                case PayPeriodPreset.FirstHalf:
                    start = first;
                    end = first.AddDays(14);
                    break;
                case PayPeriodPreset.SecondHalf:
                    start = first.AddDays(15);
                    end = last;
                    break;
                default:
                    start = first;
                    end = last;
                    break;
            }
        }

        /// <summary>A readable default name, in the style of the existing periods ("December 1-15, 2025").</summary>
        public static string SuggestName(DateTime start, DateTime end)
        {
            var inv = CultureInfo.InvariantCulture;
            start = start.Date;
            end = end.Date;

            bool sameMonth = start.Year == end.Year && start.Month == end.Month;
            if (sameMonth)
            {
                int lastDay = DateTime.DaysInMonth(start.Year, start.Month);
                if (start.Day == 1 && end.Day == lastDay)
                    return start.ToString("MMMM yyyy", inv);
                return start.ToString("MMMM", inv) + " " + start.Day + "-" + end.Day + ", " + start.Year;
            }
            return start.ToString("MMM d, yyyy", inv) + " - " + end.ToString("MMM d, yyyy", inv);
        }

        /// <summary>Creates a Draft period and returns its id. Throws InvalidOperationException with a user-facing message on bad input.</summary>
        public static int Create(string name, DateTime start, DateTime end, DateTime payDate)
        {
            if (!CanCreate())
                throw new UnauthorizedAccessException("Only Admin and Payroll users can create pay periods.");

            string problem = Validate(name, start, end, payDate);
            if (problem != null) throw new InvalidOperationException(problem);

            name = name.Trim();
            start = start.Date;
            end = end.Date;
            payDate = payDate.Date;

            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();

                string clash = FindOverlap(conn, start, end);
                if (clash != null)
                    throw new InvalidOperationException(
                        "These dates overlap an existing pay period: " + clash + ".\n\n" +
                        "Overlapping periods would pay the same attendance twice.");

                const string sql = @"
                    INSERT INTO payroll_periods (user_id, period_name, start_date, end_date, pay_date, status)
                    VALUES (@uid, @name, @start, @end, @pay, 'Draft');
                    SELECT LAST_INSERT_ID();";
                try
                {
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@uid",
                            DatabaseHelper.CurrentUserId > 0 ? (object)DatabaseHelper.CurrentUserId : DBNull.Value);
                        cmd.Parameters.AddWithValue("@name", name);
                        cmd.Parameters.Add("@start", MySqlDbType.Date).Value = start;
                        cmd.Parameters.Add("@end", MySqlDbType.Date).Value = end;
                        cmd.Parameters.Add("@pay", MySqlDbType.Date).Value = payDate;
                        int id = Convert.ToInt32(cmd.ExecuteScalar());

                        DatabaseHelper.LogActivity("Pay Period Created",
                            $"Period {id} '{name}' | {start:yyyy-MM-dd} to {end:yyyy-MM-dd} | Pay date {payDate:yyyy-MM-dd}");
                        return id;
                    }
                }
                catch (MySqlException ex) when (ex.Number == 1062)   // duplicate key
                {
                    throw new InvalidOperationException(
                        "A pay period with exactly these dates already exists.");
                }
            }
        }

        // Returns "Name (Dec 1, 2025 - Dec 15, 2025)" for a period overlapping [start, end], or null.
        // Dates are formatted by MySQL so a malformed stored date can't break the check.
        private static string FindOverlap(MySqlConnection conn, DateTime start, DateTime end)
        {
            const string sql = @"
                SELECT period_name,
                       DATE_FORMAT(start_date, '%b %e, %Y'),
                       DATE_FORMAT(end_date,   '%b %e, %Y')
                FROM   payroll_periods
                WHERE  start_date <= @end AND end_date >= @start
                ORDER  BY start_date
                LIMIT  1";
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.Add("@start", MySqlDbType.Date).Value = start;
                cmd.Parameters.Add("@end", MySqlDbType.Date).Value = end;
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    string nm = r.IsDBNull(0) ? "(unnamed)" : r.GetString(0);
                    string s = r.IsDBNull(1) ? "?" : r.GetString(1);
                    string e = r.IsDBNull(2) ? "?" : r.GetString(2);
                    return $"{nm} ({s} - {e})";
                }
            }
        }
    }
}
