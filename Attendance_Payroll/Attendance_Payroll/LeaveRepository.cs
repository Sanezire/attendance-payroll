using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using MySql.Data.MySqlClient;

namespace Attendance_Payroll
{
    public class LeaveRequestRow
    {
        public int LeaveId { get; set; }
        public string EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string LeaveName { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal TotalDays { get; set; }
        public string Reason { get; set; }
        public string Status { get; set; }
        public DateTime? Filed { get; set; }
        public string DecisionReason { get; set; }

        public bool IsPending => Status == "Pending";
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
        private string YearSuffix => EndDate.Year == DateTime.Today.Year ? "" : ", yyyy";
        public string DatesText => StartDate.Date == EndDate.Date
            ? StartDate.ToString("MMM d" + YearSuffix)
            : StartDate.ToString("MMM d") + " - " + EndDate.ToString("MMM d" + YearSuffix);
        public string DaysText => TotalDays.ToString("0.##");
        public string FiledText => Filed.HasValue ? Filed.Value.ToString(Filed.Value.Year == DateTime.Today.Year ? "MMM d" : "MMM d, yyyy") : "";
        public string ReasonText => string.IsNullOrWhiteSpace(Reason) ? "" : Reason.Trim();
        public string ReasonTip => string.IsNullOrWhiteSpace(DecisionReason)
            ? ReasonText
            : ReasonText + "\nDecision: " + DecisionReason;
    }

    public class LeaveTypeItem
    {
        public string Name { get; set; }
        public bool IsPaid { get; set; }
        public decimal? AnnualDays { get; set; }
        public override string ToString() => Name;
    }

    public class LeaveBalanceRow
    {
        public string LeaveName { get; set; }
        public decimal? Allowance { get; set; }
        public decimal Used { get; set; }
        public decimal Pending { get; set; }

        public decimal? Remaining => Allowance.HasValue ? Allowance.Value - Used - Pending : (decimal?)null;
        public string AllowanceText => Allowance.HasValue ? Allowance.Value.ToString("0.##") : "No limit";
        public string UsedText => Used.ToString("0.##");
        public string PendingText => Pending.ToString("0.##");
        public string RemainingText => Remaining.HasValue ? Remaining.Value.ToString("0.##") : "-";
    }

    public class LeaveOutRow
    {
        public string EmployeeName { get; set; }
        public string LeaveName { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string DatesText => StartDate.Date == EndDate.Date
            ? StartDate.ToString("ddd, MMM d")
            : StartDate.ToString("MMM d") + " - " + EndDate.ToString("MMM d");
    }

    public class LeaveSummary
    {
        public int Pending { get; set; }
        public int ApprovedThisMonth { get; set; }
        public int OnLeaveToday { get; set; }
        public decimal AverageDays { get; set; }
    }

    public static class LeaveRepository
    {
        public static readonly string[] StatusFilters = { "All", "Pending", "Approved", "Rejected" };

        private static List<LeaveTypeItem> DefaultTypes() => new List<LeaveTypeItem>
        {
            new LeaveTypeItem { Name = "Vacation", IsPaid = true, AnnualDays = 10m },
            new LeaveTypeItem { Name = "Sick", IsPaid = true, AnnualDays = 10m },
            new LeaveTypeItem { Name = "Emergency", IsPaid = true, AnnualDays = 5m },
            new LeaveTypeItem { Name = "Unpaid", IsPaid = false, AnnualDays = null }
        };

        private static string Str(IDataRecord r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i));
        }

        private static decimal Dec(IDataRecord r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? 0m : Convert.ToDecimal(r.GetValue(i));
        }

        private static DateTime Date(IDataRecord r, string col)
            => Convert.ToDateTime(r.GetValue(r.GetOrdinal(col))).Date;

