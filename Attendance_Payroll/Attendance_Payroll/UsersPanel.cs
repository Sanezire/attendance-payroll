using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Attendance.Shared;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private bool _usersPanelBuilt;
        private List<UserAccountRow> _userRows = new List<UserAccountRow>();
        private string _usersNotice = "";
        private TextBox _usersSearch;
        private ComboBox _usersRoleFilter;
        private ComboBox _usersStatusFilter;
        private DataGrid _usersGrid;
        private TextBlock _usersStatusBar;
        private StackPanel _usersEmptyState;
        private Button _usersEditBtn;
        private Button _usersResetBtn;
        private Button _usersToggleBtn;
        private TextBlock _usersMetricTotal;
        private TextBlock _usersMetricActive;
        private TextBlock _usersMetricInactive;
        private TextBlock _usersMetricAdmins;

        private void LoadUsersPanel()
        {
            if (!UserAccounts.CanManage())
            {
                _usersPanelBuilt = false;
                ShowUsersAccessDenied();
                return;
            }

            if (!_usersPanelBuilt)
            {
                BuildUsersPanelUI();
                _usersPanelBuilt = true;
            }

            LoadUsersData(null);
        }

        private void ShowUsersAccessDenied()
        {
            UsersHost.Children.Clear();

            var message = new TextBlock
            {
                Text = "Only administrators can manage user accounts.",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            message.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");

            var card = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(ReportCardRadius),
                Padding = new Thickness(24, 20, 24, 20),
                HorizontalAlignment = HorizontalAlignment.Left,
                MaxWidth = 560,
                Child = message
            };
            card.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            UsersHost.Children.Add(card);
        }

        private void BuildUsersPanelUI()
        {
            UsersHost.Children.Clear();

            var root = new Grid();
            for (int i = 0; i < 5; i++)
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var toolbar = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(16, 14, 16, 6)
            };
            toolbar.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            toolbar.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            Grid.SetRow(toolbar, 0);

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };

            _usersSearch = new TextBox
            {
                Width = 240,
                Height = ReportControlHeight,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(10, 0, 10, 0),
                ToolTip = "Search by username or employee name"
            };

            _usersRoleFilter = MakeCombo(160, "Role");
            ApplyReportComboTheme(_usersRoleFilter);
            _usersRoleFilter.Height = ReportControlHeight;
            _usersRoleFilter.Items.Add("All roles");
            foreach (var role in UserAccountRules.Roles)
                _usersRoleFilter.Items.Add(role);
            _usersRoleFilter.SelectedIndex = 0;

            _usersStatusFilter = MakeCombo(150, "Status");
            ApplyReportComboTheme(_usersStatusFilter);
            _usersStatusFilter.Height = ReportControlHeight;
            _usersStatusFilter.Items.Add("All statuses");
            _usersStatusFilter.Items.Add("Active");
            _usersStatusFilter.Items.Add("Inactive");
            _usersStatusFilter.SelectedIndex = 0;

            var add = MakeReportButton("Add user", 110, "AccentButton");
            add.Click += (s, e) => AddUser();
            _usersEditBtn = MakeReportButton("Edit", 90, "GlassButton");
            _usersEditBtn.Click += (s, e) => EditUser(SelectedUserRow());
            _usersResetBtn = MakeReportButton("Reset password", 150, "GlassButton");
            _usersResetBtn.Click += (s, e) => ResetUserPassword(SelectedUserRow());
            _usersToggleBtn = MakeReportButton("Deactivate", 120, "GlassButton");
            _usersToggleBtn.Click += (s, e) => ToggleUserActive(SelectedUserRow());
            var refresh = MakeReportButton("Refresh", 100, "GlassButton");
            refresh.Click += (s, e) =>
            {
                var row = SelectedUserRow();
                LoadUsersData(row == null ? (int?)null : row.UserId);
            };

            wrap.Children.Add(WrapControl(_usersSearch, "Search", new Thickness(0, 0, 12, 8)));
            wrap.Children.Add(WrapControl(_usersRoleFilter, "Role", new Thickness(0, 0, 12, 8)));
            wrap.Children.Add(WrapControl(_usersStatusFilter, "Status", new Thickness(0, 0, 12, 8)));
            wrap.Children.Add(_usersEditBtn);
            wrap.Children.Add(_usersResetBtn);
            wrap.Children.Add(_usersToggleBtn);
            wrap.Children.Add(refresh);
            wrap.Children.Add(add);
            toolbar.Child = wrap;
            root.Children.Add(toolbar);

            double half = ReportSpacing / 2;
            var cards = new UniformGrid { Columns = 4, Margin = new Thickness(-half, half, -half, half) };
            Grid.SetRow(cards, 1);
            _usersMetricTotal = MakeReportMetricValue("0");
            _usersMetricActive = MakeReportMetricValue("0");
            _usersMetricInactive = MakeReportMetricValue("0");
            _usersMetricAdmins = MakeReportMetricValue("0");
            _usersMetricActive.SetResourceReference(TextBlock.ForegroundProperty, "OkFgBrush");
            _usersMetricAdmins.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");
            cards.Children.Add(UserMetricCard("Total accounts", _usersMetricTotal));
            cards.Children.Add(UserMetricCard("Active", _usersMetricActive));
            cards.Children.Add(UserMetricCard("Inactive", _usersMetricInactive));
            cards.Children.Add(UserMetricCard("Active admins", _usersMetricAdmins));
            root.SizeChanged += (s, e) => cards.Columns = e.NewSize.Width < 760 ? 2 : 4;
            root.Children.Add(cards);

            var rowStyle = new Style(typeof(DataGridRow), (Style)FindResource("EmpRowStyle"));
            var inactiveRow = new DataTrigger { Binding = new Binding("IsActive"), Value = false };
            inactiveRow.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("TextMutedBrush")));
            rowStyle.Triggers.Add(inactiveRow);

            _usersGrid = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Single,
                SelectionUnit = DataGridSelectionUnit.FullRow,
                MinHeight = 360,
                MaxHeight = 520,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                GridLinesVisibility = DataGridGridLinesVisibility.None,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                ColumnHeaderHeight = 42,
                MinRowHeight = 54,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                CanUserReorderColumns = false,
                RowStyle = rowStyle,
                CellStyle = new Style(typeof(DataGridCell), (Style)FindResource(typeof(DataGridCell)))
            };

            _usersGrid.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            _usersGrid.SetResourceReference(DataGrid.RowBackgroundProperty, "GridRowBgBrush");
            _usersGrid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "GridRowAltBgBrush");

            var textStyle = MakeReportWrapTextStyle();
            _usersGrid.Columns.Add(MakeUserAccountColumn());
            _usersGrid.Columns.Add(MakeUserTextColumn("USERNAME", "Username", "Username",
                new DataGridLength(1, DataGridLengthUnitType.Star), 120, textStyle));
            _usersGrid.Columns.Add(MakeUserRoleColumn());
            _usersGrid.Columns.Add(MakeUserTextColumn("LAST LOGIN", "LastLoginText", "LastLogin",
                new DataGridLength(190), 150, textStyle));
            _usersGrid.Columns.Add(MakeUserTextColumn("CREATED", "CreatedText", "CreatedAt",
                new DataGridLength(130), 110, textStyle));
            _usersGrid.Columns.Add(MakeUserStatusColumn());

            _usersGrid.SelectionChanged += (s, e) => UpdateUsersButtons();
            _usersGrid.MouseDoubleClick += UsersGrid_MouseDoubleClick;

            _usersEmptyState = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _usersEmptyState.Children.Add(new TextBlock
            {
                Text = "No matching accounts",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            ((TextBlock)_usersEmptyState.Children[0]).SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            _usersEmptyState.Children.Add(new TextBlock
            {
                Text = "Try a different search or filter.",
                FontSize = 12,
                Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            ((TextBlock)_usersEmptyState.Children[1]).SetResourceReference(TextBlock.ForegroundProperty, "TextSubtleBrush");

            var gridHost = new Grid();
            gridHost.Children.Add(_usersGrid);
            gridHost.Children.Add(_usersEmptyState);
            var gridCard = new ContentControl
            {
                Style = (Style)FindResource("TableCard"),
                Content = gridHost
            };
            Grid.SetRow(gridCard, 2);
            root.Children.Add(gridCard);

            _usersStatusBar = new TextBlock
            {
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 12, 0, 0)
            };
            _usersStatusBar.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            Grid.SetRow(_usersStatusBar, 3);
            root.Children.Add(_usersStatusBar);

            UsersHost.Children.Add(root);

            _usersSearch.TextChanged += (s, e) => ApplyUserFilters(null);
            _usersRoleFilter.SelectionChanged += (s, e) => ApplyUserFilters(null);
            _usersStatusFilter.SelectionChanged += (s, e) => ApplyUserFilters(null);
        }

        private static DataGridTextColumn MakeUserTextColumn(string header, string path, string sortPath,
                                                             DataGridLength width, double minWidth, Style elementStyle)
        {
            return new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding(path),
                SortMemberPath = sortPath,
                Width = width,
                MinWidth = minWidth,
                ElementStyle = elementStyle
            };
        }

        private static Border UserMetricCard(string title, TextBlock value)
        {
            var card = MakeReportMetricCard(title, value);
            card.SetResourceReference(StyleProperty, "StatCardStyle");
            card.Margin = new Thickness(ReportSpacing / 2);
            card.Padding = new Thickness(20, 14, 20, 14);
            var label = ((StackPanel)card.Child).Children[0] as TextBlock;
            if (label != null) label.FontSize = 12;
            value.FontSize = 26;
            return card;
        }

        private const string UserXmlns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

        private static DataGridTemplateColumn MakeUserAccountColumn()
        {
            return new DataGridTemplateColumn
            {
                Header = "ACCOUNT",
                SortMemberPath = "EmployeeName",
                Width = new DataGridLength(1.6, DataGridLengthUnitType.Star),
                MinWidth = 200,
                CellTemplate = (DataTemplate)System.Windows.Markup.XamlReader.Parse(
                    "<DataTemplate " + UserXmlns + "><StackPanel Orientation=\"Horizontal\" VerticalAlignment=\"Center\">" +
                    "<Border Width=\"32\" Height=\"32\" CornerRadius=\"10\" Margin=\"0,0,12,0\" Background=\"{DynamicResource DangerBgBrush}\" BorderBrush=\"{DynamicResource LineBrush}\" BorderThickness=\"1\">" +
                    "<TextBlock Text=\"{Binding Initials}\" FontSize=\"11\" FontWeight=\"Bold\" Foreground=\"{DynamicResource AccentTextBrush}\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\"/></Border>" +
                    "<StackPanel VerticalAlignment=\"Center\"><TextBlock Text=\"{Binding DisplayName}\" FontSize=\"13\" FontWeight=\"SemiBold\" Foreground=\"{DynamicResource TextPrimaryBrush}\" TextTrimming=\"CharacterEllipsis\"/>" +
                    "<TextBlock Text=\"{Binding EmployeeSubtitle}\" FontSize=\"11\" Foreground=\"{DynamicResource TextMutedBrush}\"/></StackPanel>" +
                    "</StackPanel></DataTemplate>")
            };
        }

        private static DataGridTemplateColumn MakeUserRoleColumn()
        {
            string trigger = "<DataTrigger Binding=\"{{Binding Role}}\" Value=\"{0}\"><Setter TargetName=\"Pill\" Property=\"Background\" Value=\"{{DynamicResource {1}}}\"/><Setter TargetName=\"Label\" Property=\"Foreground\" Value=\"{{DynamicResource {2}}}\"/></DataTrigger>";
            return new DataGridTemplateColumn
            {
                Header = "ROLE",
                SortMemberPath = "Role",
                Width = new DataGridLength(120),
                MinWidth = 100,
                CellTemplate = (DataTemplate)System.Windows.Markup.XamlReader.Parse(
                    "<DataTemplate " + UserXmlns + "><Border x:Name=\"Pill\" CornerRadius=\"10\" Padding=\"10,3\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Center\" Background=\"{DynamicResource HoverBrush}\">" +
                    "<TextBlock x:Name=\"Label\" Text=\"{Binding Role}\" FontSize=\"11\" FontWeight=\"SemiBold\" Foreground=\"{DynamicResource TextMutedBrush}\"/></Border>" +
                    "<DataTemplate.Triggers>" +
                    string.Format(trigger, "Admin", "DangerBgBrush", "AccentTextBrush") +
                    string.Format(trigger, "HR", "InfoBgBrush", "InfoFgBrush") +
                    string.Format(trigger, "Manager", "OkBgBrush", "OkFgBrush") +
                    string.Format(trigger, "Payroll", "WarnBgBrush", "WarnFgBrush") +
                    "</DataTemplate.Triggers></DataTemplate>")
            };
        }

        private static DataGridTemplateColumn MakeUserStatusColumn()
        {
            var badgeStyle = new Style(typeof(Border));
            badgeStyle.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("OkBgBrush")));
            var inactiveBadge = new DataTrigger { Binding = new Binding("IsActive"), Value = false };
            inactiveBadge.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("DangerBgBrush")));
            badgeStyle.Triggers.Add(inactiveBadge);

            var labelStyle = new Style(typeof(TextBlock));
            labelStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("OkFgBrush")));
            var inactiveLabel = new DataTrigger { Binding = new Binding("IsActive"), Value = false };
            inactiveLabel.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("AccentTextBrush")));
            labelStyle.Triggers.Add(inactiveLabel);

            var label = new FrameworkElementFactory(typeof(TextBlock));
            label.SetBinding(TextBlock.TextProperty, new Binding("StatusText"));
            label.SetValue(FrameworkElement.StyleProperty, labelStyle);
            label.SetValue(TextBlock.FontSizeProperty, 11.0);
            label.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);

            var badge = new FrameworkElementFactory(typeof(Border));
            badge.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            badge.SetValue(Border.PaddingProperty, new Thickness(10, 3, 10, 3));
            badge.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            badge.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            badge.SetValue(FrameworkElement.StyleProperty, badgeStyle);
            badge.AppendChild(label);

            return new DataGridTemplateColumn
            {
                Header = "STATUS",
                SortMemberPath = "StatusText",
                Width = new DataGridLength(110),
                MinWidth = 100,
                CellTemplate = new DataTemplate { VisualTree = badge }
            };
        }

        private void LoadUsersData(int? selectUserId)
        {
            try
            {
                _userRows = UserAccounts.GetUsers();
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not load user accounts.", "Failed to load user accounts", ex);
                return;
            }

            int active = _userRows.Count(r => r.IsActive);
            _usersMetricTotal.Text = _userRows.Count.ToString();
            _usersMetricActive.Text = active.ToString();
            _usersMetricInactive.Text = (_userRows.Count - active).ToString();
            _usersMetricAdmins.Text = _userRows.Count(r => r.IsActive && UserAccountRules.IsAdmin(r.Role)).ToString();

            ApplyUserFilters(selectUserId);
        }

        private void ApplyUserFilters(int? selectUserId)
        {
            if (_usersGrid == null) return;

            var current = SelectedUserRow();
            int? keep = selectUserId ?? (current == null ? (int?)null : current.UserId);

            string role = _usersRoleFilter.SelectedIndex > 0 ? _usersRoleFilter.SelectedItem as string : null;
            string status = _usersStatusFilter.SelectedIndex > 0 ? _usersStatusFilter.SelectedItem as string : null;
            var shown = UserAccountRules.Filter(_userRows, _usersSearch.Text, role, status);

            _usersGrid.ItemsSource = shown;
            if (keep.HasValue)
                _usersGrid.SelectedItem = shown.FirstOrDefault(r => r.UserId == keep.Value);

            _usersEmptyState.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            string text = shown.Count + " of " + _userRows.Count + (_userRows.Count == 1 ? " account" : " accounts")
                          + ". Double-click an account to edit it.";
            if (_usersNotice.Length > 0) text += "  " + _usersNotice;
            _usersNotice = "";
            _usersStatusBar.Text = text;

            UpdateUsersButtons();
        }

        private UserAccountRow SelectedUserRow()
        {
            return _usersGrid == null ? null : _usersGrid.SelectedItem as UserAccountRow;
        }

        private void UpdateUsersButtons()
        {
            if (_usersEditBtn == null) return;

            var row = SelectedUserRow();
            bool hasRow = row != null;
            bool isSelf = hasRow && row.UserId == DatabaseHelper.CurrentUserId;

            _usersEditBtn.IsEnabled = hasRow;
            _usersResetBtn.IsEnabled = hasRow;
            _usersToggleBtn.Content = hasRow && !row.IsActive ? "Activate" : "Deactivate";
            _usersToggleBtn.IsEnabled = hasRow && !isSelf;
            _usersToggleBtn.ToolTip = isSelf ? "You can't deactivate your own account." : null;
        }

        private void UsersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            if (source == null) return;
            var container = ItemsControl.ContainerFromElement(_usersGrid, source) as DataGridRow;
            var row = container == null ? null : container.Item as UserAccountRow;
            if (row != null) EditUser(row);
        }

        private void AddUser()
        {
            var dialog = new UserAccountWindow(this, null);
            if (dialog.ShowDialog() != true) return;
            _usersNotice = "Account created.";
            LoadUsersData(dialog.SavedUserId);
        }

        private void EditUser(UserAccountRow row)
        {
            if (row == null) return;
            var dialog = new UserAccountWindow(this, row);
            if (dialog.ShowDialog() != true) return;
            _usersNotice = "Account updated.";
            LoadUsersData(row.UserId);
        }

        private void ResetUserPassword(UserAccountRow row)
        {
            if (row == null) return;
            var dialog = new UserPasswordWindow(this, row);
            if (dialog.ShowDialog() != true) return;
            _usersNotice = "Password reset for " + row.Username + ".";
            LoadUsersData(row.UserId);
        }

        private void ToggleUserActive(UserAccountRow row)
        {
            if (row == null) return;

            bool activate = !row.IsActive;
            string question = activate
                ? "Activate '" + row.Username + "'? They will be able to sign in again."
                : "Deactivate '" + row.Username + "'? They will no longer be able to sign in.";
            var answer = MessageBox.Show(this, question, activate ? "Activate account" : "Deactivate account",
                                         MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            try
            {
                UserAccounts.SetActive(row.UserId, activate);
                _usersNotice = (activate ? "Activated " : "Deactivated ") + row.Username + ".";
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(this, ex.Message, "User Accounts", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(this, ex.Message, "User Accounts", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not change the account status.", "Failed to change account status", ex);
            }

            LoadUsersData(row.UserId);
        }
    }
}
