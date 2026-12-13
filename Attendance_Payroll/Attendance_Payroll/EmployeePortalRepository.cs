using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MySql.Data.MySqlClient;

namespace Attendance_Payroll
{
    public class MyPayslipItem
    {
        public int PeriodId { get; set; }
        public string PeriodName { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public DateTime? PayDate { get; set; }
        public decimal GrossPay { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal NetPay { get; set; }

        public string RangeText => StartDate.ToString("MMM d") + " - " + EndDate.ToString("MMM d, yyyy");
    }

    public static class EmployeePortalRepository
    {
        public static List<MyPayslipItem> GetMyPayslips(string employeeId)
        {
            var list = new List<MyPayslipItem>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT pp.period_id, pp.period_name,
                           CAST(pp.start_date AS CHAR) AS start_txt,
                           CAST(pp.end_date   AS CHAR) AS end_txt,
                           CAST(pp.pay_date   AS CHAR) AS pay_txt,
                           pc.gross_pay, pc.total_deductions, pc.net_pay
                    FROM   payroll_calculations pc
                    JOIN   payroll_periods pp ON pp.period_id = pc.period_id
                    WHERE  pc.employee_id = @eid
                      AND  pp.status IN ('Completed', 'Locked')
                    ORDER  BY pp.end_date DESC, pp.period_id DESC";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", employeeId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            DateTime start, end, pay;
                            DateTime.TryParse(Convert.ToString(r["start_txt"]), out start);
                            DateTime.TryParse(Convert.ToString(r["end_txt"]), out end);
                            bool hasPay = DateTime.TryParse(Convert.ToString(r["pay_txt"]), out pay) && pay.Year > 1900;
                            list.Add(new MyPayslipItem
                            {
                                PeriodId = Convert.ToInt32(r["period_id"]),
                                PeriodName = Convert.ToString(r["period_name"]),
                                StartDate = start,
                                EndDate = end,
                                PayDate = hasPay ? pay : (DateTime?)null,
                                GrossPay = r["gross_pay"] == DBNull.Value ? 0m : Convert.ToDecimal(r["gross_pay"]),
                                TotalDeductions = r["total_deductions"] == DBNull.Value ? 0m : Convert.ToDecimal(r["total_deductions"]),
                                NetPay = r["net_pay"] == DBNull.Value ? 0m : Convert.ToDecimal(r["net_pay"])
                            });
                        }
                    }
                }
            }
            return list;
        }

        public static string GetPosition(string employeeId)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var cmd = new MySqlCommand("SELECT position FROM employee_infos WHERE employee_id = @eid LIMIT 1", conn))
                {
                    cmd.Parameters.AddWithValue("@eid", employeeId);
                    object v = cmd.ExecuteScalar();
                    return v == null || v == DBNull.Value ? "" : Convert.ToString(v);
                }
            }
        }

        public static void CutOff(DateTime day, out DateTime start, out DateTime end)
        {
            if (day.Day <= 15)
            {
                start = new DateTime(day.Year, day.Month, 1);
                end = new DateTime(day.Year, day.Month, 15);
            }
            else
            {
                start = new DateTime(day.Year, day.Month, 16);
                end = new DateTime(day.Year, day.Month, DateTime.DaysInMonth(day.Year, day.Month));
            }
        }
    }

    public static class EmployeeThemeStore
    {
        private static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Attendance_Payroll", "employee-themes.txt");

        public static string Load(string employeeId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(employeeId) || !File.Exists(FilePath)) return null;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0 && string.Equals(line.Substring(0, eq).Trim(), employeeId.Trim(), StringComparison.OrdinalIgnoreCase))
                        return line.Substring(eq + 1).Trim();
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not read the employee theme preference", ex);
            }
            return null;
        }

        public static void Save(string employeeId, string theme)
        {
            if (string.IsNullOrWhiteSpace(employeeId)) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var lines = File.Exists(FilePath) ? File.ReadAllLines(FilePath).ToList() : new List<string>();
                lines.RemoveAll(l =>
                {
                    int eq = l.IndexOf('=');
                    return eq <= 0 || string.Equals(l.Substring(0, eq).Trim(), employeeId.Trim(), StringComparison.OrdinalIgnoreCase);
                });
                lines.Add(employeeId.Trim() + "=" + theme);
                File.WriteAllLines(FilePath, lines);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not save the employee theme preference", ex);
            }
        }
    }
}
