using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private const double ChartPlotHeight = 130;

        private sealed class ChartBar
        {
            public string Label;
            public double Value;
            public double Overlay;
            public string ValueText;
            public string Tip;
        }

        private void LoadDashboardCharts()
        {
            try
            {
                AttendanceChartTitle.Text = AttendanceRangeTitle();
                RenderBars(AttendanceChartHost, ReadAttendanceBarsForRange(), AttendanceEmptyText(), "AccentBrush", "WarnFgBrush");
            }
            catch (Exception ex)
            {
                Logger.Error("Attendance chart failed", ex);
                RenderBars(AttendanceChartHost, new List<ChartBar>(), "Attendance data unavailable.", "AccentBrush", "WarnFgBrush");
            }

            try
            {
                PayrollChartTitle.Text = PayrollRangeTitle();
                RenderBars(PayrollChartHost, ReadPayrollBarsForRange(), PayrollEmptyText(), "InfoFgBrush", null);
            }
            catch (Exception ex)
            {
                Logger.Error("Payroll chart failed", ex);
                RenderBars(PayrollChartHost, new List<ChartBar>(), "Payroll data unavailable.", "InfoFgBrush", null);
            }
        }

        private static List<ChartBar> ReadAttendanceBars()
        {
            var present = new Dictionary<DateTime, int>();
            var late = new Dictionary<DateTime, int>();

            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT DATE(log_time) AS d, log_type, COUNT(DISTINCT employee_id) AS c
                    FROM attendance_logs
                    WHERE log_type IN ('IN','LATE')
                      AND DATE(log_time) >= DATE_SUB(CURDATE(), INTERVAL 6 DAY)
                    GROUP BY DATE(log_time), log_type";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var day = Convert.ToDateTime(r["d"]).Date;
                        int count = Convert.ToInt32(r["c"]);
                        if (Convert.ToString(r["log_type"]) == "LATE") late[day] = count;
                        else present[day] = count;
                    }
                }
            }

            var bars = new List<ChartBar>();
            for (int i = 6; i >= 0; i--)
            {
                var day = DateTime.Today.AddDays(-i);
                int p;
                int l;
                present.TryGetValue(day, out p);
                late.TryGetValue(day, out l);
                l = Math.Min(l, p);
                bars.Add(new ChartBar
                {
                    Label = day.ToString("ddd d", CultureInfo.CurrentCulture),
                    Value = p,
                    Overlay = l,
                    ValueText = p.ToString(CultureInfo.InvariantCulture),
                    Tip = day.ToString("dddd, MMM d", CultureInfo.CurrentCulture) + "\nPresent: " + p + "\nLate: " + l
                });
            }

            return bars.Any(b => b.Value > 0) ? bars : new List<ChartBar>();
        }

        private static List<ChartBar> ReadPayrollBars()
        {
            var bars = new List<ChartBar>();

            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT COALESCE(pp.period_name, CONCAT('Period ', pc.period_id)) AS period_name,
                           SUM(pc.net_pay) AS total
                    FROM payroll_calculations pc
                    LEFT JOIN payroll_periods pp ON pc.period_id = pp.period_id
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

        private static string CompactNumber(double value)
        {
            if (value >= 1000000) return (value / 1000000).ToString("0.0", CultureInfo.InvariantCulture) + "M";
            if (value >= 1000) return (value / 1000).ToString("0.0", CultureInfo.InvariantCulture) + "K";
            return value.ToString("0", CultureInfo.InvariantCulture);
        }

        private static void RenderBars(Grid host, List<ChartBar> bars, string emptyText, string fillKey, string overlayKey)
        {
            host.Children.Clear();
            host.ColumnDefinitions.Clear();

            double max = bars.Count == 0 ? 0 : bars.Max(b => b.Value);
            if (max <= 0)
            {
                var empty = new TextBlock
                {
                    Text = emptyText,
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                empty.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
                host.Children.Add(empty);
                return;
            }

            for (int i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];
                host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var column = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    ToolTip = bar.Tip,
                    Background = Brushes.Transparent
                };

                var value = new TextBlock
                {
                    Text = bar.ValueText,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4)
                };
                value.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");

                var plot = new Grid { Height = ChartPlotHeight, Width = 30 };
                var fill = MakeBar(fillKey);
                plot.Children.Add(fill);
                AnimateHeight(fill, bar.Value / max * ChartPlotHeight, i);

                if (overlayKey != null && bar.Overlay > 0)
                {
                    var overlay = MakeBar(overlayKey);
                    plot.Children.Add(overlay);
                    AnimateHeight(overlay, bar.Overlay / max * ChartPlotHeight, i);
                }

                var label = new TextBlock
                {
                    Text = bar.Label,
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 6, 0, 0)
                };
                label.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");

                column.Children.Add(value);
                column.Children.Add(plot);
                column.Children.Add(label);
                Grid.SetColumn(column, i);
                host.Children.Add(column);
            }
        }

        private static Border MakeBar(string brushKey)
        {
            var border = new Border
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                CornerRadius = new CornerRadius(6, 6, 2, 2),
                Height = 0
            };
            border.SetResourceReference(Border.BackgroundProperty, brushKey);
            return border;
        }

        private static void AnimateHeight(Border bar, double target, int index)
        {
            if (target > 0 && target < 4) target = 4;
            var animation = new DoubleAnimation(0, target, TimeSpan.FromMilliseconds(520))
            {
                BeginTime = TimeSpan.FromMilliseconds(60 * index),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            bar.BeginAnimation(FrameworkElement.HeightProperty, animation);
        }
    }
}
