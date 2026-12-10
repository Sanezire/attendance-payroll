using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using Attendance.Shared;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  PayslipWindow — previews payslips (one per page) and prints them.
    //  "Microsoft Print to PDF" in the print dialog saves them as a PDF.
    //  Draft periods print with a DRAFT banner so they can't pass as final.
    // ─────────────────────────────────────────────────────────────────
    public class PayslipWindow : Window
    {
        private readonly List<PayslipData> _slips;
        private readonly string _title;

        public PayslipWindow(List<PayslipData> slips, string title)
        {
            _slips = slips;
            _title = title;

            Title = title;
            Width = 860;
            Height = 760;
            MinWidth = 720;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, "AppBgBrush");
            SetResourceReference(ForegroundProperty, "TextPrimaryBrush");
            SetResourceReference(FontFamilyProperty, "AppFont");
            Icon = new BitmapImage(new Uri("pack://application:,,,/TTP.png"));

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 40,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                UseAeroCaptionButtons = false,
                CornerRadius = new CornerRadius(0)
            });

            NameScope.SetNameScope(this, new NameScope());
            var layout = new Grid { ClipToBounds = true };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RegisterName("RootLayout", layout);

            var backdrop = new ContentControl();
            backdrop.SetResourceReference(FrameworkElement.StyleProperty, "BackdropShapes");
            Grid.SetRowSpan(backdrop, 2);
            layout.Children.Add(backdrop);

            var titleBar = new Grid { Height = 40 };
            var titleLine = new Border { BorderThickness = new Thickness(0, 0, 0, 1) };
            titleLine.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            titleBar.Children.Add(titleLine);

            var titleLeft = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
                IsHitTestVisible = false
            };
            var logoHost = new Border
            {
                Width = 28,
                Height = 20,
                CornerRadius = new CornerRadius(5),
                Background = Brushes.White
            };
            var logo = new Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/TTP.png")),
                Stretch = Stretch.Uniform,
                Margin = new Thickness(2)
            };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            logoHost.Child = logo;
            var titleText = new TextBlock
            {
                Text = title,
                FontSize = 12,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            titleLeft.Children.Add(logoHost);
            titleLeft.Children.Add(titleText);
            titleBar.Children.Add(titleLeft);

            var captions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            captions.Children.Add(CaptionButton("CaptionButton", SystemCommands.MinimizeWindowCommand, "M0,5 H10", null));
            captions.Children.Add(CaptionButton("CaptionButton", SystemCommands.MaximizeWindowCommand, "M0.5,0.5 H9.5 V9.5 H0.5 Z", "MaximizeGlyph"));
            captions.Children.Add(CaptionButton("CaptionCloseButton", SystemCommands.CloseWindowCommand, "M0,0 L10,10 M10,0 L0,10", null));
            titleBar.Children.Add(captions);
            layout.Children.Add(titleBar);

            var root = new DockPanel();
            root.SetResourceReference(DockPanel.BackgroundProperty, "ContentBgBrush");
            Grid.SetRow(root, 1);
            layout.Children.Add(root);

            var barHost = new Border
            {
                Padding = new Thickness(20, 14, 20, 14),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            barHost.SetResourceReference(Border.BackgroundProperty, "GridHeaderBgBrush");
            barHost.SetResourceReference(Border.BorderBrushProperty, "LineBrush");

            var bar = new Grid();
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var heading = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var headingMain = new TextBlock
            {
                Text = title,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            headingMain.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            var headingSub = new TextBlock
            {
                Text = slips.Count + (slips.Count == 1 ? " payslip" : " payslips"),
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 0)
            };
            headingSub.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            heading.Children.Add(headingMain);
            heading.Children.Add(headingSub);
            Grid.SetColumn(heading, 0);
            bar.Children.Add(heading);

            var reader = new FlowDocumentScrollViewer
            {
                IsToolBarVisible = false,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(SystemParameters.VerticalScrollBarWidth, 24, 0, 24)
            };
            reader.SetResourceReference(Control.BackgroundProperty, "ContentBgBrush");

            var document = PayslipDocument.Build(slips, 760, true);
            document.PageWidth = double.NaN;
            document.MaxPageWidth = 800;
            reader.Document = document;

            if (slips.Count > 1)
            {
                var jump = new ComboBox { Width = 240, Height = 36, Margin = new Thickness(0, 0, 12, 0), VerticalContentAlignment = VerticalAlignment.Center };
                foreach (var slip in slips)
                    jump.Items.Add(string.IsNullOrWhiteSpace(slip.EmployeeName) ? slip.EmployeeId : slip.EmployeeName);
                jump.SelectionChanged += (sender, args) =>
                {
                    var sections = document.Blocks.OfType<Section>().ToList();
                    if (jump.SelectedIndex >= 0 && jump.SelectedIndex < sections.Count)
                        sections[jump.SelectedIndex].BringIntoView();
                };
                Grid.SetColumn(jump, 1);
                bar.Children.Add(jump);
            }

            var print = new Button
            {
                Content = "Print / Save as PDF",
                Height = 36,
                Padding = new Thickness(18, 0, 18, 0)
            };
            print.SetResourceReference(FrameworkElement.StyleProperty, "AccentButton");
            print.Click += Print_Click;
            Grid.SetColumn(print, 2);
            bar.Children.Add(print);

            barHost.Child = bar;
            DockPanel.SetDock(barHost, Dock.Top);
            root.Children.Add(barHost);
            root.Children.Add(reader);

            Content = layout;

            WindowChromeSupport.Attach(this);
            Loaded += (sender, args) => ThemeManager.ApplyToWindow(this);
        }

        private Button CaptionButton(string styleKey, ICommand command, string glyph, string glyphName)
        {
            var button = new Button { Command = command };
            button.SetResourceReference(FrameworkElement.StyleProperty, styleKey);
            var path = new Path
            {
                Data = Geometry.Parse(glyph),
                StrokeThickness = 1,
                SnapsToDevicePixels = true
            };
            path.SetBinding(Shape.StrokeProperty, new Binding("Foreground")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
            });
            if (glyphName != null) RegisterName(glyphName, path);
            button.Content = path;
            return button;
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true) return;

            try
            {
                // Fresh document sized to the printer's page.
                double width = dialog.PrintableAreaWidth;
                double height = dialog.PrintableAreaHeight;
                var doc = PayslipDocument.Build(_slips, width - 96);
                doc.PageWidth = width;
                doc.PageHeight = height;
                doc.PagePadding = new Thickness(48);
                doc.ColumnWidth = double.PositiveInfinity;

                dialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, _title);
                DatabaseHelper.LogActivity("Payslips Printed", $"{_title} | {_slips.Count} payslip(s).");
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not print payslips", ex);
                MessageBox.Show(this, "Could not print the payslips: " + ex.Message, "Payslips",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public static class PayslipDocument
    {
        private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x1F, 0x23, 0x28));
        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x5F, 0x66, 0x70));
        private static readonly Brush Rule = new SolidColorBrush(Color.FromRgb(0xD5, 0xD9, 0xDE));
        private static readonly Brush DraftRed = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));

        public static FlowDocument Build(IList<PayslipData> slips, double contentWidth, bool preview = false)
        {
            var doc = new FlowDocument
            {
                Background = Brushes.White,
                Foreground = Ink,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                PagePadding = new Thickness(40),
                ColumnWidth = double.PositiveInfinity,
                PageWidth = contentWidth + 80
            };

            for (int i = 0; i < slips.Count; i++)
            {
                if (preview && i > 0)
                {
                    doc.Blocks.Add(new Paragraph(new Run(" "))
                    {
                        FontSize = 2,
                        Margin = new Thickness(0, 36, 0, 36),
                        BorderBrush = Rule,
                        BorderThickness = new Thickness(0, 3, 0, 0)
                    });
                }

                var section = BuildSlip(slips[i]);
                section.BreakPageBefore = !preview && i > 0;
                doc.Blocks.Add(section);
            }
            return doc;
        }

        private static Section BuildSlip(PayslipData s)
        {
            var sec = new Section();

            if (s.Stage == PayrollWorkflow.Draft)
            {
                sec.Blocks.Add(new Paragraph(new Run("DRAFT — NOT APPROVED. Figures may still change."))
                {
                    Foreground = Brushes.White,
                    Background = DraftRed,
                    FontWeight = FontWeights.Bold,
                    Padding = new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(0, 0, 0, 10)
                });
            }

            sec.Blocks.Add(new Paragraph(new Run("TTP Attendance & Payroll"))
            { Foreground = Muted, FontSize = 11, Margin = new Thickness(0) });
            sec.Blocks.Add(new Paragraph(new Run("PAYSLIP"))
            { FontSize = 24, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 2) });
            string payDate = s.PayDate.HasValue ? s.PayDate.Value.ToString("MMM d, yyyy") : "not set";
            sec.Blocks.Add(new Paragraph(new Run(
                $"{s.PeriodName}  ·  {s.StartDate:MMM d} – {s.EndDate:MMM d, yyyy}  ·  Pay date {payDate}"))
            {
                Foreground = Muted,
                Margin = new Thickness(0, 0, 0, 14),
                Padding = new Thickness(0, 0, 0, 12),
                BorderBrush = Rule,
                BorderThickness = new Thickness(0, 0, 0, 1)
            });

            var info = NewTable(5, new[] { 0.9, 1.3, 0.15, 0.9, 1.3 });
            AddInfoRow(info, "Employee", s.EmployeeName, "Employee ID", s.EmployeeId);
            AddInfoRow(info, "Position", s.Position, "TIN", s.TinNo);
            AddInfoRow(info, "SSS No.", s.SssNo, "PhilHealth No.", s.PhilHealthNo);
            AddInfoRow(info, "Pag-IBIG No.", s.HdmfNo, "Daily rate", Peso(s.DailyRate));
            sec.Blocks.Add(info);

            // Earnings | Deductions side by side
            var earnings = new List<KeyValuePair<string, decimal>>
            {
                Pair("Basic pay", s.BasicSalary, always: true),
                Pair($"Overtime ({s.OvertimeHours:0.##} h)", s.OvertimePay),
                Pair("Regular holiday pay", s.RegularHolidayPay),
                Pair("Special holiday pay", s.SpecialHolidayPay),
                Pair("Rest day pay", s.RestDayPay),
                Pair("Rest day overtime", s.RestDayOvertimePay),
                Pair("Regular holiday overtime", s.RegularHolidayOvertimePay),
                Pair("Special holiday overtime", s.SpecialHolidayOvertimePay),
                Pair("Night differential", s.NightDifferential),
                Pair("Allowance", s.Allowance),
                Pair("Bonus", s.Bonus)
            }.Where(p => p.Key != null).ToList();

            var deductions = new List<KeyValuePair<string, decimal>>
            {
                Pair("SSS", s.SSSDeduction, always: true),
                Pair("PhilHealth", s.PhicDeduction, always: true),
                Pair("Pag-IBIG", s.HDMFDeduction, always: true),
                Pair("Withholding tax", s.TaxDeduction, always: true),
                Pair("Late", s.LateDeductions),
                Pair("Undertime", s.UndertimeDeductions),
                Pair("Absences", s.AbsenceDeductions),
                Pair("Cash advance", s.CashAdvance),
                Pair("Loan", s.LoanDeductions),
                Pair("Other", s.OtherDeductions)
            }.Where(p => p.Key != null).ToList();

            var money = NewTable(5, new[] { 1.45, 0.75, 0.15, 1.45, 0.75 });
            money.Margin = new Thickness(0, 18, 0, 0);
            var group = new TableRowGroup();
            money.RowGroups.Add(group);

            var head = new TableRow();
            head.Cells.Add(Cell("EARNINGS", bold: true, muted: true));
            head.Cells.Add(Cell(""));
            head.Cells.Add(Cell(""));
            head.Cells.Add(Cell("DEDUCTIONS", bold: true, muted: true));
            head.Cells.Add(Cell(""));
            group.Rows.Add(head);

            int rows = Math.Max(earnings.Count, deductions.Count);
            for (int i = 0; i < rows; i++)
            {
                var row = new TableRow();
                AddMoneyPair(row, i < earnings.Count ? earnings[i] : (KeyValuePair<string, decimal>?)null);
                row.Cells.Add(Cell(""));
                AddMoneyPair(row, i < deductions.Count ? deductions[i] : (KeyValuePair<string, decimal>?)null);
                group.Rows.Add(row);
            }

            var totals = new TableRow();
            totals.Cells.Add(Cell("Gross pay", bold: true, topRule: true));
            totals.Cells.Add(Cell(Peso(s.GrossPay), bold: true, right: true, topRule: true));
            totals.Cells.Add(Cell(""));
            totals.Cells.Add(Cell("Total deductions", bold: true, topRule: true));
            totals.Cells.Add(Cell(Peso(s.TotalDeductions), bold: true, right: true, topRule: true));
            group.Rows.Add(totals);
            sec.Blocks.Add(money);

            // Net pay
            var net = new Paragraph
            {
                Margin = new Thickness(0, 16, 0, 0),
                Padding = new Thickness(12, 10, 12, 10),
                Background = new SolidColorBrush(Color.FromRgb(0xF1, 0xF4, 0xF7)),
                TextAlignment = TextAlignment.Right
            };
            net.Inlines.Add(new Run("NET PAY   ") { Foreground = Muted, FontWeight = FontWeights.SemiBold });
            net.Inlines.Add(new Run(Peso(s.NetPay))
            {
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = s.NetPay < 0m ? DraftRed : Ink
            });
            sec.Blocks.Add(net);

            if (s.NetPay < 0m)
            {
                sec.Blocks.Add(new Paragraph(new Run("Deductions are higher than earnings, so net pay is negative. Review this payslip before approving."))
                { Foreground = DraftRed, FontSize = 11, Margin = new Thickness(0, 6, 0, 0), TextAlignment = TextAlignment.Right });
            }

            sec.Blocks.Add(new Paragraph(new Run(
                $"Attendance: {s.DaysPresent} day(s) present, {s.DaysAbsent} absent, " +
                $"{s.HoursWorked:0.##} regular hours, {s.OvertimeHours:0.##} overtime hours."))
            { Foreground = Muted, FontSize = 11, Margin = new Thickness(0, 12, 0, 0) });

            // Signatures
            var sign = NewTable(3, new[] { 1.0, 0.3, 1.0 });
            sign.Margin = new Thickness(0, 40, 0, 0);
            var sg = new TableRowGroup();
            sign.RowGroups.Add(sg);
            var line = new TableRow();
            line.Cells.Add(Cell(string.IsNullOrWhiteSpace(s.ProcessedBy) ? " " : s.ProcessedBy, topRule: false));
            line.Cells.Add(Cell(""));
            line.Cells.Add(Cell(" "));
            sg.Rows.Add(line);
            var labels = new TableRow();
            labels.Cells.Add(Cell("Prepared by", muted: true, topRule: true));
            labels.Cells.Add(Cell(""));
            labels.Cells.Add(Cell("Received by (signature over printed name)", muted: true, topRule: true));
            sg.Rows.Add(labels);
            sec.Blocks.Add(sign);

            sec.Blocks.Add(new Paragraph(new Run(
                $"Status: {s.Stage}  ·  Generated {DateTime.Now:MMM d, yyyy h:mm tt}"))
            { Foreground = Muted, FontSize = 10, Margin = new Thickness(0, 18, 0, 0) });

            return sec;
        }

        // ── helpers ──────────────────────────────────────────────────

        private static KeyValuePair<string, decimal> Pair(string label, decimal value, bool always = false)
            => always || value != 0m
                ? new KeyValuePair<string, decimal>(label, value)
                : new KeyValuePair<string, decimal>(null, 0m);

        private static void AddMoneyPair(TableRow row, KeyValuePair<string, decimal>? item)
        {
            row.Cells.Add(Cell(item.HasValue ? item.Value.Key : ""));
            row.Cells.Add(Cell(item.HasValue ? Peso(item.Value.Value) : "", right: true));
        }

        private static void AddInfoRow(Table t, string l1, string v1, string l2, string v2)
        {
            if (t.RowGroups.Count == 0) t.RowGroups.Add(new TableRowGroup());
            var row = new TableRow();
            row.Cells.Add(Cell(l1, muted: true));
            row.Cells.Add(Cell(string.IsNullOrWhiteSpace(v1) ? "—" : v1, bold: true));
            row.Cells.Add(Cell(""));
            row.Cells.Add(Cell(l2, muted: true));
            row.Cells.Add(Cell(string.IsNullOrWhiteSpace(v2) ? "—" : v2, bold: true));
            t.RowGroups[0].Rows.Add(row);
        }

        private static Table NewTable(int columns, double[] weights)
        {
            var t = new Table { CellSpacing = 0, Margin = new Thickness(0) };
            for (int i = 0; i < columns; i++)
                t.Columns.Add(new TableColumn { Width = new GridLength(weights[i], GridUnitType.Star) });
            return t;
        }

        private static TableCell Cell(string text, bool bold = false, bool muted = false,
                                      bool right = false, bool topRule = false)
        {
            var p = new Paragraph(new Run(text ?? ""))
            {
                Margin = new Thickness(0),
                TextAlignment = right ? TextAlignment.Right : TextAlignment.Left
            };
            if (bold) p.FontWeight = FontWeights.SemiBold;
            if (muted) p.Foreground = Muted;
            var cell = new TableCell(p) { Padding = new Thickness(0, 3, 6, 3) };
            if (topRule)
            {
                cell.BorderBrush = Rule;
                cell.BorderThickness = new Thickness(0, 1, 0, 0);
            }
            return cell;
        }

        private static string Peso(decimal v) => v < 0m ? "-₱" + (-v).ToString("N2") : "₱" + v.ToString("N2");
    }
}
