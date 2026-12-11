using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;

namespace Attendance_Payroll
{
    public class LeaveEmployeeItem
    {
        public string Id { get; set; }
        public string Label { get; set; }
    }

    public partial class MainWindow
    {
        private enum LeaveFormMode { None, New, Edit, Reject }

        private bool _lvBuilt;
        private bool _lvLoading;
        private bool _lvCanManage;
        private string _lvStatus = "All";
        private LeaveFormMode _lvMode = LeaveFormMode.None;
        private LeaveRequestRow _lvTarget;
        private List<LeaveTypeItem> _lvTypes = new List<LeaveTypeItem>();

        private ColumnDefinition _lvFormColumn;
        private Border _lvFormPanel;
        private TextBlock _lvCardPending, _lvCardApproved, _lvCardToday, _lvCardAvg;
        private TextBlock _lvCapPending, _lvCapApproved, _lvCapToday, _lvCapAvg;
        private TextBox _lvSearch;
        private TextBlock _lvSearchHint;
        private Border _lvSelStrip;
        private TextBlock _lvSelText;
        private DatePicker _lvFrom, _lvTo;
        private DataGrid _lvGrid;
        private TextBlock _lvEmpty;
        private Button _lvNewBtn, _lvEditBtn, _lvCancelBtn, _lvApproveBtn, _lvRejectBtn;
        private Border _lvActionDivider;
        private Panel _lvBalanceHost;
        private StackPanel _lvOutHost;
        private TextBlock _lvBalanceTitle, _lvBalanceEmpty, _lvOutEmpty;

        private TextBlock _lvFormTitle, _lvFormError, _lvFormHint, _lvDaysText, _lvRejectSummary;
        private Border _lvFormErrorBanner;
        private StackPanel _lvRequestFields, _lvRejectFields;
        private ComboBox _lvEmp, _lvType;
        private DatePicker _lvStart, _lvEnd;
        private TextBox _lvReason, _lvRejectReason;
        private Button _lvSaveBtn;

        private void LoadLeavePanel()
        {
            if (!_lvBuilt) BuildLeavePanel();

            _lvCanManage = PayrollWorkflow.CanApprove();
            string tip = _lvCanManage ? null : "Only Admin and Payroll users can manage leave requests.";
            _lvNewBtn.IsEnabled = _lvCanManage;
            _lvNewBtn.ToolTip = tip;

            CloseLeaveForm();
            _lvLoading = true;
            try
            {
                _lvTypes = LeaveRepository.GetTypes();
                _lvType.ItemsSource = _lvTypes;
            }
            catch (Exception ex) { Logger.Warn("Could not load leave types", ex); }
            try
            {
                _lvEmp.ItemsSource = DatabaseHelper.GetAllEmployees("", "Active")
                    .Select(e => new LeaveEmployeeItem { Id = e.EmployeeId, Label = e.FullName + " (" + e.EmployeeId + ")" })
                    .ToList();
            }
            catch (Exception ex) { Logger.Warn("Could not load employees for the leave form", ex); }
            _lvLoading = false;

            RefreshLeaveAll();
        }

        private void RefreshLeaveAll()
        {
            RefreshLeaveSummary();
            RefreshLeaveRequests();
            RefreshLeaveOut();
            RefreshLeaveBalance();
        }

        private void RefreshLeaveSummary()
        {
            try
            {
                var sum = LeaveRepository.GetSummary();
                _lvCardPending.Text = sum.Pending.ToString();
                _lvCardPending.SetResourceReference(TextBlock.ForegroundProperty, sum.Pending > 0 ? "WarnFgBrush" : "TextPrimaryBrush");
                _lvCapPending.Text = sum.Pending > 0 ? "Needs a decision" : "All caught up";
                _lvCardApproved.Text = sum.ApprovedThisMonth.ToString();
                _lvCapApproved.Text = "In " + DateTime.Today.ToString("MMMM yyyy");
                _lvCardToday.Text = sum.OnLeaveToday.ToString();
                _lvCardToday.SetResourceReference(TextBlock.ForegroundProperty, sum.OnLeaveToday > 0 ? "InfoFgBrush" : "TextPrimaryBrush");
                _lvCapToday.Text = sum.OnLeaveToday > 0 ? "On approved leave" : "Everyone is in";
                _lvCardAvg.Text = sum.AverageDays.ToString("0.0");
                _lvCapAvg.Text = "Approved requests this year";
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load leave summary", ex);
                _lvCardPending.Text = _lvCardApproved.Text = _lvCardToday.Text = _lvCardAvg.Text = "-";
                _lvCapPending.Text = _lvCapApproved.Text = _lvCapToday.Text = _lvCapAvg.Text = "Unavailable";
            }
        }

        private void RefreshLeaveRequests()
        {
            if (_lvLoading) return;
            int selectedId = (_lvGrid.SelectedItem as LeaveRequestRow)?.LeaveId ?? 0;
            try
            {
                var rows = LeaveRepository.GetRequests(_lvStatus, _lvSearch.Text, _lvFrom.SelectedDate, _lvTo.SelectedDate);
                _lvGrid.ItemsSource = rows;
                _lvEmpty.Text = "No leave requests match these filters.";
                _lvEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                var again = rows.FirstOrDefault(r => r.LeaveId == selectedId);
                if (again != null) _lvGrid.SelectedItem = again;
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load leave requests", ex);
                _lvGrid.ItemsSource = null;
                _lvEmpty.Text = "Could not load leave requests. Check the log for details.";
                _lvEmpty.Visibility = Visibility.Visible;
            }
            UpdateLeaveToolbar();
        }

