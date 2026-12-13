using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private const double PdfPageW = 1123;
        private const double PdfPageH = 794;
        private const double PdfMargin = 40;
        private const double PdfFooterH = 26;
        private const int PdfScale = 2;
        private const string PdfThemeUri = "pack://application:,,,/Attendance.Shared;component/Themes/LightTheme.xaml";

        private sealed class PdfSheet
        {
            public Grid Root;
            public StackPanel Body;
            public TextBlock PageNo;
        }

        private void ExportReportPdf(string path)
        {
            var report = _currentReport;
            string type = _repTypeCombo.SelectedItem?.ToString() ?? "Overview";
            DateTime from = _repDateFrom.SelectedDate ?? DateTime.Today;
            DateTime to = _repDateTo.SelectedDate ?? DateTime.Today;
            string range = from.ToString("MMM d, yyyy", CultureInfo.CurrentCulture) + " to " + to.ToString("MMM d, yyyy", CultureInfo.CurrentCulture);
            string generated = "Generated " + DateTime.Now.ToString("MMM d, yyyy h:mm tt", CultureInfo.CurrentCulture);

            var theme = new ResourceDictionary { Source = new Uri(PdfThemeUri, UriKind.Absolute) };
            double contentW = PdfPageW - PdfMargin * 2;
            double bodyH = PdfPageH - PdfMargin * 2 - PdfFooterH;
            var sheets = new List<PdfSheet>();
            var charts = new List<KeyValuePair<ReportChartHost, ReportChartSpec>>();

            var sheet = NewPdfSheet(theme, generated);
            sheets.Add(sheet);
            sheet.Body.Children.Add(PdfHeader(type + " report", range, true));
            var cards = PdfCards();
            if (cards != null) sheet.Body.Children.Add(cards);
            var chartRow = PdfChartRow(charts, contentW);
            if (chartRow != null) sheet.Body.Children.Add(chartRow);
            if (!string.IsNullOrEmpty(_repNotice))
            {
                var note = PdfText(_repNotice, 10.5, "TextMutedBrush");
                note.TextWrapping = TextWrapping.Wrap;
                note.Margin = new Thickness(0, 0, 0, 12);
                sheet.Body.Children.Add(note);
            }

            double[] widths = PdfColumnWidths(report, contentW);
            int alertColumn = ReportAlertColumn(report);
            sheet.Body.Children.Add(PdfTableHeader(report, widths));
            if (!PdfFits(sheet, contentW, bodyH))
            {
                sheet.Body.Children.RemoveAt(sheet.Body.Children.Count - 1);
                sheet = NewPdfSheet(theme, generated);
                sheets.Add(sheet);
                sheet.Body.Children.Add(PdfHeader(type + " report, continued", range, false));
                sheet.Body.Children.Add(PdfTableHeader(report, widths));
            }

            int stripe = 0;
            foreach (var row in report.Rows)
            {
                var line = PdfTableRow(report, row, widths, alertColumn, stripe++ % 2 == 1);
                sheet.Body.Children.Add(line);
                if (PdfFits(sheet, contentW, bodyH)) continue;
                sheet.Body.Children.Remove(line);
                sheet = NewPdfSheet(theme, generated);
                sheets.Add(sheet);
                sheet.Body.Children.Add(PdfHeader(type + " report, continued", range, false));
                sheet.Body.Children.Add(PdfTableHeader(report, widths));
                sheet.Body.Children.Add(line);
            }

            for (int i = 0; i < sheets.Count; i++)
                sheets[i].PageNo.Text = "Page " + (i + 1) + " of " + sheets.Count;

            using (var pdf = new PdfImageWriter(path))
            {
                for (int i = 0; i < sheets.Count; i++)
                {
                    var root = sheets[i].Root;
                    root.Measure(new Size(PdfPageW, PdfPageH));
                    root.Arrange(new Rect(0, 0, PdfPageW, PdfPageH));
                    root.UpdateLayout();
                    if (i == 0)
                    {
                        foreach (var chart in charts)
                            ShowChart(chart.Key, chart.Value);
                        root.UpdateLayout();
                    }
                    int w, h;
                    byte[] rgb = RenderPdfSheet(root, out w, out h);
                    pdf.AddPage(rgb, w, h);
                }
                pdf.Finish(type + " report, " + range);
            }
        }

        private bool PdfFits(PdfSheet sheet, double contentW, double bodyH)
        {
            sheet.Body.Measure(new Size(contentW, double.PositiveInfinity));
            return sheet.Body.DesiredSize.Height <= bodyH;
        }

        private PdfSheet NewPdfSheet(ResourceDictionary theme, string generated)
        {
            var root = new Grid { Width = PdfPageW, Height = PdfPageH };
            root.Resources.MergedDictionaries.Add(theme);
            root.SetResourceReference(Panel.BackgroundProperty, "PopupBgBrush");
            root.SetResourceReference(TextElement.FontFamilyProperty, "AppFont");
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);

            var dock = new DockPanel { Margin = new Thickness(PdfMargin), LastChildFill = true };
            var footer = new DockPanel { Height = PdfFooterH, VerticalAlignment = VerticalAlignment.Bottom };
            DockPanel.SetDock(footer, Dock.Bottom);
            var pageNo = PdfText("", 10, "TextMutedBrush");
            pageNo.VerticalAlignment = VerticalAlignment.Bottom;
            DockPanel.SetDock(pageNo, Dock.Right);
            footer.Children.Add(pageNo);
            var stamp = PdfText(generated, 10, "TextMutedBrush");
            stamp.VerticalAlignment = VerticalAlignment.Bottom;
            footer.Children.Add(stamp);
            dock.Children.Add(footer);

            var body = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            dock.Children.Add(body);
            root.Children.Add(dock);
            return new PdfSheet { Root = root, Body = body, PageNo = pageNo };
        }

        private static TextBlock PdfText(string text, double size, string brush)
        {
            var t = new TextBlock { Text = text ?? "", FontSize = size };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        private static FrameworkElement PdfHeader(string title, string range, bool first)
        {
            var wrap = new StackPanel { Margin = new Thickness(0, 0, 0, first ? 18 : 12) };
            var top = new DockPanel();
            var brand = PdfText("Attendance & Payroll", 11, "AccentTextBrush");
            brand.FontWeight = FontWeights.SemiBold;
            brand.VerticalAlignment = VerticalAlignment.Bottom;
            DockPanel.SetDock(brand, Dock.Right);
            top.Children.Add(brand);
            var heading = PdfText(title, first ? 24 : 15, "TextPrimaryBrush");
            heading.FontWeight = FontWeights.SemiBold;
            top.Children.Add(heading);
            wrap.Children.Add(top);
            var dates = PdfText(range, first ? 12.5 : 11, "TextMutedBrush");
            dates.Margin = new Thickness(0, first ? 4 : 2, 0, 0);
            wrap.Children.Add(dates);
            var rule = new Border { Height = 2, Margin = new Thickness(0, first ? 14 : 10, 0, 0) };
            rule.SetResourceReference(Border.BackgroundProperty, first ? "AccentBrush" : "LineBrush");
            wrap.Children.Add(rule);
            return wrap;
        }

        private static Border PdfCard(FrameworkElement child, Thickness margin)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = margin,
                Child = child
            };
            card.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            return card;
        }

        private FrameworkElement PdfCards()
        {
            if (_repCardLabels == null) return null;
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 14) };
            int shown = 0;
            for (int i = 0; i < 4; i++)
            {
                string label = _repCardLabels[i].Text;
                if (string.IsNullOrWhiteSpace(label)) continue;
                var stack = new StackPanel();
                stack.Children.Add(PdfText(label, 11, "TextMutedBrush"));
                var value = PdfText(_repCardValues[i].Text, 20, _repCardValueBrushes[i] ?? "TextPrimaryBrush");
                value.FontWeight = FontWeights.SemiBold;
                value.Margin = new Thickness(0, 2, 0, 0);
                stack.Children.Add(value);
                if (!string.IsNullOrWhiteSpace(_repCardCaptions[i].Text))
                {
                    var caption = PdfText(_repCardCaptions[i].Text, 10, "TextMutedBrush");
                    caption.TextTrimming = TextTrimming.CharacterEllipsis;
                    stack.Children.Add(caption);
                }
                grid.Children.Add(PdfCard(stack, new Thickness(i == 0 ? 0 : 6, 0, i == 3 ? 0 : 6, 0)));
                shown++;
            }
            return shown == 0 ? null : grid;
        }

        private FrameworkElement PdfChartRow(List<KeyValuePair<ReportChartHost, ReportChartSpec>> charts, double contentW)
        {
            var specs = new List<ReportChartSpec>();
            if (_repChartLeft?.Spec != null && !_repChartLeft.Spec.IsEmpty) specs.Add(_repChartLeft.Spec);
            if (_repChartRight?.Spec != null && !_repChartRight.Spec.IsEmpty) specs.Add(_repChartRight.Spec);
            if (specs.Count == 0) return null;

            var row = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7, GridUnitType.Star) });
            if (specs.Count > 1)
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star) });
            for (int i = 0; i < specs.Count; i++)
            {
                var host = new ReportChartHost();
                var dock = new DockPanel();
                var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
                host.Legend = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(host.Legend, Dock.Right);
                head.Children.Add(host.Legend);
                host.Title = PdfText("", 13, "TextPrimaryBrush");
                host.Title.FontWeight = FontWeights.SemiBold;
                host.Title.TextTrimming = TextTrimming.CharacterEllipsis;
                head.Children.Add(host.Title);
                DockPanel.SetDock(head, Dock.Top);
                dock.Children.Add(head);
                var area = new Grid { Height = 220 };
                host.Canvas = new Canvas { ClipToBounds = false };
                host.Empty = PdfText("", 12, "TextMutedBrush");
                host.Empty.HorizontalAlignment = HorizontalAlignment.Center;
                host.Empty.VerticalAlignment = VerticalAlignment.Center;
                host.Empty.Visibility = Visibility.Collapsed;
                area.Children.Add(host.Canvas);
                area.Children.Add(host.Empty);
                dock.Children.Add(area);
                var margin = specs.Count == 1 ? new Thickness(0)
                    : i == 0 ? new Thickness(0, 0, 6, 0) : new Thickness(6, 0, 0, 0);
                var card = PdfCard(dock, margin);
                card.Padding = new Thickness(18, 14, 22, 12);
                Grid.SetColumn(card, i);
                row.Children.Add(card);
                charts.Add(new KeyValuePair<ReportChartHost, ReportChartSpec>(host, specs[i]));
            }
            return row;
        }

        private static double[] PdfColumnWidths(ReportTable report, double contentW)
        {
            int n = report.Columns.Count;
            var weights = new double[n];
            double sum = 0;
            for (int i = 0; i < n; i++)
            {
                var c = report.Columns[i];
                weights[i] = c.Width > 0 ? c.Width : (c.IsNumeric ? 110 : 170);
                sum += weights[i];
            }
            for (int i = 0; i < n; i++)
                weights[i] = sum > 0 ? contentW * weights[i] / sum : contentW / Math.Max(1, n);
            return weights;
        }

        private static Grid PdfRowGrid(double[] widths)
        {
            var grid = new Grid();
            foreach (double w in widths)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
            return grid;
        }

        private static FrameworkElement PdfTableHeader(ReportTable report, double[] widths)
        {
            var grid = PdfRowGrid(widths);
            for (int i = 0; i < report.Columns.Count; i++)
            {
                var column = report.Columns[i];
                var t = PdfText(column.Header.ToUpperInvariant(), 9.5, "TextMutedBrush");
                t.FontWeight = FontWeights.SemiBold;
                t.TextWrapping = TextWrapping.Wrap;
                t.Margin = new Thickness(8, 7, 8, 7);
                t.TextAlignment = column.IsNumeric ? TextAlignment.Right : TextAlignment.Left;
                Grid.SetColumn(t, i);
                grid.Children.Add(t);
            }
            var border = new Border { BorderThickness = new Thickness(0, 0, 0, 1.5), Child = grid };
            border.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "TextMutedBrush");
            return border;
        }

        private static FrameworkElement PdfTableRow(ReportTable report, ReportRow row, double[] widths, int alertColumn, bool striped)
        {
            var grid = PdfRowGrid(widths);
            for (int i = 0; i < report.Columns.Count; i++)
            {
                bool alert = row.IsAlert && i == alertColumn;
                var t = PdfText(row.Cells[i], 10.5, alert ? "AccentTextBrush" : "TextSecondaryBrush");
                t.TextWrapping = TextWrapping.Wrap;
                t.Margin = new Thickness(8, 6, 8, 6);
                t.TextAlignment = report.Columns[i].IsNumeric ? TextAlignment.Right : TextAlignment.Left;
                if (alert || row.IsTotal) t.FontWeight = FontWeights.Bold;
                Grid.SetColumn(t, i);
                grid.Children.Add(t);
            }
            var border = new Border
            {
                BorderThickness = row.IsTotal ? new Thickness(0, 1.5, 0, 0) : new Thickness(0, 0, 0, 1),
                Child = grid
            };
            border.SetResourceReference(Border.BorderBrushProperty, row.IsTotal ? "TextMutedBrush" : "GridLineBrush");
            if (striped && !row.IsTotal) border.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
            return border;
        }

        private static byte[] RenderPdfSheet(FrameworkElement root, out int w, out int h)
        {
            w = (int)(PdfPageW * PdfScale);
            h = (int)(PdfPageH * PdfScale);
            var bitmap = new RenderTargetBitmap(w, h, 96 * PdfScale, 96 * PdfScale, PixelFormats.Pbgra32);
            bitmap.Render(root);
            int stride = w * 4;
            var bgra = new byte[stride * h];
            bitmap.CopyPixels(bgra, stride, 0);
            var rgb = new byte[w * h * 3];
            for (int s = 0, d = 0; s < bgra.Length; s += 4, d += 3)
            {
                int a = bgra[s + 3];
                int inv = 255 - a;
                rgb[d] = (byte)(bgra[s + 2] + inv);
                rgb[d + 1] = (byte)(bgra[s + 1] + inv);
                rgb[d + 2] = (byte)(bgra[s] + inv);
            }
            return rgb;
        }

        private sealed class PdfImageWriter : IDisposable
        {
            private const double PageWidthPt = 842;
            private const double PageHeightPt = 595;
            private readonly FileStream _stream;
            private readonly Dictionary<int, long> _offsets = new Dictionary<int, long>();
            private int _pages;

            public PdfImageWriter(string path)
            {
                _stream = new FileStream(path, FileMode.Create, FileAccess.Write);
                Write("%PDF-1.4\n");
                _stream.Write(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' }, 0, 6);
            }

            public void AddPage(byte[] rgb, int w, int h)
            {
                int pageObj = 4 + _pages * 3;
                int contentObj = pageObj + 1;
                int imageObj = pageObj + 2;
                string pw = PageWidthPt.ToString(CultureInfo.InvariantCulture);
                string ph = PageHeightPt.ToString(CultureInfo.InvariantCulture);

                Begin(pageObj);
                Write("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + pw + " " + ph + "] /Resources << /XObject << /Im0 " + imageObj + " 0 R >> >> /Contents " + contentObj + " 0 R >>\nendobj\n");

                byte[] content = Encoding.ASCII.GetBytes("q " + pw + " 0 0 " + ph + " 0 0 cm /Im0 Do Q");
                Begin(contentObj);
                Write("<< /Length " + content.Length + " >>\nstream\n");
                _stream.Write(content, 0, content.Length);
                Write("\nendstream\nendobj\n");

                byte[] data = Zlib(rgb);
                Begin(imageObj);
                Write("<< /Type /XObject /Subtype /Image /Width " + w + " /Height " + h + " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length " + data.Length + " >>\nstream\n");
                _stream.Write(data, 0, data.Length);
                Write("\nendstream\nendobj\n");
                _pages++;
            }

            public void Finish(string title)
            {
                Begin(1);
                Write("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
                var kids = new StringBuilder();
                for (int i = 0; i < _pages; i++) kids.Append(4 + i * 3).Append(" 0 R ");
                Begin(2);
                Write("<< /Type /Pages /Kids [" + kids + "] /Count " + _pages + " >>\nendobj\n");
                Begin(3);
                Write("<< /Title " + PdfString(title) + " /Producer " + PdfString("Attendance & Payroll") +
                      " /CreationDate (D:" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ") >>\nendobj\n");

                int size = 4 + _pages * 3;
                long xref = _stream.Position;
                var sb = new StringBuilder();
                sb.Append("xref\n0 ").Append(size).Append('\n');
                sb.Append("0000000000 65535 f\r\n");
                for (int i = 1; i < size; i++)
                    sb.Append(_offsets[i].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n\r\n");
                sb.Append("trailer\n<< /Size ").Append(size).Append(" /Root 1 0 R /Info 3 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
                Write(sb.ToString());
            }

            public void Dispose()
            {
                _stream.Dispose();
            }

            private void Begin(int obj)
            {
                _offsets[obj] = _stream.Position;
                Write(obj + " 0 obj\n");
            }

            private void Write(string text)
            {
                byte[] bytes = Encoding.ASCII.GetBytes(text);
                _stream.Write(bytes, 0, bytes.Length);
            }

            private static string PdfString(string text)
            {
                var sb = new StringBuilder("<FEFF");
                foreach (char c in text ?? "") sb.Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                return sb.Append('>').ToString();
            }

            private static byte[] Zlib(byte[] data)
            {
                using (var ms = new MemoryStream())
                {
                    ms.WriteByte(0x78);
                    ms.WriteByte(0x9C);
                    using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, true))
                        deflate.Write(data, 0, data.Length);
                    uint a = 1, b = 0;
                    int index = 0;
                    while (index < data.Length)
                    {
                        int end = Math.Min(data.Length, index + 5552);
                        for (; index < end; index++)
                        {
                            a += data[index];
                            b += a;
                        }
                        a %= 65521;
                        b %= 65521;
                    }
                    uint adler = (b << 16) | a;
                    ms.WriteByte((byte)(adler >> 24));
                    ms.WriteByte((byte)(adler >> 16));
                    ms.WriteByte((byte)(adler >> 8));
                    ms.WriteByte((byte)adler);
                    return ms.ToArray();
                }
            }
        }
    }
}