        public static List<LeaveTypeItem> GetTypes()
        {
            try
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    var list = new List<LeaveTypeItem>();
                    using (var cmd = new MySqlCommand(
                        "SELECT leave_name, is_paid, annual_days FROM leave_types ORDER BY sort_order, leave_name", conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int a = r.GetOrdinal("annual_days");
                            list.Add(new LeaveTypeItem
                            {
                                Name = Str(r, "leave_name"),
                                IsPaid = Convert.ToBoolean(r.GetValue(r.GetOrdinal("is_paid"))),
                                AnnualDays = r.IsDBNull(a) ? (decimal?)null : Convert.ToDecimal(r.GetValue(a))
                            });
                        }
                    }
                    return list.Count > 0 ? list : DefaultTypes();
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load leave types; using the built-in list", ex);
                return DefaultTypes();
            }
        }

        public static List<LeaveRequestRow> GetRequests(string status, string search, DateTime? from, DateTime? to)
        {
            var list = new List<LeaveRequestRow>();
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    bool hasDecision = HasDecisionColumns(conn);
                    string sql = @"
                        SELECT la.leave_id, la.employee_id, la.leave_name, la.start_date, la.end_date,
                               la.total_days, la.reason, la.status, la.created_at,
                               " + (hasDecision ? "la.decision_reason" : "NULL AS decision_reason") + @",
                               ei.first_name, ei.last_name
                        FROM   leave_applications la
                        LEFT JOIN employee_infos ei ON ei.employee_id = la.employee_id
                        WHERE  (@status = 'All' OR la.status = @status)
                          AND  (@search = '' OR la.employee_id LIKE @like
                                OR CONCAT(ei.first_name, ' ', ei.last_name) LIKE @like)
                          AND  (@from IS NULL OR la.end_date   >= @from)
                          AND  (@to   IS NULL OR la.start_date <= @to)
                        ORDER  BY (la.status = 'Pending') DESC, la.start_date DESC, la.leave_id DESC";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        string term = (search ?? "").Trim();
                        cmd.Parameters.AddWithValue("@status", string.IsNullOrEmpty(status) ? "All" : status);
                        cmd.Parameters.AddWithValue("@search", term);
                        cmd.Parameters.AddWithValue("@like", "%" + term + "%");
                        cmd.Parameters.AddWithValue("@from", from.HasValue ? (object)from.Value.ToString("yyyy-MM-dd") : DBNull.Value);
                        cmd.Parameters.AddWithValue("@to", to.HasValue ? (object)to.Value.ToString("yyyy-MM-dd") : DBNull.Value);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                int c = r.GetOrdinal("created_at");
                                list.Add(new LeaveRequestRow
                                {
                                    LeaveId = Convert.ToInt32(r.GetValue(r.GetOrdinal("leave_id"))),
                                    EmployeeId = Str(r, "employee_id"),
                                    EmployeeName = (Str(r, "first_name") + " " + Str(r, "last_name")).Trim(),
                                    LeaveName = Str(r, "leave_name"),
                                    StartDate = Date(r, "start_date"),
                                    EndDate = Date(r, "end_date"),
                                    TotalDays = Dec(r, "total_days"),
                                    Reason = Str(r, "reason"),
                                    Status = Str(r, "status"),
                                    Filed = r.IsDBNull(c) ? (DateTime?)null : Convert.ToDateTime(r.GetValue(c)),
                                    DecisionReason = Str(r, "decision_reason")
                                });
                            }
                        }
                    }
                }
            }
            return list;
        }

        public static LeaveSummary GetSummary()
        {
            var s = new LeaveSummary();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                var today = DateTime.Today;
                var monthStart = new DateTime(today.Year, today.Month, 1);
                s.Pending = Scalar<int>(conn, "SELECT COUNT(*) FROM leave_applications WHERE status = 'Pending'");
                s.ApprovedThisMonth = Scalar<int>(conn,
                    "SELECT COUNT(*) FROM leave_applications WHERE status = 'Approved' AND updated_at >= @a AND updated_at < @b",
                    ("@a", monthStart.ToString("yyyy-MM-dd")), ("@b", monthStart.AddMonths(1).ToString("yyyy-MM-dd")));
                s.OnLeaveToday = Scalar<int>(conn,
                    "SELECT COUNT(DISTINCT employee_id) FROM leave_applications WHERE status = 'Approved' AND @d BETWEEN start_date AND end_date",
                    ("@d", today.ToString("yyyy-MM-dd")));
                s.AverageDays = Scalar<decimal>(conn,
                    "SELECT COALESCE(AVG(total_days), 0) FROM leave_applications WHERE status = 'Approved' AND start_date >= @y",
                    ("@y", new DateTime(today.Year, 1, 1).ToString("yyyy-MM-dd")));
            }
            return s;
        }

        private static T Scalar<T>(MySqlConnection conn, string sql, params (string Name, object Value)[] args)
        {
            using (var cmd = new MySqlCommand(sql, conn))
            {
                foreach (var a in args) cmd.Parameters.AddWithValue(a.Name, a.Value);
                object v = cmd.ExecuteScalar();
                if (v == null || v == DBNull.Value) return default(T);
                return (T)Convert.ChangeType(v, typeof(T));
            }
        }

        public static List<LeaveOutRow> GetWhoIsOut(DateTime from, DateTime to)
        {
            var list = new List<LeaveOutRow>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT la.leave_name, la.start_date, la.end_date, ei.first_name, ei.last_name, la.employee_id
                    FROM   leave_applications la
                    LEFT JOIN employee_infos ei ON ei.employee_id = la.employee_id
                    WHERE  la.status = 'Approved' AND la.end_date >= @from AND la.start_date <= @to
                    ORDER  BY la.start_date, ei.last_name, ei.first_name";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@from", from.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@to", to.ToString("yyyy-MM-dd"));
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string name = (Str(r, "first_name") + " " + Str(r, "last_name")).Trim();
                            list.Add(new LeaveOutRow
                            {
                                EmployeeName = name.Length > 0 ? name : Str(r, "employee_id"),
                                LeaveName = Str(r, "leave_name"),
                                StartDate = Date(r, "start_date"),
                                EndDate = Date(r, "end_date")
                            });
                        }
                    }
                }
            }
            return list;
        }

        public static List<LeaveBalanceRow> GetBalances(string employeeId, int year, List<LeaveTypeItem> types)
        {
            var rows = new List<LeaveBalanceRow>();
            var overrides = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                try
                {
                    using (var cmd = new MySqlCommand(
                        "SELECT leave_name, allowance_days FROM leave_balances WHERE employee_id = @e AND leave_year = @y", conn))
                    {
                        cmd.Parameters.AddWithValue("@e", employeeId);
                        cmd.Parameters.AddWithValue("@y", year);
                        using (var r = cmd.ExecuteReader())
                            while (r.Read()) overrides[Str(r, "leave_name")] = Dec(r, "allowance_days");
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn("Could not load per-employee leave allowances; using the defaults", ex);
                }

                var used = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                var pending = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                const string sql = @"
                    SELECT leave_name, status, COALESCE(SUM(total_days), 0) AS days
                    FROM   leave_applications
                    WHERE  employee_id = @e AND status IN ('Approved', 'Pending')
                      AND  start_date >= @a AND start_date < @b
                    GROUP  BY leave_name, status";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@e", employeeId);
                    cmd.Parameters.AddWithValue("@a", new DateTime(year, 1, 1).ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@b", new DateTime(year + 1, 1, 1).ToString("yyyy-MM-dd"));
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var target = Str(r, "status") == "Approved" ? used : pending;
                            target[Str(r, "leave_name")] = Dec(r, "days");
                        }
                    }
                }

                foreach (var t in types)
                {
                    decimal? allowance = t.AnnualDays;
                    decimal over;
                    if (overrides.TryGetValue(t.Name, out over)) allowance = over;
                    decimal u, p;
                    used.TryGetValue(t.Name, out u);
                    pending.TryGetValue(t.Name, out p);
                    rows.Add(new LeaveBalanceRow { LeaveName = t.Name, Allowance = allowance, Used = u, Pending = p });
                }
            }
            return rows;
        }

        public static decimal CountLeaveDays(DateTime start, DateTime end)
        {
            decimal days = 0m;
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                for (var d = start.Date; d <= end.Date; d = d.AddDays(1))
                {
                    if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) continue;
                    if (HolidayRepository.Find(conn, d) != null) continue;
                    days++;
                }
            }
            return days;
        }

        public static string FindOverlap(string employeeId, DateTime start, DateTime end, int excludeId)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT leave_name, start_date, end_date, status
                    FROM   leave_applications
                    WHERE  employee_id = @e AND status IN ('Pending', 'Approved')
                      AND  leave_id <> @id AND start_date <= @end AND end_date >= @start
                    ORDER  BY start_date LIMIT 1";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@e", employeeId);
                    cmd.Parameters.AddWithValue("@id", excludeId);
                    cmd.Parameters.AddWithValue("@start", start.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@end", end.ToString("yyyy-MM-dd"));
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return null;
                        var row = new LeaveRequestRow { StartDate = Date(r, "start_date"), EndDate = Date(r, "end_date") };
                        return "This employee already has " + Str(r, "status").ToLowerInvariant() + " " +
                               Str(r, "leave_name").ToLowerInvariant() + " leave on " + row.DatesText + ".";
                    }
                }
            }
        }

        private static bool HasDecisionColumns(MySqlConnection conn)
        {
            using (var cmd = new MySqlCommand(
                @"SELECT COUNT(*) FROM information_schema.columns
                  WHERE table_schema = DATABASE() AND table_name = 'leave_applications'
                    AND column_name IN ('decision_reason', 'decided_at')", conn))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 2;
        }

        public static int Insert(string employeeId, string leaveName, bool isPaid, DateTime start, DateTime end,
                                 decimal days, string reason)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    INSERT INTO leave_applications
                        (employee_id, leave_name, start_date, end_date, total_days, reason, is_paid, status)
                    VALUES (@e, @n, @s, @en, @d, @r, @p, 'Pending')";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@e", employeeId);
                    cmd.Parameters.AddWithValue("@n", leaveName);
                    cmd.Parameters.AddWithValue("@s", start.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@en", end.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@d", days);
                    cmd.Parameters.AddWithValue("@r", reason ?? "");
                    cmd.Parameters.AddWithValue("@p", isPaid ? 1 : 0);
                    cmd.ExecuteNonQuery();
                    return (int)cmd.LastInsertedId;
                }
            }
        }

        public static bool UpdatePending(int leaveId, string employeeId, string leaveName, bool isPaid,
                                         DateTime start, DateTime end, decimal days, string reason)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    UPDATE leave_applications
                    SET    employee_id = @e, leave_name = @n, start_date = @s, end_date = @en,
                           total_days = @d, reason = @r, is_paid = @p
                    WHERE  leave_id = @id AND status = 'Pending'";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", leaveId);
                    cmd.Parameters.AddWithValue("@e", employeeId);
                    cmd.Parameters.AddWithValue("@n", leaveName);
                    cmd.Parameters.AddWithValue("@s", start.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@en", end.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@d", days);
                    cmd.Parameters.AddWithValue("@r", reason ?? "");
                    cmd.Parameters.AddWithValue("@p", isPaid ? 1 : 0);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static bool Cancel(int leaveId)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var cmd = new MySqlCommand(
                    "UPDATE leave_applications SET status = 'Cancelled' WHERE leave_id = @id AND status = 'Pending'", conn))
                {
                    cmd.Parameters.AddWithValue("@id", leaveId);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static bool Decide(int leaveId, bool approve, string reason, out bool reasonSaved)
        {
            reasonSaved = true;
            string status = approve ? "Approved" : "Rejected";
            object approver = string.IsNullOrWhiteSpace(DatabaseHelper.CurrentEmployeeId)
                ? (object)DBNull.Value : DatabaseHelper.CurrentEmployeeId;
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                bool full = HasDecisionColumns(conn);
                string sql = full
                    ? @"UPDATE leave_applications
                        SET status = @s, approved_by = @a, decision_reason = @r, decided_at = NOW()
                        WHERE leave_id = @id AND status = 'Pending'"
                    : @"UPDATE leave_applications SET status = @s, approved_by = @a
                        WHERE leave_id = @id AND status = 'Pending'";
                reasonSaved = full || string.IsNullOrWhiteSpace(reason);
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", leaveId);
                    cmd.Parameters.AddWithValue("@s", status);
                    cmd.Parameters.AddWithValue("@a", approver);
                    if (full) cmd.Parameters.AddWithValue("@r", string.IsNullOrWhiteSpace(reason) ? (object)DBNull.Value : reason.Trim());
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }
    }
}
