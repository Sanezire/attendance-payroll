using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  Settings → Holidays (Task 12)
    //  Built in code inside the HolidaysHost card in MainWindow.xaml.
    //  Reuses the form helpers from PayrollRulesPanel.cs.
    // ─────────────────────────────────────────────────────────────────
    public partial class MainWindow
    {
        private bool _holBuilt;
        private bool _holLoading;
        private ComboBox _holYearCombo;
        private DataGrid _holGrid;
        private TextBlock _holFormTitle;
        private TextBlock _holFormHint;
        private TextBox _holName;
        private DatePicker _holDate;
        private ComboBox _holType;
        private CheckBox _holRecurring;
        private TextBox _holDescription;
        private Button _holSaveBtn;
        private Button _holDeleteBtn;
        private Button _holNewBtn;
        private HolidayItem _holEditing;   // null = adding a new holiday

        private void LoadHolidaysCard()
        {
            if (HolidaysHost == null) return;
            if (!_holBuilt) BuildHolidaysCard();

            bool canEdit = CanEditPayrollRules();
            _holSaveBtn.IsEnabled = canEdit;
            _holNewBtn.IsEnabled = canEdit;
            _holName.IsReadOnly = !canEdit;
            _holDate.IsEnabled = canEdit;
            _holType.IsEnabled = canEdit;
            _holRecurring.IsEnabled = canEdit;
            _holDescription.IsReadOnly = !canEdit;
            _holSaveBtn.ToolTip = canEdit ? null : "Only Admin and Payroll users can change holidays.";

            try
            {
                int selected = _holYearCombo.SelectedItem is int y ? y : DateTime.Today.Year;
                _holLoading = true;
                _holYearCombo.ItemsSource = HolidayRepository.GetYears();
                _holYearCombo.SelectedItem = selected;
                _holLoading = false;
                LoadHolidayYear();
            }
            catch (Exception ex)
            {
                _holLoading = false;
                Logger.Warn("Could not load holidays", ex);
                _holFormHint.Text = "Could not load holidays: " + ex.Message;
            }
        }

        private void BuildHolidaysCard()
        {
            var host = HolidaysHost;
            host.Children.Clear();

            host.Children.Add(MakeText("Holidays", "TextPrimaryBrush", 15, FontWeights.SemiBold));
            var sub = MakeText(
                "Holidays payroll uses for holiday pay. Tick \u201crepeats every year\u201d only for fixed-date holidays " +
                "(New Year\u2019s Day, Independence Day, Christmas). Holidays whose date changes \u2014 Holy Week, Eid, " +
                "National Heroes Day, Chinese New Year \u2014 are added for each year. If a repeating holiday is moved " +
                "in one year, add it on the new date with the same name; that year then uses the new date.",
                "TextDimBrush", 12, FontWeights.Normal);
            sub.TextWrapping = TextWrapping.Wrap;
            sub.MaxWidth = 760;
            sub.HorizontalAlignment = HorizontalAlignment.Left;
            sub.Margin = new Thickness(0, 6, 0, 14);
            host.Children.Add(sub);

            _holYearCombo = new ComboBox { Width = 120, Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
            if (TryFindResource("FormComboStyle") is Style comboStyle) _holYearCombo.Style = comboStyle;
            _holYearCombo.Width = 120;
            _holYearCombo.SelectionChanged += (s, e) => { if (!_holLoading) LoadHolidayYear(); };
            host.Children.Add(MakeLabeled("Year", _holYearCombo, 136));

            _holGrid = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Single,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                ColumnHeaderHeight = 38,
                RowHeight = 34,
                MaxHeight = 380
            };
            _holGrid.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            _holGrid.SetResourceReference(DataGrid.RowBackgroundProperty, "GridRowBgBrush");
            _holGrid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "GridRowAltBgBrush");
            _holGrid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "GridLineBrush");
            if (TryFindResource("FadeInRow") is Style rowStyle) _holGrid.RowStyle = rowStyle;
            _holGrid.Columns.Add(TextCol("Date", "DateDisplay", 170));
            _holGrid.Columns.Add(TextCol("Holiday", "Name", 0));
            _holGrid.Columns.Add(TextCol("Type", "Type", 100));
            _holGrid.Columns.Add(TextCol("Repeats", "RepeatsDisplay", 190));
            _holGrid.SelectionChanged += (s, e) =>
            {
                if (_holGrid.SelectedItem is HolidayItem h) EditHoliday(h);
            };

            var gridCard = new ContentControl
            {
                Content = _holGrid,
                MaxWidth = 820,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 16)
            };
            if (TryFindResource("TableCard") is Style cardStyle) gridCard.Style = cardStyle;
            host.Children.Add(gridCard);

            // ── Add / edit form ──
            _holFormTitle = MakeText("Add a holiday", "TextSecondaryBrush", 13, FontWeights.SemiBold);
            _holFormTitle.Margin = new Thickness(0, 0, 0, 6);
            host.Children.Add(_holFormTitle);

            var inputStyle = TryFindResource("FormInputStyle") as Style;
            var form = new WrapPanel();
            _holName = new TextBox { Width = 300, MaxLength = 255 };
            if (inputStyle != null) _holName.Style = inputStyle;
            _holName.Width = 300;
            form.Children.Add(MakeLabeled("Name", _holName, 316));

            _holDate = new DatePicker { Width = 170, Height = 38, VerticalContentAlignment = VerticalAlignment.Center };
            form.Children.Add(MakeLabeled("Date", _holDate, 186));

            _holType = new ComboBox { Width = 140, Height = 38, ItemsSource = HolidayRepository.Types, SelectedIndex = 0 };
            if (TryFindResource("FormComboStyle") is Style typeStyle) _holType.Style = typeStyle;
            _holType.Width = 140;
            form.Children.Add(MakeLabeled("Type", _holType, 156));
            host.Children.Add(form);

            _holRecurring = new CheckBox { Margin = new Thickness(0, 2, 0, 10), FontSize = 12 };
            _holRecurring.SetResourceReference(Control.ForegroundProperty, "TextPrimaryBrush");
            _holRecurring.Content = "Repeats every year on this date (fixed-date holidays only)";
            host.Children.Add(_holRecurring);

            _holDescription = new TextBox { Width = 638 };
            if (inputStyle != null) _holDescription.Style = inputStyle;
            _holDescription.Width = 638;
            host.Children.Add(MakeLabeled("Note (optional, e.g. the proclamation number)", _holDescription, 656));

            _holFormHint = MakeText("", "TextDimBrush", 11, FontWeights.Normal);
            _holFormHint.TextWrapping = TextWrapping.Wrap;
            _holFormHint.MaxWidth = 760;
            _holFormHint.HorizontalAlignment = HorizontalAlignment.Left;
            host.Children.Add(_holFormHint);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            _holSaveBtn = MakeActionButton("Add holiday", true);
            _holSaveBtn.Click += HolSave_Click;
            _holNewBtn = MakeActionButton("New", false);
            _holNewBtn.Margin = new Thickness(10, 0, 0, 0);
            _holNewBtn.Click += (s, e) => NewHoliday();
            _holDeleteBtn = MakeActionButton("Delete", false);
            _holDeleteBtn.Margin = new Thickness(10, 0, 0, 0);
            _holDeleteBtn.Click += HolDelete_Click;
            buttons.Children.Add(_holSaveBtn);
            buttons.Children.Add(_holNewBtn);
            buttons.Children.Add(_holDeleteBtn);
            host.Children.Add(buttons);

            NewHoliday();
            _holBuilt = true;
        }

        private static DataGridTextColumn TextCol(string header, string path, double width)
            => new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding(path),
                Width = width > 0 ? new DataGridLength(width) : new DataGridLength(1, DataGridLengthUnitType.Star)
            };

        private void LoadHolidayYear()
        {
            int year = _holYearCombo.SelectedItem is int y ? y : DateTime.Today.Year;
            try
            {
                var list = HolidayRepository.GetForYear(year);
                _holGrid.ItemsSource = list;
                if (_holEditing == null) _holFormHint.Text =
                    $"{list.Count} holiday{(list.Count == 1 ? "" : "s")} in {year}. Select one to edit it.";
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load holidays for " + year, ex);
                _holFormHint.Text = "Could not load holidays: " + ex.Message;
            }
        }

        private void NewHoliday()
        {
            _holEditing = null;
            _holGrid.SelectedItem = null;
            _holFormTitle.Text = "Add a holiday";
            _holName.Text = "";
            int year = _holYearCombo.SelectedItem is int y ? y : DateTime.Today.Year;
            _holDate.SelectedDate = year == DateTime.Today.Year ? DateTime.Today : new DateTime(year, 1, 1);
            _holType.SelectedItem = "Regular";
            _holRecurring.IsChecked = false;
            _holDescription.Text = "";
            _holSaveBtn.Content = "Add holiday";
            _holDeleteBtn.IsEnabled = false;
            _holFormHint.Text = "";
        }

        private void EditHoliday(HolidayItem h)
        {
            _holEditing = h;
            _holFormTitle.Text = "Edit: " + h.Name;
            _holName.Text = h.Name;
            _holDate.SelectedDate = h.Date;   // the saved date, not the projected one
            _holType.SelectedItem = h.Type;
            _holRecurring.IsChecked = h.IsRecurring;
            _holDescription.Text = h.Description ?? "";
            _holSaveBtn.Content = "Save changes";
            _holDeleteBtn.IsEnabled = CanEditPayrollRules();
            _holFormHint.Text = h.IsRecurring && h.OccursOn.Year != h.Date.Year
                ? $"This repeats every year and was saved for {h.Date:MMM d, yyyy}. Changes here affect every year. " +
                  $"To move it in {h.OccursOn.Year} only, click New and add \u201c{h.Name}\u201d on the new date."
                : "";
        }

        private void HolSave_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEditPayrollRules()) return;
            var item = new HolidayItem
            {
                HolidayId = _holEditing?.HolidayId ?? 0,
                Name = (_holName.Text ?? "").Trim(),
                Date = _holDate.SelectedDate?.Date ?? DateTime.MinValue,
                Type = _holType.SelectedItem as string ?? "Regular",
                IsRecurring = _holRecurring.IsChecked == true,
                Description = _holDescription.Text
            };

            var errors = HolidayRepository.Validate(item);
            if (errors.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, errors), "Holidays",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!ConfirmFinalisedPeriods(item, _holEditing)) return;

            try
            {
                bool adding = item.HolidayId == 0;
                HolidayRepository.Save(item);
                DatabaseHelper.LogActivity(adding ? "Holiday Added" : "Holiday Updated",
                    $"{item.Name} | {item.Date:yyyy-MM-dd} | {item.Type}" + (item.IsRecurring ? " | every year" : ""));

                _holLoading = true;
                _holYearCombo.ItemsSource = HolidayRepository.GetYears();
                _holYearCombo.SelectedItem = item.Date.Year;
                _holLoading = false;
                NewHoliday();
                LoadHolidayYear();
                _holFormHint.Text = $"\u2714 {item.Name} {(adding ? "added" : "saved")}. " +
                                    "Reprocess draft payroll periods that include this date.";
            }
            catch (Exception ex)
            {
                _holLoading = false;
                Logger.Warn("Could not save holiday", ex);
                MessageBox.Show(this, ex.Message, "Holidays", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void HolDelete_Click(object sender, RoutedEventArgs e)
        {
            var h = _holEditing;
            if (h == null || !CanEditPayrollRules()) return;

            string scope = h.IsRecurring ? " It repeats every year, so it will be removed from every year." : "";
            if (MessageBox.Show(this, $"Delete \u201c{h.Name}\u201d ({h.Date:MMM d, yyyy})?{scope}", "Delete Holiday",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            if (!ConfirmFinalisedPeriods(null, h)) return;

            try
            {
                HolidayRepository.Delete(h.HolidayId);
                DatabaseHelper.LogActivity("Holiday Deleted", $"{h.Name} | {h.Date:yyyy-MM-dd}");
                NewHoliday();
                LoadHolidayYear();
                _holFormHint.Text = $"\u2714 {h.Name} deleted.";
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not delete holiday", ex);
                MessageBox.Show(this, "Could not delete the holiday: " + ex.Message, "Holidays",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Warns when the change touches approved or locked pay periods. Only the
        // exact dates are checked (not every year a recurring holiday repeats in).
        private bool ConfirmFinalisedPeriods(HolidayItem changed, HolidayItem original)
        {
            var dates = new List<DateTime>();
            if (changed != null) dates.Add(changed.Date);
            if (original != null) { dates.Add(original.Date); dates.Add(original.OccursOn); }
            try
            {
                var periods = HolidayRepository.FinalisedPeriodsCovering(dates.Where(d => d != DateTime.MinValue));
                if (periods.Count == 0) return true;
                return MessageBox.Show(this,
                    "These approved or locked pay periods include this date:\n\n  " +
                    string.Join("\n  ", periods) +
                    "\n\nTheir saved pay won\u2019t change, but it would if they were processed again. Continue?",
                    "Holidays", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not check pay periods for a holiday change", ex);
                return true;
            }
        }
    }
}