        private void RefreshLeaveOut()
        {
            _lvOutHost.Children.Clear();
            try
            {
                var rows = LeaveRepository.GetWhoIsOut(DateTime.Today, DateTime.Today.AddDays(13));
                _lvOutEmpty.Text = "Nobody is out in the next 14 days.";
                _lvOutEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                foreach (var row in rows)
                {
                    var line = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
                    line.Children.Add(MakeText(row.EmployeeName, "TextPrimaryBrush", 12, FontWeights.SemiBold));
                    line.Children.Add(MakeText(row.DatesText + "  ·  " + row.LeaveName, "TextMutedBrush", 11, FontWeights.Normal));
                    _lvOutHost.Children.Add(line);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load who's out", ex);
                _lvOutEmpty.Text = "Could not load the list.";
                _lvOutEmpty.Visibility = Visibility.Visible;
            }
        }

        private void RefreshLeaveBalance()
        {
            _lvBalanceHost.Children.Clear();
            var row = _lvGrid.SelectedItem as LeaveRequestRow;
            if (row == null)
            {
                _lvBalanceTitle.Text = "Leave balance";
                _lvBalanceEmpty.Text = "Select a request to see that employee's balance.";
                _lvBalanceEmpty.Visibility = Visibility.Visible;
                return;
            }

            _lvBalanceTitle.Text = row.EmployeeName + " - " + row.StartDate.Year;
            try
            {
                var balances = LeaveRepository.GetBalances(row.EmployeeId, row.StartDate.Year, _lvTypes);
                _lvBalanceEmpty.Visibility = balances.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                _lvBalanceEmpty.Text = "No leave types are set up.";
                foreach (var b in balances) _lvBalanceHost.Children.Add(BuildBalanceLine(b));
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load leave balances", ex);
                _lvBalanceEmpty.Text = "Could not load the balance.";
                _lvBalanceEmpty.Visibility = Visibility.Visible;
            }
        }

        private FrameworkElement BuildBalanceLine(LeaveBalanceRow b)
        {
            var line = new StackPanel { Margin = new Thickness(0, 0, 14, 12) };
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.Children.Add(MakeText(b.LeaveName, "TextPrimaryBrush", 12, FontWeights.SemiBold));
            var right = MakeText(b.Allowance.HasValue ? b.RemainingText + " left" : "No limit", "TextSecondaryBrush", 12, FontWeights.SemiBold);
            Grid.SetColumn(right, 1);
            top.Children.Add(right);
            line.Children.Add(top);

            if (b.Allowance.HasValue && b.Allowance.Value > 0m)
            {
                double total = (double)b.Allowance.Value;
                double used = Math.Min(total, Math.Max(0.0, (double)b.Used));
                double pending = Math.Min(total - used, Math.Max(0.0, (double)b.Pending));
                double rest = Math.Max(0.0, total - used - pending);
                var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 6, 0, 4), ClipToBounds = true };
                track.SetResourceReference(Border.BackgroundProperty, "LineBrush");
                var bar = new Grid();
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(used, 0.0001), GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(pending, 0.0001), GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(rest, 0.0001), GridUnitType.Star) });
                var usedFill = new Border();
                usedFill.SetResourceReference(Border.BackgroundProperty, "InfoFgBrush");
                var pendingFill = new Border();
                pendingFill.SetResourceReference(Border.BackgroundProperty, "WarnFgBrush");
                Grid.SetColumn(pendingFill, 1);
                bar.Children.Add(usedFill);
                bar.Children.Add(pendingFill);
                track.Child = bar;
                line.Children.Add(track);
            }

            string detail = b.Allowance.HasValue
                ? b.UsedText + " used, " + b.PendingText + " pending of " + b.AllowanceText
                : b.UsedText + " used, " + b.PendingText + " pending";
            var foot = MakeText(detail, "TextMutedBrush", 11, FontWeights.Normal);
            foot.Margin = new Thickness(0, b.Allowance.HasValue && b.Allowance.Value > 0m ? 0 : 4, 0, 0);
            line.Children.Add(foot);
            return line;
        }

        private void UpdateLeaveToolbar()
        {
            var row = _lvGrid.SelectedItem as LeaveRequestRow;
            _lvSelStrip.Visibility = row != null ? Visibility.Visible : Visibility.Collapsed;
            bool actionable = row != null && row.IsPending && _lvCanManage;
            var show = actionable ? Visibility.Visible : Visibility.Collapsed;
            _lvEditBtn.Visibility = show;
            _lvCancelBtn.Visibility = show;
            _lvApproveBtn.Visibility = show;
            _lvRejectBtn.Visibility = show;
            _lvActionDivider.Visibility = show;
            if (row == null) return;
            _lvSelText.Text = row.EmployeeName + "  \u00B7  " + row.LeaveName + "  \u00B7  " + row.DatesText +
                              "  \u00B7  " + row.DaysText + (row.TotalDays == 1m ? " day" : " days") + "  \u00B7  " + row.Status;
        }

        private void BuildLeavePanel()
        {
            _lvBuilt = true;
            LeavePanel.Children.Clear();
            LeavePanel.ColumnDefinitions.Clear();
            LeavePanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _lvFormColumn = new ColumnDefinition { Width = new GridLength(0) };
            LeavePanel.ColumnDefinitions.Add(_lvFormColumn);

            var left = new Grid { Margin = new Thickness(28, 20, 16, 20) };
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 160 });
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var cards = new UniformGrid { Rows = 1, Columns = 4, Margin = new Thickness(0, 0, 0, 14) };
            cards.Children.Add(BuildLeaveCard("Pending requests", out _lvCardPending, out _lvCapPending, new Thickness(0, 0, 8, 0)));
            cards.Children.Add(BuildLeaveCard("Approved this month", out _lvCardApproved, out _lvCapApproved, new Thickness(4, 0, 4, 0)));
            cards.Children.Add(BuildLeaveCard("On leave today", out _lvCardToday, out _lvCapToday, new Thickness(4, 0, 4, 0)));
            cards.Children.Add(BuildLeaveCard("Average days per request", out _lvCardAvg, out _lvCapAvg, new Thickness(8, 0, 0, 0)));
            left.Children.Add(cards);

            var bar = BuildLeaveFilterBar();
            Grid.SetRow(bar, 1);
            left.Children.Add(bar);

            var actionRow = BuildLeaveActionRow();
            Grid.SetRow(actionRow, 2);
            left.Children.Add(actionRow);

            var table = new ContentControl();
            table.SetResourceReference(FrameworkElement.StyleProperty, "TableCard");
            var tableGrid = new Grid();
            _lvGrid = BuildLeaveGrid();
            tableGrid.Children.Add(_lvGrid);
            _lvEmpty = MakeText("", "TextDimBrush", 13, FontWeights.Normal);
            _lvEmpty.HorizontalAlignment = HorizontalAlignment.Center;
            _lvEmpty.VerticalAlignment = VerticalAlignment.Center;
            _lvEmpty.IsHitTestVisible = false;
            _lvEmpty.Visibility = Visibility.Collapsed;
            tableGrid.Children.Add(_lvEmpty);
            table.Content = tableGrid;
            Grid.SetRow(table, 3);
            left.Children.Add(table);

            var lower = new UniformGrid { Rows = 1, Columns = 2, Height = 210, Margin = new Thickness(0, 14, 0, 0) };
            _lvBalanceHost = new UniformGrid { Columns = 2 };
            var balanceCard = BuildSideCard(out _lvBalanceTitle, _lvBalanceHost, out _lvBalanceEmpty, "Leave balance");
            balanceCard.Margin = new Thickness(0, 0, 6, 0);
            lower.Children.Add(balanceCard);
            _lvOutHost = new StackPanel();
            TextBlock outTitle;
            var outCard = BuildSideCard(out outTitle, _lvOutHost, out _lvOutEmpty, "Who's out in the next 14 days");
            outCard.Margin = new Thickness(6, 0, 0, 0);
            lower.Children.Add(outCard);
            Grid.SetRow(lower, 4);
            left.Children.Add(lower);

            LeavePanel.Children.Add(left);

            _lvFormPanel = BuildLeaveFormPanel();
            _lvFormPanel.Visibility = Visibility.Collapsed;
            Grid.SetColumn(_lvFormPanel, 1);
            LeavePanel.Children.Add(_lvFormPanel);
        }

        private FrameworkElement BuildLeaveCard(string label, out TextBlock value, out TextBlock caption, Thickness margin)
        {
            var card = new Border { Margin = margin };
            card.SetResourceReference(FrameworkElement.StyleProperty, "StatCardStyle");
            var stack = new StackPanel();
            value = MakeText("-", "TextPrimaryBrush", 28, FontWeights.Bold);
            caption = MakeText("", "TextDimBrush", 11, FontWeights.Normal);
            stack.Children.Add(MakeText(label, "TextMutedBrush", 12, FontWeights.Normal));
            stack.Children.Add(value);
            stack.Children.Add(caption);
            card.Child = stack;
            return card;
        }

        private Border BuildSideCard(out TextBlock title, Panel host, out TextBlock empty, string heading)
        {
            var card = new Border { Padding = new Thickness(18, 16, 18, 8) };
            card.SetResourceReference(FrameworkElement.StyleProperty, "CardIn");
            var outer = new DockPanel();
            title = MakeText(heading, "TextPrimaryBrush", 13, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 0, 0, 12);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            DockPanel.SetDock(title, Dock.Top);
            outer.Children.Add(title);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var inner = new StackPanel();
            empty = MakeText("", "TextDimBrush", 12, FontWeights.Normal);
            empty.TextWrapping = TextWrapping.Wrap;
            inner.Children.Add(host);
            inner.Children.Add(empty);
            scroll.Content = inner;
            outer.Children.Add(scroll);
            card.Child = outer;
            return card;
        }

        private FrameworkElement BuildLeaveActionRow()
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _lvNewBtn = new Button { Content = "New leave request", Height = 38, Padding = new Thickness(18, 0, 18, 0), Margin = new Thickness(0, 0, 12, 0) };
            _lvNewBtn.SetResourceReference(FrameworkElement.StyleProperty, "AccentButton");
            _lvNewBtn.Click += (s, e) => OpenLeaveForm(LeaveFormMode.New, null);
            row.Children.Add(_lvNewBtn);

            _lvSelStrip = new Border { Padding = new Thickness(14, 4, 6, 4), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Visibility = Visibility.Collapsed };
            _lvSelStrip.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            _lvSelStrip.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            Grid.SetColumn(_lvSelStrip, 1);

            var dock = new DockPanel();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(buttons, Dock.Right);

            _lvEditBtn = LeaveStripButton("Edit");
            _lvEditBtn.Click += (s, e) => OpenLeaveForm(LeaveFormMode.Edit, _lvGrid.SelectedItem as LeaveRequestRow);
            _lvCancelBtn = LeaveStripButton("Withdraw request");
            _lvCancelBtn.Click += LeaveCancel_Click;

            _lvActionDivider = new Border { Width = 1, Height = 22, Margin = new Thickness(6, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            _lvActionDivider.SetResourceReference(Border.BackgroundProperty, "LineBrush");

            _lvApproveBtn = LeaveStripButton("Approve");
            _lvApproveBtn.SetResourceReference(Control.BackgroundProperty, "OkBgBrush");
            _lvApproveBtn.SetResourceReference(Control.BorderBrushProperty, "OkFgBrush");
            _lvApproveBtn.SetResourceReference(Control.ForegroundProperty, "OkFgBrush");
            _lvApproveBtn.Click += (s, e) =>
            {
                var sel = _lvGrid.SelectedItem as LeaveRequestRow;
                if (sel != null && sel.IsPending && _lvCanManage) ApproveLeave(sel);
            };
            _lvRejectBtn = LeaveStripButton("Reject");
            _lvRejectBtn.SetResourceReference(FrameworkElement.StyleProperty, "AccentButton");
            _lvRejectBtn.Click += (s, e) =>
            {
                var sel = _lvGrid.SelectedItem as LeaveRequestRow;
                if (sel != null && sel.IsPending && _lvCanManage) OpenLeaveForm(LeaveFormMode.Reject, sel);
            };

            buttons.Children.Add(_lvEditBtn);
            buttons.Children.Add(_lvCancelBtn);
            buttons.Children.Add(_lvActionDivider);
            buttons.Children.Add(_lvApproveBtn);
            buttons.Children.Add(_lvRejectBtn);
            dock.Children.Add(buttons);

            _lvSelText = MakeText("", "TextSecondaryBrush", 12, FontWeights.Normal);
            _lvSelText.VerticalAlignment = VerticalAlignment.Center;
            _lvSelText.TextTrimming = TextTrimming.CharacterEllipsis;
            dock.Children.Add(_lvSelText);

            _lvSelStrip.Child = dock;
            row.Children.Add(_lvSelStrip);
            return row;
        }

        private Button LeaveStripButton(string text)
        {
            var b = new Button { Content = text, Height = 32, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 6, 0), FontSize = 12 };
            b.SetResourceReference(FrameworkElement.StyleProperty, "GlassButton");
            return b;
        }

        private FrameworkElement BuildLeaveFilterBar()
        {
            var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };

            var chips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 6), VerticalAlignment = VerticalAlignment.Center };
            foreach (var name in LeaveRepository.StatusFilters)
            {
                var chip = new RadioButton { Content = name, Tag = name, GroupName = "LeaveStatusChips", IsChecked = name == "All" };
                if (TryFindResource("FilterChipStyle") is Style chipStyle) chip.Style = chipStyle;
                chip.Click += (s, e) =>
                {
                    _lvStatus = (string)((RadioButton)s).Tag;
                    RefreshLeaveRequests();
                };
                chips.Children.Add(chip);
            }
            wrap.Children.Add(chips);

            var searchHost = new Grid { Width = 230, Margin = new Thickness(0, 0, 14, 6) };
            _lvSearch = new TextBox { Height = 36, VerticalContentAlignment = VerticalAlignment.Center };
            if (TryFindResource("FormInputStyle") is Style inputStyle) _lvSearch.Style = inputStyle;
            _lvSearch.Height = 36;
            _lvSearchHint = MakeText("Search employee name or ID", "TextDimBrush", 12, FontWeights.Normal);
            _lvSearchHint.Margin = new Thickness(12, 0, 0, 0);
            _lvSearchHint.VerticalAlignment = VerticalAlignment.Center;
            _lvSearchHint.IsHitTestVisible = false;
            _lvSearch.TextChanged += (s, e) =>
            {
                _lvSearchHint.Visibility = _lvSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                RefreshLeaveRequests();
            };
            searchHost.Children.Add(_lvSearch);
            searchHost.Children.Add(_lvSearchHint);
            wrap.Children.Add(searchHost);

            wrap.Children.Add(MakeBarLabel("FROM"));
            _lvFrom = new DatePicker { Width = 140, Height = 36, Margin = new Thickness(0, 0, 10, 6) };
            _lvFrom.SelectedDateChanged += (s, e) => RefreshLeaveRequests();
            wrap.Children.Add(_lvFrom);
            wrap.Children.Add(MakeBarLabel("TO"));
            _lvTo = new DatePicker { Width = 140, Height = 36, Margin = new Thickness(0, 0, 10, 6) };
            _lvTo.SelectedDateChanged += (s, e) => RefreshLeaveRequests();
            wrap.Children.Add(_lvTo);

            var clear = LeaveButton("Clear dates");
            clear.Click += (s, e) =>
            {
                _lvLoading = true;
                _lvFrom.SelectedDate = null;
                _lvTo.SelectedDate = null;
                _lvLoading = false;
                RefreshLeaveRequests();
            };
            wrap.Children.Add(clear);
            return wrap;
        }

        private TextBlock MakeBarLabel(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
            return t;
        }

        private Button LeaveButton(string text)
        {
            var b = new Button { Content = text, Height = 36, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 8, 6) };
            b.SetResourceReference(FrameworkElement.StyleProperty, "GlassButton");
            return b;
        }

        private const string LeaveXmlns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

        private static DataTemplate LeaveTemplate(string body)
            => (DataTemplate)XamlReader.Parse("<DataTemplate " + LeaveXmlns + ">" + body + "</DataTemplate>");

        private DataGrid BuildLeaveGrid()
        {
            var grid = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                SelectionMode = DataGridSelectionMode.Single,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                ColumnHeaderHeight = 38,
                RowHeight = 44,
                BorderThickness = new Thickness(0),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            grid.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            grid.SetResourceReference(DataGrid.RowBackgroundProperty, "GridRowBgBrush");
            grid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "GridRowAltBgBrush");
            grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "GridLineBrush");
            grid.Background = System.Windows.Media.Brushes.Transparent;
            if (TryFindResource("FadeInRow") is Style rowStyle) grid.RowStyle = rowStyle;
            var cellText = TryFindResource("EmpCellText") as Style;

            grid.Columns.Add(new DataGridTextColumn { Header = "EMPLOYEE", Binding = new System.Windows.Data.Binding("EmployeeName"), Width = new DataGridLength(1.3, DataGridLengthUnitType.Star), MinWidth = 130, ElementStyle = cellText });
            grid.Columns.Add(new DataGridTextColumn { Header = "TYPE", Binding = new System.Windows.Data.Binding("LeaveName"), Width = 130, MinWidth = 130, ElementStyle = cellText });
            grid.Columns.Add(new DataGridTextColumn { Header = "DATES", Binding = new System.Windows.Data.Binding("DatesText"), Width = 170, MinWidth = 170, ElementStyle = cellText });
            grid.Columns.Add(new DataGridTextColumn { Header = "DAYS", Binding = new System.Windows.Data.Binding("DaysText"), Width = 64, MinWidth = 64 });
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "REASON",
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                MinWidth = 90,
                CellTemplate = LeaveTemplate(
                    "<TextBlock Text=\"{Binding ReasonText}\" ToolTip=\"{Binding ReasonTip}\" TextTrimming=\"CharacterEllipsis\" VerticalAlignment=\"Center\" Foreground=\"{DynamicResource TextMutedBrush}\"/>")
            });
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "STATUS",
                Width = 125,
                MinWidth = 125,
                CellTemplate = LeaveTemplate(
                    "<Border x:Name=\"Pill\" CornerRadius=\"11\" Padding=\"10,2\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Center\" Background=\"{DynamicResource CardAltBgBrush}\">" +
                    "<TextBlock x:Name=\"Label\" Text=\"{Binding Status}\" FontSize=\"11\" FontWeight=\"SemiBold\" Foreground=\"{DynamicResource TextMutedBrush}\"/></Border>" +
                    "<DataTemplate.Triggers>" +
                    "<DataTrigger Binding=\"{Binding Status}\" Value=\"Pending\"><Setter TargetName=\"Pill\" Property=\"Background\" Value=\"{DynamicResource WarnBgBrush}\"/><Setter TargetName=\"Label\" Property=\"Foreground\" Value=\"{DynamicResource WarnFgBrush}\"/></DataTrigger>" +
                    "<DataTrigger Binding=\"{Binding Status}\" Value=\"Approved\"><Setter TargetName=\"Pill\" Property=\"Background\" Value=\"{DynamicResource OkBgBrush}\"/><Setter TargetName=\"Label\" Property=\"Foreground\" Value=\"{DynamicResource OkFgBrush}\"/></DataTrigger>" +
                    "<DataTrigger Binding=\"{Binding Status}\" Value=\"Rejected\"><Setter TargetName=\"Pill\" Property=\"Background\" Value=\"{DynamicResource DangerBgBrush}\"/><Setter TargetName=\"Label\" Property=\"Foreground\" Value=\"{DynamicResource AccentTextBrush}\"/></DataTrigger>" +
                    "</DataTemplate.Triggers>")
            });
            grid.Columns.Add(new DataGridTextColumn { Header = "FILED", Binding = new System.Windows.Data.Binding("FiledText"), Width = 115, MinWidth = 115 });

            grid.SelectionChanged += (s, e) =>
            {
                UpdateLeaveToolbar();
                RefreshLeaveBalance();
            };
            return grid;
        }

        private void ApproveLeave(LeaveRequestRow row)
        {
            try
            {
                bool reasonSaved;
                if (!LeaveRepository.Decide(row.LeaveId, true, null, out reasonSaved))
                {
                    MessageBox.Show(this, "This request is no longer pending.", "Leave", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    DatabaseHelper.LogActivity("Leave Approved",
                        row.EmployeeName + " | " + row.LeaveName + " | " + row.DatesText + " | " + row.DaysText + " day(s)");
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not approve leave request " + row.LeaveId, ex);
                MessageBox.Show(this, "Could not approve the request: " + ex.Message, "Leave", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            RefreshLeaveAll();
        }

        private void LeaveCancel_Click(object sender, RoutedEventArgs e)
        {
            var row = _lvGrid.SelectedItem as LeaveRequestRow;
            if (row == null || !row.IsPending) return;
            var ask = MessageBox.Show(this,
                "Withdraw " + row.EmployeeName + "'s " + row.LeaveName.ToLowerInvariant() + " leave request for " + row.DatesText + "?",
                "Withdraw leave request", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes) return;
            try
            {
                if (LeaveRepository.Cancel(row.LeaveId))
                    DatabaseHelper.LogActivity("Leave Cancelled",
                        row.EmployeeName + " | " + row.LeaveName + " | " + row.DatesText + " | " + row.DaysText + " day(s)");
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not cancel leave request " + row.LeaveId, ex);
                MessageBox.Show(this, "Could not withdraw the request: " + ex.Message, "Leave", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            CloseLeaveForm();
            RefreshLeaveAll();
        }

        private Border BuildLeaveFormPanel()
        {
            var panel = new Border { Margin = new Thickness(12, 0, 0, 0) };
            panel.SetResourceReference(FrameworkElement.StyleProperty, "CardIn");
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new Border { Padding = new Thickness(20, 14, 20, 14), BorderThickness = new Thickness(0, 0, 0, 1) };
            header.SetResourceReference(Border.BackgroundProperty, "GridHeaderBgBrush");
            header.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            _lvFormTitle = MakeText("New leave request", "TextPrimaryBrush", 15, FontWeights.Bold);
            header.Child = _lvFormTitle;
            root.Children.Add(header);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(scroll, 1);
            var body = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };

            _lvFormErrorBanner = new Border { Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(0, 0, 0, 2), Visibility = Visibility.Collapsed };
            _lvFormErrorBanner.SetResourceReference(Border.BackgroundProperty, "DangerBgBrush");
            _lvFormErrorBanner.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            _lvFormError = MakeText("", "AccentTextBrush", 11, FontWeights.Normal);
            _lvFormError.TextWrapping = TextWrapping.Wrap;
            _lvFormErrorBanner.Child = _lvFormError;
            body.Children.Add(_lvFormErrorBanner);

            _lvRequestFields = new StackPanel();
            _lvEmp = new ComboBox { Height = 38, SelectedValuePath = "Id", DisplayMemberPath = "Label", IsEditable = false };
            _lvType = new ComboBox { Height = 38, DisplayMemberPath = "Name" };
            _lvStart = new DatePicker { Height = 38 };
            _lvEnd = new DatePicker { Height = 38 };
            _lvReason = new TextBox { Height = 90, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MaxLength = 500, VerticalContentAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _lvDaysText = MakeText("", "TextPrimaryBrush", 13, FontWeights.SemiBold);
            _lvFormHint = MakeText("", "TextMutedBrush", 11, FontWeights.Normal);
            _lvFormHint.TextWrapping = TextWrapping.Wrap;
            _lvFormHint.Margin = new Thickness(0, 2, 0, 0);

            _lvRequestFields.Children.Add(FormField("EMPLOYEE", _lvEmp));
            _lvRequestFields.Children.Add(FormField("LEAVE TYPE", _lvType));
            var dates = new Grid();
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            dates.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            var startField = FormField("START DATE", _lvStart);
            var endField = FormField("END DATE", _lvEnd);
            Grid.SetColumn(endField, 2);
            dates.Children.Add(startField);
            dates.Children.Add(endField);
            _lvRequestFields.Children.Add(dates);
            var daysBox = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            daysBox.Children.Add(_lvDaysText);
            daysBox.Children.Add(_lvFormHint);
            _lvRequestFields.Children.Add(daysBox);
            _lvRequestFields.Children.Add(FormField("REASON", _lvReason));
            body.Children.Add(_lvRequestFields);

            _lvRejectFields = new StackPanel { Visibility = Visibility.Collapsed };
            _lvRejectSummary = MakeText("", "TextSecondaryBrush", 12, FontWeights.Normal);
            _lvRejectSummary.TextWrapping = TextWrapping.Wrap;
            _lvRejectReason = new TextBox { Height = 90, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MaxLength = 255, VerticalContentAlignment = VerticalAlignment.Top };
            _lvRejectFields.Children.Add(_lvRejectSummary);
            _lvRejectFields.Children.Add(FormField("REASON FOR REJECTING", _lvRejectReason));
            body.Children.Add(_lvRejectFields);

            _lvStart.SelectedDateChanged += (s, e) => UpdateLeavePreview();
            _lvEnd.SelectedDateChanged += (s, e) => UpdateLeavePreview();
            _lvType.SelectionChanged += (s, e) => UpdateLeavePreview();
            _lvEmp.SelectionChanged += (s, e) => UpdateLeavePreview();

            scroll.Content = body;
            root.Children.Add(scroll);

            var footer = new Border { Padding = new Thickness(20, 12, 20, 12), BorderThickness = new Thickness(0, 1, 0, 0) };
            footer.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "Close", Height = 38, Padding = new Thickness(18, 0, 18, 0), Margin = new Thickness(0, 0, 10, 0) };
            cancel.SetResourceReference(FrameworkElement.StyleProperty, "GlassButton");
            cancel.Click += (s, e) => CloseLeaveForm();
            _lvSaveBtn = new Button { Content = "Submit request", Height = 38, Padding = new Thickness(18, 0, 18, 0) };
            _lvSaveBtn.SetResourceReference(FrameworkElement.StyleProperty, "AccentButton");
            _lvSaveBtn.Click += LeaveSave_Click;
            buttons.Children.Add(cancel);
            buttons.Children.Add(_lvSaveBtn);
            footer.Child = buttons;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            panel.Child = root;
            return panel;
        }

        private StackPanel FormField(string label, FrameworkElement input)
        {
            var p = new StackPanel { Margin = new Thickness(0, 0, 0, 0) };
            var t = MakeText(label, "TextMutedBrush", 10, FontWeights.SemiBold);
            t.Margin = new Thickness(0, 12, 0, 4);
            p.Children.Add(t);
            p.Children.Add(input);
            return p;
        }

        private void OpenLeaveForm(LeaveFormMode mode, LeaveRequestRow row)
        {
            if (!_lvCanManage) return;
            if (mode != LeaveFormMode.New && row == null) return;
            _lvMode = mode;
            _lvTarget = row;
            _lvFormErrorBanner.Visibility = Visibility.Collapsed;
            bool reject = mode == LeaveFormMode.Reject;
            _lvRequestFields.Visibility = reject ? Visibility.Collapsed : Visibility.Visible;
            _lvRejectFields.Visibility = reject ? Visibility.Visible : Visibility.Collapsed;

            _lvLoading = true;
            if (reject)
            {
                _lvFormTitle.Text = "Reject leave request";
                _lvRejectSummary.Text = row.EmployeeName + " - " + row.LeaveName + " leave, " + row.DatesText + " (" + row.DaysText + " day(s)).";
                _lvRejectReason.Text = "";
                _lvSaveBtn.Content = "Reject request";
            }
            else if (mode == LeaveFormMode.Edit)
            {
                _lvFormTitle.Text = "Edit leave request";
                _lvEmp.SelectedValue = row.EmployeeId;
                _lvType.SelectedItem = _lvTypes.FirstOrDefault(t => string.Equals(t.Name, row.LeaveName, StringComparison.OrdinalIgnoreCase));
                _lvStart.SelectedDate = row.StartDate;
                _lvEnd.SelectedDate = row.EndDate;
                _lvReason.Text = row.Reason;
                _lvSaveBtn.Content = "Save changes";
            }
            else
            {
                _lvFormTitle.Text = "New leave request";
                _lvEmp.SelectedIndex = -1;
                _lvType.SelectedIndex = _lvTypes.Count > 0 ? 0 : -1;
                _lvStart.SelectedDate = null;
                _lvEnd.SelectedDate = null;
                _lvReason.Text = "";
                _lvSaveBtn.Content = "Submit request";
            }
            _lvLoading = false;
            UpdateLeavePreview();

            _lvFormColumn.Width = new GridLength(420);
            _lvFormPanel.Visibility = Visibility.Visible;
        }

        private void CloseLeaveForm()
        {
            if (_lvFormColumn == null) return;
            _lvMode = LeaveFormMode.None;
            _lvTarget = null;
            _lvFormColumn.Width = new GridLength(0);
            _lvFormPanel.Visibility = Visibility.Collapsed;
        }

        private void ShowLeaveError(string message)
        {
            _lvFormError.Text = message;
            _lvFormErrorBanner.Visibility = Visibility.Visible;
        }

        private void UpdateLeavePreview()
        {
            if (_lvLoading || _lvMode == LeaveFormMode.Reject || _lvMode == LeaveFormMode.None) return;
            _lvDaysText.Text = "";
            _lvFormHint.Text = "";
            var start = _lvStart.SelectedDate;
            var end = _lvEnd.SelectedDate;
            if (!start.HasValue || !end.HasValue) return;
            if (end.Value < start.Value)
            {
                _lvFormHint.Text = "The end date is before the start date.";
                return;
            }
            try
            {
                decimal days = LeaveRepository.CountLeaveDays(start.Value, end.Value);
                _lvDaysText.Text = days.ToString("0.##") + (days == 1m ? " working day" : " working days");
                _lvFormHint.Text = "Weekends and holidays are not counted.";
                var type = _lvType.SelectedItem as LeaveTypeItem;
                string empId = _lvEmp.SelectedValue as string;
                if (type != null && type.IsPaid && !string.IsNullOrEmpty(empId))
                {
                    var left = RemainingFor(empId, type, start.Value.Year, days);
                    if (left.HasValue)
                        _lvFormHint.Text += " " + left.Value.ToString("0.##") + " day(s) of " + type.Name.ToLowerInvariant() + " leave left after this request.";
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not preview leave days", ex);
            }
        }

        private decimal? RemainingFor(string employeeId, LeaveTypeItem type, int year, decimal requestedDays)
        {
            var balance = LeaveRepository.GetBalances(employeeId, year, _lvTypes)
                .FirstOrDefault(b => string.Equals(b.LeaveName, type.Name, StringComparison.OrdinalIgnoreCase));
            if (balance == null || !balance.Remaining.HasValue) return null;
            decimal remaining = balance.Remaining.Value;
            if (_lvMode == LeaveFormMode.Edit && _lvTarget != null && _lvTarget.IsPending
                && _lvTarget.EmployeeId == employeeId && _lvTarget.StartDate.Year == year
                && string.Equals(_lvTarget.LeaveName, type.Name, StringComparison.OrdinalIgnoreCase))
                remaining += _lvTarget.TotalDays;
            return remaining - requestedDays;
        }

        private void LeaveSave_Click(object sender, RoutedEventArgs e)
        {
            if (!_lvCanManage) return;
            if (_lvMode == LeaveFormMode.Reject) { ConfirmLeaveReject(); return; }
            if (_lvMode != LeaveFormMode.New && _lvMode != LeaveFormMode.Edit) return;

            string empId = _lvEmp.SelectedValue as string;
            var type = _lvType.SelectedItem as LeaveTypeItem;
            var start = _lvStart.SelectedDate;
            var end = _lvEnd.SelectedDate;
            if (string.IsNullOrEmpty(empId)) { ShowLeaveError("Choose an employee."); return; }
            if (type == null) { ShowLeaveError("Choose a leave type."); return; }
            if (!start.HasValue || !end.HasValue) { ShowLeaveError("Enter both the start and end dates."); return; }
            if (end.Value < start.Value) { ShowLeaveError("The end date cannot be before the start date."); return; }
            if (start.Value.Year != end.Value.Year) { ShowLeaveError("A request cannot span two calendar years. File one request for each year."); return; }

            try
            {
                decimal days = LeaveRepository.CountLeaveDays(start.Value, end.Value);
                if (days <= 0m) { ShowLeaveError("That range has no working days (weekends and holidays are not counted)."); return; }

                int excludeId = _lvMode == LeaveFormMode.Edit && _lvTarget != null ? _lvTarget.LeaveId : 0;
                string overlap = LeaveRepository.FindOverlap(empId, start.Value, end.Value, excludeId);
                if (overlap != null) { ShowLeaveError(overlap); return; }

                if (type.IsPaid)
                {
                    var left = RemainingFor(empId, type, start.Value.Year, days);
                    if (left.HasValue && left.Value < 0m)
                    {
                        ShowLeaveError("This request is " + (-left.Value).ToString("0.##") + " day(s) over the " +
                                       type.Name.ToLowerInvariant() + " leave balance. Reduce the dates or file it as unpaid leave.");
                        return;
                    }
                }

                string who = (_lvEmp.SelectedItem as LeaveEmployeeItem)?.Label ?? empId;
                string dateText = new LeaveRequestRow { StartDate = start.Value, EndDate = end.Value }.DatesText;
                if (_lvMode == LeaveFormMode.Edit)
                {
                    if (!LeaveRepository.UpdatePending(excludeId, empId, type.Name, type.IsPaid, start.Value, end.Value, days, _lvReason.Text.Trim()))
                    {
                        ShowLeaveError("This request is no longer pending, so it cannot be edited.");
                        return;
                    }
                    DatabaseHelper.LogActivity("Leave Updated", who + " | " + type.Name + " | " + dateText + " | " + days.ToString("0.##") + " day(s)");
                }
                else
                {
                    LeaveRepository.Insert(empId, type.Name, type.IsPaid, start.Value, end.Value, days, _lvReason.Text.Trim());
                    DatabaseHelper.LogActivity("Leave Filed", who + " | " + type.Name + " | " + dateText + " | " + days.ToString("0.##") + " day(s)");
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not save leave request", ex);
                ShowLeaveError("Could not save the request: " + ex.Message);
                return;
            }

            CloseLeaveForm();
            RefreshLeaveAll();
        }

        private void ConfirmLeaveReject()
        {
            var row = _lvTarget;
            if (row == null) return;
            string reason = _lvRejectReason.Text.Trim();
            if (reason.Length == 0) { ShowLeaveError("Enter a short reason for rejecting this request."); return; }
            try
            {
                bool reasonSaved;
                if (!LeaveRepository.Decide(row.LeaveId, false, reason, out reasonSaved))
                {
                    ShowLeaveError("This request is no longer pending.");
                    return;
                }
                DatabaseHelper.LogActivity("Leave Rejected",
                    row.EmployeeName + " | " + row.LeaveName + " | " + row.DatesText + " | Reason: " + reason);
                if (!reasonSaved)
                    MessageBox.Show(this, "The request was rejected, but the reason was only saved in the activity log. Run migrate_leave.sql to store it on the request.",
                        "Leave", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not reject leave request " + row.LeaveId, ex);
                ShowLeaveError("Could not reject the request: " + ex.Message);
                return;
            }
            CloseLeaveForm();
            RefreshLeaveAll();
        }
    }
}
