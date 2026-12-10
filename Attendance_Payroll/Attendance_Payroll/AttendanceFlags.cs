using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MySql.Data.MySqlClient;

namespace Attendance_Payroll
{
    public static class AttendanceFlagRules
    {
        public const int OvertimeAfterMinutes = 8 * 60;
        public const int FallbackBreakMinutes = 60;
        public static readonly TimeSpan FallbackShiftStart = new TimeSpan(8, 0, 0);
        public static readonly TimeSpan FallbackShiftEnd = new TimeSpan(17, 0, 0);

        public static void Apply(IEnumerable<AttendanceLog> rows, IEnumerable<AttendanceLog> punches,
            TimeSpan shiftStart, TimeSpan lateCutoff, TimeSpan shiftEnd, int breakMinutes, DateTime now)
        {
            var days = punches
                .GroupBy(p => Key(p))
                .ToDictionary(g => g.Key, g => g.OrderBy(p => p.LogTime).ThenBy(p => p.LogId).ToList(), StringComparer.OrdinalIgnoreCase);

            foreach (var row in rows)
            {
                row.LateTip = null;
                row.NoClockOutTip = null;
                row.OvertimeTip = null;

                List<AttendanceLog> day;
                if (!days.TryGetValue(Key(row), out day)) continue;

                var firstIn = day.FirstOrDefault(p => p.LogType == "IN" || p.LogType == "LATE");
                if (firstIn == null) continue;

                var last = day[day.Count - 1];
                var lastOut = day.LastOrDefault(p => p.LogType == "OUT");

                if (row.LogId == firstIn.LogId)
                {
                    if (firstIn.LogType == "LATE" || firstIn.LogTime.TimeOfDay > lateCutoff)
                    {
                        int grace = (int)(lateCutoff - shiftStart).TotalMinutes;
                        row.LateTip = "Clocked in " + Clock(firstIn.LogTime.TimeOfDay) + "; shift starts " + Clock(shiftStart)
                                      + (grace > 0 ? " (" + grace.ToString(CultureInfo.InvariantCulture) + " min grace)" : "");
                    }

                    bool dayIsOver = firstIn.LogTime.Date < now.Date || now.TimeOfDay > shiftEnd;
                    if (last.LogType != "OUT" && dayIsOver)
                        row.NoClockOutTip = "Last punch was " + last.LogTypeDisplay + " at " + Clock(last.LogTime.TimeOfDay) + "; no Clock Out after it";
                }

                if (lastOut != null && row.LogId == lastOut.LogId)
                {
                    var breakStart = day.FirstOrDefault(p => p.LogType == "BREAK_START");
                    var breakEnd = day.LastOrDefault(p => p.LogType == "BREAK_END");
                    int rest = breakStart != null && breakEnd != null
                        ? (int)(breakEnd.LogTime - breakStart.LogTime).TotalMinutes
                        : breakMinutes;
                    int worked = Math.Max(0, (int)(lastOut.LogTime - firstIn.LogTime).TotalMinutes - rest);
                    if (worked > OvertimeAfterMinutes)
                        row.OvertimeTip = "Worked " + Duration(worked) + " (" + Duration(worked - OvertimeAfterMinutes) + " over "
                                          + (OvertimeAfterMinutes / 60).ToString(CultureInfo.InvariantCulture) + " hours)";
                }
            }
        }

        private static string Key(AttendanceLog log)
        {
            return log.EmployeeId + "|" + log.LogTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        private static string Clock(TimeSpan time)
        {
            return time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        }

        private static string Duration(int minutes)
        {
            return (minutes / 60).ToString(CultureInfo.InvariantCulture) + " h " + (minutes % 60).ToString(CultureInfo.InvariantCulture) + " m";
        }
    }

    public partial class MainWindow
    {
        private void ApplyAttendanceFlags(List<AttendanceLog> rows)
        {
            if (rows.Count == 0) return;

            Safe("Attendance row flags", () =>
            {
                WorkSchedule schedule = DatabaseHelper.GetDefaultSchedule();
                AttendanceFlagRules.Apply(rows, LoadDayPunches(rows),
                    schedule?.ShiftStart ?? AttendanceFlagRules.FallbackShiftStart,
                    ShiftCutoff(),
                    schedule?.ShiftEnd ?? AttendanceFlagRules.FallbackShiftEnd,
                    schedule?.BreakDurationMinutes ?? AttendanceFlagRules.FallbackBreakMinutes,
                    DateTime.Now);
            });
        }

        private static List<AttendanceLog> LoadDayPunches(List<AttendanceLog> rows)
        {
            var days = rows.Select(r => new { r.EmployeeId, Day = r.LogTime.Date }).Distinct().ToList();
            var punches = new List<AttendanceLog>();

            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var cmd = new MySqlCommand { Connection = conn })
                {
                    var sql = new StringBuilder("SELECT log_id, employee_id, log_type, log_time FROM attendance_logs WHERE ");
                    for (int i = 0; i < days.Count; i++)
                    {
                        if (i > 0) sql.Append(" OR ");
                        sql.AppendFormat(CultureInfo.InvariantCulture,
                            "(employee_id = @e{0} AND log_time >= @d{0} AND log_time < @n{0})", i);
                        cmd.Parameters.AddWithValue("@e" + i, days[i].EmployeeId);
                        cmd.Parameters.AddWithValue("@d" + i, days[i].Day);
                        cmd.Parameters.AddWithValue("@n" + i, days[i].Day.AddDays(1));
                    }
                    cmd.CommandText = sql.ToString();

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            punches.Add(new AttendanceLog
                            {
                                LogId = r.GetInt64("log_id"),
                                EmployeeId = r.GetString("employee_id"),
                                LogType = r.GetString("log_type"),
                                LogTime = r.GetDateTime("log_time")
                            });
                        }
                    }
                }
            }
            return punches;
        }
    }
}
