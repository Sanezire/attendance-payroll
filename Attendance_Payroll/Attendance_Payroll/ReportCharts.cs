using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using MySql.Data.MySqlClient;

namespace Attendance_Payroll
{
    public enum ReportChartKind { Line, Stacked, Grouped, HorizontalBars, Donut }

    public sealed class ReportChartSeries
    {
        public string Name { get; set; }
        public string BrushKey { get; set; }
        public double[] Values { get; set; }
    }

    public sealed class ReportChartSpec
    {
        public ReportChartKind Kind { get; set; }
        public string Title { get; set; }
        public string[] Labels { get; set; } = new string[0];
        public List<ReportChartSeries> Series { get; set; } = new List<ReportChartSeries>();
        public Func<double, string> Format { get; set; } = v => v.ToString("N0", CultureInfo.InvariantCulture);
        public double? Max { get; set; }
        public string CenterText { get; set; }
        public string CenterCaption { get; set; }
        public string EmptyText { get; set; } = "No data for this range.";
        public bool ShowLegend { get; set; } = true;

        public bool IsEmpty => Series.Count == 0 || Labels.Length == 0 || Series.All(s => s.Values.All(v => Math.Abs(v) < 0.0000001));
    }

    public partial class MainWindow
    {
        private TextBlock[] _repCardLabels;
        private TextBlock[] _repCardValues;
        private TextBlock[] _repCardCaptions;
        private readonly string[] _repCardValueBrushes = new string[4];
        private ReportChartHost _repChartLeft;
        private ReportChartHost _repChartRight;
        private StackPanel _repRangeChips;
        private bool _repChipSync;

        private sealed class ReportChartHost
        {
            public TextBlock Title;
            public StackPanel Legend;
            public Canvas Canvas;
            public TextBlock Empty;
            public ReportChartSpec Spec;
        }

        private static readonly string[] ReportTypes =
            { "Overview", "Attendance", "Attendance Exceptions", "Payroll", "Contributions and Tax", "Leave", "Activity Logs" };

        private FrameworkElement BuildReportTypeChips()
        {
            var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            foreach (var type in ReportTypes)
            {
                var chip = new RadioButton { Content = type, Tag = type, GroupName = "ReportTypeChips", IsChecked = type == "Overview" };
                if (TryFindResource("FilterChipStyle") is Style chipStyle) chip.Style = chipStyle;
                chip.Margin = new Thickness(0, 2, 6, 6);
                chip.Checked += (s, e) =>
                {
                    if (_repChipSync) return;
                    _repTypeCombo.SelectedItem = (string)((RadioButton)s).Tag;
                };
                wrap.Children.Add(chip);
            }
            return wrap;
        }

