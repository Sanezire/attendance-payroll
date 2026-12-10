using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  Settings → Payroll Rules
    //  Edits the effective-dated rates the payroll engine uses. The form is
    //  built in code inside the PayrollRulesHost card in MainWindow.xaml.
    //  Rates are entered as percentages (5 = 5%), multipliers as plain
    //  numbers (1.25 = 125%), amounts in pesos.
    // ─────────────────────────────────────────────────────────────────
    public partial class MainWindow
    {
        private sealed class RuleField
        {
            public string Label;
            public bool Percent;
            public Func<PayrollRules, decimal> Get;
            public Action<PayrollRules, decimal> Set;
            public TextBox Box;
        }

        public sealed class TaxBracketRow
        {
            public decimal Over { get; set; }
            public decimal BaseTax { get; set; }
            public decimal RatePercent { get; set; }
        }

        private bool _rulesBuilt;
        private bool _rulesLoading;
        private readonly List<RuleField> _ruleFields = new List<RuleField>();
        private ObservableCollection<TaxBracketRow> _taxRows = new ObservableCollection<TaxBracketRow>();
        private DatePicker _rulesEffectiveDate;
        private ComboBox _rulesVersionCombo;
        private TextBox _rulesNotes;
        private TextBlock _rulesStatus;
        private DataGrid _rulesTaxGrid;
        private Button _rulesSaveBtn;
        private Button _rulesDefaultsBtn;

        private static bool CanEditPayrollRules()
            => DatabaseHelper.IsCurrentUserAdmin()
               || string.Equals(DatabaseHelper.CurrentUserRole, "Payroll", StringComparison.OrdinalIgnoreCase);

        private void LoadPayrollRulesCard()
        {
            if (PayrollRulesHost == null) return;
            if (!_rulesBuilt) BuildPayrollRulesCard();

            bool canEdit = CanEditPayrollRules();
            foreach (var f in _ruleFields) f.Box.IsReadOnly = !canEdit;
            _rulesTaxGrid.IsReadOnly = !canEdit;
            _rulesNotes.IsReadOnly = !canEdit;
            _rulesEffectiveDate.IsEnabled = canEdit;
            _rulesSaveBtn.IsEnabled = canEdit;
            _rulesDefaultsBtn.IsEnabled = canEdit;
            _rulesSaveBtn.ToolTip = canEdit ? null : "Only Admin and Payroll users can change payroll rules.";

            try
            {
                var versions = PayrollRulesRepository.GetVersions();
                _rulesLoading = true;
                _rulesVersionCombo.Items.Clear();
                foreach (var v in versions)
                    _rulesVersionCombo.Items.Add(new ComboBoxItem
                    {
                        Content = $"Effective {v.EffectiveDate:MMM d, yyyy}"
                                  + (string.IsNullOrWhiteSpace(v.Notes) ? "" : $" — {v.Notes}"),
                        Tag = v.EffectiveDate
                    });
                _rulesLoading = false;

                var current = PayrollRulesRepository.GetRulesFor(DateTime.Today);
                ShowRules(current, current.RuleId > 0 ? current.EffectiveDate : DateTime.Today);

                var match = _rulesVersionCombo.Items.OfType<ComboBoxItem>()
                    .FirstOrDefault(i => (DateTime)i.Tag == current.EffectiveDate.Date);
                _rulesLoading = true;
                _rulesVersionCombo.SelectedItem = current.RuleId > 0 ? match : null;
                _rulesLoading = false;

                _rulesStatus.Text = current.RuleId > 0
                    ? $"In effect today: version effective {current.EffectiveDate:MMM d, yyyy}"
                      + (string.IsNullOrWhiteSpace(current.CreatedBy) ? "" : $", saved by {current.CreatedBy}") + "."
                    : "No rules saved yet — payroll is using the built-in defaults shown below.";
            }
            catch (Exception ex)
            {
                _rulesLoading = false;
                Logger.Warn("Could not load payroll rules", ex);
                ShowRules(PayrollRules.Defaults(), DateTime.Today);
                _rulesStatus.Text = "Could not load payroll rules from the database (payroll is using the built-in defaults shown below): "
                                    + ex.Message;
            }
        }

        private void BuildPayrollRulesCard()
        {
            var host = PayrollRulesHost;
            host.Children.Clear();

            host.Children.Add(MakeText("Payroll Rules", "TextPrimaryBrush", 15, FontWeights.SemiBold));
            var sub = MakeText(
                "Rates used when payroll is processed. Each save is kept as a version with an effective date; " +
                "a payroll period uses the version in effect on its end date, so past periods keep their rates.",
                "TextDimBrush", 12, FontWeights.Normal);
            sub.Margin = new Thickness(0, 6, 0, 0);
            sub.TextWrapping = TextWrapping.Wrap;
            sub.MaxWidth = 720;
            sub.HorizontalAlignment = HorizontalAlignment.Left;
            host.Children.Add(sub);

            _rulesStatus = MakeText("", "AccentBrush", 11, FontWeights.SemiBold);
            _rulesStatus.Margin = new Thickness(0, 8, 0, 14);
            _rulesStatus.TextWrapping = TextWrapping.Wrap;
            host.Children.Add(_rulesStatus);

            // Version picker + effective date
            var top = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            _rulesVersionCombo = new ComboBox { Width = 300, Height = 38, VerticalContentAlignment = VerticalAlignment.Center };
            _rulesVersionCombo.SelectionChanged += RulesVersionCombo_SelectionChanged;
            top.Children.Add(MakeLabeled("Saved versions", _rulesVersionCombo, 316));
            _rulesEffectiveDate = new DatePicker { Width = 170, Height = 38, VerticalContentAlignment = VerticalAlignment.Center };
            top.Children.Add(MakeLabeled("Effective date", _rulesEffectiveDate, 186));
            host.Children.Add(top);

            _ruleFields.Clear();
            AddRuleSection(host, "Overtime & premiums", new[]
            {
                Mult("Regular OT ×", r => r.OtRegularMultiplier, (r, v) => r.OtRegularMultiplier = v),
                Mult("Rest-day OT ×", r => r.OtRestDayMultiplier, (r, v) => r.OtRestDayMultiplier = v),
                Mult("Regular holiday OT ×", r => r.OtRegularHolidayMultiplier, (r, v) => r.OtRegularHolidayMultiplier = v),
                Mult("Special holiday OT ×", r => r.OtSpecialHolidayMultiplier, (r, v) => r.OtSpecialHolidayMultiplier = v),
                Mult("Rest day, worked ×", r => r.RestDayWorkedMultiplier, (r, v) => r.RestDayWorkedMultiplier = v),
                Mult("Regular holiday, worked ×", r => r.RegularHolidayWorkedMultiplier, (r, v) => r.RegularHolidayWorkedMultiplier = v),
                Mult("Regular holiday, unworked ×", r => r.RegularHolidayUnworkedMultiplier, (r, v) => r.RegularHolidayUnworkedMultiplier = v),
                Mult("Special holiday, worked ×", r => r.SpecialHolidayWorkedMultiplier, (r, v) => r.SpecialHolidayWorkedMultiplier = v),
                Mult("Reg. holiday on rest day ×", r => r.RegularHolidayRestDayWorkedMultiplier, (r, v) => r.RegularHolidayRestDayWorkedMultiplier = v),
                Mult("Spl. holiday on rest day ×", r => r.SpecialHolidayRestDayWorkedMultiplier, (r, v) => r.SpecialHolidayRestDayWorkedMultiplier = v),
                Mult("Reg. holiday rest-day OT ×", r => r.OtRegularHolidayRestDayMultiplier, (r, v) => r.OtRegularHolidayRestDayMultiplier = v),
                Mult("Spl. holiday rest-day OT ×", r => r.OtSpecialHolidayRestDayMultiplier, (r, v) => r.OtSpecialHolidayRestDayMultiplier = v),
                Pct("Night differential %", r => r.NightDiffRate, (r, v) => r.NightDiffRate = v)
            });
            AddRuleSection(host, "SSS (employee share)", new[]
            {
                Pct("Employee rate %", r => r.SssEmployeeRate, (r, v) => r.SssEmployeeRate = v),
                Amt("MSC floor ₱", r => r.SssMscFloor, (r, v) => r.SssMscFloor = v),
                Amt("MSC ceiling ₱", r => r.SssMscCeiling, (r, v) => r.SssMscCeiling = v),
                Amt("MSC step ₱", r => r.SssMscStep, (r, v) => r.SssMscStep = v)
            });
            AddRuleSection(host, "PhilHealth (employee share)", new[]
            {
                Pct("Employee rate %", r => r.PhilHealthEmployeeRate, (r, v) => r.PhilHealthEmployeeRate = v),
                Amt("Minimum share ₱", r => r.PhilHealthMinShare, (r, v) => r.PhilHealthMinShare = v),
                Amt("Maximum share ₱", r => r.PhilHealthMaxShare, (r, v) => r.PhilHealthMaxShare = v)
            });
            AddRuleSection(host, "Pag-IBIG / HDMF (employee share)", new[]
            {
                Pct("Rate %", r => r.HdmfRate, (r, v) => r.HdmfRate = v),
                Pct("Low rate %", r => r.HdmfLowRate, (r, v) => r.HdmfLowRate = v),
                Amt("Low rate applies up to ₱", r => r.HdmfLowThreshold, (r, v) => r.HdmfLowThreshold = v),
                Amt("Max fund salary ₱", r => r.HdmfMaxFundSalary, (r, v) => r.HdmfMaxFundSalary = v)
            });

            // Tax table
            var taxHeader = MakeText("Withholding tax — annual table", "TextSecondaryBrush", 13, FontWeights.SemiBold);
            taxHeader.Margin = new Thickness(0, 14, 0, 4);
            host.Children.Add(taxHeader);
            var taxHint = MakeText("Income over the start amount pays base tax + rate × the excess. Add or delete rows as needed.",
                "TextDimBrush", 11, FontWeights.Normal);
            taxHint.Margin = new Thickness(0, 0, 0, 8);
            host.Children.Add(taxHint);

            _rulesTaxGrid = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = true,
                CanUserDeleteRows = true,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                ItemsSource = _taxRows,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                ColumnHeaderHeight = 38,
                RowHeight = 36
            };
            // Same theme brushes as the Employees/Attendance tables, so it follows dark/light mode
            _rulesTaxGrid.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            _rulesTaxGrid.SetResourceReference(DataGrid.RowBackgroundProperty, "GridRowBgBrush");
            _rulesTaxGrid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "GridRowAltBgBrush");
            _rulesTaxGrid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "GridLineBrush");
            if (TryFindResource("FadeInRow") is Style rowStyle) _rulesTaxGrid.RowStyle = rowStyle;
            _rulesTaxGrid.Columns.Add(MoneyColumn("Annual income over (₱)", "Over", "0.##"));
            _rulesTaxGrid.Columns.Add(MoneyColumn("Base tax (₱)", "BaseTax", "0.##"));
            _rulesTaxGrid.Columns.Add(MoneyColumn("Rate on excess (%)", "RatePercent", "0.##"));
            var taxCard = new ContentControl
            {
                Content = _rulesTaxGrid,
                MaxWidth = 560,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 12)
            };
            if (TryFindResource("TableCard") is Style cardStyle) taxCard.Style = cardStyle;
            host.Children.Add(taxCard);

            _rulesNotes = new TextBox { Width = 502, MaxLength = 255 };
            if (TryFindResource("FormInputStyle") is Style inputStyle) _rulesNotes.Style = inputStyle;
            host.Children.Add(MakeLabeled("Note for this version (e.g. “SSS 2025 schedule”)", _rulesNotes, 520));

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            _rulesSaveBtn = MakeActionButton("Save rules", true);
            _rulesSaveBtn.Click += RulesSave_Click;
            _rulesDefaultsBtn = MakeActionButton("Load built-in defaults", false);
            _rulesDefaultsBtn.Margin = new Thickness(10, 0, 0, 0);
            _rulesDefaultsBtn.Click += (s, e) => ShowRules(PayrollRules.Defaults(), _rulesEffectiveDate.SelectedDate ?? DateTime.Today);
            buttons.Children.Add(_rulesSaveBtn);
            buttons.Children.Add(_rulesDefaultsBtn);
            host.Children.Add(buttons);

            _rulesBuilt = true;
        }

        private void RulesVersionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_rulesLoading || !(_rulesVersionCombo.SelectedItem is ComboBoxItem item)) return;
            try
            {
                var date = (DateTime)item.Tag;
                ShowRules(PayrollRulesRepository.GetRulesFor(date), date);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load payroll rules version", ex);
            }
        }

        private void ShowRules(PayrollRules rules, DateTime effectiveDate)
        {
            foreach (var f in _ruleFields)
            {
                decimal v = f.Get(rules);
                f.Box.Text = f.Percent ? (v * 100m).ToString("0.####", CultureInfo.CurrentCulture)
                                       : v.ToString("0.####", CultureInfo.CurrentCulture);
            }
            _taxRows.Clear();
            foreach (var b in (rules.TaxBrackets ?? PayrollRules.DefaultTaxBrackets()).OrderBy(b => b.Over))
                _taxRows.Add(new TaxBracketRow { Over = b.Over, BaseTax = b.BaseTax, RatePercent = b.Rate * 100m });
            _rulesEffectiveDate.SelectedDate = effectiveDate.Date;
            _rulesNotes.Text = rules.Notes ?? "";
        }

        private void RulesSave_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEditPayrollRules()) return;
            _rulesTaxGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (_rulesEffectiveDate.SelectedDate == null)
            {
                MessageBox.Show(this, "Choose an effective date for these rules.", "Payroll Rules",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var rules = new PayrollRules
            {
                EffectiveDate = _rulesEffectiveDate.SelectedDate.Value.Date,
                Notes = _rulesNotes.Text
            };
            var errors = new List<string>();
            foreach (var f in _ruleFields)
            {
                string raw = (f.Box.Text ?? "").Replace("₱", "").Replace("%", "").Trim();
                if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal v))
                {
                    errors.Add($"“{f.Label}” is not a number.");
                    continue;
                }
                f.Set(rules, f.Percent ? v / 100m : v);
            }
            rules.TaxBrackets = _taxRows
                .Where(r => r != null)
                .Select(r => new TaxBracket { Over = r.Over, BaseTax = r.BaseTax, Rate = r.RatePercent / 100m })
                .ToList();
            errors.AddRange(rules.Validate());

            if (errors.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, errors.Distinct()),
                    "Payroll Rules — please fix", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var finalisedUntil = PayrollRulesRepository.LatestFinalisedPeriodOnOrAfter(rules.EffectiveDate);
                if (finalisedUntil.HasValue)
                {
                    var answer = MessageBox.Show(this,
                        $"Completed or locked payroll periods ending as late as {finalisedUntil.Value:MMM d, yyyy} " +
                        $"fall on or after {rules.EffectiveDate:MMM d, yyyy}. Their saved figures will not change, " +
                        "but they would use these rules if processed again.\n\nSave anyway?",
                        "Payroll Rules", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (answer != MessageBoxResult.Yes) return;
                }

                PayrollRulesRepository.Save(rules);
                DatabaseHelper.LogActivity("Payroll Rules Updated",
                    $"Saved payroll rules effective {rules.EffectiveDate:yyyy-MM-dd}"
                    + (string.IsNullOrWhiteSpace(rules.Notes) ? "" : $" ({rules.Notes.Trim()})") + ".");
                LoadPayrollRulesCard();
                MessageBox.Show(this,
                    $"Payroll rules saved. Periods ending on or after {rules.EffectiveDate:MMM d, yyyy} will use them.",
                    "Payroll Rules", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not save payroll rules", ex);
                MessageBox.Show(this, "Could not save the payroll rules: " + ex.Message, "Payroll Rules",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ── form helpers ─────────────────────────────────────────────

        private static RuleField Mult(string label, Func<PayrollRules, decimal> get, Action<PayrollRules, decimal> set)
            => new RuleField { Label = label, Get = get, Set = set };

        private static RuleField Amt(string label, Func<PayrollRules, decimal> get, Action<PayrollRules, decimal> set)
            => new RuleField { Label = label, Get = get, Set = set };

        private static RuleField Pct(string label, Func<PayrollRules, decimal> get, Action<PayrollRules, decimal> set)
            => new RuleField { Label = label, Get = get, Set = set, Percent = true };

        private void AddRuleSection(StackPanel host, string title, IEnumerable<RuleField> fields)
        {
            var header = MakeText(title, "TextSecondaryBrush", 13, FontWeights.SemiBold);
            header.Margin = new Thickness(0, 14, 0, 6);
            host.Children.Add(header);

            var wrap = new WrapPanel();
            var inputStyle = TryFindResource("FormInputStyle") as Style;
            foreach (var f in fields)
            {
                f.Box = new TextBox { Width = 170, TextAlignment = TextAlignment.Right };
                if (inputStyle != null) f.Box.Style = inputStyle;
                wrap.Children.Add(MakeLabeled(f.Label, f.Box, 186));
                _ruleFields.Add(f);
            }
            host.Children.Add(wrap);
        }

        private static FrameworkElement MakeLabeled(string label, FrameworkElement input, double width)
        {
            var panel = new StackPanel
            {
                Width = width,
                Margin = new Thickness(0, 0, 0, 8),
                HorizontalAlignment = HorizontalAlignment.Left   // keeps the Note field from centring
            };
            var t = MakeText(label, "TextDimBrush", 11, FontWeights.Normal);
            t.Margin = new Thickness(0, 0, 0, 4);
            panel.Children.Add(t);
            input.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(input);
            return panel;
        }

        private static TextBlock MakeText(string text, string brushKey, double size, FontWeight weight)
        {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = weight };
            t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return t;
        }

        private Button MakeActionButton(string text, bool primary)
        {
            var b = new Button { Content = text, Height = 38, MinWidth = 130, Padding = new Thickness(14, 0, 14, 0) };
            if (TryFindResource("EmpActionBtn") is Style style) b.Style = style;
            if (primary)
            {
                b.SetResourceReference(Control.BackgroundProperty, "AccentBrush");
                b.Foreground = System.Windows.Media.Brushes.White;
            }
            return b;
        }

        private static DataGridTextColumn MoneyColumn(string header, string path, string format)
        {
            var right = new Style(typeof(TextBlock));
            right.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
            return new DataGridTextColumn
            {
                Header = header,
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                Binding = new Binding(path)
                {
                    StringFormat = format,
                    ConverterCulture = CultureInfo.CurrentCulture,
                    UpdateSourceTrigger = UpdateSourceTrigger.LostFocus
                },
                ElementStyle = right
            };
        }
    }
}
