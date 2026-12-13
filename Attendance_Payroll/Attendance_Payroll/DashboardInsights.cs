using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Attendance_Payroll
{
    public sealed class AttentionLeaveItem
    {
        public int LeaveId { get; set; }
        public string Name { get; set; }
        public string Detail { get; set; }
    }

    public sealed class AttentionTextItem
    {
        public string Title { get; set; }
        public string Detail { get; set; }
    }

    public sealed class PresenceItem
    {
        public string Name { get; set; }
        public string Detail { get; set; }
        public string TimeStr { get; set; }
    }

    public sealed class UpcomingItem
    {
        public string Icon { get; set; }
        public string Title { get; set; }
        public string Detail { get; set; }
        public string DateStr { get; set; }
        public DateTime Date { get; set; }
    }

    public partial class MainWindow
    {
        private int _dashRange = 1;
        private int _ringPresent;
        private int _ringLate;
        private int _ringActive;

        private void LoadAttendanceStats()
        {
            DateTime today = DateTime.Today;
            TimeSpan cutoff = ShiftCutoff();
            Safe("Attendance page counts", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    AttStatPresent.Text = PresentOn(conn, today).ToString(CultureInfo.InvariantCulture);
                    AttStatLate.Text = LateOn(conn, today, cutoff).ToString(CultureInfo.InvariantCulture);
                    AttStatAbsent.Text = AbsentOn(conn, today, true, cutoff).ToString(CultureInfo.InvariantCulture);
                    AttStatOnLeave.Text = OnLeaveOn(conn, today).ToString(CultureInfo.InvariantCulture);
                }
            });
        }

        private void UpdateAttendanceRing()
        {
            int active = Math.Max(0, _ringActive);
            int late = Math.Min(Math.Max(0, _ringLate), Math.Max(0, _ringPresent));
            int onTime = Math.Max(0, _ringPresent - late);
            if (active == 0)
            {
                AttendanceRingPct.Text = "—";
                AttendanceRingArc.Data = null;
                AttendanceRingLate.Data = null;
                HeroSummary.Text = "No active employees yet.";
                return;
            }
            double onFrac = Math.Min(1.0, (double)onTime / active);
            double lateFrac = Math.Min(1.0 - onFrac, (double)late / active);
            AttendanceRingPct.Text = ((int)Math.Round(100.0 * _ringPresent / active)).ToString(CultureInfo.InvariantCulture) + "%";
            AttendanceRingArc.Data = RingArc(0.0, onFrac);
            AttendanceRingLate.Data = RingArc(onFrac, lateFrac);
            HeroSummary.Text = _ringPresent.ToString(CultureInfo.InvariantCulture) + " of " + active.ToString(CultureInfo.InvariantCulture)
                               + (active == 1 ? " active employee has" : " active employees have") + " clocked in.";
        }

        private static System.Windows.Media.Geometry RingArc(double startFrac, double sweepFrac)
        {
            if (sweepFrac <= 0.001) return null;
            const double r = 63;
            const double c = 75;
            if (sweepFrac >= 0.999)
                return new System.Windows.Media.EllipseGeometry(new Point(c, c), r, r);
            double a0 = startFrac * 2 * Math.PI - Math.PI / 2;
            double a1 = (startFrac + sweepFrac) * 2 * Math.PI - Math.PI / 2;
            var p0 = new Point(c + r * Math.Cos(a0), c + r * Math.Sin(a0));
            var p1 = new Point(c + r * Math.Cos(a1), c + r * Math.Sin(a1));
            var fig = new System.Windows.Media.PathFigure { StartPoint = p0, IsClosed = false, IsFilled = false };
            fig.Segments.Add(new System.Windows.Media.ArcSegment(p1, new Size(r, r), 0, sweepFrac > 0.5,
                System.Windows.Media.SweepDirection.Clockwise, true));
            var geo = new System.Windows.Media.PathGeometry();
            geo.Figures.Add(fig);
            return geo;
        }

        public sealed class PayrollStatusItem
        {
            public string Title { get; set; }
            public string Stage { get; set; }
            public string Detail { get; set; }
        }

        private void LoadNextPayroll()
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT pp.period_name, CAST(pp.pay_date AS CHAR) AS pay_txt, pp.status,
                           (SELECT COUNT(*) FROM payroll_calculations pc WHERE pc.period_id = pp.period_id) AS processed
                    FROM   payroll_periods pp
                    WHERE  pp.pay_date >= CURDATE()
                    ORDER  BY pp.pay_date, pp.period_id
                    LIMIT  1";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        DateTime pay;
                        DateTime.TryParse(Convert.ToString(r["pay_txt"]), out pay);
                        int processed = Convert.ToInt32(r["processed"]);
                        int days = (pay.Date - DateTime.Today).Days;
                        StatNextPayroll.Text = pay.ToString("MMM d");
                        string when = days == 0 ? "today" : days == 1 ? "tomorrow" : "in " + days + " days";
                        StatNextPayrollSub.Text = Convert.ToString(r["period_name"]) + "  ·  " + when + "  ·  "
                                                  + (processed > 0 ? processed + " processed" : "not processed yet");
                        return;
                    }
                }
            }
            DateTime today = DateTime.Today;
            DateTime cut = today.Day <= 15 ? new DateTime(today.Year, today.Month, 15)
                                           : new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));
            StatNextPayroll.Text = cut.ToString("MMM d");
            StatNextPayrollSub.Text = "Next cut-off  ·  no pay period set up yet";
        }

        private void LoadPayrollStatus()
        {
            var items = new List<PayrollStatusItem>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT pp.period_name, pp.status, CAST(pp.pay_date AS CHAR) AS pay_txt,
                           COUNT(pc.payroll_id) AS processed, COALESCE(SUM(pc.net_pay), 0) AS net
                    FROM   payroll_periods pp
                    LEFT JOIN payroll_calculations pc ON pc.period_id = pp.period_id
                    GROUP  BY pp.period_id, pp.period_name, pp.status, pp.pay_date, pp.end_date
                    ORDER  BY pp.end_date DESC, pp.period_id DESC
                    LIMIT  3";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int processed = Convert.ToInt32(r["processed"]);
                        decimal net = Convert.ToDecimal(r["net"]);
                        DateTime pay;
                        bool hasPay = DateTime.TryParse(Convert.ToString(r["pay_txt"]), out pay) && pay.Year > 1900;
                        string detail = processed == 0
                            ? "Not processed yet"
                            : processed + (processed == 1 ? " employee" : " employees") + "  ·  \u20B1" + net.ToString("N2", CultureInfo.InvariantCulture) + " net";
                        if (hasPay) detail += "  ·  pay date " + pay.ToString("MMM d");
                        items.Add(new PayrollStatusItem
                        {
                            Title = Convert.ToString(r["period_name"]),
                            Stage = PayrollWorkflow.ToStage(Convert.ToString(r["status"])),
                            Detail = detail
                        });
                    }
                }
            }
            PayrollStatusList.ItemsSource = items;
            PayrollStatusEmpty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private const string NoClockInFilter = @"
            e.is_active = 1
            AND e.date_hired <= @d
            AND NOT EXISTS (SELECT 1 FROM attendance_logs l
                            WHERE l.employee_id = e.employee_id
                              AND l.log_type IN ('IN','LATE')
                              AND DATE(l.log_time) = @d)
            AND NOT EXISTS (SELECT 1 FROM leave_applications la
                            WHERE la.employee_id = e.employee_id
                              AND la.status = 'Approved'
                              AND @d BETWEEN la.start_date AND la.end_date)";

        private static bool Safe(string what, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error(what, ex);
                return false;
            }
        }

        private static MySqlParameter P(string name, object value)
        {
            return new MySqlParameter(name, value);
        }

        private static int CountOf(MySqlConnection conn, string sql, params MySqlParameter[] parameters)
        {
            using (var cmd = new MySqlCommand(sql, conn))
            {
                if (parameters != null && parameters.Length > 0) cmd.Parameters.AddRange(parameters);
                object value = cmd.ExecuteScalar();
                return value == null || value == DBNull.Value ? 0 : Convert.ToInt32(value);
            }
        }

        private void LoadDashboardInsights()
        {
            Safe("Dashboard stat tiles", LoadStatTiles);
            Safe("Dashboard needs attention", LoadAttention);
            Safe("Dashboard presence", LoadPresence);
            Safe("Dashboard upcoming", LoadUpcoming);
            Safe("Dashboard next payroll", LoadNextPayroll);
            Safe("Dashboard payroll status", LoadPayrollStatus);
        }

        private static bool IsWorkday(MySqlConnection conn, DateTime day)
        {
            if (day.DayOfWeek == DayOfWeek.Sunday) return false;
            return HolidayRepository.Find(conn, day.Date) == null;   // includes recurring holidays
        }

        private static TimeSpan ShiftCutoff()
        {
            try
            {
                var schedule = DatabaseHelper.GetDefaultSchedule();
                if (schedule != null)
                    return schedule.ShiftStart + TimeSpan.FromMinutes(schedule.GracePeriodMinutes);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not read the default work schedule for the dashboard", ex);
            }
            return new TimeSpan(8, 10, 0);
        }

        private static int PresentOn(MySqlConnection conn, DateTime day)
        {
            return CountOf(conn,
                "SELECT COUNT(DISTINCT employee_id) FROM attendance_logs WHERE log_type IN ('IN','LATE') AND DATE(log_time) = @d",
                P("@d", day.Date));
        }

        private static int LateOn(MySqlConnection conn, DateTime day, TimeSpan cutoff)
        {
            const string sql = @"
                SELECT COUNT(*) FROM (
                    SELECT employee_id, MIN(log_time) AS first_in, MAX(log_type = 'LATE') AS has_late
                    FROM attendance_logs
                    WHERE log_type IN ('IN','LATE') AND DATE(log_time) = @d
                    GROUP BY employee_id) t
                WHERE t.has_late = 1 OR TIME(t.first_in) > @cut";
            return CountOf(conn, sql, P("@d", day.Date), P("@cut", cutoff));
        }

        private static int OnLeaveOn(MySqlConnection conn, DateTime day)
        {
            const string sql = @"
                SELECT COUNT(DISTINCT la.employee_id)
                FROM leave_applications la
                JOIN employee_infos e ON e.employee_id = la.employee_id
                WHERE la.status = 'Approved' AND e.is_active = 1 AND @d BETWEEN la.start_date AND la.end_date";
            return CountOf(conn, sql, P("@d", day.Date));
        }

        private static int AbsentOn(MySqlConnection conn, DateTime day, bool waitForCutoff, TimeSpan cutoff)
        {
            if (!IsWorkday(conn, day)) return 0;
            if (waitForCutoff && DateTime.Now.TimeOfDay < cutoff) return 0;
            return CountOf(conn, "SELECT COUNT(*) FROM employee_infos e WHERE " + NoClockInFilter, P("@d", day.Date));
        }

        private static void SetTrend(TextBlock target, int current, int previous, int goodDirection)
        {
            if (target == null) return;
            int diff = current - previous;
            string brush;
            if (diff == 0)
            {
                target.Text = "— same as yesterday";
                brush = "TextSubtleBrush";
            }
            else
            {
                target.Text = (diff > 0 ? "▲ " : "▼ ")
                              + Math.Abs(diff).ToString(CultureInfo.InvariantCulture) + " vs yesterday";
                if (goodDirection == 0) brush = "InfoFgBrush";
                else brush = (diff > 0) == (goodDirection > 0) ? "OkFgBrush" : "WarnFgBrush";
            }
            target.SetResourceReference(TextBlock.ForegroundProperty, brush);
        }

        private void LoadStatTiles()
        {
            DateTime today = DateTime.Today;
            DateTime yesterday = today.AddDays(-1);
            int active = 0;
            TimeSpan cutoff = ShiftCutoff();

            Safe("Employee tile", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    active = CountOf(conn, "SELECT COUNT(*) FROM employee_infos WHERE is_active = 1");
                    int before = CountOf(conn, "SELECT COUNT(*) FROM employee_infos WHERE is_active = 1 AND date_hired < CURDATE()");
                    SetTrend(StatEmployeesTrend, active, before, 0);
                }
            });

            Safe("Pending leave tile", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    int now = CountOf(conn, "SELECT COUNT(*) FROM leave_applications WHERE status = 'Pending'");
                    int before = CountOf(conn, "SELECT COUNT(*) FROM leave_applications WHERE DATE(created_at) < CURDATE() AND (status = 'Pending' OR DATE(updated_at) = CURDATE())");
                    SetTrend(StatLeaveTrend, now, before, -1);
                    StatLeave.Text = now.ToString(CultureInfo.InvariantCulture);
                    NavLeaveBadgeText.Text = now > 99 ? "99+" : now.ToString(CultureInfo.InvariantCulture);
                    NavLeaveBadge.Visibility = now > 0 ? Visibility.Visible : Visibility.Collapsed;
                    if (now > 0)
                    {
                        PendingLeaveCard.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                        StatLeave.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");
                    }
                    else
                    {
                        PendingLeaveCard.ClearValue(Border.BorderBrushProperty);
                        StatLeave.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
                    }
                }
            });

            Safe("System users tile", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    int now = CountOf(conn, "SELECT COUNT(*) FROM system_users WHERE is_active = 1");
                    int before = CountOf(conn, "SELECT COUNT(*) FROM system_users WHERE is_active = 1 AND DATE(created_at) < CURDATE()");
                    SetTrend(StatUsersTrend, now, before, 0);
                }
            });

            Safe("Present tile", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    int present = PresentOn(conn, today);
                    int before = PresentOn(conn, yesterday);
                    StatPresent.Text = present.ToString(CultureInfo.InvariantCulture);
                    int pct = active > 0 ? (int)Math.Round(100.0 * present / active) : 0;
                    StatPresentSub.Text = pct.ToString(CultureInfo.InvariantCulture) + "% attendance";
                    _ringPresent = present;
                    _ringActive = active;
                    UpdateAttendanceRing();
                    SetTrend(StatPresentTrend, present, before, 1);
                }
            });

            Safe("Late tile", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    int now = LateOn(conn, today, cutoff);
                    int before = LateOn(conn, yesterday, cutoff);
                    StatLate.Text = now.ToString(CultureInfo.InvariantCulture);
                    _ringLate = now;
                    UpdateAttendanceRing();
                    SetTrend(StatLateTrend, now, before, -1);
                }
            });

            Safe("Absent tile", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    int now = AbsentOn(conn, today, true, cutoff);
                    int before = AbsentOn(conn, yesterday, false, cutoff);
                    StatAbsent.Text = now.ToString(CultureInfo.InvariantCulture);
                    SetTrend(StatAbsentTrend, now, before, -1);
                }
            });

            Safe("On leave tile", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    int now = OnLeaveOn(conn, today);
                    int before = OnLeaveOn(conn, yesterday);
                    StatOnLeave.Text = now.ToString(CultureInfo.InvariantCulture);
                    SetTrend(StatOnLeaveTrend, now, before, 0);
                }
            });
        }

        private void LoadAttention()
        {
            var leaves = new List<AttentionLeaveItem>();
            var missing = new List<AttentionTextItem>();
            var periods = new List<AttentionTextItem>();
            int leaveTotal = 0;
            int missingTotal = 0;
            int periodTotal = 0;
            bool failed = false;
            TimeSpan cutoff = ShiftCutoff();

            if (!Safe("Pending leave list", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    leaveTotal = CountOf(conn, "SELECT COUNT(*) FROM leave_applications WHERE status = 'Pending'");
                    const string sql = @"
                        SELECT la.leave_id, CONCAT(e.first_name, ' ', e.last_name) AS emp_name, la.leave_name,
                               la.start_date, la.end_date, la.total_days
                        FROM leave_applications la
                        JOIN employee_infos e ON e.employee_id = la.employee_id
                        WHERE la.status = 'Pending'
                        ORDER BY la.start_date, la.leave_id
                        LIMIT 5";
                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            DateTime start = Convert.ToDateTime(r["start_date"]);
                            DateTime end = Convert.ToDateTime(r["end_date"]);
                            decimal days = Convert.ToDecimal(r["total_days"]);
                            string range = start.Date == end.Date
                                ? start.ToString("MMM d", CultureInfo.CurrentCulture)
                                : start.ToString("MMM d", CultureInfo.CurrentCulture) + " - " + end.ToString("MMM d", CultureInfo.CurrentCulture);
                            leaves.Add(new AttentionLeaveItem
                            {
                                LeaveId = Convert.ToInt32(r["leave_id"]),
                                Name = Convert.ToString(r["emp_name"]),
                                Detail = Convert.ToString(r["leave_name"]) + " · " + range + " · " + days.ToString("0.##", CultureInfo.InvariantCulture) + (days == 1m ? " day" : " days")
                            });
                        }
                    }
                }
            })) failed = true;

            if (!Safe("No clock-in list", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    if (!IsWorkday(conn, DateTime.Today) || DateTime.Now.TimeOfDay < cutoff) return;
                    missingTotal = CountOf(conn, "SELECT COUNT(*) FROM employee_infos e WHERE " + NoClockInFilter, P("@d", DateTime.Today));
                    string sql = "SELECT e.first_name, e.last_name, e.position FROM employee_infos e WHERE " + NoClockInFilter + " ORDER BY e.last_name, e.first_name LIMIT 5";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@d", DateTime.Today);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                missing.Add(new AttentionTextItem
                                {
                                    Title = Convert.ToString(r["first_name"]) + " " + Convert.ToString(r["last_name"]),
                                    Detail = Convert.ToString(r["position"])
                                });
                            }
                        }
                    }
                }
            })) failed = true;

            if (!Safe("Unprocessed payroll periods", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    const string filter = @"
                        pp.end_date < CURDATE()
                        AND (pp.status IS NULL OR pp.status NOT IN ('Completed','Locked'))
                        AND NOT EXISTS (SELECT 1 FROM payroll_calculations pc WHERE pc.period_id = pp.period_id)";
                    periodTotal = CountOf(conn, "SELECT COUNT(*) FROM payroll_periods pp WHERE " + filter);
                    using (var cmd = new MySqlCommand("SELECT pp.period_name, pp.end_date FROM payroll_periods pp WHERE " + filter + " ORDER BY pp.end_date DESC LIMIT 5", conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            DateTime end = Convert.ToDateTime(r["end_date"]);
                            periods.Add(new AttentionTextItem
                            {
                                Title = r["period_name"] == DBNull.Value ? "Payroll period" : Convert.ToString(r["period_name"]),
                                Detail = "Ended " + end.ToString("MMM d, yyyy", CultureInfo.CurrentCulture)
                            });
                        }
                    }
                }
            })) failed = true;

            AttnLeaveList.ItemsSource = leaves;
            AttnMissingList.ItemsSource = missing;
            AttnPeriodList.ItemsSource = periods;

            AttnLeaveCount.Text = leaveTotal.ToString(CultureInfo.InvariantCulture);
            AttnMissingCount.Text = missingTotal.ToString(CultureInfo.InvariantCulture);
            AttnPeriodCount.Text = periodTotal.ToString(CultureInfo.InvariantCulture);

            AttnLeaveGroup.Visibility = leaveTotal > 0 ? Visibility.Visible : Visibility.Collapsed;
            AttnMissingGroup.Visibility = missingTotal > 0 ? Visibility.Visible : Visibility.Collapsed;
            AttnPeriodGroup.Visibility = periodTotal > 0 ? Visibility.Visible : Visibility.Collapsed;

            AttnLeaveMore.Text = leaveTotal > leaves.Count ? "+" + (leaveTotal - leaves.Count).ToString(CultureInfo.InvariantCulture) + " more" : "";
            AttnMissingMore.Text = missingTotal > missing.Count ? "+" + (missingTotal - missing.Count).ToString(CultureInfo.InvariantCulture) + " more" : "";
            AttnPeriodMore.Text = periodTotal > periods.Count ? "+" + (periodTotal - periods.Count).ToString(CultureInfo.InvariantCulture) + " more" : "";

            int total = leaveTotal + missingTotal + periodTotal;
            AttnTotalBadge.Text = total.ToString(CultureInfo.InvariantCulture);
            AttnTotalBadgeHost.Visibility = total > 0 ? Visibility.Visible : Visibility.Collapsed;
            AttnEmptyText.Text = failed && total == 0 ? "Some items could not be loaded." : "Nothing needs your attention right now.";
            AttnEmpty.Visibility = total == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void LeaveDecision_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button == null || !(button.Tag is int)) return;

            int leaveId = (int)button.Tag;
            bool approve = string.Equals(button.CommandParameter as string, "Approve", StringComparison.Ordinal);

            try
            {
                int changed;
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        UPDATE leave_applications
                        SET status = @status, approved_by = @by
                        WHERE leave_id = @id AND status = 'Pending'";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@status", approve ? "Approved" : "Rejected");
                        cmd.Parameters.AddWithValue("@by", string.IsNullOrEmpty(DatabaseHelper.CurrentEmployeeId) ? (object)DBNull.Value : DatabaseHelper.CurrentEmployeeId);
                        cmd.Parameters.AddWithValue("@id", leaveId);
                        changed = cmd.ExecuteNonQuery();
                    }
                }

                if (changed > 0)
                    DatabaseHelper.LogActivity(approve ? "Leave Approved" : "Leave Rejected", "Leave request #" + leaveId.ToString(CultureInfo.InvariantCulture) + (approve ? " approved from the dashboard." : " rejected from the dashboard."));
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not update the leave request.", "Leave decision failed", ex);
            }

            LoadDashboardStats();
        }

        private void AttnOpenPayroll_Click(object sender, RoutedEventArgs e)
        {
            NavigateTo("Payroll");
        }

        private static string ActivityIconFor(string type)
        {
            string t = (type ?? "").ToLowerInvariant();
            if (t.Contains("logout")) return "\uE7E8";
            if (t.Contains("login")) return "\uE77B";
            if (t.Contains("fingerprint")) return "\uE928";
            if (t.Contains("payroll")) return "\uE825";
            if (t.Contains("session")) return "\uE768";
            if (t.Contains("setting")) return "\uE713";
            if (t.Contains("report")) return "\uE890";
            if (t.Contains("leave")) return "\uE787";
            if (t.Contains("delete")) return "\uE74D";
            if (t.Contains("add")) return "\uE710";
            if (t.Contains("update")) return "\uE70F";
            if (t.Contains("employee")) return "\uE716";
            if (t.Contains("attendance")) return "\uE121";
            return "\uE81C";
        }

        private void ActivityViewAll_Click(object sender, RoutedEventArgs e)
        {
            NavigateTo("Settings");
        }

        private void LoadPresence()
        {
            var list = new List<PresenceItem>();
            int total = 0;
            bool ok = Safe("Who is in right now", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT CONCAT(e.first_name, ' ', e.last_name) AS emp_name, e.position,
                               MIN(CASE WHEN l.log_type IN ('IN','LATE') THEN l.log_time END) AS first_in,
                               SUBSTRING_INDEX(GROUP_CONCAT(l.log_type ORDER BY l.log_time DESC, l.log_id DESC), ',', 1) AS last_type
                        FROM attendance_logs l
                        JOIN employee_infos e ON e.employee_id = l.employee_id
                        WHERE DATE(l.log_time) = CURDATE() AND e.is_active = 1
                        GROUP BY e.employee_id, e.first_name, e.last_name, e.position
                        HAVING first_in IS NOT NULL AND last_type <> 'OUT'
                        ORDER BY first_in";
                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            total++;
                            if (list.Count >= 8) continue;
                            DateTime firstIn = Convert.ToDateTime(r["first_in"]);
                            string last = Convert.ToString(r["last_type"]);
                            list.Add(new PresenceItem
                            {
                                Name = Convert.ToString(r["emp_name"]),
                                Detail = last == "BREAK_START" ? "On break" : Convert.ToString(r["position"]),
                                TimeStr = firstIn.ToString("h:mm tt", CultureInfo.CurrentCulture)
                            });
                        }
                    }
                }
            });

            PresenceList.ItemsSource = list;
            PresenceCount.Text = total.ToString(CultureInfo.InvariantCulture);
            PresenceMore.Text = total > list.Count ? "+" + (total - list.Count).ToString(CultureInfo.InvariantCulture) + " more" : "";
            PresenceEmptyText.Text = ok ? "Nobody is clocked in right now." : "Presence data unavailable.";
            PresenceEmpty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static DateTime NextOccurrence(DateTime source, DateTime today)
        {
            int month = source.Month;
            int day = source.Day;
            DateTime candidate = BuildDate(today.Year, month, day);
            if (candidate < today) candidate = BuildDate(today.Year + 1, month, day);
            return candidate;
        }

        private static DateTime BuildDate(int year, int month, int day)
        {
            int max = DateTime.DaysInMonth(year, month);
            return new DateTime(year, month, Math.Min(day, max));
        }

        private void LoadUpcoming()
        {
            var items = new List<UpcomingItem>();
            DateTime today = DateTime.Today;
            DateTime limit = today.AddDays(30);
            bool failed = false;

            if (!Safe("Upcoming holidays", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    const string sql = "SELECT DISTINCT holiday_name, holiday_date, holiday_type, is_recurring FROM holidays";
                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        var seen = new HashSet<string>();
                        while (r.Read())
                        {
                            DateTime date = Convert.ToDateTime(r["holiday_date"]).Date;
                            bool recurring = r["is_recurring"] != DBNull.Value && Convert.ToBoolean(r["is_recurring"]);
                            DateTime next = recurring ? NextOccurrence(date, today) : date;
                            if (next < today || next > limit) continue;
                            string name = Convert.ToString(r["holiday_name"]);
                            if (!seen.Add(name + "|" + next.ToString("yyyyMMdd", CultureInfo.InvariantCulture))) continue;
                            string type = r["holiday_type"] == DBNull.Value ? "" : Convert.ToString(r["holiday_type"]);
                            items.Add(new UpcomingItem
                            {
                                Icon = "",
                                Title = name,
                                Detail = string.IsNullOrEmpty(type) ? "Holiday" : type + " holiday",
                                Date = next
                            });
                        }
                    }
                }
            })) failed = true;

            if (!Safe("Upcoming birthdays", () =>
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    const string sql = "SELECT first_name, last_name, date_of_birth FROM employee_infos WHERE is_active = 1 AND date_of_birth IS NOT NULL";
                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            DateTime dob = Convert.ToDateTime(r["date_of_birth"]);
                            DateTime next = NextOccurrence(dob, today);
                            if (next > limit) continue;
                            int turning = next.Year - dob.Year;
                            items.Add(new UpcomingItem
                            {
                                Icon = "",
                                Title = Convert.ToString(r["first_name"]) + " " + Convert.ToString(r["last_name"]),
                                Detail = "Birthday" + (turning > 0 && turning < 120 ? " · turns " + turning.ToString(CultureInfo.InvariantCulture) : ""),
                                Date = next
                            });
                        }
                    }
                }
            })) failed = true;

            foreach (var item in items)
            {
                int days = (int)(item.Date - today).TotalDays;
                item.DateStr = days == 0 ? "Today" : days == 1 ? "Tomorrow" : item.Date.ToString("MMM d", CultureInfo.CurrentCulture);
            }

            var shown = items.OrderBy(i => i.Date).ThenBy(i => i.Title).Take(8).ToList();
            UpcomingList.ItemsSource = shown;
            UpcomingEmptyText.Text = failed && shown.Count == 0 ? "Upcoming events unavailable." : "Nothing in the next 30 days.";
            UpcomingEmpty.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void DashboardRange_Checked(object sender, RoutedEventArgs e)
        {
            var radio = sender as RadioButton;
            if (radio == null || AttendanceChartHost == null || PayrollChartHost == null) return;
            int range;
            if (!int.TryParse(Convert.ToString(radio.Tag), out range)) return;
            _dashRange = range;
            LoadDashboardCharts();
        }

        private string AttendanceRangeTitle()
        {
            return _dashRange == 0 ? "Attendance · today by hour" : _dashRange == 2 ? "Attendance · this month by week" : "Attendance · last 7 days";
        }

        private string PayrollRangeTitle()
        {
            return _dashRange == 0 ? "Net pay · period covering today" : _dashRange == 2 ? "Net pay · periods this month" : "Net pay · last 6 periods";
        }

        private List<ChartBar> ReadAttendanceBarsForRange()
        {
            if (_dashRange == 0) return ReadAttendanceBarsToday();
            if (_dashRange == 2) return ReadAttendanceBarsMonth();
            return ReadAttendanceBars();
        }

        private List<ChartBar> ReadPayrollBarsForRange()
        {
            if (_dashRange == 1) return ReadPayrollBars();
            return ReadPayrollBarsInRange(_dashRange == 0);
        }

        private string AttendanceEmptyText()
        {
            return _dashRange == 0 ? "No clock-ins recorded today." : _dashRange == 2 ? "No attendance recorded this month." : "No attendance recorded in the last 7 days.";
        }

        private string PayrollEmptyText()
        {
            return _dashRange == 0 ? "No payroll period covers today." : _dashRange == 2 ? "No payroll periods fall in this month." : "No payroll has been processed yet.";
        }

        private static List<ChartBar> ReadAttendanceBarsToday()
        {
            var present = new Dictionary<int, int>();
            var late = new Dictionary<int, int>();

            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT HOUR(log_time) AS h, log_type, COUNT(DISTINCT employee_id) AS c
                    FROM attendance_logs
                    WHERE log_type IN ('IN','LATE') AND DATE(log_time) = CURDATE()
                    GROUP BY HOUR(log_time), log_type";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int hour = Convert.ToInt32(r["h"]);
                        int count = Convert.ToInt32(r["c"]);
                        if (Convert.ToString(r["log_type"]) == "LATE") late[hour] = count;
                        else present[hour] = count;
                    }
                }
            }

            var bars = new List<ChartBar>();
            for (int h = 6; h <= 18; h++)
            {
                int p;
                int l;
                present.TryGetValue(h, out p);
                late.TryGetValue(h, out l);
                l = Math.Min(l, p);
                string label = DateTime.Today.AddHours(h).ToString("h tt", CultureInfo.CurrentCulture);
                bars.Add(new ChartBar
                {
                    Label = label,
                    Value = p,
                    Overlay = l,
                    ValueText = p.ToString(CultureInfo.InvariantCulture),
                    Tip = label + "\nClock-ins: " + p + "\nLate: " + l
                });
            }

            return bars.Any(b => b.Value > 0) ? bars : new List<ChartBar>();
        }

        private static List<ChartBar> ReadAttendanceBarsMonth()
        {
            DateTime first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            int days = DateTime.DaysInMonth(first.Year, first.Month);
            int weeks = (days + 6) / 7;
            var present = new int[weeks];
            var late = new int[weeks];

            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT DATE(log_time) AS d, log_type, COUNT(DISTINCT employee_id) AS c
                    FROM attendance_logs
                    WHERE log_type IN ('IN','LATE') AND DATE(log_time) >= @first AND DATE(log_time) <= CURDATE()
                    GROUP BY DATE(log_time), log_type";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@first", first);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            DateTime day = Convert.ToDateTime(r["d"]).Date;
                            int week = Math.Min((day.Day - 1) / 7, weeks - 1);
                            int count = Convert.ToInt32(r["c"]);
                            if (Convert.ToString(r["log_type"]) == "LATE") late[week] += count;
                            else present[week] += count;
                        }
                    }
                }
            }

            var bars = new List<ChartBar>();
            for (int w = 0; w < weeks; w++)
            {
                int startDay = w * 7 + 1;
                int endDay = Math.Min(startDay + 6, days);
                int p = present[w];
                int l = Math.Min(late[w], p);
                string label = startDay.ToString(CultureInfo.InvariantCulture) + "-" + endDay.ToString(CultureInfo.InvariantCulture);
                bars.Add(new ChartBar
                {
                    Label = label,
                    Value = p,
                    Overlay = l,
                    ValueText = p.ToString(CultureInfo.InvariantCulture),
                    Tip = first.ToString("MMM", CultureInfo.CurrentCulture) + " " + label + "\nPresent (employee-days): " + p + "\nLate: " + l
                });
            }

            return bars.Any(b => b.Value > 0) ? bars : new List<ChartBar>();
        }

        private static List<ChartBar> ReadPayrollBarsInRange(bool todayOnly)
        {
            var bars = new List<ChartBar>();

            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                string window = todayOnly
                    ? "pp.start_date <= CURDATE() AND pp.end_date >= CURDATE()"
                    : "pp.start_date <= LAST_DAY(CURDATE()) AND pp.end_date >= DATE_FORMAT(CURDATE(), '%Y-%m-01')";
                string sql = @"
                    SELECT COALESCE(pp.period_name, CONCAT('Period ', pc.period_id)) AS period_name,
                           SUM(pc.net_pay) AS total
                    FROM payroll_calculations pc
                    JOIN payroll_periods pp ON pc.period_id = pp.period_id
                    WHERE " + window + @"
                    GROUP BY pc.period_id, pp.period_name, pp.start_date
                    ORDER BY pp.start_date DESC, pc.period_id DESC
                    LIMIT 6";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        double total = r["total"] == DBNull.Value ? 0 : Convert.ToDouble(r["total"]);
                        string name = Convert.ToString(r["period_name"]);
                        bars.Add(new ChartBar
                        {
                            Label = name.Length > 12 ? name.Substring(0, 11) + "…" : name,
                            Value = total,
                            ValueText = CompactNumber(total),
                            Tip = name + "\nNet pay: " + total.ToString("N2", CultureInfo.CurrentCulture)
                        });
                    }
                }
            }

            bars.Reverse();
            return bars.Any(b => b.Value > 0) ? bars : new List<ChartBar>();
        }
    }
}