        private FrameworkElement BuildReportRangeChips()
        {
            var box = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(3), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 12, 8) };
            box.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
            box.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            _repRangeChips = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var name in new[] { "This week", "This month", "Last 3 months", "Custom" })
            {
                var chip = new RadioButton { Content = name, Tag = name, GroupName = "ReportRangeChips", IsChecked = name == "This month" };
                if (TryFindResource("RangeToggleStyle") is Style style) chip.Style = style;
                chip.Checked += ReportRangeChip_Checked;
                _repRangeChips.Children.Add(chip);
            }
            box.Child = _repRangeChips;
            return box;
        }

        private void ReportRangeChip_Checked(object sender, RoutedEventArgs e)
        {
            if (_repChipSync || _repDateFrom == null) return;
            string range = (string)((RadioButton)sender).Tag;
            DateTime today = DateTime.Today;
            DateTime from;
            switch (range)
            {
                case "This week":
                    int offset = ((int)today.DayOfWeek + 6) % 7;
                    from = today.AddDays(-offset);
                    break;
                case "This month":
                    from = new DateTime(today.Year, today.Month, 1);
                    break;
                case "Last 3 months":
                    from = today.AddMonths(-3).AddDays(1);
                    break;
                default:
                    return;
            }
            _repChipSync = true;
            try
            {
                _repDateFrom.SelectedDate = from;
                _repDateTo.SelectedDate = today;
            }
            finally
            {
                _repChipSync = false;
            }
            LoadReportsData();
        }

        private void MarkReportRangeCustom()
        {
            if (_repChipSync || _repRangeChips == null) return;
            _repChipSync = true;
            try
            {
                foreach (RadioButton chip in _repRangeChips.Children)
                    chip.IsChecked = (string)chip.Tag == "Custom";
            }
            finally
            {
                _repChipSync = false;
            }
        }

        private FrameworkElement BuildReportCards()
        {
            var cards = new UniformGrid { Columns = 4, Margin = new Thickness(0, ReportSpacing, 0, 0) };
            _repCardLabels = new TextBlock[4];
            _repCardValues = new TextBlock[4];
            _repCardCaptions = new TextBlock[4];
            for (int i = 0; i < 4; i++)
            {
                var stack = new StackPanel();
                _repCardLabels[i] = new TextBlock { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
                _repCardLabels[i].SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
                _repCardValues[i] = MakeReportMetricValue("—");
                _repCardValues[i].FontSize = 26;
                _repCardCaptions[i] = new TextBlock { FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
                _repCardCaptions[i].SetResourceReference(TextBlock.ForegroundProperty, "TextSubtleBrush");
                stack.Children.Add(_repCardLabels[i]);
                stack.Children.Add(_repCardValues[i]);
                stack.Children.Add(_repCardCaptions[i]);
                var card = new Border
                {
                    Margin = new Thickness(i == 0 ? 0 : ReportSpacing / 2, 0, i == 3 ? 0 : ReportSpacing / 2, 0),
                    Child = stack
                };
                card.SetResourceReference(StyleProperty, "StatCardStyle");
                card.Padding = new Thickness(20, 16, 20, 16);
                cards.Children.Add(card);
            }
            _repMetricEmployees = _repCardValues[0];
            _repMetricAttendance = _repCardValues[1];
            _repMetricPayroll = _repCardValues[2];
            _repMetricLeaves = _repCardValues[3];
            return cards;
        }

        private FrameworkElement BuildReportChartsRow()
        {
            var row = new Grid { Margin = new Thickness(0, ReportSpacing, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star) });
            Border left, right;
            _repChartLeft = BuildChartCard(out left);
            _repChartRight = BuildChartCard(out right);
            left.Margin = new Thickness(0, 0, ReportSpacing / 2, 0);
            right.Margin = new Thickness(ReportSpacing / 2, 0, 0, 0);
            Grid.SetColumn(right, 1);
            row.Children.Add(left);
            row.Children.Add(right);
            return row;
        }

        private ReportChartHost BuildChartCard(out Border card)
        {
            var host = new ReportChartHost();
            card = new Border { Padding = new Thickness(22, 18, 22, 16) };
            card.SetResourceReference(StyleProperty, "StatCardStyle");
            card.Padding = new Thickness(22, 18, 22, 16);
            var dock = new DockPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            host.Legend = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(host.Legend, Dock.Right);
            head.Children.Add(host.Legend);
            host.Title = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            host.Title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            head.Children.Add(host.Title);
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);
            var area = new Grid { Height = 230 };
            host.Canvas = new Canvas { ClipToBounds = false, Background = Brushes.Transparent };
            host.Empty = new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            host.Empty.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
            area.Children.Add(host.Canvas);
            area.Children.Add(host.Empty);
            dock.Children.Add(area);
            card.Child = dock;
            var h = host;
            host.Canvas.SizeChanged += (s, e) => DrawChart(h);
            return host;
        }

        private void SetReportCard(int index, string label, string value, string caption, string valueBrush = "TextPrimaryBrush")
        {
            if (_repCardLabels == null) return;
            _repCardLabels[index].Text = label;
            _repCardValues[index].Text = value;
            _repCardValues[index].SetResourceReference(TextBlock.ForegroundProperty, valueBrush);
            _repCardValueBrushes[index] = valueBrush;
            _repCardCaptions[index].Text = caption ?? "";
        }

        private void ShowChart(ReportChartHost host, ReportChartSpec spec)
        {
            if (host == null) return;
            host.Spec = spec;
            host.Title.Text = spec.Title;
            host.Legend.Children.Clear();
            if (spec.ShowLegend && spec.Kind != ReportChartKind.Donut && spec.Kind != ReportChartKind.HorizontalBars && spec.Series.Count > 1)
            {
                foreach (var s in spec.Series)
                {
                    var swatch = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(2), Margin = new Thickness(12, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
                    swatch.SetResourceReference(Border.BackgroundProperty, s.BrushKey);
                    var name = new TextBlock { Text = s.Name, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
                    name.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
                    host.Legend.Children.Add(swatch);
                    host.Legend.Children.Add(name);
                }
            }
            DrawChart(host);
        }

        private void ShowChartError(ReportChartHost host, string title, Exception ex)
        {
            Logger.Warn("Report chart failed: " + title, ex);
            ShowChart(host, new ReportChartSpec { Title = title, EmptyText = "Chart unavailable. Check the log for details." });
        }

        private void DrawChart(ReportChartHost host)
        {
            var c = host.Canvas;
            c.Children.Clear();
            var spec = host.Spec;
            if (spec == null) return;
            double w = c.ActualWidth, h = c.ActualHeight;
            if (spec.IsEmpty)
            {
                host.Empty.Text = spec.EmptyText;
                host.Empty.Visibility = Visibility.Visible;
                return;
            }
            host.Empty.Visibility = Visibility.Collapsed;
            if (w < 40 || h < 40) return;
            switch (spec.Kind)
            {
                case ReportChartKind.Line: DrawLine(c, spec, w, h); break;
                case ReportChartKind.Stacked: DrawBars(c, spec, w, h, true); break;
                case ReportChartKind.Grouped: DrawBars(c, spec, w, h, false); break;
                case ReportChartKind.HorizontalBars: DrawHorizontal(c, spec, w, h); break;
                case ReportChartKind.Donut: DrawDonut(c, spec, w, h); break;
            }
        }

        private const double ChartLeft = 56;
        private const double ChartBottom = 26;

        private static TextBlock ChartText(string text, double size, string brush)
        {
            var t = new TextBlock { Text = text, FontSize = size };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        private static void Place(Canvas c, FrameworkElement e, double x, double y, double align)
        {
            e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(e, x - e.DesiredSize.Width * align);
            Canvas.SetTop(e, y - e.DesiredSize.Height / 2);
            c.Children.Add(e);
        }

        private static double NiceMax(double max)
        {
            if (max <= 0) return 1;
            double exp = Math.Pow(10, Math.Floor(Math.Log10(max)));
            double f = max / exp;
            double nice = f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10;
            return nice * exp;
        }

        private static void DrawGrid(Canvas c, ReportChartSpec spec, double w, double h, double max)
        {
            double plotH = h - ChartBottom - 6;
            for (int i = 0; i <= 3; i++)
            {
                double y = 6 + plotH * (1 - i / 3.0);
                var line = new Line { X1 = ChartLeft, X2 = w, Y1 = y, Y2 = y, StrokeThickness = 1 };
                line.SetResourceReference(Shape.StrokeProperty, "LineBrush");
                if (i > 0) line.StrokeDashArray = new DoubleCollection { 4, 4 };
                c.Children.Add(line);
                Place(c, ChartText(spec.Format(max * i / 3.0), 10.5, "TextSubtleBrush"), ChartLeft - 8, y, 1);
            }
        }

        private static void DrawXLabels(Canvas c, ReportChartSpec spec, double w, double h, Func<int, double> xAt)
        {
            int n = spec.Labels.Length;
            double plotW = w - ChartLeft;
            int step = Math.Max(1, (int)Math.Ceiling(n / Math.Max(1.0, plotW / 56.0)));
            for (int i = 0; i < n; i += step)
                Place(c, ChartText(spec.Labels[i], 10.5, "TextSubtleBrush"), xAt(i), h - ChartBottom / 2 + 2, 0.5);
        }

        private static ToolTip Tip(string label, string series, string value)
            => new ToolTip { Content = label + (string.IsNullOrEmpty(series) ? "" : "  ·  " + series) + ":  " + value };

        private static void DrawLine(Canvas c, ReportChartSpec spec, double w, double h)
        {
            int n = spec.Labels.Length;
            double max = spec.Max ?? NiceMax(spec.Series.SelectMany(s => s.Values).DefaultIfEmpty(0).Max() * 1.1);
            DrawGrid(c, spec, w, h, max);
            double plotH = h - ChartBottom - 6;
            double plotW = w - ChartLeft - 24;
            Func<int, double> xAt = i => n == 1 ? ChartLeft + 12 + plotW / 2 : ChartLeft + 12 + plotW * i / (n - 1);
            foreach (var s in spec.Series)
            {
                var pts = new PointCollection();
                for (int i = 0; i < n; i++)
                    pts.Add(new Point(xAt(i), 6 + plotH * (1 - Math.Max(0, s.Values[i]) / max)));
                var poly = new Polyline { Points = pts, StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round };
                poly.SetResourceReference(Shape.StrokeProperty, s.BrushKey);
                c.Children.Add(poly);
                for (int i = 0; i < n; i++)
                {
                    bool last = i == n - 1;
                    double r = last ? 5 : 3.5;
                    var dot = new Ellipse { Width = r * 2, Height = r * 2, StrokeThickness = 2, ToolTip = Tip(spec.Labels[i], spec.Series.Count > 1 ? s.Name : null, spec.Format(s.Values[i])) };
                    dot.SetResourceReference(Shape.StrokeProperty, s.BrushKey);
                    dot.SetResourceReference(Shape.FillProperty, last ? s.BrushKey : "AppBgBrush");
                    Canvas.SetLeft(dot, pts[i].X - r);
                    Canvas.SetTop(dot, pts[i].Y - r);
                    c.Children.Add(dot);
                }
            }
            DrawXLabels(c, spec, w, h, xAt);
        }

        private static void DrawBars(Canvas c, ReportChartSpec spec, double w, double h, bool stacked)
        {
            int n = spec.Labels.Length;
            double max;
            if (stacked)
                max = Enumerable.Range(0, n).Select(i => spec.Series.Sum(s => Math.Max(0, s.Values[i]))).DefaultIfEmpty(0).Max();
            else
                max = spec.Series.SelectMany(s => s.Values).DefaultIfEmpty(0).Max();
            max = spec.Max ?? NiceMax(max * 1.1);
            DrawGrid(c, spec, w, h, max);
            double plotH = h - ChartBottom - 6;
            double slot = (w - ChartLeft) / n;
            for (int i = 0; i < n; i++)
            {
                double baseY = 6 + plotH;
                if (stacked)
                {
                    double bw = Math.Min(48, slot * 0.6);
                    double x = ChartLeft + slot * i + (slot - bw) / 2;
                    foreach (var s in spec.Series)
                    {
                        double v = Math.Max(0, s.Values[i]);
                        double bh = plotH * v / max;
                        if (bh < 0.5) continue;
                        var rect = new Rectangle { Width = bw, Height = bh, RadiusX = 3, RadiusY = 3, ToolTip = Tip(spec.Labels[i], spec.Series.Count > 1 ? s.Name : null, spec.Format(v)) };
                        rect.SetResourceReference(Shape.FillProperty, s.BrushKey);
                        Canvas.SetLeft(rect, x);
                        Canvas.SetTop(rect, baseY - bh);
                        c.Children.Add(rect);
                        baseY -= bh;
                    }
                }
                else
                {
                    int k = spec.Series.Count;
                    double group = Math.Min(slot * 0.75, 28 * k);
                    double bw = group / k;
                    double x0 = ChartLeft + slot * i + (slot - group) / 2;
                    for (int j = 0; j < k; j++)
                    {
                        var s = spec.Series[j];
                        double v = Math.Max(0, s.Values[i]);
                        double bh = plotH * v / max;
                        if (bh < 0.5) continue;
                        var rect = new Rectangle { Width = Math.Max(2, bw - 3), Height = bh, RadiusX = 3, RadiusY = 3, ToolTip = Tip(spec.Labels[i], s.Name, spec.Format(v)) };
                        rect.SetResourceReference(Shape.FillProperty, s.BrushKey);
                        Canvas.SetLeft(rect, x0 + j * bw);
                        Canvas.SetTop(rect, baseY - bh);
                        c.Children.Add(rect);
                    }
                }
            }
            DrawXLabels(c, spec, w, h, i => ChartLeft + slot * i + slot / 2);
        }

        private static void DrawHorizontal(Canvas c, ReportChartSpec spec, double w, double h)
        {
            var s = spec.Series[0];
            int n = spec.Labels.Length;
            double max = s.Values.DefaultIfEmpty(0).Max();
            if (max <= 0) max = 1;
            const double labelW = 130;
            double valueW = 70;
            double trackW = Math.Max(20, w - labelW - valueW);
            double rowH = Math.Min(40, h / Math.Max(1, n));
            for (int i = 0; i < n; i++)
            {
                double y = i * rowH + rowH / 2;
                var label = ChartText(spec.Labels[i], 12, "TextSecondaryBrush");
                label.MaxWidth = labelW - 12;
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                Place(c, label, labelW - 12, y, 1);
                var track = new Rectangle { Width = trackW, Height = rowH * 0.5, RadiusX = 4, RadiusY = 4 };
                track.SetResourceReference(Shape.FillProperty, "HoverBrush");
                Canvas.SetLeft(track, labelW);
                Canvas.SetTop(track, y - rowH * 0.25);
                c.Children.Add(track);
                double bw = Math.Max(3, trackW * s.Values[i] / max);
                var bar = new Rectangle { Width = bw, Height = rowH * 0.5, RadiusX = 4, RadiusY = 4, ToolTip = Tip(spec.Labels[i], null, spec.Format(s.Values[i])) };
                bar.SetResourceReference(Shape.FillProperty, s.BrushKey);
                Canvas.SetLeft(bar, labelW);
                Canvas.SetTop(bar, y - rowH * 0.25);
                c.Children.Add(bar);
                Place(c, ChartText(spec.Format(s.Values[i]), 11, "TextMutedBrush"), labelW + trackW + 8, y, 0);
            }
        }

        private static void DrawDonut(Canvas c, ReportChartSpec spec, double w, double h)
        {
            var slices = spec.Series.Where(s => s.Values[0] > 0).ToList();
            double total = slices.Sum(s => s.Values[0]);
            double size = Math.Min(h - 10, w * 0.45);
            double r = size / 2 - 12;
            double cx = size / 2, cy = h / 2;
            double a0 = -Math.PI / 2;
            double gap = slices.Count > 1 ? 0.035 : 0;
            foreach (var s in slices)
            {
                double sweep = 2 * Math.PI * s.Values[0] / total;
                double a1 = a0 + sweep - gap;
                Shape arc;
                if (slices.Count == 1)
                {
                    arc = new Ellipse { Width = r * 2, Height = r * 2 };
                    Canvas.SetLeft(arc, cx - r);
                    Canvas.SetTop(arc, cy - r);
                }
                else
                {
                    var fig = new PathFigure { StartPoint = new Point(cx + r * Math.Cos(a0), cy + r * Math.Sin(a0)), IsClosed = false, IsFilled = false };
                    fig.Segments.Add(new ArcSegment(new Point(cx + r * Math.Cos(a1), cy + r * Math.Sin(a1)), new Size(r, r), 0, a1 - a0 > Math.PI, SweepDirection.Clockwise, true));
                    var geo = new PathGeometry();
                    geo.Figures.Add(fig);
                    arc = new Path { Data = geo };
                }
                arc.StrokeThickness = 22;
                arc.SetResourceReference(Shape.StrokeProperty, s.BrushKey);
                arc.ToolTip = Tip(s.Name, null, spec.Format(s.Values[0]) + "  (" + Math.Round(100 * s.Values[0] / total) + "%)");
                c.Children.Add(arc);
                a0 += sweep;
            }
            var center = new StackPanel();
            var big = ChartText(spec.CenterText ?? spec.Format(total), 24, "TextPrimaryBrush");
            big.FontWeight = FontWeights.Bold;
            big.HorizontalAlignment = HorizontalAlignment.Center;
            center.Children.Add(big);
            if (!string.IsNullOrEmpty(spec.CenterCaption))
            {
                var cap = ChartText(spec.CenterCaption, 11, "TextMutedBrush");
                cap.HorizontalAlignment = HorizontalAlignment.Center;
                center.Children.Add(cap);
            }
            Place(c, center, cx, cy, 0.5);

            double lx = size + 16;
            double rowH = 28;
            double top = cy - rowH * spec.Series.Count / 2 + rowH / 2;
            double listW = Math.Max(120, w - lx);
            for (int i = 0; i < spec.Series.Count; i++)
            {
                var s = spec.Series[i];
                double y = top + i * rowH;
                var sw = new Rectangle { Width = 10, Height = 10, RadiusX = 3, RadiusY = 3 };
                sw.SetResourceReference(Shape.FillProperty, s.BrushKey);
                Canvas.SetLeft(sw, lx);
                Canvas.SetTop(sw, y - 5);
                c.Children.Add(sw);
                var name = ChartText(s.Name, 12.5, "TextSecondaryBrush");
                name.MaxWidth = Math.Max(40, listW - 120);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                Place(c, name, lx + 18, y, 0);
                var val = ChartText(spec.Format(s.Values[0]), 12.5, "TextPrimaryBrush");
                val.FontWeight = FontWeights.SemiBold;
                Place(c, val, lx + listW - 48, y, 1);
                string pct = total > 0 ? Math.Round(100 * s.Values[0] / total).ToString(CultureInfo.InvariantCulture) + "%" : "0%";
                Place(c, ChartText(pct, 11.5, "TextMutedBrush"), lx + listW, y, 1);
            }
        }

        private static string ChartPeso(double v) => "₱" + v.ToString("N0", CultureInfo.InvariantCulture);
        private static string ChartPesoShort(double v)
        {
            double a = Math.Abs(v);
            if (a >= 1000000) return "₱" + (v / 1000000).ToString("0.#", CultureInfo.InvariantCulture) + "M";
            if (a >= 1000) return "₱" + (v / 1000).ToString(a >= 10000 ? "0" : "0.#", CultureInfo.InvariantCulture) + "k";
            return "₱" + v.ToString("0", CultureInfo.InvariantCulture);
        }
        private static string ChartCount(double v) => Math.Round(v).ToString("N0", CultureInfo.InvariantCulture);
        private static string ChartPct(double v) => Math.Round(v).ToString(CultureInfo.InvariantCulture) + "%";

        private static List<DateTime> WorkDays(DateTime from, DateTime to)
        {
            var days = new List<DateTime>();
            DateTime last = to.Date > DateTime.Today ? DateTime.Today : to.Date;
            for (var d = from.Date; d <= last; d = d.AddDays(1))
                if (d.DayOfWeek != DayOfWeek.Sunday) days.Add(d);
            return days;
        }

        private static string DayLabel(DateTime d, int index) => index == 0 || d.Day == 1 ? d.ToString("MMM d") : d.Day.ToString(CultureInfo.InvariantCulture);

        private static Dictionary<DateTime, List<TimeSpan>> FirstClockIns(DateTime from, DateTime to)
        {
            var map = new Dictionary<DateTime, List<TimeSpan>>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT DATE(log_time) AS d, MIN(log_time) AS first_in
                    FROM attendance_logs
                    WHERE log_type = 'IN' AND DATE(log_time) BETWEEN @from AND @to
                    GROUP BY employee_id, DATE(log_time)";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    BindReportDates(cmd, from, to);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            DateTime d = Convert.ToDateTime(r["d"]).Date;
                            DateTime t = Convert.ToDateTime(r["first_in"]);
                            List<TimeSpan> list;
                            if (!map.TryGetValue(d, out list)) map[d] = list = new List<TimeSpan>();
                            list.Add(t.TimeOfDay);
                        }
                    }
                }
            }
            return map;
        }

        private static List<PayrollExportRecord> PayrollInRange(DateTime from, DateTime to)
            => DatabaseHelper.GetPayrollExportRecords()
                .Where(r => (!r.StartDate.HasValue || r.StartDate.Value.Date <= to.Date) &&
                            (!r.EndDate.HasValue || r.EndDate.Value.Date >= from.Date))
                .ToList();

        private static List<IGrouping<string, PayrollExportRecord>> ByPeriod(List<PayrollExportRecord> records)
            => records.GroupBy(r => r.PeriodName ?? r.PayPeriod ?? "")
                      .OrderBy(g => g.Min(r => r.StartDate ?? DateTime.MinValue))
                      .ToList();

        private static string PeriodLabel(IGrouping<string, PayrollExportRecord> g)
        {
            var start = g.Min(r => r.StartDate);
            return start.HasValue ? start.Value.ToString("MMM d") : g.Key;
        }

        private void LoadReportVisuals(string type, DateTime from, DateTime to, ReportTable report)
        {
            for (int i = 0; i < 4; i++) SetReportCard(i, "", "—", "");
            switch (type)
            {
                case "Attendance": AttendanceVisuals(from, to, report); break;
                case "Attendance Exceptions": ExceptionVisuals(from, to, report); break;
                case "Payroll": PayrollVisuals(from, to); break;
                case "Contributions and Tax": ContributionVisuals(from, to); break;
                case "Leave": LeaveVisuals(report); break;
                case "Activity Logs": ActivityVisuals(report); break;
                default: OverviewVisuals(from, to, report); break;
            }
        }

        private static string OverviewValue(ReportTable report, string item)
        {
            var row = report.Rows.FirstOrDefault(r => r.Cells.Length > 2 && string.Equals(r.Cells[1], item, StringComparison.OrdinalIgnoreCase));
            return row == null ? "—" : row.Cells[2];
        }

        private void OverviewVisuals(DateTime from, DateTime to, ReportTable report)
        {
            SetReportCard(0, "Attendance rate", OverviewValue(report, "Attendance Rate"), "Working days only");
            SetReportCard(1, "Late minutes", OverviewValue(report, "Total Late Minutes"), "After the grace period", "WarnFgBrush");
            string net = OverviewValue(report, "Net Pay");
            SetReportCard(2, "Payroll net", net, "Pay periods in this range", net.StartsWith("-") ? "AccentTextBrush" : "TextPrimaryBrush");
            SetReportCard(3, "Pending leave", OverviewValue(report, "Pending Leave"), "Waiting for a decision", "InfoFgBrush");

            const string t1 = "Attendance rate per day";
            try
            {
                var days = WorkDays(from, to);
                int active;
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    active = ReportInt(conn, "SELECT COUNT(*) FROM employee_infos WHERE is_active = 1");
                }
                var firsts = FirstClockIns(from, to);
                var values = days.Select(d =>
                {
                    List<TimeSpan> list;
                    int present = firsts.TryGetValue(d, out list) ? list.Count : 0;
                    return active > 0 ? Math.Min(100.0, 100.0 * present / active) : 0;
                }).ToArray();
                ShowChart(_repChartLeft, new ReportChartSpec
                {
                    Kind = ReportChartKind.Line,
                    Title = t1,
                    Labels = days.Select((d, i) => DayLabel(d, i)).ToArray(),
                    Series = { new ReportChartSeries { Name = "Attendance", BrushKey = "AccentBrush", Values = values } },
                    Format = ChartPct,
                    Max = 100,
                    EmptyText = "No attendance in this range."
                });
            }
            catch (Exception ex) { ShowChartError(_repChartLeft, t1, ex); }

            const string t2 = "Attendance split";
            try
            {
                var records = DatabaseHelper.GetAttendanceReport(from, to);
                double present = records.Sum(r => r.Totals.DaysPresent);
                double late = records.Sum(r => r.Totals.LateDays);
                double absent = records.Sum(r => r.Totals.DaysAbsent);
                double leave = (double)records.Sum(r => r.Totals.LeaveDays + r.Totals.UnpaidLeaveDays);
                double worked = present + absent;
                ShowChart(_repChartRight, new ReportChartSpec
                {
                    Kind = ReportChartKind.Donut,
                    Title = t2,
                    Labels = new[] { "" },
                    Series =
                    {
                        new ReportChartSeries { Name = "On time", BrushKey = "AccentBrush", Values = new[] { Math.Max(0, present - late) } },
                        new ReportChartSeries { Name = "Late", BrushKey = "WarnFgBrush", Values = new[] { late } },
                        new ReportChartSeries { Name = "Absent", BrushKey = "TextDimBrush", Values = new[] { absent } },
                        new ReportChartSeries { Name = "On leave", BrushKey = "InfoFgBrush", Values = new[] { leave } }
                    },
                    Format = ChartCount,
                    CenterText = worked > 0 ? ChartPct(100 * present / worked) : "—",
                    CenterCaption = "attendance"
                });
            }
            catch (Exception ex) { ShowChartError(_repChartRight, t2, ex); }
        }

        private static ReportRow TotalRow(ReportTable report) => report.Rows.FirstOrDefault(r => r.IsTotal);

        private static double ChartNum(object v)
        {
            if (v == null) return 0;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        private void AttendanceVisuals(DateTime from, DateTime to, ReportTable report)
        {
            var total = TotalRow(report);
            if (total != null)
            {
                double present = ChartNum(total.Values[2]), absent = ChartNum(total.Values[3]);
                double late = ChartNum(total.Values[5]), ot = ChartNum(total.Values[8]);
                SetReportCard(0, "Present days", ChartCount(present), report.DataRowCount + " employees");
                SetReportCard(1, "Late arrivals", ChartCount(late), present > 0 ? ChartPct(100 * late / present) + " of present days" : "", "WarnFgBrush");
                SetReportCard(2, "Absences", ChartCount(absent), "Excluding leave and holidays");
                SetReportCard(3, "Overtime hours", ot.ToString("0.#", CultureInfo.InvariantCulture), "Across all employees", "InfoFgBrush");
            }

            const string t1 = "On time and late per day";
            try
            {
                var days = WorkDays(from, to);
                var firsts = FirstClockIns(from, to);
                TimeSpan cutoff = ShiftCutoff();
                var onTime = new double[days.Count];
                var late = new double[days.Count];
                for (int i = 0; i < days.Count; i++)
                {
                    List<TimeSpan> list;
                    if (!firsts.TryGetValue(days[i], out list)) continue;
                    late[i] = list.Count(t => t > cutoff);
                    onTime[i] = list.Count - late[i];
                }
                ShowChart(_repChartLeft, new ReportChartSpec
                {
                    Kind = ReportChartKind.Stacked,
                    Title = t1,
                    Labels = days.Select((d, i) => DayLabel(d, i)).ToArray(),
                    Series =
                    {
                        new ReportChartSeries { Name = "On time", BrushKey = "AccentBrush", Values = onTime },
                        new ReportChartSeries { Name = "Late", BrushKey = "WarnFgBrush", Values = late }
                    },
                    Format = ChartCount
                });
            }
            catch (Exception ex) { ShowChartError(_repChartLeft, t1, ex); }

            const string t2 = "Most late minutes";
            try
            {
                var top = report.Rows.Where(r => !r.IsTotal)
                    .Select(r => new { Name = Convert.ToString(r.Values[0]), Minutes = ChartNum(r.Values[6]) })
                    .Where(x => x.Minutes > 0)
                    .OrderByDescending(x => x.Minutes)
                    .Take(5)
                    .ToList();
                ShowChart(_repChartRight, new ReportChartSpec
                {
                    Kind = ReportChartKind.HorizontalBars,
                    Title = t2,
                    Labels = top.Select(x => x.Name).ToArray(),
                    Series = { new ReportChartSeries { Name = "Late minutes", BrushKey = "WarnFgBrush", Values = top.Select(x => x.Minutes).ToArray() } },
                    Format = v => ChartCount(v) + " min",
                    EmptyText = "Nobody was late in this range."
                });
            }
            catch (Exception ex) { ShowChartError(_repChartRight, t2, ex); }
        }

        private static readonly string[] ExceptionBrushes = { "WarnFgBrush", "AccentBrush", "InfoFgBrush", "OkFgBrush", "TextDimBrush" };

        private void ExceptionVisuals(DateTime from, DateTime to, ReportTable report)
        {
            var rows = report.Rows.Where(r => !r.IsTotal).ToList();
            var kinds = rows.GroupBy(r => Convert.ToString(r.Values[2]))
                            .OrderByDescending(g => g.Count())
                            .ToList();
            SetReportCard(0, "Exceptions", ChartCount(rows.Count), "In this range", rows.Count > 0 ? "AccentTextBrush" : "TextPrimaryBrush");
            for (int i = 0; i < 3; i++)
            {
                if (i < kinds.Count)
                    SetReportCard(i + 1, kinds[i].Key, ChartCount(kinds[i].Count()), rows.Count > 0 ? ChartPct(100.0 * kinds[i].Count() / rows.Count) + " of exceptions" : "");
                else
                    SetReportCard(i + 1, "—", "0", "");
            }

            const string t1 = "Exceptions per week";
            try
            {
                int weeks = Math.Max(1, (int)Math.Ceiling(((to.Date - from.Date).TotalDays + 1) / 7.0));
                var top = kinds.Take(4).ToList();
                var spec = new ReportChartSpec
                {
                    Kind = ReportChartKind.Grouped,
                    Title = t1,
                    Labels = Enumerable.Range(0, weeks).Select(i => from.Date.AddDays(7 * i).ToString("MMM d")).ToArray(),
                    Format = ChartCount
                };
                for (int k = 0; k < top.Count; k++)
                {
                    var values = new double[weeks];
                    foreach (var r in top[k])
                    {
                        int w = (int)((Convert.ToDateTime(r.Values[0]).Date - from.Date).TotalDays / 7);
                        if (w >= 0 && w < weeks) values[w]++;
                    }
                    spec.Series.Add(new ReportChartSeries { Name = top[k].Key, BrushKey = ExceptionBrushes[k], Values = values });
                }
                ShowChart(_repChartLeft, spec);
            }
            catch (Exception ex) { ShowChartError(_repChartLeft, t1, ex); }

            const string t2 = "By type";
            try
            {
                var spec = new ReportChartSpec { Kind = ReportChartKind.Donut, Title = t2, Labels = new[] { "" }, Format = ChartCount, CenterCaption = "exceptions" };
                for (int k = 0; k < kinds.Count && k < ExceptionBrushes.Length; k++)
                    spec.Series.Add(new ReportChartSeries { Name = kinds[k].Key, BrushKey = ExceptionBrushes[k], Values = new double[] { kinds[k].Count() } });
                ShowChart(_repChartRight, spec);
            }
            catch (Exception ex) { ShowChartError(_repChartRight, t2, ex); }
        }

        private void PayrollVisuals(DateTime from, DateTime to)
        {
            List<PayrollExportRecord> records;
            try { records = PayrollInRange(from, to); }
            catch (Exception ex)
            {
                ShowChartError(_repChartLeft, "Net pay per period", ex);
                ShowChartError(_repChartRight, "What makes up gross pay", ex);
                return;
            }
            double net = (double)records.Sum(r => r.NetPay);
            double gross = (double)records.Sum(r => r.GrossPay);
            double ded = (double)records.Sum(r => r.TotalDeductions);
            SetReportCard(0, "Net pay", ChartPeso(net), records.Count == 0 ? "No payroll in this range" : "Pay periods in this range", net < 0 ? "AccentTextBrush" : "TextPrimaryBrush");
            SetReportCard(1, "Gross pay", ChartPeso(gross), "Before deductions");
            SetReportCard(2, "Deductions", ChartPeso(ded), gross > 0 ? ChartPct(100 * ded / gross) + " of gross" : "");
            SetReportCard(3, "Employees paid", ChartCount(records.Select(r => r.EmployeeId).Distinct(StringComparer.OrdinalIgnoreCase).Count()), ByPeriod(records).Count + " pay period(s)");

            var periods = ByPeriod(records);
            var labels = periods.Select(PeriodLabel).ToArray();
            ShowChart(_repChartLeft, new ReportChartSpec
            {
                Kind = ReportChartKind.Line,
                Title = "Net pay per period",
                Labels = labels,
                Series = { new ReportChartSeries { Name = "Net pay", BrushKey = "AccentBrush", Values = periods.Select(g => (double)g.Sum(r => r.NetPay)).ToArray() } },
                Format = ChartPesoShort,
                EmptyText = "No payroll in this range."
            });
            ShowChart(_repChartRight, new ReportChartSpec
            {
                Kind = ReportChartKind.Stacked,
                Title = "What makes up gross pay",
                Labels = labels,
                Series =
                {
                    new ReportChartSeries { Name = "Basic", BrushKey = "AccentBrush", Values = periods.Select(g => (double)g.Sum(r => r.BasicSalary)).ToArray() },
                    new ReportChartSeries { Name = "Overtime and holiday", BrushKey = "InfoFgBrush", Values = periods.Select(g => (double)Math.Max(0m, g.Sum(r => r.GrossPay - r.BasicSalary - r.Allowance - r.Bonus))).ToArray() },
                    new ReportChartSeries { Name = "Allowance and bonus", BrushKey = "OkFgBrush", Values = periods.Select(g => (double)g.Sum(r => r.Allowance + r.Bonus)).ToArray() }
                },
                Format = ChartPesoShort,
                EmptyText = "No payroll in this range."
            });
        }

        private void ContributionVisuals(DateTime from, DateTime to)
        {
            List<PayrollExportRecord> records;
            try { records = PayrollInRange(from, to); }
            catch (Exception ex)
            {
                ShowChartError(_repChartLeft, "Contributions per period", ex);
                ShowChartError(_repChartRight, "Share of the total", ex);
                return;
            }
            double sss = (double)records.Sum(r => r.SssDeduction);
            double phic = (double)records.Sum(r => r.PhilHealthDeduction);
            double hdmf = (double)records.Sum(r => r.PagIbigDeduction);
            double tax = (double)records.Sum(r => r.TaxDeduction);
            SetReportCard(0, "SSS", ChartPeso(sss), "Employee share");
            SetReportCard(1, "PhilHealth", ChartPeso(phic), "Employee share");
            SetReportCard(2, "Pag-IBIG", ChartPeso(hdmf), "Employee share");
            SetReportCard(3, "Withholding tax", ChartPeso(tax), records.Count(r => r.TaxDeduction > 0) + " payslip(s) taxed");

            var periods = ByPeriod(records);
            ShowChart(_repChartLeft, new ReportChartSpec
            {
                Kind = ReportChartKind.Grouped,
                Title = "Contributions per period",
                Labels = periods.Select(PeriodLabel).ToArray(),
                Series =
                {
                    new ReportChartSeries { Name = "SSS", BrushKey = "AccentBrush", Values = periods.Select(g => (double)g.Sum(r => r.SssDeduction)).ToArray() },
                    new ReportChartSeries { Name = "PhilHealth", BrushKey = "InfoFgBrush", Values = periods.Select(g => (double)g.Sum(r => r.PhilHealthDeduction)).ToArray() },
                    new ReportChartSeries { Name = "Pag-IBIG", BrushKey = "OkFgBrush", Values = periods.Select(g => (double)g.Sum(r => r.PagIbigDeduction)).ToArray() },
                    new ReportChartSeries { Name = "Tax", BrushKey = "WarnFgBrush", Values = periods.Select(g => (double)g.Sum(r => r.TaxDeduction)).ToArray() }
                },
                Format = ChartPesoShort,
                EmptyText = "No payroll in this range."
            });
            ShowChart(_repChartRight, new ReportChartSpec
            {
                Kind = ReportChartKind.Donut,
                Title = "Share of the total",
                Labels = new[] { "" },
                Series =
                {
                    new ReportChartSeries { Name = "SSS", BrushKey = "AccentBrush", Values = new[] { sss } },
                    new ReportChartSeries { Name = "PhilHealth", BrushKey = "InfoFgBrush", Values = new[] { phic } },
                    new ReportChartSeries { Name = "Pag-IBIG", BrushKey = "OkFgBrush", Values = new[] { hdmf } },
                    new ReportChartSeries { Name = "Tax", BrushKey = "WarnFgBrush", Values = new[] { tax } }
                },
                Format = ChartPesoShort,
                CenterCaption = "total",
                EmptyText = "No payroll in this range."
            });
        }

        private void LeaveVisuals(ReportTable report)
        {
            var rows = report.Rows.Where(r => !r.IsTotal).ToList();
            Func<ReportRow, string> status = r => Convert.ToString(r.Values[1]);
            int approved = rows.Count(r => status(r) == "Approved");
            int rejected = rows.Count(r => status(r) == "Rejected");
            double days = rows.Where(r => status(r) == "Approved").Sum(r => ChartNum(r.Values[5]));
            SetReportCard(0, "Requests", ChartCount(rows.Count), "Overlapping this range");
            SetReportCard(1, "Approved", ChartCount(approved), rows.Count > 0 ? ChartPct(100.0 * approved / rows.Count) : "", "OkFgBrush");
            SetReportCard(2, "Rejected", ChartCount(rejected), rows.Count > 0 ? ChartPct(100.0 * rejected / rows.Count) : "", rejected > 0 ? "AccentTextBrush" : "TextPrimaryBrush");
            SetReportCard(3, "Days approved", days.ToString("0.#", CultureInfo.InvariantCulture), "Paid and unpaid", "InfoFgBrush");

            const string t1 = "Requests per month";
            try
            {
                var months = rows.Select(r => Convert.ToDateTime(r.Values[2])).Select(d => new DateTime(d.Year, d.Month, 1)).Distinct().OrderBy(d => d).ToList();
                Func<string, double[]> perMonth = s => months.Select(m => (double)rows.Count(r =>
                {
                    var d = Convert.ToDateTime(r.Values[2]);
                    return status(r) == s && d.Year == m.Year && d.Month == m.Month;
                })).ToArray();
                ShowChart(_repChartLeft, new ReportChartSpec
                {
                    Kind = ReportChartKind.Stacked,
                    Title = t1,
                    Labels = months.Select(m => m.ToString("MMM yyyy")).ToArray(),
                    Series =
                    {
                        new ReportChartSeries { Name = "Approved", BrushKey = "OkFgBrush", Values = perMonth("Approved") },
                        new ReportChartSeries { Name = "Rejected", BrushKey = "AccentBrush", Values = perMonth("Rejected") },
                        new ReportChartSeries { Name = "Pending", BrushKey = "WarnFgBrush", Values = perMonth("Pending") }
                    },
                    Format = ChartCount,
                    EmptyText = "No leave requests in this range."
                });
            }
            catch (Exception ex) { ShowChartError(_repChartLeft, t1, ex); }

            const string t2 = "Days by leave type";
            try
            {
                var byType = rows.Where(r => status(r) == "Approved" || status(r) == "Pending")
                                 .GroupBy(r => Convert.ToString(r.Values[4]))
                                 .OrderByDescending(g => g.Sum(r => ChartNum(r.Values[5])))
                                 .ToList();
                string[] brushes = { "InfoFgBrush", "AccentBrush", "WarnFgBrush", "OkFgBrush", "TextDimBrush" };
                var spec = new ReportChartSpec { Kind = ReportChartKind.Donut, Title = t2, Labels = new[] { "" }, Format = v => v.ToString("0.#", CultureInfo.InvariantCulture), CenterCaption = "days", EmptyText = "No approved or pending leave." };
                for (int i = 0; i < byType.Count && i < brushes.Length; i++)
                    spec.Series.Add(new ReportChartSeries { Name = byType[i].Key, BrushKey = brushes[i], Values = new[] { byType[i].Sum(r => ChartNum(r.Values[5])) } });
                ShowChart(_repChartRight, spec);
            }
            catch (Exception ex) { ShowChartError(_repChartRight, t2, ex); }
        }

        private void ActivityVisuals(ReportTable report)
        {
            var rows = report.Rows.Where(r => !r.IsTotal).ToList();
            var users = rows.GroupBy(r => string.IsNullOrWhiteSpace(Convert.ToString(r.Values[2])) ? "System" : Convert.ToString(r.Values[2]))
                            .OrderByDescending(g => g.Count()).ToList();
            int logins = rows.Count(r => Convert.ToString(r.Values[1]).IndexOf("login", StringComparison.OrdinalIgnoreCase) >= 0);
            SetReportCard(0, "Actions", ChartCount(rows.Count), rows.Count >= 500 ? "First 500 shown" : "In this range");
            SetReportCard(1, "Most active", users.Count > 0 ? users[0].Key : "—", users.Count > 0 ? users[0].Count() + " actions" : "");
            SetReportCard(2, "Logins", ChartCount(logins), users.Count + " user(s)");
            SetReportCard(3, "Action types", ChartCount(rows.Select(r => Convert.ToString(r.Values[1])).Distinct().Count()), "Distinct activity types");

            const string t1 = "Actions per day";
            try
            {
                var days = rows.Select(r => Convert.ToDateTime(r.Values[0]).Date).Distinct().OrderBy(d => d).ToList();
                ShowChart(_repChartLeft, new ReportChartSpec
                {
                    Kind = ReportChartKind.Stacked,
                    Title = t1,
                    Labels = days.Select((d, i) => DayLabel(d, i)).ToArray(),
                    Series = { new ReportChartSeries { Name = "Actions", BrushKey = "AccentBrush", Values = days.Select(d => (double)rows.Count(r => Convert.ToDateTime(r.Values[0]).Date == d)).ToArray() } },
                    Format = ChartCount,
                    EmptyText = "No activity in this range."
                });
            }
            catch (Exception ex) { ShowChartError(_repChartLeft, t1, ex); }

            const string t2 = "Actions by user";
            try
            {
                var top = users.Take(6).ToList();
                ShowChart(_repChartRight, new ReportChartSpec
                {
                    Kind = ReportChartKind.HorizontalBars,
                    Title = t2,
                    Labels = top.Select(g => g.Key).ToArray(),
                    Series = { new ReportChartSeries { Name = "Actions", BrushKey = "AccentBrush", Values = top.Select(g => (double)g.Count()).ToArray() } },
                    Format = ChartCount,
                    EmptyText = "No activity in this range."
                });
            }
            catch (Exception ex) { ShowChartError(_repChartRight, t2, ex); }
        }
    }
}
