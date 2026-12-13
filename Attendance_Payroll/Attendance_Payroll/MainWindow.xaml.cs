using MySql.Data.MySqlClient;
using System;
using Attendance.Shared;
using System.Collections.Generic;
using System.Reflection;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.Win32;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Attendance_Payroll
{
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _clockTimer;

        // â”€â”€ Employee module state â”€â”€
        private bool _isEditMode = false;
        private EmployeeInfo _selectedEmployee = null;

        // â”€â”€ Attendance module state â”€â”€
        private AttendanceLog _selectedLog = null;
        private AttendanceLog _editingLog = null;
        private bool _attIsEditMode = false;

        // â”€â”€ Attendance session (Start Attendance) â”€â”€
        private IFingerprintService _fingerprintService;
        private CancellationTokenSource _scanCts;
        private bool _sessionRunning = false;   // scanner loop is active
        private bool _overlayOpen = false;    // overlay is visible
        private readonly ObservableCollection<AttendanceLog> _liveLog
            = new ObservableCollection<AttendanceLog>();

        // â”€â”€ Fix #5: per-employee scan cooldown (prevents Clock In/Out loop) â”€â”€
        private readonly Dictionary<string, DateTime> _lastScanTime
            = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private const int ScanCooldownSeconds = 5;

        // â”€â”€ Fix #1: multi-scan registration state (5 required scans) â”€â”€
        private const int RequiredScans = 5;
        private int _regScansDone = 0;
        private List<byte[]> _regScanSamples;
        private CancellationTokenSource _regCts;
        private string _regTargetEmployeeId;
        private bool _regInProgress = false;

        // â”€â”€ Attendance form mode â”€â”€
        private enum AttFormMode { None, ManualAttendance, FingerprintRegistration }

        // â”€â”€ Payroll module â€” control references (built programmatically) â”€â”€
        private ComboBox _payEmpCombo;
        private ComboBox _payPeriodCombo;
        private TextBox _payAllowance;
        private TextBox _payBonus;
        private TextBox _payCashAdv;
        private TextBox _payLoanDed;
        private Button _payProcessBtn;
        private Button _payExportBtn;
        private DataGrid _payResultGrid;
        private TextBlock _payStatusBar;
        private TextBlock _payLblGross;
        private TextBlock _payLblDed;
        private TextBlock _payLblNet;
        private TextBlock _payLblDays;
        private bool _payPanelBuilt = false;

        // Reports module state
        private bool _reportsPanelBuilt = false;
        private bool _reportsDatesInitialized = false;
        private DatePicker _repDateFrom;
        private DatePicker _repDateTo;
        private ComboBox _repTypeCombo;
        private DataGrid _repGrid;
        private TextBlock _repStatusBar;
        private TextBlock _repMetricEmployees;
        private TextBlock _repMetricAttendance;
        private TextBlock _repMetricPayroll;
        private TextBlock _repMetricLeaves;
        private ReportTable _currentReport = new ReportTable();
        private const string PayrollRangeSql = "FROM payroll_calculations pc LEFT JOIN payroll_periods pp ON pp.period_id = pc.period_id WHERE (pp.start_date IS NULL OR pp.start_date <= @to) AND (pp.end_date IS NULL OR pp.end_date >= @from)";
        private string _repNotice;
        private StackPanel _repEmptyState;

        // â”€â”€ Settings module state â”€â”€
        private bool _themeToggleReady = false;
        private bool _settingsDatesInitialized = false;
        private bool _actLogTypesLoaded = false;
        private ActivityLogEntry _selectedActivityLog;

        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        //  Constructor
        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        public MainWindow()
        {
            InitializeComponent();
            WindowChromeSupport.Attach(this);
            TrySetIcon();

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += (s, e) =>
                TopBarClock.Text = DateTime.Now.ToString("ddd, MMM d  -  hh:mm:ss tt");
            _clockTimer.Start();

            LiveLogList.ItemsSource = _liveLog;
            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
        }

        private void TrySetIcon()
        {
            try
            {
                var uri = new Uri("pack://application:,,,/TTP.png");
                this.Icon = new System.Windows.Media.Imaging.BitmapImage(uri);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load main window icon", ex);
            }
        }

        private static TextBlock FindFirstTextBlock(DependencyObject root)
        {
            if (root == null) return null;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                var textBlock = child as TextBlock ?? FindFirstTextBlock(child);
                if (textBlock != null) return textBlock;
            }

            return null;
        }

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  Allow dragging the borderless window
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private void TopBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                this.DragMove();
        }

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  Window loaded
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            string fullName = DatabaseHelper.CurrentFullName ?? DatabaseHelper.CurrentUsername ?? "User";
            string role = DatabaseHelper.CurrentUserRole ?? "User";

            SidebarUsername.Text = fullName;
            SidebarRole.Text = role;
            TopBarInitials.Text = InitialsOf(fullName);

            string hour = DateTime.Now.Hour < 12 ? "Good morning" :
                          DateTime.Now.Hour < 17 ? "Good afternoon" : "Good evening";
            GreetingText.Text = $"{hour}, {fullName}!";
            SubGreeting.Text = $"Today is {DateTime.Now:dddd, MMMM d, yyyy}  -  {role} Portal";

            SyncThemeToggle();
            UpdateThemeLabels();
            _themeToggleReady = true;

            LoadDashboardStats();
        }

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  Dashboard stats
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private void LoadDashboardStats()
        {
            try
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    StatEmployees.Text = QueryScalar(conn, "SELECT COUNT(*) FROM employee_infos WHERE is_active = 1").ToString();
                    StatPresent.Text = QueryScalar(conn, "SELECT COUNT(DISTINCT employee_id) FROM attendance_logs WHERE log_type='IN' AND DATE(log_time)=CURDATE()").ToString();
                    StatLeave.Text = QueryScalar(conn, "SELECT COUNT(*) FROM leave_applications WHERE status='Pending'").ToString();
                    StatUsers.Text = QueryScalar(conn, "SELECT COUNT(*) FROM system_users WHERE is_active = 1").ToString();
                }

                LoadDashboardInsights();

                var activities = DatabaseHelper.GetActivityLogs(limit: 8)
                    .Select(l => new ActivityEntry
                    {
                        ActivityType = l.ActivityType,
                        Icon = ActivityIconFor(l.ActivityType),
                        Description = l.Description,
                        TimeStr = l.ActivityTime.ToString("MMM d  hh:mm tt")
                    })
                    .ToList();
                RecentActivityList.ItemsSource = activities;
                LoadDashboardCharts();
            }
            catch (Exception ex)
            {
                Logger.Error("Dashboard refresh failed", ex);
                try { StatEmployees.Text = "-"; } catch { /* best-effort label fallback; the original error is logged above */ }
                try { StatPresent.Text = "-"; } catch { /* best-effort label fallback; the original error is logged above */ }
                try { StatLeave.Text = "-"; } catch { /* best-effort label fallback; the original error is logged above */ }
                try { StatUsers.Text = "-"; } catch { /* best-effort label fallback; the original error is logged above */ }
                try { SubGreeting.Text += $"  (DB: {ex.Message})"; } catch { /* best-effort label fallback; the original error is logged above */ }
            }
        }

        private static int QueryScalar(MySqlConnection conn, string sql)
        {
            using (var cmd = new MySqlCommand(sql, conn))
                return Convert.ToInt32(cmd.ExecuteScalar());
        }

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  Navigation
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private static string InitialsOf(string name)
        {
            var parts = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            string first = parts[0].Substring(0, 1);
            string last = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1) : "";
            return (first + last).ToUpperInvariant();
        }

        private void SettingsShortcut_Click(object sender, RoutedEventArgs e)
        {
            switch ((sender as Button)?.Tag as string)
            {
                case "Payroll": tabSettingsPayroll.IsChecked = true; break;
                case "Holidays": tabSettingsHolidays.IsChecked = true; break;
                case "Activity": tabSettingsActivity.IsChecked = true; break;
            }
        }

        private void QuickActions_Click(object sender, RoutedEventArgs e)
        {
            QuickActionsPopup.IsOpen = !QuickActionsPopup.IsOpen;
        }

        private void QuickAction_Click(object sender, RoutedEventArgs e)
        {
            QuickActionsPopup.IsOpen = false;
            string action = (sender as Button)?.Tag as string;
            try
            {
                switch (action)
                {
                    case "AddEmployee":
                        NavigateTo("Employees");
                        BtnAddEmployee_Click(btnAddEmp, new RoutedEventArgs());
                        break;
                    case "ManualAttendance":
                        NavigateTo("Attendance");
                        BtnManualAttendance_Click(btnManualAtt, new RoutedEventArgs());
                        break;
                    case "Payroll":
                        NavigateTo("Payroll");
                        break;
                    case "LeaveRequest":
                        NavigateTo("Leave");
                        OpenLeaveForm(LeaveFormMode.New, null);
                        break;
                    case "Reports":
                        NavigateTo("Reports");
                        break;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Quick action failed: " + action, ex);
            }
        }

        private void NavButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn) NavigateTo(btn.Tag?.ToString());
        }

        private void NavigateTo(string page)
        {
            if (string.IsNullOrEmpty(page)) return;

            var def = (Style)FindResource("NavButtonStyle");
            var active = (Style)FindResource("NavButtonActiveStyle");
            btnDashboard.Style = def;
            btnEmployees.Style = def;
            btnAttendance.Style = def;
            btnPayroll.Style = def;
            btnLeave.Style = def;
            btnReports.Style = def;
            btnSettings.Style = def;
            btnUsers.Style = def;

            DashboardPanel.Visibility = Visibility.Collapsed;
            EmployeePanel.Visibility = Visibility.Collapsed;
            AttendancePanel.Visibility = Visibility.Collapsed;
            PayrollPanel.Visibility = Visibility.Collapsed;
            LeavePanel.Visibility = Visibility.Collapsed;
            ReportsPanel.Visibility = Visibility.Collapsed;
            UsersPanel.Visibility = Visibility.Collapsed;
            SettingsPanel.Visibility = Visibility.Collapsed;
            PlaceholderPanel.Visibility = Visibility.Collapsed;

            if (page != "Settings")
                CloseActivityLogForm();

            switch (page)
            {
                case "Dashboard":
                    btnDashboard.Style = active;
                    PageTitle.Text = "Dashboard";
                    DashboardPanel.Visibility = Visibility.Visible;
                    LoadDashboardStats();
                    break;

                case "Employees":
                    btnEmployees.Style = active;
                    PageTitle.Text = "Employees";
                    EmployeePanel.Visibility = Visibility.Visible;
                    CloseEmployeeForm();
                    LoadEmployees();
                    break;

                case "Attendance":
                    btnAttendance.Style = active;
                    PageTitle.Text = "Attendance";
                    AttendancePanel.Visibility = Visibility.Visible;
                    CloseAttForm();
                    LoadAttendanceLogs();
                    LoadAttendanceStats();
                    break;

                case "Payroll":
                    btnPayroll.Style = active;
                    PageTitle.Text = "Payroll";
                    PayrollPanel.Visibility = Visibility.Visible;
                    LoadPayrollPanel();
                    break;

                case "Leave":
                    btnLeave.Style = active;
                    PageTitle.Text = "Leave";
                    LeavePanel.Visibility = Visibility.Visible;
                    LoadLeavePanel();
                    break;

                case "Reports":
                    btnReports.Style = active;
                    PageTitle.Text = "Reports";
                    ReportsPanel.Visibility = Visibility.Visible;
                    LoadReportsPanel();
                    break;

                case "Settings":
                    btnSettings.Style = active;
                    PageTitle.Text = "Settings";
                    SettingsPanel.Visibility = Visibility.Visible;
                    LoadSettingsPanel();
                    DatabaseHelper.LogActivity("Settings View", "Opened system settings.");
                    break;

                case "Users":
                    btnUsers.Style = active;
                    PageTitle.Text = "User Accounts";
                    UsersPanel.Visibility = Visibility.Visible;
                    LoadUsersPanel();
                    break;
            }
        }

        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        //  SETTINGS MODULE
        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

        private void LoadReportsPanel()
        {
            if (!_reportsPanelBuilt)
            {
                BuildReportsPanelUI();
                _reportsPanelBuilt = true;
            }

            if (!_reportsDatesInitialized)
            {
                _repChipSync = true;
                _repDateTo.SelectedDate = DateTime.Today;
                _repDateFrom.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                _repChipSync = false;
                _reportsDatesInitialized = true;
            }

            LoadReportsData();
            DatabaseHelper.LogActivity("Reports View", "Opened reports panel.");
        }

        private void BuildReportsPanelUI()
        {
            ReportsHost.Children.Clear();

            var root = new Grid();
            for (int i = 0; i < 6; i++)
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

            _repTypeCombo = MakeCombo(210, "Report Type");
            foreach (var type in ReportTypes)
                _repTypeCombo.Items.Add(type);
            _repTypeCombo.SelectedIndex = 0;
            _repTypeCombo.SelectionChanged += (s, e) => { if (_reportsPanelBuilt) LoadReportsData(); };

            _repDateFrom = new DatePicker { Width = 150, Height = ReportControlHeight, SelectedDateFormat = DatePickerFormat.Short };
            _repDateTo = new DatePicker { Width = 150, Height = ReportControlHeight, SelectedDateFormat = DatePickerFormat.Short };
            RoundReportControl(_repDateFrom);
            RoundReportControl(_repDateTo);
            _repDateFrom.SelectedDateChanged += (s, e) => { if (_reportsPanelBuilt && !_repChipSync) { MarkReportRangeCustom(); LoadReportsData(); } };
            _repDateTo.SelectedDateChanged += (s, e) => { if (_reportsPanelBuilt && !_repChipSync) { MarkReportRangeCustom(); LoadReportsData(); } };

            var refresh = MakeReportButton("Refresh", 110, "GlassButton");
            refresh.Click += (s, e) => LoadReportsData();
            var export = MakeReportButton("Export", 110, "AccentButton");
            export.Click += ExportCurrentReport_Click;

            var stack = new StackPanel();
            var chipRow = BuildReportTypeChips();
            ((FrameworkElement)chipRow).Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(chipRow);
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            wrap.Children.Add(BuildReportRangeChips());
            wrap.Children.Add(WrapControl(_repDateFrom, "From", new Thickness(0, 0, 12, 8)));
            wrap.Children.Add(WrapControl(_repDateTo, "To", new Thickness(0, 0, 12, 8)));
            wrap.Children.Add(refresh);
            wrap.Children.Add(export);
            stack.Children.Add(wrap);
            toolbar.Child = stack;
            root.Children.Add(toolbar);

            var cards = BuildReportCards();
            Grid.SetRow(cards, 1);
            root.SizeChanged += (s, e) => ((UniformGrid)cards).Columns = e.NewSize.Width < 760 ? 2 : 4;
            root.Children.Add(cards);

            var charts = BuildReportChartsRow();
            Grid.SetRow(charts, 2);
            root.Children.Add(charts);

            _repGrid = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                MinHeight = 360,
                MaxHeight = 520,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                GridLinesVisibility = DataGridGridLinesVisibility.None,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                ColumnHeaderHeight = 42,
                MinRowHeight = 44,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                CanUserReorderColumns = false,
                RowStyle = MakeReportRowStyle()
            };
            _repGrid.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            _repGrid.SetResourceReference(DataGrid.RowBackgroundProperty, "GridRowBgBrush");
            _repGrid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "GridRowAltBgBrush");
            _repGrid.Sorting += ReportGrid_Sorting;
            _repGrid.MouseDoubleClick += ReportGrid_MouseDoubleClick;
            var reportCellStyle = new Style(typeof(DataGridCell), (Style)FindResource(typeof(DataGridCell)));
            _repGrid.CellStyle = reportCellStyle;
            _repAlertCellStyle = new Style(typeof(DataGridCell), reportCellStyle);
            var alertTrigger = new DataTrigger { Binding = new Binding("IsAlert"), Value = true };
            alertTrigger.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("AccentTextBrush")));
            alertTrigger.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
            _repAlertCellStyle.Triggers.Add(alertTrigger);
            var totalTrigger = new DataTrigger { Binding = new Binding("IsTotal"), Value = true };
            totalTrigger.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
            reportCellStyle.Triggers.Add(totalTrigger);
            _repEmptyState = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _repEmptyState.Children.Add(new TextBlock
            {
                Text = "No data for this period",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = ThemeManager.GetBrush("TextPrimaryBrush")
            });
            _repEmptyState.Children.Add(new TextBlock
            {
                Text = "Try a wider date range or a different report type.",
                FontSize = 12,
                Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = ThemeManager.GetBrush("TextSubtleBrush")
            });

            var gridHost = new Grid();
            gridHost.Children.Add(_repGrid);
            gridHost.Children.Add(_repEmptyState);
            var gridCard = new ContentControl
            {
                Style = (Style)FindResource("TableCard"),
                Content = gridHost,
                Margin = new Thickness(0, ReportSpacing, 0, 0)
            };
            Grid.SetRow(gridCard, 3);
            root.Children.Add(gridCard);

            _repStatusBar = new TextBlock
            {
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 12, 0, 0)
            };
            _repStatusBar.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            Grid.SetRow(_repStatusBar, 4);
            root.Children.Add(_repStatusBar);

            ReportsHost.Children.Add(root);
        }

        private const double ReportCardRadius = 14;
        private const double ReportControlRadius = 10;
        private const double ReportControlHeight = 38;
        private const double ReportSpacing = 16;
        private Style _repAlertCellStyle;

        private Button MakeReportButton(string text, double width, string styleKey)
        {
            var btn = new Button
            {
                Content = text,
                Width = width,
                Style = (Style)FindResource(styleKey),
                Height = ReportControlHeight,
                Margin = new Thickness(0, 0, 8, 8),
                Padding = new Thickness(14, 0, 14, 0),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            RoundReportControl(btn);
            return btn;
        }

        private static void RoundReportControl(Control control)
        {
            control.Loaded += (s, e) =>
            {
                control.ApplyTemplate();
                if (control.Template == null) return;
                bool isDate = control is DatePicker;
                var outer = control.Template.FindName(isDate ? "Bd" : "Root", control) as Border;
                if (outer != null) outer.CornerRadius = new CornerRadius(ReportControlRadius);
                var inner = control.Template.FindName(isDate ? "Hv" : "HoverLayer", control) as Border;
                if (inner != null)
                    inner.CornerRadius = isDate
                        ? new CornerRadius(0, ReportControlRadius - 1, ReportControlRadius - 1, 0)
                        : new CornerRadius(ReportControlRadius - 1);
            };
        }

        private static TextBlock MakeReportMetricValue(string text)
        {
            var value = new TextBlock
            {
                Text = text,
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 4, 0, 0)
            };
            value.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            return value;
        }

        private static Border MakeReportMetricCard(string title, TextBlock valueBlock)
        {
            var label = new TextBlock
            {
                Text = title,
                FontSize = 10,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = title
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            var sp = new StackPanel();
            sp.Children.Add(label);
            sp.Children.Add(valueBlock);

            var card = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(ReportCardRadius),
                Margin = new Thickness(ReportSpacing / 2),
                Padding = new Thickness(16, 12, 16, 12),
                Child = sp
            };
            card.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            return card;
        }

        private Style MakeReportRowStyle()
        {
            var rowStyle = new Style(typeof(DataGridRow), (Style)FindResource("EmpRowStyle"));
            var alertRow = new DataTrigger { Binding = new Binding("IsAlert"), Value = true };
            alertRow.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("DangerBgBrush")));
            rowStyle.Triggers.Add(alertRow);
            return rowStyle;
        }

        private static int ReportAlertColumn(ReportTable report)
        {
            for (int i = 0; i < report.Columns.Count; i++)
                if (string.Equals(report.Columns[i].Header, "Value", StringComparison.OrdinalIgnoreCase)) return i;
            for (int i = 0; i < report.Columns.Count; i++)
                if (report.Columns[i].Header.IndexOf("Net Pay", StringComparison.OrdinalIgnoreCase) >= 0) return i;
            for (int i = report.Columns.Count - 1; i >= 0; i--)
                if (report.Columns[i].IsNumeric) return i;
            return -1;
        }

        private Style MakeReportWrapTextStyle()
        {
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
            style.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 8, 0, 8)));
            style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,
                new Binding("Text") { RelativeSource = RelativeSource.Self }));
            return style;
        }

        private static void ApplyReportInputTheme(Control control)
        {
            control.Background = ThemeManager.GetBrush("InputBgBrush");
            control.Foreground = ThemeManager.GetBrush("TextPrimaryBrush");
            control.BorderBrush = ThemeManager.GetBrush("BorderLightBrush");

            var datePicker = control as DatePicker;
            if (datePicker != null)
            {
                var textBoxStyle = new Style(typeof(DatePickerTextBox));
                textBoxStyle.Setters.Add(new Setter(Control.BackgroundProperty, ThemeManager.GetBrush("InputBgBrush")));
                textBoxStyle.Setters.Add(new Setter(Control.ForegroundProperty, ThemeManager.GetBrush("TextPrimaryBrush")));
                textBoxStyle.Setters.Add(new Setter(Control.BorderBrushProperty, ThemeManager.GetBrush("BorderLightBrush")));
                datePicker.Resources[typeof(DatePickerTextBox)] = textBoxStyle;
            }
        }

        private static void ApplyReportComboTheme(ComboBox combo)
        {
            combo.Background = ThemeManager.GetBrush("InputBgBrush");
            combo.Foreground = ThemeManager.GetBrush("TextPrimaryBrush");
            combo.BorderBrush = ThemeManager.GetBrush("BorderLightBrush");
            combo.Template = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                 xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
                 TargetType=""{x:Type ComboBox}"">
    <Grid>
        <ToggleButton Focusable=""False""
                      ClickMode=""Press""
                      IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"">
            <ToggleButton.Template>
                <ControlTemplate TargetType=""ToggleButton"">
                    <Border Background=""{DynamicResource InputBgBrush}""
                            BorderBrush=""{DynamicResource BorderLightBrush}""
                            BorderThickness=""1""
                            CornerRadius=""10"">
                        <Grid>
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width=""*""/>
                                <ColumnDefinition Width=""32""/>
                            </Grid.ColumnDefinitions>
                            <TextBlock Text=""{Binding SelectionBoxItem, RelativeSource={RelativeSource AncestorType=ComboBox}}""
                                       Foreground=""{DynamicResource TextPrimaryBrush}""
                                       VerticalAlignment=""Center""
                                       Margin=""10,0,4,0""/>
                            <Path Grid.Column=""1""
                                  Data=""M 0 0 L 4 4 L 8 0 Z""
                                  Fill=""{DynamicResource TextPrimaryBrush}""
                                  Width=""8""
                                  Height=""4""
                                  HorizontalAlignment=""Center""
                                  VerticalAlignment=""Center""/>
                        </Grid>
                    </Border>
                </ControlTemplate>
            </ToggleButton.Template>
        </ToggleButton>
        <Popup x:Name=""PART_Popup""
               Placement=""Bottom""
               AllowsTransparency=""True""
               Focusable=""False""
               IsOpen=""{TemplateBinding IsDropDownOpen}"">
            <Border Background=""{DynamicResource PopupBgBrush}""
                    BorderBrush=""{DynamicResource BorderLightBrush}""
                    BorderThickness=""1""
                    CornerRadius=""10""
                    Padding=""4""
                    MinWidth=""{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}"">
                <ScrollViewer MaxHeight=""220"">
                    <ItemsPresenter/>
                </ScrollViewer>
            </Border>
        </Popup>
    </Grid>
</ControlTemplate>");
            combo.Resources[SystemColors.WindowBrushKey] = ThemeManager.GetBrush("InputBgBrush");
            combo.Resources[SystemColors.ControlBrushKey] = ThemeManager.GetBrush("InputBgBrush");
            combo.Resources[SystemColors.HighlightBrushKey] = new SolidColorBrush(Color.FromRgb(0xCC, 0x1C, 0x1C));
            combo.Resources[SystemColors.HighlightTextBrushKey] = Brushes.White;

            var itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, ThemeManager.GetBrush("InputBgBrush")));
            itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, ThemeManager.GetBrush("TextPrimaryBrush")));
            itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 7, 10, 7)));
            combo.ItemContainerStyle = itemStyle;

            var template = new DataTemplate();
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding("."));
            text.SetValue(TextBlock.ForegroundProperty, ThemeManager.GetBrush("TextPrimaryBrush"));
            text.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            template.VisualTree = text;
            combo.ItemTemplate = template;
        }

        private void LoadReportsData()
        {
            if (_repGrid == null) return;

            DateTime from = _repDateFrom.SelectedDate ?? DateTime.Today.AddDays(-30);
            DateTime to = _repDateTo.SelectedDate ?? DateTime.Today;
            if (to < from)
            {
                _repStatusBar.Text = "The report end date must be after the start date.";
                return;
            }

            string reportType = _repTypeCombo.SelectedItem?.ToString() ?? "Overview";
            _repNotice = null;
            try
            {
                var report = BuildReport(reportType, from, to);
                report.FileName = $"Report - {reportType} - {from:yyyy-MM-dd} to {to:yyyy-MM-dd}.csv";
                ShowReport(report);
                LoadReportVisuals(reportType, from, to, report);
                int count = _currentReport.DataRowCount;
                _repStatusBar.Text = $"{reportType} report: {count} row{(count == 1 ? "" : "s")} for {from:MMM d, yyyy} - {to:MMM d, yyyy}. Payroll figures use pay periods that overlap these dates." + (string.IsNullOrEmpty(_repNotice) ? "" : " " + _repNotice);
            }
            catch (Exception ex)
            {
                ShowReport(new ReportTable());
                _repStatusBar.Text = "Error loading report: " + ex.Message;
            }
        }

        private void ShowReport(ReportTable report)
        {
            _currentReport = report;
            _repGrid.ItemsSource = null;
            _repGrid.Columns.Clear();
            int alertColumn = ReportAlertColumn(report);
            for (int i = 0; i < report.Columns.Count; i++)
            {
                var column = report.Columns[i];
                bool wraps = column.Width <= 0 && !column.IsNumeric;
                var gridColumn = new DataGridTextColumn
                {
                    Header = column.Header.ToUpperInvariant(),
                    Binding = new Binding($"Cells[{i}]"),
                    SortMemberPath = $"Cells[{i}]",
                    Width = column.Width > 0 ? new DataGridLength(column.Width) : new DataGridLength(1, DataGridLengthUnitType.Star),
                    MinWidth = wraps ? 200 : 90,
                    ElementStyle = wraps ? MakeReportWrapTextStyle() : (Style)FindResource(column.IsNumeric ? "EmpCellTextRight" : "EmpCellText")
                };
                if (i == alertColumn && _repAlertCellStyle != null)
                    gridColumn.CellStyle = _repAlertCellStyle;
                if (column.IsNumeric)
                    gridColumn.HeaderStyle = (Style)FindResource("EmpHeaderRight");
                _repGrid.Columns.Add(gridColumn);
            }
            _repGrid.ItemsSource = report.Rows;
            UpdateReportEmptyState();
        }

        private void ReportGrid_Sorting(object sender, DataGridSortingEventArgs e)
        {
            e.Handled = true;
            bool ascending = e.Column.SortDirection != System.ComponentModel.ListSortDirection.Ascending;
            _currentReport.Sort(_repGrid.Columns.IndexOf(e.Column), ascending);
            foreach (var column in _repGrid.Columns)
                column.SortDirection = null;
            e.Column.SortDirection = ascending
                ? System.ComponentModel.ListSortDirection.Ascending
                : System.ComponentModel.ListSortDirection.Descending;
            _repGrid.ItemsSource = _currentReport.Rows;
        }

        private void ReportGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            if (source == null) return;
            var container = ItemsControl.ContainerFromElement(_repGrid, source) as DataGridRow;
            var target = (container?.Item as ReportRow)?.Tag as Tuple<string, DateTime>;
            if (target == null) return;
            OpenAttendanceFor(target.Item1, target.Item2);
        }

        private void OpenAttendanceFor(string employeeId, DateTime date)
        {
            _attRangeSync = true;
            try
            {
                ClearAttRangeChips();
                attDateFrom.SelectedDate = date.Date;
                attDateTo.SelectedDate = date.Date;
                cmbAttLogType.SelectedIndex = 0;
                cmbAttMethod.SelectedIndex = 0;
                txtAttSearch.Text = employeeId;
            }
            finally
            {
                _attRangeSync = false;
            }
            _attPage = 1;
            NavigateTo("Attendance");
        }

        private void UpdateReportEmptyState()
        {
            if (_repEmptyState == null) return;
            _repEmptyState.Visibility = _currentReport.Rows.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        private ReportTable BuildReport(string reportType, DateTime from, DateTime to)
        {
            switch (reportType)
            {
                case "Attendance": return BuildAttendanceReport(from, to);
                case "Attendance Exceptions": return BuildAttendanceExceptionsReport(from, to);
                case "Payroll": return BuildPayrollReport(from, to);
                case "Contributions and Tax": return BuildContributionsReport(from, to);
                case "Activity Logs": return BuildActivityReport(from, to);
                case "Leave": return BuildLeaveReport(from, to);
                default: return BuildOverviewReport(from, to);
            }
        }

        private void LoadReportMetrics(DateTime from, DateTime to)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                _repMetricEmployees.Text = ReportInt(conn, "SELECT COUNT(*) FROM employee_infos WHERE is_active = 1").ToString();
                _repMetricAttendance.Text = ReportInt(conn, "SELECT COUNT(*) FROM attendance_logs WHERE DATE(log_time) BETWEEN @from AND @to", from, to).ToString();
                decimal netTotal = ReportDecimal(conn, "SELECT COALESCE(SUM(pc.net_pay),0) " + PayrollRangeSql, from, to);
                _repMetricPayroll.Text = $"₱{netTotal:N2}";
                _repMetricPayroll.SetResourceReference(TextBlock.ForegroundProperty,
                    netTotal < 0m ? "AccentTextBrush" : "TextPrimaryBrush");
                _repMetricLeaves.Text = ReportInt(conn, "SELECT COUNT(*) FROM leave_applications WHERE start_date <= @to AND end_date >= @from", from, to).ToString();
            }
        }

        private ReportTable BuildOverviewReport(DateTime from, DateTime to)
        {
            var report = new ReportTable(
                new ReportColumn("Category", ReportKind.Text, 150),
                new ReportColumn("Item", ReportKind.Text, 240),
                new ReportColumn("Value", ReportKind.Mixed, 170),
                new ReportColumn("Detail", ReportKind.Text, 0));

            int present = 0, absent = 0, lateMinutes = 0;
            string attendanceProblem = null;
            try
            {
                var records = DatabaseHelper.GetAttendanceReport(from, to);
                present = records.Sum(r => r.Totals.DaysPresent);
                absent = records.Sum(r => r.Totals.DaysAbsent);
                lateMinutes = records.Sum(r => r.Totals.LateMinutes);
            }
            catch (Exception ex)
            {
                attendanceProblem = ex.Message;
            }

            decimal gross, deductions, netTotal;
            int negativeRows, pendingLeave;
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                gross = ReportDecimal(conn, "SELECT COALESCE(SUM(pc.gross_pay),0) " + PayrollRangeSql, from, to);
                deductions = ReportDecimal(conn, "SELECT COALESCE(SUM(pc.total_deductions),0) " + PayrollRangeSql, from, to);
                netTotal = ReportDecimal(conn, "SELECT COALESCE(SUM(pc.net_pay),0) " + PayrollRangeSql, from, to);
                negativeRows = ReportInt(conn, "SELECT COUNT(*) " + PayrollRangeSql + " AND pc.net_pay < 0", from, to);
                pendingLeave = ReportInt(conn, "SELECT COUNT(*) FROM leave_applications WHERE status='Pending' AND start_date <= @to AND end_date >= @from", from, to);
            }

            int workingDays = present + absent;
            const string attendanceBasis = "Selected dates, working days only";
            if (attendanceProblem != null)
            {
                report.Add("Attendance", "Attendance Rate", "Unavailable", attendanceProblem);
                report.Add("Attendance", "Total Late Minutes", "Unavailable", attendanceProblem);
                report.Add("Attendance", "Absent Days", "Unavailable", attendanceProblem);
            }
            else
            {
                string rate = workingDays > 0
                    ? (100m * present / workingDays).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%"
                    : "n/a";
                report.Add("Attendance", "Attendance Rate", rate,
                    workingDays > 0
                        ? $"{present} of {workingDays} working days present. Leave, holidays and Sundays are not counted"
                        : "No working days with attendance data in this range");
                report.Add("Attendance", "Total Late Minutes", lateMinutes, attendanceBasis + ", after the grace period");
                report.Add("Attendance", "Absent Days", absent, attendanceBasis);
            }

            const string payrollBasis = "Pay periods that overlap the selected dates";
            report.Add("Payroll", "Payroll Gross", gross, payrollBasis);
            report.Add("Payroll", "Total Deductions", deductions, payrollBasis);
            report.Add("Payroll", "Net Pay", netTotal, netTotal < 0m ? "Total is negative. " + payrollBasis : payrollBasis).IsAlert = netTotal < 0m;
            report.Add("Payroll", "Negative Net Pay Rows", negativeRows,
                negativeRows > 0 ? "Review these in the Payroll report. " + payrollBasis : payrollBasis).IsAlert = negativeRows > 0;
            report.Add("Leave", "Pending Leave", pendingLeave, "Requests awaiting approval that overlap the selected dates");
            return report;
        }

        private ReportTable BuildContributionsReport(DateTime from, DateTime to)
        {
            var records = DatabaseHelper.GetPayrollExportRecords()
                .Where(r => (!r.StartDate.HasValue || r.StartDate.Value.Date <= to.Date) &&
                            (!r.EndDate.HasValue || r.EndDate.Value.Date >= from.Date))
                .ToList();

            var report = new ReportTable(
                new ReportColumn("Employee", ReportKind.Text, 0),
                new ReportColumn("Employee ID", ReportKind.Text, 130),
                new ReportColumn("SSS", ReportKind.Money, 130),
                new ReportColumn("PhilHealth", ReportKind.Money, 130),
                new ReportColumn("Pag-IBIG", ReportKind.Money, 130),
                new ReportColumn("Withholding Tax", ReportKind.Money, 170));

            var perEmployee = records
                .GroupBy(r => r.EmployeeId ?? "", StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    Id = g.Key,
                    Name = g.First().EmployeeName,
                    Sss = g.Sum(r => r.SssDeduction),
                    PhilHealth = g.Sum(r => r.PhilHealthDeduction),
                    PagIbig = g.Sum(r => r.PagIbigDeduction),
                    Tax = g.Sum(r => r.TaxDeduction)
                })
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            foreach (var x in perEmployee)
                report.Add(x.Name, x.Id, x.Sss, x.PhilHealth, x.PagIbig, x.Tax);

            if (perEmployee.Count > 0)
            {
                report.Add("TOTAL", "",
                    perEmployee.Sum(x => x.Sss),
                    perEmployee.Sum(x => x.PhilHealth),
                    perEmployee.Sum(x => x.PagIbig),
                    perEmployee.Sum(x => x.Tax)).IsTotal = true;
                _repNotice = "Employee share only, as saved in payroll calculations.";
            }
            return report;
        }

        private ReportTable BuildAttendanceReport(DateTime from, DateTime to)
        {
            var records = DatabaseHelper.GetAttendanceReport(from, to);
            var report = new ReportTable(
                new ReportColumn("Employee", ReportKind.Text, 0),
                new ReportColumn("Employee ID", ReportKind.Text, 120),
                new ReportColumn("Present", ReportKind.Count, 80),
                new ReportColumn("Absent", ReportKind.Count, 80),
                new ReportColumn("Leave Days", ReportKind.Days, 100),
                new ReportColumn("Late Count", ReportKind.Count, 95),
                new ReportColumn("Late Minutes", ReportKind.Count, 110),
                new ReportColumn("Undertime Minutes", ReportKind.Count, 140),
                new ReportColumn("OT Hours", ReportKind.Days, 90),
                new ReportColumn("No Clock-Out", ReportKind.Count, 110));
            foreach (var r in records)
            {
                var t = r.Totals;
                report.Add(r.FullName, r.EmployeeId, t.DaysPresent, t.DaysAbsent,
                    t.LeaveDays + t.UnpaidLeaveDays, t.LateDays, t.LateMinutes,
                    t.EarlyDeptMinutes, t.OvertimeHours, t.MissingOutDays);
            }
            if (records.Count > 0)
            {
                report.Add("TOTAL", "",
                    records.Sum(r => r.Totals.DaysPresent),
                    records.Sum(r => r.Totals.DaysAbsent),
                    records.Sum(r => r.Totals.LeaveDays + r.Totals.UnpaidLeaveDays),
                    records.Sum(r => r.Totals.LateDays),
                    records.Sum(r => r.Totals.LateMinutes),
                    records.Sum(r => r.Totals.EarlyDeptMinutes),
                    records.Sum(r => r.Totals.OvertimeHours),
                    records.Sum(r => r.Totals.MissingOutDays)).IsTotal = true;
            }
            return report;
        }

        private ReportTable BuildAttendanceExceptionsReport(DateTime from, DateTime to)
        {
            var found = DatabaseHelper.GetAttendanceExceptions(from, to);
            var report = new ReportTable(
                new ReportColumn("Date", ReportKind.Date, 120),
                new ReportColumn("Employee", ReportKind.Text, 0),
                new ReportColumn("Exception", ReportKind.Text, 150),
                new ReportColumn("Time In", ReportKind.Text, 100),
                new ReportColumn("Time Out", ReportKind.Text, 100),
                new ReportColumn("Minutes", ReportKind.Count, 100));
            foreach (var item in found)
            {
                var row = report.Add(item.Date, item.FullName, item.Kind,
                    item.TimeIn.HasValue ? item.TimeIn.Value.ToString("HH:mm") : "",
                    item.TimeOut.HasValue ? item.TimeOut.Value.ToString("HH:mm") : "",
                    item.Minutes.HasValue ? (object)item.Minutes.Value : null);
                row.Tag = Tuple.Create(item.EmployeeId, item.Date);
            }
            if (found.Count > 0)
                _repNotice = "Double-click a row to open that day in the Attendance tab.";
            return report;
        }

        private ReportTable BuildPayrollReport(DateTime from, DateTime to)
        {
            var records = DatabaseHelper.GetPayrollExportRecords()
                .Where(r => (!r.StartDate.HasValue || r.StartDate.Value.Date <= to.Date) &&
                            (!r.EndDate.HasValue || r.EndDate.Value.Date >= from.Date))
                .ToList();
            bool showAbsence = records.Any(r => r.AbsenceDeductions != 0m);
            bool showOther = records.Any(r => r.OtherDeductions != 0m);

            var money = new List<Tuple<string, Func<PayrollExportRecord, decimal>>>();
            Action<string, Func<PayrollExportRecord, decimal>> add = (header, value) => money.Add(Tuple.Create(header, value));
            add("Gross", r => r.GrossPay);
            add("Late and Undertime", r => r.LateDeductions + r.UndertimeDeductions);
            if (showAbsence) add("Absence", r => r.AbsenceDeductions);
            add("SSS", r => r.SssDeduction);
            add("PhilHealth", r => r.PhilHealthDeduction);
            add("Pag-IBIG", r => r.PagIbigDeduction);
            add("Tax", r => r.TaxDeduction);
            add("Cash Advance and Loans", r => r.CashAdvance + r.LoanDeductions);
            if (showOther) add("Other", r => r.OtherDeductions);
            add("Net", r => r.NetPay);

            var columns = new List<ReportColumn>
            {
                new ReportColumn("Employee", ReportKind.Text, 180),
                new ReportColumn("Pay Period", ReportKind.Text, 240)
            };
            columns.AddRange(money.Select(c => new ReportColumn(c.Item1, ReportKind.Money, c.Item1.Length > 12 ? 190 : 120)));
            var report = new ReportTable(columns.ToArray());

            foreach (var r in records)
            {
                var values = new List<object> { r.EmployeeName, new ReportPeriod(r.PeriodName, r.PayPeriod, r.StartDate, r.EndDate) };
                values.AddRange(money.Select(c => (object)c.Item2(r)));
                report.Add(values.ToArray()).IsAlert = r.NetPay < 0m;
            }

            if (records.Count > 0)
            {
                var totals = new List<object> { "TOTAL", "" };
                totals.AddRange(money.Select(c => (object)records.Sum(c.Item2)));
                var totalRow = report.Add(totals.ToArray());
                totalRow.IsTotal = true;
                totalRow.IsAlert = records.Sum(r => r.NetPay) < 0m;
            }
            return report;
        }
        private ReportTable BuildActivityReport(DateTime from, DateTime to)
        {
            var entries = DatabaseHelper.GetActivityLogs(from, to, limit: 501);
            if (entries.Count > 500)
            {
                entries = entries.Take(500).ToList();
                _repNotice = "Showing the first 500 activity entries. Narrow the date range to see the rest.";
            }

            var report = new ReportTable(
                new ReportColumn("Time", ReportKind.DateTime, 190),
                new ReportColumn("Type", ReportKind.Text, 190),
                new ReportColumn("User", ReportKind.Text, 150),
                new ReportColumn("Description", ReportKind.Text, 0));
            foreach (var r in entries)
                report.Add(r.ActivityTime, r.ActivityType, r.Username, r.Description);
            return report;
        }

        private ReportTable BuildLeaveReport(DateTime from, DateTime to)
        {
            var report = new ReportTable(
                new ReportColumn("Employee", ReportKind.Text, 0),
                new ReportColumn("Status", ReportKind.Text, 130),
                new ReportColumn("From", ReportKind.Date, 140),
                new ReportColumn("To", ReportKind.Date, 140),
                new ReportColumn("Leave Type", ReportKind.Text, 200),
                new ReportColumn("Days", ReportKind.Days, 100));
            const string sql = @"
                SELECT la.leave_name, la.status, la.total_days, la.start_date, la.end_date,
                       CONCAT(ei.first_name,' ',ei.last_name) AS emp_name
                FROM leave_applications la
                JOIN employee_infos ei ON ei.employee_id = la.employee_id
                WHERE la.start_date <= @to AND la.end_date >= @from
                ORDER BY la.start_date DESC";
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    BindReportDates(cmd, from, to);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            report.Add(r.GetString("emp_name"), r.GetString("status"), r.GetDateTime("start_date"), r.GetDateTime("end_date"), r.GetString("leave_name"), r.GetDecimal("total_days"));
                        }
                    }
                }
            }
            return report;
        }

        private static int ReportInt(MySqlConnection conn, string sql, DateTime? from = null, DateTime? to = null)
        {
            using (var cmd = new MySqlCommand(sql, conn))
            {
                BindReportDates(cmd, from, to);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static decimal ReportDecimal(MySqlConnection conn, string sql, DateTime? from = null, DateTime? to = null)
        {
            using (var cmd = new MySqlCommand(sql, conn))
            {
                BindReportDates(cmd, from, to);
                var value = cmd.ExecuteScalar();
                return value == null || value == DBNull.Value ? 0m : Convert.ToDecimal(value);
            }
        }

        private static void BindReportDates(MySqlCommand cmd, DateTime? from, DateTime? to)
        {
            if (from.HasValue) cmd.Parameters.AddWithValue("@from", from.Value.ToString("yyyy-MM-dd"));
            if (to.HasValue) cmd.Parameters.AddWithValue("@to", to.Value.ToString("yyyy-MM-dd"));
        }

        private void ExportCurrentReport_Click(object sender, RoutedEventArgs e)
        {
            if (_currentReport.Rows.Count == 0)
            {
                MessageBox.Show("There are no report rows to export.", "Nothing to Export", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Export Report",
                Filter = "PDF document with charts (*.pdf)|*.pdf|CSV file (*.csv)|*.csv",
                FilterIndex = 1,
                DefaultExt = ".pdf",
                AddExtension = true,
                FileName = Path.GetFileNameWithoutExtension(_currentReport.FileName ?? "Report")
            };

            if (dialog.ShowDialog(this) != true) return;

            bool pdf = string.Equals(Path.GetExtension(dialog.FileName), ".pdf", StringComparison.OrdinalIgnoreCase);
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                if (pdf)
                    ExportReportPdf(dialog.FileName);
                else
                    File.WriteAllText(dialog.FileName, _currentReport.ToCsv(), new UTF8Encoding(true));
                Mouse.OverrideCursor = null;
                MessageBox.Show("Report exported to " + Path.GetFileName(dialog.FileName) + ".", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Mouse.OverrideCursor = null;
                Logger.Warn("Report export failed", ex);
                MessageBox.Show("Error exporting report:\n\n" + ex.Message, "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadSettingsPanel()
        {
            if (!_settingsDatesInitialized)
            {
                actDateTo.SelectedDate = DateTime.Today;
                actDateFrom.SelectedDate = DateTime.Today.AddDays(-30);
                _settingsDatesInitialized = true;
            }

            var version = Assembly.GetExecutingAssembly().GetName().Version;
            SettingsAppVersion.Text = version != null
                ? $"{version.Major}.{version.Minor}.{version.Build}"
                : "1.0.0";
            SettingsSignedInUser.Text =
                $"{DatabaseHelper.CurrentFullName ?? DatabaseHelper.CurrentUsername} ({DatabaseHelper.CurrentUserRole})";

            try
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    SettingsDbStatus.Text = "Connected";
                    SettingsDbStatus.SetResourceReference(TextBlock.ForegroundProperty, "OkFgBrush");
                }
            }
            catch (Exception ex)
            {
                SettingsDbStatus.Text = "Unavailable";
                SettingsDbStatus.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");
                SettingsDbStatus.ToolTip = ex.Message;
            }

            SyncThemeToggle();
            UpdateThemeLabels();
            EnsureActivityTypeCombo();
            ConfigureActivityLogPermissions();
            LoadActivityLogs();
            LoadPayrollRulesCard();
            LoadHolidaysCard();
        }

        private void ConfigureActivityLogPermissions()
        {
            bool isAdmin = DatabaseHelper.IsCurrentUserAdmin();
            if (btnClearAllActivity != null)
            {
                bool hasRows = (dgActivityLog?.ItemsSource as System.Collections.ICollection)?.Count > 0;
                btnClearAllActivity.IsEnabled = isAdmin && hasRows;
                btnClearAllActivity.ToolTip = isAdmin
                    ? "Permanently delete the activity log entries currently shown, using the dates, type and search above."
                    : "Only administrators can delete activity logs.";
            }
        }

        private void BtnPrivacyPolicy_Click(object sender, RoutedEventArgs e)
        {
            var policy = new PrivacyPolicyWindow { Owner = this };
            policy.ShowDialog();
        }

        private void EnsureActivityTypeCombo()
        {
            if (_actLogTypesLoaded || actFldType == null) return;

            actFldType.Items.Clear();
            string[] types =
            {
                "Login", "Logout", "Employee Added", "Employee Updated",
                "Employee Activated", "Employee Deactivated",
                "Attendance Added", "Attendance Updated", "Attendance Deleted",
                "Fingerprint Registered", "Fingerprint Removed",
                "Attendance Session Started", "Attendance Session Ended",
                "Payroll View", "Payroll Processed", "Payroll Rules Updated",
                "Payroll Approved", "Payroll Reopened", "Payroll Locked", "Payslips Printed",
                "Holiday Added", "Holiday Updated", "Holiday Deleted",
                "User Created", "User Updated", "User Role Changed",
                "User Password Reset", "User Activated", "User Deactivated",
                "Theme Changed", "Settings View",
                "Activity Log Created", "Activity Log Updated", "Activity Log Deleted"
            };
            foreach (var t in types)
                actFldType.Items.Add(t);

            _actLogTypesLoaded = true;
        }

        private void LoadActivityLogs()
        {
            if (dgActivityLog == null) return;

            try
            {
                string typeFilter = (cmbActType?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All Types";
                var logs = DatabaseHelper.GetActivityLogs(
                    actDateFrom?.SelectedDate,
                    actDateTo?.SelectedDate,
                    typeFilter,
                    txtActSearch?.Text,
                    limit: 500);

                dgActivityLog.ItemsSource = logs;
                ActivityLogCountLabel.Text =
                    $"{logs.Count} record{(logs.Count == 1 ? "" : "s")} shown (most recent first)";
                if (btnClearAllActivity != null)
                {
                    btnClearAllActivity.Content = logs.Count == 0 ? "Delete shown" : $"Delete {logs.Count} shown";
                    btnClearAllActivity.IsEnabled = logs.Count > 0 && DatabaseHelper.IsCurrentUserAdmin();
                }
            }
            catch (Exception ex)
            {
                dgActivityLog.ItemsSource = null;
                ActivityLogCountLabel.Text = "Failed to load activity log: " + ex.Message;
            }
        }

        private void BtnRefreshActivity_Click(object sender, RoutedEventArgs e) => LoadActivityLogs();

        private void DgActivityLog_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selectedActivityLog = dgActivityLog?.SelectedItem as ActivityLogEntry;
            bool has = _selectedActivityLog != null;
            if (btnEditActivity != null) btnEditActivity.IsEnabled = has;
            if (btnDeleteActivity != null) btnDeleteActivity.IsEnabled = has;
        }

        private void BtnEditActivity_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedActivityLog == null) return;

            try
            {
                var editor = new ActivityLogEditWindow(_selectedActivityLog)
                {
                    Owner = this
                };

                if (editor.ShowDialog() != true)
                    return;

                bool ok = DatabaseHelper.UpdateActivityLog(
                    _selectedActivityLog.ActivityId,
                    editor.ActivityType,
                    editor.Description,
                    editor.ActivityTime,
                    editor.IpAddress);

                if (!ok)
                {
                    MessageBox.Show("Update failed. The entry may no longer exist.",
                        "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                DatabaseHelper.LogActivity("Activity Log Updated",
                    $"Updated activity log #{_selectedActivityLog.ActivityId} ({editor.ActivityType}).");
                LoadActivityLogs();
                LoadDashboardStats();
                MessageBox.Show("Activity log entry updated.", "Success",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error opening or updating activity log:\n\n" + ex.Message,
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDeleteActivity_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedActivityLog == null) return;

            var confirm = MessageBox.Show(
                $"Delete activity log #{_selectedActivityLog.ActivityId}?\n\n" +
                $"Type: {_selectedActivityLog.ActivityType}\n" +
                $"Description: {_selectedActivityLog.Description}\n\n" +
                "This action cannot be undone.",
                "Confirm Delete",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                int id = _selectedActivityLog.ActivityId;
                string summary = $"{_selectedActivityLog.ActivityType}: {_selectedActivityLog.Description}";
                if (DatabaseHelper.DeleteActivityLog(id))
                {
                    DatabaseHelper.LogActivity("Activity Log Deleted",
                        $"Removed activity log #{id} ({summary}).");
                    CloseActivityLogForm();
                    LoadActivityLogs();
                    LoadDashboardStats();
                    MessageBox.Show("Activity log entry deleted.", "Deleted",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Delete failed. The entry may no longer exist.",
                        "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error deleting entry:\n\n" + ex.Message,
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClearAllActivity_Click(object sender, RoutedEventArgs e)
        {
            if (!DatabaseHelper.IsCurrentUserAdmin())
            {
                MessageBox.Show(
                    "Only administrators can clear all activity logs.",
                    "Permission Required",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var shown = (dgActivityLog?.ItemsSource as IEnumerable<ActivityLogEntry>)?.ToList()
                        ?? new List<ActivityLogEntry>();
            if (shown.Count == 0)
            {
                MessageBox.Show("There are no activity log entries shown to delete.", "Nothing to Delete",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string range = (actDateFrom?.SelectedDate?.ToString("MMM d, yyyy") ?? "the beginning") + " to " +
                           (actDateTo?.SelectedDate?.ToString("MMM d, yyyy") ?? "today");
            string message = $"Permanently delete the {shown.Count} activity log entr{(shown.Count == 1 ? "y" : "ies")} shown ({range}, current type and search)?\n\n" +
                             "Entries outside these filters are kept. This can't be undone.";
            bool confirmed = shown.Count > 20
                ? TypedConfirmWindow.Ask(this, "Delete activity log entries", message, "DELETE", $"Delete {shown.Count}")
                : MessageBox.Show(message, "Delete Activity Log Entries", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
            if (!confirmed) return;

            try
            {
                if (btnClearAllActivity != null) btnClearAllActivity.IsEnabled = false;

                int deletedCount = DatabaseHelper.DeleteActivityLogs(shown.Select(x => x.ActivityId).ToList());
                DatabaseHelper.LogActivity("Activity Log Deleted",
                    $"Deleted {deletedCount} activity log entr{(deletedCount == 1 ? "y" : "ies")} ({range}).");
                _selectedActivityLog = null;
                CloseActivityLogForm();
                LoadActivityLogs();
                LoadDashboardStats();

                MessageBox.Show(
                    $"{deletedCount} activity log entr{(deletedCount == 1 ? "y" : "ies")} deleted.",
                    "Activity Log Entries Deleted",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "Permission Required",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error deleting activity log entries:\n\n" + ex.Message,
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                ConfigureActivityLogPermissions();
            }
        }

        private void BtnSaveActivity_Click(object sender, RoutedEventArgs e)
        {
            HideActLogFormError();

            string type = actFldType?.Text?.Trim();
            string description = actFldDescription?.Text?.Trim();
            string ip = actFldIp?.Text?.Trim();

            if (string.IsNullOrWhiteSpace(type))
            {
                ShowActLogFormError("Activity type is required.");
                return;
            }
            if (string.IsNullOrWhiteSpace(description))
            {
                ShowActLogFormError("Description is required.");
                return;
            }
            if (!actFldDate.SelectedDate.HasValue)
            {
                ShowActLogFormError("Date is required.");
                return;
            }

            DateTime activityTime;
            try
            {
                activityTime = CombineDateAndTime(actFldDate.SelectedDate.Value, actFldTime?.Text);
            }
            catch (Exception ex)
            {
                ShowActLogFormError(ex.Message);
                return;
            }

            try
            {
                if (_selectedActivityLog == null)
                {
                    ShowActLogFormError("No entry selected to update.");
                    return;
                }

                bool ok = DatabaseHelper.UpdateActivityLog(
                    _selectedActivityLog.ActivityId, type, description, activityTime, ip);
                if (!ok)
                {
                    ShowActLogFormError("Update failed. The entry may no longer exist.");
                    return;
                }

                DatabaseHelper.LogActivity("Activity Log Updated",
                    $"Updated activity log #{_selectedActivityLog.ActivityId} ({type}).");
                MessageBox.Show("Activity log entry updated.", "Success",
                    MessageBoxButton.OK, MessageBoxImage.Information);

                CloseActivityLogForm();
                LoadActivityLogs();
                LoadDashboardStats();
            }
            catch (Exception ex)
            {
                ShowActLogFormError("Error: " + ex.Message);
            }
        }

        private void BtnCancelActivity_Click(object sender, RoutedEventArgs e)
            => CloseActivityLogForm();

        private void OpenActivityLogForm()
        {
            ActLogFormColumn.Width = new GridLength(340);
            HideActLogFormError();
        }

        private void CloseActivityLogForm()
        {
            ActLogFormColumn.Width = new GridLength(0);
            HideActLogFormError();
        }

        private void PopulateActivityLogForm(ActivityLogEntry entry)
        {
            actFldType.Text = entry.ActivityType ?? "";
            actFldDescription.Text = entry.Description ?? "";
            actFldDate.SelectedDate = entry.ActivityTime.Date;
            actFldTime.Text = entry.ActivityTime.ToString("h:mm tt");
            actFldIp.Text = string.IsNullOrWhiteSpace(entry.IpAddress) ||
                            entry.IpAddress == "-" ||
                            entry.IpAddress == "—"
                ? "127.0.0.1"
                : entry.IpAddress;
        }

        private static DateTime CombineDateAndTime(DateTime date, string timeText)
        {
            var day = date.Date;
            if (string.IsNullOrWhiteSpace(timeText))
                return day.Add(DateTime.Now.TimeOfDay);

            if (DateTime.TryParse(timeText.Trim(), out var parsed))
                return day.Add(parsed.TimeOfDay);

            throw new FormatException("Invalid time. Use a format like 2:30 PM.");
        }

        private void ShowActLogFormError(string message)
        {
            ActLogFormErrorText.Text = message;
            ActLogFormErrorBanner.Visibility = Visibility.Visible;
        }

        private void HideActLogFormError()
        {
            if (ActLogFormErrorBanner != null)
                ActLogFormErrorBanner.Visibility = Visibility.Collapsed;
        }

        private void ActFilter_Changed(object sender, RoutedEventArgs e)
        {
            if (SettingsPanel?.Visibility != Visibility.Visible) return;
            LoadActivityLogs();
        }

        private void TxtActSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (ActSearchPlaceholder != null)
            {
                ActSearchPlaceholder.Visibility = string.IsNullOrEmpty(txtActSearch.Text)
                    ? Visibility.Visible : Visibility.Collapsed;
            }
            if (SettingsPanel?.Visibility == Visibility.Visible)
                LoadActivityLogs();
        }

        private void ThemeToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (!_themeToggleReady) return;

            bool wantLight = ThemeToggle.IsChecked == true;
            string target = wantLight ? ThemeManager.Light : ThemeManager.Dark;
            if (!string.Equals(target, ThemeManager.CurrentTheme, StringComparison.OrdinalIgnoreCase))
                ThemeManager.ApplyTheme(target, persist: true, logActivity: true);

            UpdateThemeLabels();
            if (SettingsPanel.Visibility == Visibility.Visible)
                LoadActivityLogs();
        }

        private void SyncThemeToggle()
        {
            if (ThemeToggle == null) return;
            _themeToggleReady = false;
            ThemeToggle.IsChecked = !ThemeManager.IsDark;
            _themeToggleReady = true;
        }

        private void UpdateThemeLabels()
        {
            if (ThemeModeLabel == null) return;

            if (ThemeManager.IsDark)
            {
                ThemeModeLabel.Text = "Dark mode";
                ThemeModeDescription.Text =
                    "Applies to the admin dashboard only. Employees choose their own mode.";
            }
            else
            {
                ThemeModeLabel.Text = "Light mode";
                ThemeModeDescription.Text =
                    "Applies to the admin dashboard only. Employees choose their own mode.";
            }
        }

        private void ThemeManager_ThemeChanged(object sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                SyncThemeToggle();
                UpdateThemeLabels();

                if (_payPanelBuilt)
                {
                    _payPanelBuilt = false;
                    PayrollPanel.Children.Clear();
                    if (PayrollPanel.Visibility == Visibility.Visible)
                        LoadPayrollPanel();
                }

                if (_reportsPanelBuilt)
                {
                    _reportsPanelBuilt = false;
                    ReportsHost.Children.Clear();
                    if (ReportsPanel.Visibility == Visibility.Visible)
                        LoadReportsPanel();
                }

                if (_usersPanelBuilt)
                {
                    _usersPanelBuilt = false;
                    UsersHost.Children.Clear();
                    if (UsersPanel.Visibility == Visibility.Visible)
                        LoadUsersPanel();
                }

                if (_overlayOpen)
                    SetSessionStatus(_sessionRunning);
            });
        }

        private void ShowPlaceholder(string title, string icon, string subtitle)
        {
            PageTitle.Text = title;
            PlaceholderTitle.Text = title;
            PlaceholderIcon.Text = icon;
            PlaceholderSub.Text = subtitle;
            PlaceholderPanel.Visibility = Visibility.Visible;
        }

        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        //  EMPLOYEE MODULE
        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

        private void LoadEmployees(string search = "")
        {
            string filter = _empStatus;
            try
            {
                int total;
                var employees = DatabaseHelper.GetEmployeesPage(search, filter, _empPage, _empPageSize, out total, _empSortColumn, _empSortDesc, _empFingerprint);
                int pages = Math.Max(1, (int)Math.Ceiling(total / (double)_empPageSize));
                if (_empPage > pages)
                {
                    _empPage = pages;
                    employees = DatabaseHelper.GetEmployeesPage(search, filter, _empPage, _empPageSize, out total, _empSortColumn, _empSortDesc, _empFingerprint);
                }
                dgEmployees.ItemsSource = employees;
                UpdateEmployeePager(total, pages, employees.Count);
                UpdateEmployeeEmptyState(total, search, filter, _empFingerprint);
                UpdateEmployeeSortIndicators();
            }
            catch (Exception ex)
            {
                EmpEmptyState.Visibility = Visibility.Collapsed;
                EmpCountLabel.Text = "Failed to load employees: " + ex.Message;
            }
        }


        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            SearchPlaceholder.Visibility = string.IsNullOrEmpty(txtSearch.Text)
                ? Visibility.Visible : Visibility.Collapsed;
            _empPage = 1;
            LoadEmployees(txtSearch.Text);
        }

        private void TxtSearch_GotFocus(object sender, RoutedEventArgs e)
            => SearchPlaceholder.Visibility = Visibility.Collapsed;

        private void TxtSearch_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(txtSearch.Text))
                SearchPlaceholder.Visibility = Visibility.Visible;
        }

        private void DgEmployees_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selectedEmployee = dgEmployees.SelectedItems.Count == 1 ? dgEmployees.SelectedItem as EmployeeInfo : null;
            UpdateEmployeeBulkBar();
            bool has = _selectedEmployee != null;
            btnEditEmp.IsEnabled = has;
            btnToggleActive.IsEnabled = has;

            if (_selectedEmployee != null)
            {
                if (_selectedEmployee.IsActive)
                {
                    // Destructive action: red-tinted.
                    btnToggleActive.Content = "Deactivate";
                    btnToggleActive.SetResourceReference(Control.BackgroundProperty, "DangerBgBrush");
                    btnToggleActive.SetResourceReference(Control.ForegroundProperty, "AccentTextBrush");
                }
                else
                {
                    btnToggleActive.Content = "Activate";
                    btnToggleActive.SetResourceReference(Control.BackgroundProperty, "OkBgBrush");
                    btnToggleActive.SetResourceReference(Control.ForegroundProperty, "OkFgBrush");
                }
            }
            else
            {
                btnToggleActive.Content = "Deactivate";
                btnToggleActive.SetResourceReference(Control.BackgroundProperty, "InputBgBrush");
                btnToggleActive.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            }
        }

        private static SolidColorBrush MakeBrush(byte r, byte g, byte b)
            => new SolidColorBrush(Color.FromRgb(r, g, b));

        private void BtnAddEmployee_Click(object sender, RoutedEventArgs e)
        {
            _isEditMode = false;
            FormModeLabel.Text = "Add Employee";
            ClearEmployeeForm();
            try
            {
                fldEmpId.Text = DatabaseHelper.GenerateNextEmployeeId();
                fldEmpId.IsReadOnly = false;
            }
            catch { fldEmpId.Text = ""; }
            OpenEmployeeForm();
        }

        private void BtnEditEmployee_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedEmployee == null) return;
            _isEditMode = true;
            FormModeLabel.Text = "Edit Employee";
            PopulateEmployeeForm(_selectedEmployee);
            fldEmpId.IsReadOnly = true;
            OpenEmployeeForm();
        }

        private void BtnToggleActive_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedEmployee == null) return;
            bool willActivate = !_selectedEmployee.IsActive;
            string action = willActivate ? "Activate" : "Deactivate";
            string verb = willActivate ? "activate" : "deactivate";
            string outcome = willActivate ? "active and able to log in" : "deactivated";

            var confirm = MessageBox.Show(
                $"{action} employee '{_selectedEmployee.FullName}' ({_selectedEmployee.EmployeeId})?\n\n" +
                $"The employee will be {outcome}.",
                $"Confirm {action}",
                MessageBoxButton.YesNo,
                willActivate ? MessageBoxImage.Question : MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;
            try
            {
                bool ok = DatabaseHelper.SetEmployeeActive(_selectedEmployee.EmployeeId, willActivate);
                if (ok)
                {
                    DatabaseHelper.LogActivity(
                        willActivate ? "Employee Activated" : "Employee Deactivated",
                        $"Employee {_selectedEmployee.EmployeeId} ({_selectedEmployee.FullName}) was {verb}d.");
                    MessageBox.Show($"Employee {verb}d successfully.", "Done",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    LoadEmployees(txtSearch.Text);
                    CloseEmployeeForm();
                }
                else
                {
                    MessageBox.Show($"{action} failed. Please try again.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSaveEmployee_Click(object sender, RoutedEventArgs e)
        {
            HideFormError();
            EmployeeInfo emp = GetFormEmployee();
            if (emp == null) return;
            try
            {
                bool ok;
                if (_isEditMode)
                {
                    emp.IsActive = _selectedEmployee?.IsActive ?? true;
                    ok = DatabaseHelper.UpdateEmployee(emp);
                    if (ok)
                        DatabaseHelper.LogActivity("Employee Updated",
                            $"Employee {emp.EmployeeId} ({emp.FullName}) was updated.");
                }
                else
                {
                    ok = DatabaseHelper.AddEmployee(emp);
                    if (ok)
                        DatabaseHelper.LogActivity("Employee Added",
                            $"New employee {emp.EmployeeId} ({emp.FullName}) was registered.");
                }

                if (ok)
                {
                    LoadEmployees(txtSearch.Text);
                    CloseEmployeeForm();
                    MessageBox.Show(
                        _isEditMode ? "Employee updated successfully." : "Employee added successfully.",
                        "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    ShowFormError("Save failed. Please check the data and try again.");
                }
            }
            catch (Exception ex)
            {
                string msg = ex.Message;
                if (msg.Contains("Duplicate entry"))
                {
                    if (msg.Contains("phone_number")) ShowFormError("Phone number already in use.");
                    else if (msg.Contains("email")) ShowFormError("Email address already in use.");
                    else if (msg.Contains("sss_num")) ShowFormError("SSS number already in use.");
                    else if (msg.Contains("tin_num")) ShowFormError("TIN number already in use.");
                    else if (msg.Contains("philhealth_num")) ShowFormError("PhilHealth number already in use.");
                    else if (msg.Contains("hdmf_num")) ShowFormError("HDMF number already in use.");
                    else if (msg.Contains("employee_id")) ShowFormError("Employee ID already exists.");
                    else ShowFormError("Duplicate value: " + msg);
                }
                else ShowFormError("Error: " + msg);
            }
        }

        private void BtnCancelEmployee_Click(object sender, RoutedEventArgs e)
            => CloseEmployeeForm();

        private void OpenEmployeeForm()
        {
            FormColumn.Width = new GridLength(390);
            HideFormError();
        }

        private void CloseEmployeeForm()
        {
            FormColumn.Width = new GridLength(0);
        }

        private void PopulateEmployeeForm(EmployeeInfo emp)
        {
            fldEmpId.Text = emp.EmployeeId;
            fldFirstName.Text = emp.FirstName;
            fldLastName.Text = emp.LastName;
            fldPosition.Text = emp.Position;
            fldEmail.Text = emp.Email;
            fldPhone.Text = emp.PhoneNumber;
            fldMonthlyRate.Text = emp.MonthlyRate.ToString("F2");
            fldMinWageEarner.IsChecked = emp.IsMinimumWageEarner;
            fldSss.Text = emp.SssNum;
            fldTin.Text = emp.TinNum;
            fldPhilhealth.Text = emp.PhilhealthNum;
            fldHdmf.Text = emp.HdmfNum;
            fldDob.SelectedDate = emp.DateOfBirth;
            fldDateHired.SelectedDate = emp.DateHired;
            foreach (ComboBoxItem item in fldGender.Items)
            {
                if (item.Content?.ToString() == emp.Gender)
                { fldGender.SelectedItem = item; break; }
            }
        }

        private void ClearEmployeeForm()
        {
            fldEmpId.Text = ""; fldFirstName.Text = ""; fldLastName.Text = "";
            fldPosition.Text = ""; fldEmail.Text = ""; fldPhone.Text = "";
            fldMonthlyRate.Text = ""; fldSss.Text = ""; fldTin.Text = "";
            fldMinWageEarner.IsChecked = false;
            fldPhilhealth.Text = ""; fldHdmf.Text = "";
            fldDob.SelectedDate = null; fldDateHired.SelectedDate = null;
            fldGender.SelectedIndex = 0;
        }

        private EmployeeInfo GetFormEmployee()
        {
            string empId = fldEmpId.Text.Trim().ToUpper();
            string firstName = fldFirstName.Text.Trim();
            string lastName = fldLastName.Text.Trim();
            string position = fldPosition.Text.Trim();
            string phone = fldPhone.Text.Trim();
            string rateStr = fldMonthlyRate.Text.Trim();
            string sss = fldSss.Text.Trim();
            string tin = fldTin.Text.Trim();
            string ph = fldPhilhealth.Text.Trim();
            string hdmf = fldHdmf.Text.Trim();

            if (string.IsNullOrWhiteSpace(empId)) { ShowFormError("Employee ID is required."); return null; }
            if (empId.Length < 5) { ShowFormError("Employee ID must be ≥ 5 chars."); return null; }
            if (string.IsNullOrWhiteSpace(firstName)) { ShowFormError("First name is required."); return null; }
            if (string.IsNullOrWhiteSpace(lastName)) { ShowFormError("Last name is required."); return null; }
            if (string.IsNullOrWhiteSpace(position)) { ShowFormError("Position is required."); return null; }
            if (string.IsNullOrWhiteSpace(phone)) { ShowFormError("Phone number is required."); return null; }
            if (!IsValidPhilippineNumber(phone)) { ShowFormError("Phone: use 09XXXXXXXXX or +639XXXXXXXXX."); return null; }
            if (string.IsNullOrWhiteSpace(sss)) { ShowFormError("SSS number is required."); return null; }
            if (string.IsNullOrWhiteSpace(tin)) { ShowFormError("TIN number is required."); return null; }
            if (string.IsNullOrWhiteSpace(ph)) { ShowFormError("PhilHealth number is required."); return null; }
            if (string.IsNullOrWhiteSpace(hdmf)) { ShowFormError("HDMF number is required."); return null; }
            if (!decimal.TryParse(rateStr, out decimal rate) || rate < 0)
            { ShowFormError("Monthly rate must be a valid positive number."); return null; }

            string gender = (fldGender.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
            if (gender == "") gender = null;

            return new EmployeeInfo
            {
                EmployeeId = empId,
                FirstName = firstName,
                LastName = lastName,
                Position = position,
                Gender = gender,
                DateOfBirth = fldDob.SelectedDate,
                DateHired = fldDateHired.SelectedDate,
                Email = string.IsNullOrWhiteSpace(fldEmail.Text) ? null : fldEmail.Text.Trim(),
                PhoneNumber = phone,
                MonthlyRate = rate,
                IsMinimumWageEarner = fldMinWageEarner.IsChecked == true,
                SssNum = sss,
                TinNum = tin,
                PhilhealthNum = ph,
                HdmfNum = hdmf,
                IsActive = true
            };
        }

        private void FldPhone_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            var box = (TextBox)sender;
            if (e.Text == "+")
            { e.Handled = !(box.Text.Length == 0 && box.SelectionStart == 0); return; }
            e.Handled = !e.Text.All(char.IsDigit);
        }

        private void FldPhone_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (e.DataObject.GetDataPresent(typeof(string)))
            {
                string pasted = (string)e.DataObject.GetData(typeof(string));
                string clean = "";
                foreach (char c in pasted)
                {
                    if (char.IsDigit(c)) clean += c;
                    else if (c == '+' && clean.Length == 0) clean += c;
                }
                e.DataObject = new DataObject(typeof(string), clean);
            }
            else e.CancelCommand();
        }

        private static bool IsValidPhilippineNumber(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return false;
            string p = phone.Trim();
            if (p.StartsWith("+63"))
                return p.Length == 13 && p.Substring(3).All(char.IsDigit);
            if (p.StartsWith("09"))
                return p.Length == 11 && p.All(char.IsDigit);
            return false;
        }

        private void ShowFormError(string msg)
        {
            FormErrorText.Text = "⚠  " + msg;
            FormErrorBanner.Visibility = Visibility.Visible;
        }

        private void HideFormError()
            => FormErrorBanner.Visibility = Visibility.Collapsed;

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  Logout
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            if (_sessionRunning)
            {
                MessageBox.Show("Please stop the attendance scanner before logging out.",
                    "Scanner Active", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = MessageBox.Show(
                "Are you sure you want to log out?", "Confirm Logout",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            DatabaseHelper.LogActivity("Logout", "User logged out of the system");
            DatabaseHelper.ClearSession();
            RememberedLogin.Clear();
            _clockTimer.Stop();
            CancelFingerprintRegistration();
            DisposeCurrentFingerprintService();
            FingerprintDeviceGate.ForceReleaseAll();

            var login = new LoginWindow();
            login.Show();
            this.Close();
        }

        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        //  ATTENDANCE MODULE
        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

        private bool _attRangeSync;

        private void AttFilter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_attRangeSync) return;
            ClearAttRangeChips();
            ReloadAttendanceFromFirstPage();
        }

        private void ClearAttRangeChips()
        {
            foreach (var chip in new[] { chipAttToday, chipAttYesterday, chipAttWeek, chipAttPeriod })
                if (chip != null) chip.IsChecked = false;
        }

        private void AttRangeChip_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton chip) ApplyAttRange(chip.Tag as string);
        }

        private void BtnAttShowWeek_Click(object sender, RoutedEventArgs e)
        {
            chipAttWeek.IsChecked = true;
            ApplyAttRange("Week");
        }

        private void ApplyAttRange(string range)
        {
            DateTime from = DateTime.Today;
            DateTime to = DateTime.Today;

            if (range == "Yesterday")
            {
                from = to = DateTime.Today.AddDays(-1);
            }
            else if (range == "Week")
            {
                from = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
                to = from.AddDays(6);
            }
            else if (range == "Period")
            {
                var periods = DatabaseHelper.GetPayrollPeriods();
                var period = periods.FirstOrDefault(p => p.StartDate.Date <= DateTime.Today && DateTime.Today <= p.EndDate.Date)
                             ?? periods.FirstOrDefault();
                if (period == null)
                {
                    ClearAttRangeChips();
                    MessageBox.Show("No pay periods are set up yet.", "Pay period",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                from = period.StartDate.Date;
                to = period.EndDate.Date;
            }

            _attRangeSync = true;
            try
            {
                attDateFrom.SelectedDate = from;
                attDateTo.SelectedDate = to;
            }
            finally
            {
                _attRangeSync = false;
            }
            ReloadAttendanceFromFirstPage();
        }

        private void AttFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
            => ReloadAttendanceFromFirstPage();

        private void BtnRefreshAtt_Click(object sender, RoutedEventArgs e)
        {
            LoadAttendanceLogs();
            LoadAttendanceStats();
        }

        private void TxtAttSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            AttSearchPlaceholder.Visibility = string.IsNullOrEmpty(txtAttSearch.Text)
                ? Visibility.Visible : Visibility.Collapsed;
            ReloadAttendanceFromFirstPage();
        }

        private void TxtAttSearch_GotFocus(object sender, RoutedEventArgs e)
            => AttSearchPlaceholder.Visibility = Visibility.Collapsed;

        private void TxtAttSearch_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(txtAttSearch.Text))
                AttSearchPlaceholder.Visibility = Visibility.Visible;
        }

        private void DgAttendance_SelectionChanged(object sender, SelectionChangedEventArgs e)
            => UpdateAttendanceSelection();

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  MANUAL ATTENDANCE
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private void BtnManualAttendance_Click(object sender, RoutedEventArgs e)
        {
            _attIsEditMode = false;
            OpenAttFormManual();
            LoadEmployeesIntoCombo();
            ClearManualAttForm();
            AttFormTitle.Text = "Manual Attendance";
            AttFormIcon.Text = "\uE70F";
        }

        private void BtnEditLog_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLog == null) return;
            _attIsEditMode = true;
            _editingLog = _selectedLog;
            OpenAttFormManual();
            LoadEmployeesIntoCombo();
            PopulateManualAttForm(_selectedLog);
            AttFormTitle.Text = "Edit Attendance Log";
            AttFormIcon.Text = "\uE70F";
        }

        private void BtnDeleteLog_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLog == null) return;

            var confirm = MessageBox.Show(
                $"Delete attendance log #{_selectedLog.LogId}?\n\n" +
                $"Employee: {_selectedLog.DisplayName}\n" +
                $"Type: {_selectedLog.LogTypeDisplay}  |  {_selectedLog.LogDateStr} {_selectedLog.LogTimeStr}",
                "Confirm Delete",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                bool ok = DatabaseHelper.DeleteAttendanceLog(_selectedLog.LogId);
                if (ok)
                {
                    DatabaseHelper.LogActivity("Attendance Deleted",
                        $"Log #{_selectedLog.LogId} for {_selectedLog.EmployeeId} deleted.");
                    MessageBox.Show("Record deleted.", "Done",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    LoadAttendanceLogs();
                    CloseAttForm();
                }
                else
                {
                    MessageBox.Show("Delete failed.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSaveAttendanceLog_Click(object sender, RoutedEventArgs e)
        {
            HideAttFormError();

            var empItem = cmbManualEmployee.SelectedItem as AttendanceEmployeeItem;
            if (empItem == null)
            { ShowAttFormError("Please select an employee."); return; }

            string logType = (cmbManualLogType.SelectedItem as ComboBoxItem)?.Content?.ToString();
            if (string.IsNullOrEmpty(logType))
            { ShowAttFormError("Please select a log type."); return; }

            // Fix #2: validate and read the date from the picker
            if (!attManualDate.SelectedDate.HasValue)
            { ShowAttFormError("Please select a date."); return; }

            string timeStr = fldManualTime.Text.Trim();
            if (!TimeSpan.TryParse(timeStr, out TimeSpan ts))
            { ShowAttFormError("Time must be in HH:MM:SS format (24-hour)."); return; }

            DateTime logTime = attManualDate.SelectedDate.Value.Date + ts;
            string notes = fldManualNotes.Text.Trim();

            try
            {
                bool ok;
                if (_attIsEditMode && _editingLog != null)
                {
                    var updated = new AttendanceLog
                    {
                        LogId = _editingLog.LogId,
                        EmployeeId = empItem.EmployeeId,
                        LogType = logType,
                        LogTime = logTime,
                        VerificationMethod = "Manual",
                        Notes = notes,
                        IsVerified = true
                    };
                    ok = DatabaseHelper.UpdateAttendanceLog(updated);
                    if (ok)
                        DatabaseHelper.LogActivity("Attendance Updated",
                            $"Log #{_editingLog.LogId} for {empItem.EmployeeId} updated to {logTime:yyyy-MM-dd HH:mm}.");
                }
                else
                {
                    var newLog = new AttendanceLog
                    {
                        EmployeeId = empItem.EmployeeId,
                        LogType = logType,
                        LogTime = logTime,
                        VerificationMethod = "Manual",
                        Notes = notes,
                        IsVerified = true
                    };
                    long newId = DatabaseHelper.AddAttendanceLog(newLog);
                    ok = newId > 0;
                    if (ok)
                        DatabaseHelper.LogActivity("Attendance Added",
                            $"Manual attendance #{newId} for {empItem.EmployeeId} — {logType} on {logTime:yyyy-MM-dd}.");
                }

                if (ok)
                {
                    LoadAttendanceLogs();
                    CloseAttForm();
                    MessageBox.Show(
                        _attIsEditMode ? "Log updated successfully." : "Attendance recorded successfully.",
                        "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    ShowAttFormError("Save failed. Please check data and try again.");
                }
            }
            catch (Exception ex)
            {
                ShowAttFormError("Error: " + ex.Message);
            }
        }

        private void BtnCancelAttForm_Click(object sender, RoutedEventArgs e)
            => CloseAttForm();

        // â”€â”€ Manual form helpers â”€â”€
        private void LoadEmployeesIntoCombo()
        {
            try
            {
                var items = DatabaseHelper.GetEmployeesForAttendance();
                cmbManualEmployee.ItemsSource = items;
                if (items.Count > 0) cmbManualEmployee.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not load the employee list for manual attendance entry.", "Failed to load employees into manual attendance combo", ex);
            }
        }

        private void ClearManualAttForm()
        {
            cmbManualEmployee.SelectedIndex = -1;
            cmbManualLogType.SelectedIndex = 0;

            // Fix #2: always ensure today's date is visible and editable
            attManualDate.SelectedDate = DateTime.Today;
            attManualDate.DisplayDate = DateTime.Today;

            fldManualTime.Text = DateTime.Now.ToString("HH:mm:ss");
            fldManualNotes.Text = "";
            fldManualLogId.Text = "(new record)";
            HideAttFormError();
        }

        private void PopulateManualAttForm(AttendanceLog log)
        {
            var items = cmbManualEmployee.ItemsSource as List<AttendanceEmployeeItem>;
            if (items != null)
            {
                var item = items.FirstOrDefault(i => i.EmployeeId == log.EmployeeId);
                if (item != null) cmbManualEmployee.SelectedItem = item;
            }

            foreach (ComboBoxItem ci in cmbManualLogType.Items)
            {
                if (ci.Content?.ToString() == log.LogType)
                { cmbManualLogType.SelectedItem = ci; break; }
            }

            // Fix #2: explicitly set both SelectedDate AND DisplayDate so the
            // date is always visible and correct when editing an existing record
            attManualDate.SelectedDate = log.LogTime.Date;
            attManualDate.DisplayDate = log.LogTime.Date;

            fldManualTime.Text = log.LogTime.ToString("HH:mm:ss");
            fldManualNotes.Text = log.Notes ?? "";
            fldManualLogId.Text = log.LogId.ToString();
            HideAttFormError();
        }

        private void ShowAttFormError(string msg)
        {
            AttFormErrorText.Text = "⚠  " + msg;
            AttFormErrorBanner.Visibility = Visibility.Visible;
        }

        private void HideAttFormError()
            => AttFormErrorBanner.Visibility = Visibility.Collapsed;

        // â”€â”€ Form panel open/close â”€â”€
        private void OpenAttFormManual()
        {
            AttFormColumn.Width = new GridLength(420);
            ManualAttScroll.Visibility = Visibility.Visible;
            FingerprintRegPanel.Visibility = Visibility.Collapsed;
            AttFormFooter.Visibility = Visibility.Visible;
            HideAttFormError();
        }

        private void OpenAttFormFingerprint()
        {
            AttFormColumn.Width = new GridLength(420);
            ManualAttScroll.Visibility = Visibility.Collapsed;
            FingerprintRegPanel.Visibility = Visibility.Visible;
            AttFormFooter.Visibility = Visibility.Collapsed;
        }

        private void CloseAttForm()
        {
            bool registering = _regInProgress;
            CancelFingerprintRegistration();
            if (!_sessionRunning && !registering) DisposeCurrentFingerprintService();

            AttFormColumn.Width = new GridLength(0);
            ManualAttScroll.Visibility = Visibility.Visible;
            FingerprintRegPanel.Visibility = Visibility.Collapsed;
            AttFormFooter.Visibility = Visibility.Visible;
        }

        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        //  FIX #1 & #3 â€” FINGERPRINT REGISTRATION  (5-scan flow)
        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

        // The registration dropdown lists active employees who don't have a fingerprint yet. The
        // "Show enrolled employees" box adds the ones who do, so a fingerprint can be re-registered or removed.
        // (GetEmployeesForAttendance is shared with Manual Attendance, so the filter is applied here.)
        private bool _loadingFingerprintList;
        private bool ShowEnrolledEmployees => chkShowEnrolled.IsChecked == true;

        /// <summary>Reloads the dropdown; keeps the given employee selected if they are still listed.</summary>
        private void ReloadFingerprintEmployees(string reselectEmployeeId = null)
        {
            var all = DatabaseHelper.GetEmployeesForAttendance();
            var items = ShowEnrolledEmployees ? all : all.Where(i => !i.HasTemplate).ToList();

            cmbFingerprintEmployee.ItemsSource = items;
            cmbFingerprintEmployee.SelectedItem = reselectEmployeeId == null
                ? null
                : items.FirstOrDefault(i => i.EmployeeId == reselectEmployeeId);
            UpdateFingerprintListNote();
        }

        // Footer hint while nobody is selected
        private void UpdateFingerprintListNote()
        {
            if (cmbFingerprintEmployee.SelectedItem != null) return;
            FpFooterNote.Text = cmbFingerprintEmployee.Items.Count == 0 && !ShowEnrolledEmployees
                ? "Every active employee already has a fingerprint registered. Tick \"Show enrolled employees\" to re-register or remove one."
                : "Select an employee to begin registration.";
        }

        private void ChkShowEnrolled_Changed(object sender, RoutedEventArgs e)
        {
            if (_loadingFingerprintList) return;
            try
            {
                var current = (cmbFingerprintEmployee.SelectedItem as AttendanceEmployeeItem)?.EmployeeId;
                ReloadFingerprintEmployees(current);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load employees: " + ex.Message, "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnFingerprintRegistration_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _loadingFingerprintList = true;
                chkShowEnrolled.IsChecked = false;   // off by default every time the panel opens
                ReloadFingerprintEmployees();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load employees: " + ex.Message, "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            finally
            {
                _loadingFingerprintList = false;
            }

            ResetFingerprintRegistrationUI();
            UpdateFingerprintListNote();
            AttFormTitle.Text = "Fingerprint Registration";
            AttFormIcon.Text = "\uE928";
            OpenAttFormFingerprint();
        }

        // Fix #3: Close button â€” cancels any in-progress scan AND closes the panel
        private void BtnCloseFingerprintReg_Click(object sender, RoutedEventArgs e)
        {
            CancelFingerprintRegistration();
            CloseAttForm();
        }

        // Fix #3: Cancel button â€” cancels an in-progress scan WITHOUT closing the panel
        //  Allows the operator to restart the registration for the same employee.
        private void BtnCancelFingerprintReg_Click(object sender, RoutedEventArgs e)
        {
            if (!_regInProgress) return;

            CancelFingerprintRegistration();

            // Restore UI to "ready to start" state so operator can retry
            FpScanStatus.Text = "Scan cancelled. Select Register fingerprint to try again.";
            SetFpScanState("idle");
            UpdateFpSteps(0);
            FpScanCountText.Text = "";

            var item = cmbFingerprintEmployee.SelectedItem as AttendanceEmployeeItem;
            if (item != null)
            {
                UpdateFingerprintRegisterButtonState();
                btnDeleteFingerprint.IsEnabled = DatabaseHelper.HasBiometricTemplate(item.EmployeeId);
            }
        }

        private void CancelFingerprintRegistration()
        {
            if (_regInProgress)
            {
                _regCts?.Cancel();
                _regInProgress = false;
                _regScansDone = 0;
                _regScanSamples?.Clear();
            }
        }

        private void ResetFingerprintRegistrationUI()
        {
            FpEmployeeCard.Visibility = Visibility.Collapsed;
            chkFingerprintConsent.IsChecked = false;
            chkFingerprintConsent.IsEnabled = true;
            chkFingerprintConsent.Visibility = Visibility.Collapsed;
            FpScanArea.Visibility = Visibility.Collapsed;
            FpNoSelectionMsg.Visibility = Visibility.Visible;
            FpProgressBar.Visibility = Visibility.Collapsed;
            FpScanCountText.Visibility = Visibility.Collapsed;
            UpdateFpSteps(0);
            SetFpScanState("idle");
            btnDoRegisterFingerprint.IsEnabled = false;
            btnCancelFingerprintReg.Visibility = Visibility.Collapsed;
            btnDeleteFingerprint.IsEnabled = false;
            FpFooterNote.Text = "Select an employee to begin registration.";
        }

        private void CmbFingerprintEmployee_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Cancel any running registration when the employee selection changes
            CancelFingerprintRegistration();

            var item = cmbFingerprintEmployee.SelectedItem as AttendanceEmployeeItem;
            if (item == null)
            {
                FpEmployeeCard.Visibility = Visibility.Collapsed;
                FpScanArea.Visibility = Visibility.Collapsed;
                FpNoSelectionMsg.Visibility = Visibility.Visible;
                FpProgressBar.Visibility = Visibility.Collapsed;
                FpScanCountText.Visibility = Visibility.Collapsed;
                chkFingerprintConsent.IsChecked = false;
                chkFingerprintConsent.Visibility = Visibility.Collapsed;
                btnDoRegisterFingerprint.IsEnabled = false;
                btnDeleteFingerprint.IsEnabled = false;
                return;
            }

            FpNoSelectionMsg.Visibility = Visibility.Collapsed;
            FpEmployeeCard.Visibility = Visibility.Visible;
            chkFingerprintConsent.IsChecked = false;
            chkFingerprintConsent.IsEnabled = true;
            chkFingerprintConsent.Visibility = Visibility.Visible;
            FpEmpName.Text = item.FullName;
            FpEmpInitials.Text = InitialsOf(item.FullName);
            FpEmpId.Text = item.EmployeeId;
            FpEmpPosition.Text = item.Position;

            bool hasTemplate = DatabaseHelper.HasBiometricTemplate(item.EmployeeId);
            FpEnrolledBadge.Visibility = hasTemplate ? Visibility.Visible : Visibility.Collapsed;
            FpNotEnrolledBadge.Visibility = hasTemplate ? Visibility.Collapsed : Visibility.Visible;

            FpRegisterText.Text = hasTemplate ? "Re-register fingerprint" : "Register fingerprint";
            btnDoRegisterFingerprint.IsEnabled = false;
            btnDeleteFingerprint.IsEnabled = hasTemplate;

            FpScanArea.Visibility = Visibility.Collapsed;
            FpProgressBar.Visibility = Visibility.Collapsed;
            FpScanCountText.Visibility = Visibility.Collapsed;
            FpScanStatus.Text = "Waiting for scanner…";
            SetFpScanState("idle");
            FpFooterNote.Text = hasTemplate
                ? $"{item.FullName} already has a fingerprint on file. Check consent to re-register."
                : $"Ready to enrol {item.FullName}. Check consent to enable fingerprint registration.";

            _regTargetEmployeeId = item.EmployeeId;
        }

        private void ChkFingerprintConsent_Changed(object sender, RoutedEventArgs e)
        {
            UpdateFingerprintRegisterButtonState();
        }

        private string _fpState = "idle";

        private void SetFpScanState(string state)
        {
            _fpState = state;
            string brush = state == "done" ? "OkFgBrush" : state == "warn" ? "WarnFgBrush" : state == "scan" ? "AccentBrush" : "TextMutedBrush";
            FpScanIcon.Tag = FindResource(state == "done" ? "IconCheck" : "IconFingerprint");
            FpScanIcon.SetResourceReference(Control.ForegroundProperty, brush);
            FpScanRing.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, state == "idle" ? "LineBrush" : brush);
            FpScanStatus.SetResourceReference(TextBlock.ForegroundProperty,
                state == "warn" ? "WarnFgBrush" : state == "done" ? "OkFgBrush" : "TextMutedBrush");
        }

        private void UpdateFpSteps(int done)
        {
            var steps = new[] { FpStep1, FpStep2, FpStep3, FpStep4, FpStep5 };
            for (int i = 0; i < steps.Length; i++)
                steps[i].SetResourceReference(Border.BackgroundProperty,
                    i < done ? "OkFgBrush" : i == done && _regInProgress ? "AccentBrush" : "LineBrush");
        }

        private void UpdateFingerprintRegisterButtonState()
        {
            bool hasEmployee = cmbFingerprintEmployee?.SelectedItem is AttendanceEmployeeItem;
            bool hasConsent = chkFingerprintConsent?.IsChecked == true;
            if (btnDoRegisterFingerprint != null)
                btnDoRegisterFingerprint.IsEnabled = hasEmployee && hasConsent && !_regInProgress;
            if (btnCancelFingerprintReg != null)
                btnCancelFingerprintReg.Visibility = _regInProgress ? Visibility.Visible : Visibility.Collapsed;
        }

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  Fix #1: 5-scan enrollment flow using DigitalPersona DPUruNet
        //
        //  â€¢ Uses FingerprintServiceFactory.Create() so it auto-selects the
        //    real DigitalPersona device when available, or simulated otherwise.
        //  â€¢ After 5 successful scans, fuses all samples into a single
        //    high-quality enrollment template via DigitalPersona's Enrollment
        //    class (far more accurate than just saving the last scan).
        //  â€¢ A failed scan does NOT reset the counter â€” just prompts retry.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private async void BtnDoRegisterFingerprint_Click(object sender, RoutedEventArgs e)
        {
            var item = cmbFingerprintEmployee.SelectedItem as AttendanceEmployeeItem;
            if (item == null) return;
            if (chkFingerprintConsent.IsChecked != true)
            {
                FpScanStatus.Text = "Consent is required before biometric fingerprint enrollment.";
                FpFooterNote.Text = "Check the biometric data consent agreement to continue.";
                return;
            }

            // Reset scan state
            _regScansDone = 0;
            _regScanSamples = new List<byte[]>();
            _regInProgress = true;
            chkFingerprintConsent.IsEnabled = false;
            chkShowEnrolled.IsEnabled = false;   // the list must not change under an active scan

            btnDoRegisterFingerprint.IsEnabled = false;
            btnDeleteFingerprint.IsEnabled = false;
            FpScanArea.Visibility = Visibility.Visible;
            FpProgressBar.Visibility = Visibility.Visible;
            FpScanCountText.Visibility = Visibility.Visible;
            FpScanCountText.Text = "";
            btnCancelFingerprintReg.Visibility = Visibility.Visible;
            UpdateFpSteps(0);
            SetFpScanState("scan");

            _regCts = new CancellationTokenSource();

            try
            {
                if (!FingerprintDeviceGate.TryAcquire(FingerprintDeviceGate.OwnerRegistration))
                {
                    string owner = FingerprintDeviceGate.CurrentOwner ?? "another module";
                    SetFpScanState("warn");
                    FpScanStatus.Text = $"Reader in use ({owner}). Stop the other session first.";
                    UpdateFingerprintRegisterButtonState();
                    _regInProgress = false;
                    return;
                }

                // Fix #6: use the factory â€” tries DigitalPersona, falls back to simulation
                if (_fingerprintService == null || !(_fingerprintService is DigitalPersonaFingerprintService) || !_fingerprintService.IsDeviceConnected)
                {
                    DisposeCurrentFingerprintService();
                    _fingerprintService = FingerprintServiceFactory.Create();

                    // Wire status events for registration
                    _fingerprintService.StatusChanged -= OnRegScannerStatus;
                    _fingerprintService.StatusChanged += OnRegScannerStatus;
                    _fingerprintService.ErrorOccurred -= OnRegScannerError;
                    _fingerprintService.ErrorOccurred += OnRegScannerError;
                }

                if (!(_fingerprintService is DigitalPersonaFingerprintService))
                {
                    DisposeCurrentFingerprintService();
                    FingerprintDeviceGate.Release(FingerprintDeviceGate.OwnerRegistration);
                    SetFpScanState("warn");
                    FpScanStatus.Text = FingerprintServiceFactory.FingerprintReaderRequiredMessage;
                    FpFooterNote.Text = FingerprintServiceFactory.FingerprintReaderRequiredMessage;
                    UpdateFingerprintRegisterButtonState();
                    _regInProgress = false;
                    return;
                }

                FpScanStatus.Text = "Initializing device…";
                bool init = await _fingerprintService.InitializeAsync();

                if (!init || _regCts.IsCancellationRequested)
                {
                    FingerprintDeviceGate.Release(FingerprintDeviceGate.OwnerRegistration);
                    SetFpScanState("warn");
                    FpScanStatus.Text = "Device initialization failed. " +
                                        "Ensure the DigitalPersona reader is connected and try again.";
                    UpdateFingerprintRegisterButtonState();
                    _regInProgress = false;
                    return;
                }

                var otherTemplates = DatabaseHelper.GetAllBiometricTemplates()
                    .Where(t => !string.Equals(t.EmployeeId, item.EmployeeId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                string duplicateOf = null;

                // â”€â”€ 5-scan loop â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                while (_regScansDone < RequiredScans && !_regCts.IsCancellationRequested)
                {
                    SetFpScanState("scan");
                    UpdateFpSteps(_regScansDone);
                    FpScanCountText.Text = $"Scan {_regScansDone + 1} of {RequiredScans}";
                    FpScanStatus.Text = "Place a finger on the scanner…";

                    byte[] template = null;
                    bool scanOk = false;

                    try
                    {
                        template = await _fingerprintService.CaptureTemplateAsync(_regCts.Token);
                        scanOk = template != null && template.Length > 0;
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception scanEx)
                    {
                        // Fix #1: scan failure does NOT reset the entire process â€” just retry
                        SetFpScanState("warn");
                        FpScanStatus.Text = $"Scan failed ({scanEx.Message}). " +
                                            "lift finger and try again…";
                        try { await Task.Delay(1200, _regCts.Token); } catch { break; }
                        continue;
                    }

                    if (!scanOk)
                    {
                        SetFpScanState("warn");
                        FpScanStatus.Text = "Poor quality scan. Lift your finger and try again…";
                        try { await Task.Delay(1200, _regCts.Token); } catch { break; }
                        continue;
                    }

                    duplicateOf = FingerprintServiceFactory.FindMatchingEmployee(
                        _fingerprintService, template, otherTemplates, item.EmployeeId);
                    if (duplicateOf != null) break;

                    _regScansDone++;
                    _regScanSamples.Add(template);

                    // Update progress bar
                    UpdateFpSteps(_regScansDone);
                    FpScanCountText.Text = $"{_regScansDone} of {RequiredScans} captured";
                    FpScanStatus.Text = _regScansDone < RequiredScans
                        ? "Captured. Lift your finger, then place it again…"
                        : "All scans captured. Building the template…";

                    if (_regScansDone < RequiredScans)
                    {
                        // Brief pause so the user can lift their finger
                        try { await Task.Delay(900, _regCts.Token); } catch { break; }
                    }
                }

                if (duplicateOf == null && !_regCts.IsCancellationRequested && _regScansDone >= RequiredScans)
                {
                    try
                    {
                        byte[] fused = await Task.Run(() =>
                            FingerprintServiceFactory.CreateEnrollmentTemplate(_fingerprintService, _regScanSamples));
                        duplicateOf = FingerprintServiceFactory.FindMatchingEmployee(
                            _fingerprintService, fused, otherTemplates, item.EmployeeId);
                    }
                    catch (Exception checkEx)
                    {
                        Logger.Warn("Duplicate check on the fused fingerprint template failed", checkEx);
                    }
                }

                if (duplicateOf != null)
                {
                    ShowDuplicateFingerprint(item, duplicateOf);
                    return;
                }

                if (_regCts.IsCancellationRequested)
                {
                    FpScanStatus.Text = "Registration cancelled.";
                    return;
                }

                if (_regScansDone < RequiredScans)
                {
                    SetFpScanState("warn");
                    FpScanStatus.Text =
                        $"Only {_regScansDone} of {RequiredScans} scans completed. " +
                        "Please try again.";
                    UpdateFingerprintRegisterButtonState();
                    _regInProgress = false;
                    return;
                }

                // â”€â”€ Build final enrollment template â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                // Fix #1: fuse all 5 samples using DPUruNet Enrollment class
                // (much more accurate than storing a single scan).
                byte[] finalTemplate;
                int avgQuality = 90;

                if (!(_fingerprintService is DigitalPersonaFingerprintService))
                {
                    SetFpScanState("warn");
                    FpScanStatus.Text = FingerprintServiceFactory.FingerprintReaderRequiredMessage;
                    FpFooterNote.Text = FingerprintServiceFactory.FingerprintReaderRequiredMessage;
                    return;
                }

                try
                {
                    FpScanStatus.Text = "Combining the scans into one template…";
                    finalTemplate = await Task.Run(() =>
                        FingerprintServiceFactory.CreateEnrollmentTemplate(
                            _fingerprintService, _regScanSamples));
                }
                catch (Exception fusionEx)
                {
                    // Fall back to using the last captured sample
                    finalTemplate = _regScanSamples[_regScanSamples.Count - 1];
                    SetFpScanState("warn");
                    FpScanStatus.Text =
                        $"Template fusion failed ({fusionEx.Message}). " +
                        "Using last scan as template…";
                }

                bool saved = DatabaseHelper.SaveBiometricTemplate(
                    item.EmployeeId, finalTemplate, avgQuality);

                if (saved)
                {
                    SetFpScanState("done");
                    FpScanCountText.Text = "Fingerprint registered";
                    FpScanStatus.Text = $"{item.FullName} can now clock in with this fingerprint.";
                    DatabaseHelper.LogActivity("Fingerprint Registered",
                        $"Fingerprint enrolled for {item.EmployeeId} ({item.FullName}) — " +
                        $"{RequiredScans} scans fused.");

                    FpEnrolledBadge.Visibility = Visibility.Visible;
                    FpNotEnrolledBadge.Visibility = Visibility.Collapsed;
                    FpRegisterText.Text = "Re-register fingerprint";
                    btnDeleteFingerprint.IsEnabled = true;

                    // Refresh the list. Box unticked: the employee is now enrolled, so they drop out and the
                    // form clears for the next person. Box ticked: they stay selected and show as enrolled.
                    ReloadFingerprintEmployees(item.EmployeeId);
                    FpFooterNote.Text =
                        $"{item.FullName}'s fingerprint is enrolled ({RequiredScans} scans).";
                }
                else
                {
                    SetFpScanState("warn");
                    FpScanStatus.Text =
                        "Could not save the fingerprint. Please try again.";
                }
            }
            catch (OperationCanceledException)
            {
                FpScanStatus.Text = "Registration cancelled.";
            }
            catch (Exception ex)
            {
                SetFpScanState("warn");
                FpScanStatus.Text = $"Error: {ex.Message}";
                MessageBox.Show("Registration error: " + ex.Message, "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _regInProgress = false;
                chkFingerprintConsent.IsEnabled = true;
                chkShowEnrolled.IsEnabled = true;
                if (_fpState == "scan") SetFpScanState("idle");
                UpdateFingerprintRegisterButtonState();
                if (!_sessionRunning) DisposeCurrentFingerprintService();
            }
        }

        private void ShowDuplicateFingerprint(AttendanceEmployeeItem item, string ownerId)
        {
            string ownerName = ownerId;
            try
            {
                var owner = DatabaseHelper.GetEmployeesForAttendance()
                    .FirstOrDefault(x => string.Equals(x.EmployeeId, ownerId, StringComparison.OrdinalIgnoreCase));
                if (owner != null) ownerName = owner.FullName;
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not look up the employee who owns a duplicate fingerprint", ex);
            }

            _regScanSamples?.Clear();
            _regScansDone = 0;
            UpdateFpSteps(0);
            SetFpScanState("warn");
            FpScanCountText.Text = "Already registered";
            FpScanStatus.Text = $"This finger is already registered to {ownerName} ({ownerId}). " +
                                "Use a different finger, or remove it from that employee first.";
            FpFooterNote.Text = $"Nothing was saved for {item.FullName}.";
            DatabaseHelper.LogActivity("Fingerprint Duplicate Blocked",
                $"Registration for {item.EmployeeId} ({item.FullName}) stopped: the finger matches {ownerId} ({ownerName}).");
        }

        // Status relay for the registration panel (keeps UI responsive)
        private void OnRegScannerStatus(object sender, string status)
            => Dispatcher.Invoke(() => { try { FpScanStatus.Text = status; } catch (Exception ex) { Logger.Warn("Could not update fingerprint scan status label", ex); } });

        private void OnRegScannerError(object sender, string error)
            => Dispatcher.Invoke(() =>
            {
                try { SetFpScanState("warn"); FpScanStatus.Text = error; } catch (Exception ex) { Logger.Warn("Could not show fingerprint scanner error on screen: " + error, ex); }
            });

        private void BtnDeleteFingerprint_Click(object sender, RoutedEventArgs e)
        {
            var item = cmbFingerprintEmployee.SelectedItem as AttendanceEmployeeItem;
            if (item == null) return;

            var confirm = MessageBox.Show(
                $"Remove the fingerprint template for {item.FullName}?\n\n" +
                "They will no longer be able to use biometric attendance until re-enrolled.",
                "Confirm Remove Fingerprint",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                bool ok = DatabaseHelper.DeleteBiometricTemplate(item.EmployeeId);
                if (ok)
                {
                    DatabaseHelper.LogActivity("Fingerprint Removed",
                        $"Fingerprint template removed for {item.EmployeeId} ({item.FullName}).");
                    MessageBox.Show("Fingerprint removed.", "Done",
                        MessageBoxButton.OK, MessageBoxImage.Information);

                    FpEnrolledBadge.Visibility = Visibility.Collapsed;
                    FpNotEnrolledBadge.Visibility = Visibility.Visible;
                    FpRegisterText.Text = "Register fingerprint";
                    btnDeleteFingerprint.IsEnabled = false;
                    FpScanArea.Visibility = Visibility.Collapsed;
                    FpProgressBar.Visibility = Visibility.Collapsed;
                    FpScanCountText.Visibility = Visibility.Collapsed;
                    FpFooterNote.Text = $"{item.FullName} fingerprint removed.";
                }
                else
                {
                    MessageBox.Show("Could not remove fingerprint.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        //  FIX #4 â€” START ATTENDANCE SESSION (overlay only, no auto-scan)
        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

        // Open the overlay â€” scanner does NOT start automatically
        private void BtnStartAttendance_Click(object sender, RoutedEventArgs e)
        {
            if (_overlayOpen)
            {
                MessageBox.Show("The attendance session overlay is already open.",
                    "Already Open", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _liveLog.Clear();
            _lastScanTime.Clear();
            ResetScanPreview();

            // Overlay opens â€” scanner does NOT start yet
            StartAttOverlay.Visibility = Visibility.Visible;
            _overlayOpen = true;

            SetSessionStatus(running: false);
            ScannerStatusText.Text = "Click Start Scanner to begin.";
            ScannerSubText.Text = "Device not started";

            CloseAttForm();
        }

        // Fix #4: Start Scanner â€” initialises DigitalPersona reader and begins scanning
        private async void BtnStartScanner_Click(object sender, RoutedEventArgs e)
        {
            if (_sessionRunning)
            {
                MessageBox.Show("Scanner is already running.",
                    "Already Running", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnStartScanner.IsEnabled = false;

            // Load templates from database
            List<(string EmployeeId, byte[] Template)> templates;
            try
            {
                templates = DatabaseHelper.GetAllBiometricTemplates();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load biometric templates: " + ex.Message,
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                btnStartScanner.IsEnabled = true;
                return;
            }

            if (templates.Count == 0)
            {
                var choice = MessageBox.Show(
                    "No fingerprint templates are registered.\n\n" +
                    "The session will run in simulation mode and will not match real employees.\n\n" +
                    "Start anyway?",
                    "No Templates Found",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (choice != MessageBoxResult.Yes)
                {
                    btnStartScanner.IsEnabled = true;
                    return;
                }
            }

            ScannerStatusText.Text = "Initializing device...";
            ScannerSubText.Text = "";

            if (!FingerprintDeviceGate.TryAcquire(FingerprintDeviceGate.OwnerAttendance))
            {
                string owner = FingerprintDeviceGate.CurrentOwner ?? "another module";
                MessageBox.Show(
                    $"The fingerprint reader is currently in use ({owner}).\n\n" +
                    "Close the other session or wait for login to finish, then try again.",
                    "Reader Busy", MessageBoxButton.OK, MessageBoxImage.Warning);
                btnStartScanner.IsEnabled = true;
                return;
            }

            // Fix #6: clean service lifecycle â€” subscribe events exactly once
            DisposeCurrentFingerprintService();

            // Fix #6: auto-select DigitalPersona or fall back to simulation
            _fingerprintService = FingerprintServiceFactory.Create();
            _fingerprintService.StatusChanged += OnScannerStatusChanged;
            _fingerprintService.ErrorOccurred += OnScannerError;
            _fingerprintService.FingerprintCaptured += OnFingerprintCaptured;

            bool init = await _fingerprintService.InitializeAsync();
            if (!init)
            {
                FingerprintDeviceGate.Release(FingerprintDeviceGate.OwnerAttendance);
                OnScannerError(null,
                    "Device initialization failed. " +
                    "Ensure the DigitalPersona reader is connected and try again.");
                btnStartScanner.IsEnabled = true;
                return;
            }

            // Mark device online in database
            int deviceId = DatabaseHelper.EnsureDefaultDevice();
            DatabaseHelper.SetDeviceOnline(deviceId, true);
            DatabaseHelper.LogActivity("Attendance Session Started",
                $"Biometric attendance session started by {DatabaseHelper.CurrentFullName}.");

            _sessionRunning = true;
            SetSessionStatus(running: true);

            // Launch identification loop (non-blocking background task)
            _scanCts = new CancellationTokenSource();
            _ = Task.Run(async () =>
            {
                try
                {
                    await _fingerprintService.StartIdentificationAsync(templates, _scanCts.Token);
                }
                catch (OperationCanceledException) { /* expected: the attendance session was stopped by the user */ }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() => OnScannerError(null, ex.Message));
                }
                finally
                {
                    Dispatcher.Invoke(() =>
                    {
                        if (_sessionRunning) StopScannerOnly();
                    });
                }
            });
        }

        // Fix #4: Stop Scanner â€” stops scanning but keeps overlay open
        private void BtnStopScanner_Click(object sender, RoutedEventArgs e)
        {
            if (!_sessionRunning) return;
            StopScannerOnly();
        }

        // Fix #4: Close â€” stops scanner (if running) and closes overlay
        private void BtnCloseAttSession_Click(object sender, RoutedEventArgs e)
        {
            if (_sessionRunning)
            {
                var confirm = MessageBox.Show(
                    "The scanner is still running. Stop it and close the session?",
                    "Close Session", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
            }

            StopAttendanceSession();
        }

        // Legacy handler (kept so XAML that still references it doesn't break)
        private void BtnStopAttendance_Click(object sender, RoutedEventArgs e)
            => StopAttendanceSession();

        // â”€â”€ Internal helpers â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

        // Stop scanner loop but leave overlay visible
        private void StopScannerOnly()
        {
            _scanCts?.Cancel();
            _fingerprintService?.StopCapturing();

            int deviceId = DatabaseHelper.EnsureDefaultDevice();
            DatabaseHelper.SetDeviceOnline(deviceId, false);

            _sessionRunning = false;
            SetSessionStatus(running: false);
            ScannerStatusText.Text = "Scanner stopped. Click Start Scanner to resume.";
            ScannerSubText.Text = "";

            ResetScanPreview();
            btnStartScanner.IsEnabled = true;
        }

        // Stop scanner AND close overlay
        private void StopAttendanceSession(string reason = null)
        {
            _scanCts?.Cancel();

            DisposeCurrentFingerprintService();

            int deviceId = DatabaseHelper.EnsureDefaultDevice();
            DatabaseHelper.SetDeviceOnline(deviceId, false);

            DatabaseHelper.LogActivity("Attendance Session Ended",
                $"Session ended. {_liveLog.Count} scan(s) recorded. " + (reason ?? ""));

            Dispatcher.Invoke(() =>
            {
                StartAttOverlay.Visibility = Visibility.Collapsed;
                _overlayOpen = false;
                _sessionRunning = false;
                SetSessionStatus(running: false);
                ResetScanPreview();
                LoadAttendanceLogs();
            });
        }

        // Fix #6: single disposal point â€” unsubscribes all events, calls Dispose()
        private void DisposeCurrentFingerprintService()
        {
            if (_fingerprintService != null)
            {
                _fingerprintService.StopCapturing();
                _fingerprintService.StatusChanged -= OnScannerStatusChanged;
                _fingerprintService.ErrorOccurred -= OnScannerError;
                _fingerprintService.FingerprintCaptured -= OnFingerprintCaptured;
                _fingerprintService.StatusChanged -= OnRegScannerStatus;
                _fingerprintService.ErrorOccurred -= OnRegScannerError;
                _fingerprintService.Dispose();
                _fingerprintService = null;
            }

            FingerprintDeviceGate.Release(FingerprintDeviceGate.OwnerAttendance);
            FingerprintDeviceGate.Release(FingerprintDeviceGate.OwnerRegistration);
        }

        // Update session status badge in overlay header
        private void SetSessionStatus(bool running)
        {
            IsSessionLive = running;
            btnStartScanner.IsEnabled = !running;
            btnStopScanner.IsEnabled = running;
        }

        private void OnScannerStatusChanged(object sender, string status)
            => Dispatcher.Invoke(() => ScannerStatusText.Text = status);

        private void OnScannerError(object sender, string error)
        {
            Dispatcher.Invoke(() =>
            {
                ScannerStatusText.Text = "Warning: " + error;
                ScannerSubText.Text = "Check device connection.";
            });
        }

        private void OnFingerprintCaptured(object sender, FingerprintCapturedEventArgs args)
        {
            // Fix #6: process on UI thread exactly once
            Dispatcher.Invoke(() => ProcessFingerprintScan(args));
        }

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  FIX #5: Core scan processing with cooldown guard
        //
        //  Prevents the Clock In / Clock Out rapid-toggle loop by ignoring
        //  repeated scans from the same employee within ScanCooldownSeconds.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private void ProcessFingerprintScan(FingerprintCapturedEventArgs args)
        {
            if (string.IsNullOrEmpty(args.MatchedEmployeeId))
            {
                ScannerStatusText.Text = "Fingerprint not recognized.";
                ScannerSubText.Text = "Try again or use Manual Attendance.";
                return;
            }

            string empId = args.MatchedEmployeeId;
            DateTime now = DateTime.Now;

            // Fix #5: enforce cooldown â€” ignore rapid repeat scans
            if (_lastScanTime.TryGetValue(empId, out DateTime lastScan))
            {
                double elapsed = (now - lastScan).TotalSeconds;
                if (elapsed < ScanCooldownSeconds)
                {
                    int remaining = (int)Math.Ceiling(ScanCooldownSeconds - elapsed);
                    CooldownBanner.Visibility = Visibility.Visible;
                    CooldownText.Text =
                        $"Cooldown: {empId} already scanned. Wait {remaining}s.";
                    ScannerSubText.Text =
                        $"Scan ignored - cooldown active ({remaining}s remaining)";
                    return;
                }
            }

            // Record scan time FIRST to prevent rapid re-entry before DB write completes
            _lastScanTime[empId] = now;
            CooldownBanner.Visibility = Visibility.Collapsed;

            // Fix #7: resolve employee name immediately for live log
            string empName = DatabaseHelper.GetEmployeeName(empId);
            args.MatchedEmployeeName = empName;

            // Determine next log type in the strict sequence for today.
            // Returns null when the employee already has an OUT for today.
            string logType = DetermineLogType(empId);

            if (logType == null)
            {
                // Attendance already completed â€” reject the scan
                ScannerStatusText.Text =
                    $"{(string.IsNullOrEmpty(empName) ? empId : empName)}: " +
                    "Attendance already completed for today.";
                ScannerSubText.Text = "All 4 stages (IN - Break Start - Break End - OUT) recorded.";
                // Clear the cooldown entry so the message appears every scan, not just once
                _lastScanTime.Remove(empId);
                return;
            }

            try
            {
                long newId = DatabaseHelper.AddAttendanceLog(new AttendanceLog
                {
                    EmployeeId = empId,
                    LogType = logType,
                    LogTime = now,
                    VerificationMethod = "Biometric",
                    ConfidenceScore = args.MatchConfidence,
                    IsVerified = true,
                    Notes = $"Auto-scan  conf:{args.MatchConfidence:F0}%"
                });

                if (newId > 0)
                {
                    _liveLog.Insert(0, new AttendanceLog
                    {
                        LogId = newId,
                        EmployeeId = empId,
                        EmployeeName = string.IsNullOrEmpty(empName) ? empId : empName,
                        LogType = logType,
                        LogTime = now
                    });

                    string logLabel;
                    switch (logType)
                    {
                        case "IN": logLabel = "CLOCK IN"; break;
                        case "BREAK_START": logLabel = "BREAK START"; break;
                        case "BREAK_END": logLabel = "BREAK END"; break;
                        default: logLabel = "CLOCK OUT"; break;
                    }

                    string capturedLabel = $"Captured {now:HH:mm:ss} | {(string.IsNullOrEmpty(empName) ? empId : empName)} | Confidence: {args.MatchConfidence:F0}%";
                    ResetScanPreview();
                    FpImageLabel.Text = capturedLabel;
                    StartScanPreviewTimer();

                    ScannerSubText.Text =
                        $"Recorded: {empName} - {logLabel} at {now:HH:mm:ss}";

                    LiveLogScroll.ScrollToTop();
                    RefreshAttendanceLive(newId);

                    // â”€â”€ Display live fingerprint image â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                    // Converts the raw grayscale pixel data from the sensor into a
                    // WPF BitmapSource and shows it in place of the idle hand icon.
                    // Gracefully skipped when RawImageBytes is null (e.g. degraded
                    // capture or hardware that does not expose raw image bytes).
                    if (args.RawImageBytes != null
                        && args.ImageWidth > 0
                        && args.ImageHeight > 0)
                    {
                        BitmapSource fpBmp = CreateFingerprintBitmap(
                            args.RawImageBytes, args.ImageWidth, args.ImageHeight);

                        if (fpBmp != null)
                        {
                            ScanFingerprintImage.Source = fpBmp;
                            FpScanImageBorder.Visibility = Visibility.Visible;
                            ScannerIcon.Visibility = Visibility.Collapsed;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ScannerStatusText.Text = "Database error: " + ex.Message;
            }
        }

        /// <summary>
        ///  Returns the next expected log_type for this employee today,
        ///  following the strict sequence: IN â†’ BREAK_START â†’ BREAK_END â†’ OUT.
        ///  Returns <c>null</c> if the employee already has an OUT log for today
        ///  (attendance complete â€” scan must be rejected).
        /// </summary>
        private static string DetermineLogType(string employeeId)
        {
            try
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT log_type FROM attendance_logs
                        WHERE  employee_id = @eid
                          AND  DATE(log_time) = CURDATE()
                        ORDER  BY log_time DESC
                        LIMIT  1";

                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@eid", employeeId);
                        var result = cmd.ExecuteScalar();

                        // No log today â†’ first scan of the day is always IN
                        if (result == null || result == DBNull.Value)
                            return "IN";

                        switch (result.ToString())
                        {
                            case "IN": return "BREAK_START";
                            case "BREAK_START": return "BREAK_END";
                            case "BREAK_END": return "OUT";
                            case "OUT": return null; // attendance complete â€” reject scan
                            default: return "IN"; // unexpected state: restart sequence
                        }
                    }
                }
            }
            catch
            {
                return "IN";
            }
        }

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  CreateFingerprintBitmap
        //
        //  Converts raw 8-bit grayscale pixel data delivered by the sensor
        //  (via FingerprintCapturedEventArgs.RawImageBytes) into a frozen WPF
        //  BitmapSource that can be assigned directly to Image.Source.
        //
        //  Design notes
        //  â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        //  â€¢ Mirrors fingerprint_functions.CreateBitmap() but is static so it
        //    requires no fingerprint_functions instance at the UI layer.
        //  â€¢ Bgr24 chosen over Gray8 because WPF's Image control renders Bgr24
        //    correctly on all display configurations without needing a palette.
        //  â€¢ bmp.Freeze() makes the BitmapSource immutable and thread-safe;
        //    it can be assigned to Image.Source from the UI thread without
        //    InvalidOperationException even when created on a background thread.
        //  â€¢ All failures return null so callers can skip display gracefully.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private static BitmapSource CreateFingerprintBitmap(
            byte[] grayBytes, int width, int height)
        {
            try
            {
                if (grayBytes == null
                    || width <= 0
                    || height <= 0
                    || grayBytes.Length < width * height)
                    return null;

                // Expand 8-bit grayscale â†’ BGR24 (3 bytes per pixel).
                int stride = width * 3;
                var rgb = new byte[height * stride];
                int srcLen = width * height;

                for (int i = 0; i < srcLen; i++)
                {
                    byte v = grayBytes[i];
                    rgb[i * 3] = v;  // B
                    rgb[i * 3 + 1] = v;  // G
                    rgb[i * 3 + 2] = v;  // R
                }

                var bmp = BitmapSource.Create(
                    width, height,
                    96, 96,             // standard screen DPI
                    PixelFormats.Bgr24,
                    null,               // no palette needed for Bgr24
                    rgb,
                    stride);

                bmp.Freeze();   // immutable + thread-safe
                return bmp;
            }
            catch { return null; }
        }

        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
        //  PAYROLL MODULE  (UI built in code â€” C# 7.3 compatible)
        // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

        private void LoadPayrollPanel()
        {
            // Build the UI only once; subsequent calls just refresh data.
            if (!_payPanelBuilt)
            {
                BuildPayrollPanelUI();
                _payPanelBuilt = true;
            }

            try
            {
                var employees = DatabaseHelper.GetAllEmployees(statusFilter: "Active");
                _payEmpCombo.DisplayMemberPath = "FullName";
                _payEmpCombo.SelectedValuePath = "EmployeeId";
                TextSearch.SetTextPath(_payEmpCombo, "FullName");
                _payEmpCombo.ItemsSource = employees;

                var periods = DatabaseHelper.GetPayrollPeriods();
                _payPeriodCombo.DisplayMemberPath = "PayrollComboLabel";
                _payPeriodCombo.SelectedValuePath = "PeriodId";
                TextSearch.SetTextPath(_payPeriodCombo, "PayrollComboLabel");
                _payPeriodCombo.ItemsSource = periods;

                if (periods.Count > 0)
                    _payPeriodCombo.SelectedIndex = 0;

                _payStatusBar.Text =
                    "Select an employee and a pay period, then click \u2699 Process Payroll.";

                RefreshPayrollWorkflow();
                DatabaseHelper.LogActivity("Payroll View", "Opened payroll panel.");
            }
            catch (Exception ex)
            {
                _payStatusBar.Text = "Error loading payroll panel: " + ex.Message;
            }
        }

        // â”€â”€ Builds all payroll controls and attaches them to PayrollPanel â”€â”€
        // Corner radius shared by the Payroll tab's containers (matches the app's TableCard)
        private const double PayrollCornerRadius = 14;

        private void BuildPayrollPanelUI()
        {
            PayrollPanel.Children.Clear();

            var root = new Grid { Background = Brushes.Transparent, Margin = new Thickness(4, 18, 4, 4) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var toolbar = new Border { Padding = new Thickness(22, 18, 22, 18) };
            toolbar.SetResourceReference(StyleProperty, "StatCardStyle");
            toolbar.Padding = new Thickness(22, 18, 22, 18);
            Grid.SetRow(toolbar, 0);

            var toolWrap = new WrapPanel { Orientation = Orientation.Horizontal };

            _payEmpCombo = MakeCombo(220, "Employee");
            _payPeriodCombo = MakeCombo(240, "Pay Period");
            _payAllowance = MakeNumBox(100, "Allowance (\u20b1)");
            _payBonus = MakeNumBox(100, "Bonus (\u20b1)");
            _payCashAdv = MakeNumBox(100, "Cash Advance (\u20b1)");
            _payLoanDed = MakeNumBox(100, "Loan Ded. (\u20b1)");

            _payEmpCombo.DisplayMemberPath = "FullName";
            _payEmpCombo.SelectedValuePath = "EmployeeId";
            TextSearch.SetTextPath(_payEmpCombo, "FullName");

            _payPeriodCombo.DisplayMemberPath = "PayrollComboLabel";
            _payPeriodCombo.SelectedValuePath = "PeriodId";
            TextSearch.SetTextPath(_payPeriodCombo, "PayrollComboLabel");

            var formComboStyle = (Style)FindResource("FormComboStyle");
            _payEmpCombo.Style = formComboStyle;
            _payEmpCombo.Width = 220;
            _payEmpCombo.Height = 38;
            _payPeriodCombo.Style = formComboStyle;
            _payPeriodCombo.Width = 240;
            _payPeriodCombo.Height = 38;

            _payProcessBtn = PayToolbarButton("\uE768", "Process payroll", "AccentButton", new Thickness(0, 16, 0, 0));
            _payProcessBtn.Click += PayProcessBtn_Click;
            _payExportBtn = PayToolbarButton("\uE896", "Export report", "EmpActionBtn", new Thickness(8, 16, 0, 0));
            _payExportBtn.Click += PayExportBtn_Click;

            toolWrap.Children.Add(WrapControl(_payEmpCombo, "Employee", new Thickness(0, 0, 12, 0)));
            toolWrap.Children.Add(WrapControl(_payPeriodCombo, "Pay period", new Thickness(0, 0, 12, 0)));
            toolWrap.Children.Add(WrapControl(_payAllowance, "Allowance (\u20b1)", new Thickness(0, 0, 12, 0)));
            toolWrap.Children.Add(WrapControl(_payBonus, "Bonus (\u20b1)", new Thickness(0, 0, 12, 0)));
            toolWrap.Children.Add(WrapControl(_payCashAdv, "Cash advance (\u20b1)", new Thickness(0, 0, 12, 0)));
            toolWrap.Children.Add(WrapControl(_payLoanDed, "Loan deduction (\u20b1)", new Thickness(0, 0, 16, 0)));
            toolWrap.Children.Add(_payProcessBtn);
            toolWrap.Children.Add(CreatePayProcessAllButton());
            toolWrap.Children.Add(_payExportBtn);
            toolWrap.Children.Add(CreatePayNewPeriodButton());

            var toolStack = new StackPanel();
            toolStack.Children.Add(toolWrap);
            var divider = new Border { Height = 1, Margin = new Thickness(0, 16, 0, 0) };
            divider.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            toolStack.Children.Add(divider);
            toolStack.Children.Add(BuildPayrollWorkflowBar());
            toolbar.Child = toolStack;
            root.Children.Add(toolbar);

            var cards = new UniformGrid { Rows = 1, Margin = new Thickness(0, 16, 0, 0) };
            Grid.SetRow(cards, 1);

            _payLblGross = PaySummaryValue("TextPrimaryBrush");
            _payLblDed = PaySummaryValue("TextPrimaryBrush");
            _payLblNet = PaySummaryValue("AccentTextBrush");
            _payLblDays = PaySummaryValue("TextPrimaryBrush");
            _payLblDays.Text = "0";

            cards.Children.Add(MakeSummaryCard("Gross pay", _payLblGross, new Thickness(0, 0, 8, 0)));
            cards.Children.Add(MakeSummaryCard("Total deductions", _payLblDed, new Thickness(8, 0, 8, 0)));
            cards.Children.Add(MakeSummaryCard("Net pay", _payLblNet, new Thickness(8, 0, 8, 0)));
            cards.Children.Add(MakeSummaryCard("Days present", _payLblDays, new Thickness(8, 0, 0, 0)));
            root.Children.Add(cards);

            _payResultGrid = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                ColumnHeaderHeight = 42,
                RowHeight = 44,
                SelectionMode = DataGridSelectionMode.Single,
                CanUserResizeRows = false
            };
            _payResultGrid.SetResourceReference(Control.ForegroundProperty, "TextSecondaryBrush");
            _payResultGrid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "GridLineBrush");
            _payResultGrid.SetResourceReference(DataGrid.RowBackgroundProperty, "GridRowBgBrush");
            _payResultGrid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty, "GridRowAltBgBrush");
            if (TryFindResource("FadeInRow") is Style payRowStyle) _payResultGrid.RowStyle = payRowStyle;

            // Column definitions: (header, binding path, format, width)
            var cols = new (string Header, string Path, string Fmt, double W)[]
            {
                ("Employee",          "EmployeeName",        "{0}",          180),
                ("Monthly Rate",      "MonthlyRate",         "\u20b1{0:N2}", 130),
                ("Daily Rate",        "DailyRate",           "\u20b1{0:N2}", 110),
                ("Days Present",      "DaysPresent",         "{0}",          100),
                ("Days Absent",       "DaysAbsent",          "{0}",          100),
                ("Basic Salary",      "BasicSalary",         "\u20b1{0:N2}", 130),
                ("OT Hours",          "OvertimeHours",       "{0:N2}",        90),
                ("OT Pay",            "OvertimePay",         "\u20b1{0:N2}", 110),
                ("Reg Hol Pay",       "RegularHolidayPay",   "\u20b1{0:N2}", 110),
                ("Spl Hol Pay",       "SpecialHolidayPay",   "\u20b1{0:N2}", 110),
                ("Rest Day Pay",      "RestDayPay",          "\u20b1{0:N2}", 110),
                ("Rest Day OT",       "RestDayOvertimePay",  "\u20b1{0:N2}", 110),
                ("Reg Hol OT",        "RegularHolidayOvertimePay", "\u20b1{0:N2}", 110),
                ("Spl Hol OT",        "SpecialHolidayOvertimePay", "\u20b1{0:N2}", 110),
                ("Allowance",         "Allowance",           "\u20b1{0:N2}", 110),
                ("Bonus",             "Bonus",               "\u20b1{0:N2}", 100),
                ("Gross Pay",         "GrossPay",            "\u20b1{0:N2}", 130),
                ("Late Ded.",         "LateDeductions",      "\u20b1{0:N2}", 100),
                ("Absent Ded.",       "AbsenceDeductions",   "\u20b1{0:N2}", 110),
                ("Undertime Ded.",    "UndertimeDeductions", "\u20b1{0:N2}", 120),
                ("SSS",               "SSSDeduction",        "\u20b1{0:N2}", 100),
                ("PhilHealth",        "PhicDeduction",       "\u20b1{0:N2}", 110),
                ("Pag-IBIG",          "HDMFDeduction",       "\u20b1{0:N2}", 100),
                ("W/holding Tax",     "TaxDeduction",        "\u20b1{0:N2}", 120),
                ("Cash Advance",      "CashAdvance",         "\u20b1{0:N2}", 110),
                ("Loan Ded.",         "LoanDeductions",      "\u20b1{0:N2}", 100),
                ("Total Deductions",  "TotalDeductions",     "\u20b1{0:N2}", 140),
                ("Net Pay",           "NetPay",              "\u20b1{0:N2}", 130),
            };

            foreach (var col in cols)
            {
                if (col.Path == "EmployeeName")
                {
                    _payResultGrid.Columns.Add(new DataGridTemplateColumn
                    {
                        Header = "EMPLOYEE",
                        Width = 220,
                        SortMemberPath = "EmployeeName",
                        CellTemplate = (DataTemplate)System.Windows.Markup.XamlReader.Parse(
                            "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">" +
                            "<StackPanel Orientation=\"Horizontal\" VerticalAlignment=\"Center\">" +
                            "<Border Width=\"28\" Height=\"28\" CornerRadius=\"9\" Margin=\"0,0,10,0\" Background=\"{DynamicResource DangerBgBrush}\">" +
                            "<TextBlock Text=\"{Binding Initials}\" FontSize=\"10.5\" FontWeight=\"Bold\" Foreground=\"{DynamicResource AccentTextBrush}\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\"/></Border>" +
                            "<TextBlock Text=\"{Binding EmployeeName}\" FontWeight=\"SemiBold\" Foreground=\"{DynamicResource TextPrimaryBrush}\" VerticalAlignment=\"Center\" TextTrimming=\"CharacterEllipsis\"/>" +
                            "</StackPanel></DataTemplate>")
                    });
                    continue;
                }
                var column = new DataGridTextColumn
                {
                    Header = col.Header.ToUpperInvariant(),
                    Binding = new System.Windows.Data.Binding(col.Path) { StringFormat = col.Fmt },
                    Width = col.W
                };
                if (col.Path == "NetPay")
                {
                    var netStyle = new Style(typeof(TextBlock));
                    netStyle.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Bold));
                    netStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("TextPrimaryBrush")));
                    netStyle.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
                    column.ElementStyle = netStyle;
                }
                _payResultGrid.Columns.Add(column);
            }

            var gridCard = new ContentControl { Margin = new Thickness(0, 16, 0, 0), Content = _payResultGrid };
            gridCard.SetResourceReference(StyleProperty, "TableCard");
            Grid.SetRow(gridCard, 2);
            root.Children.Add(gridCard);

            _payStatusBar = new TextBlock { FontSize = 12, Text = "Ready." };
            _payStatusBar.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            var statusBorder = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 9, 16, 9),
                Margin = new Thickness(0, 12, 0, 0),
                Child = _payStatusBar
            };
            statusBorder.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            statusBorder.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            Grid.SetRow(statusBorder, 3);
            root.Children.Add(statusBorder);

            PayrollPanel.Children.Add(root);
        }

        // â”€â”€ UI factory helpers â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

        private Button PayToolbarButton(string glyph, string text, string styleKey, Thickness margin)
        {
            var b = new Button { Height = 38, Padding = new Thickness(16, 0, 16, 0), Margin = margin, VerticalAlignment = VerticalAlignment.Bottom };
            b.SetResourceReference(StyleProperty, styleKey);
            b.Height = 38;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });
            row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            b.Content = row;
            return b;
        }

        private static TextBlock PaySummaryValue(string brushKey)
        {
            var t = new TextBlock { Text = "\u20b10.00", FontSize = 24, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return t;
        }

        private static ComboBox MakeCombo(double width, string label)
        {
            var combo = new ComboBox { Width = width, Height = 38, IsTextSearchEnabled = true };
            try { combo.Style = (Style)Application.Current.FindResource("FormComboStyle"); } catch (Exception ex) { Logger.Warn("Could not apply FormComboStyle to combo box", ex); }
            return combo;
        }

        private static TextBox MakeNumBox(double width, string label)
        {
            return new TextBox
            {
                Text = "0",
                Width = width,
                Height = 38,
                Padding = new Thickness(10, 0, 10, 0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        private static StackPanel WrapControl(UIElement ctrl, string labelText, Thickness margin)
        {
            var sp = new StackPanel { Orientation = Orientation.Vertical, Margin = margin };
            var label = new TextBlock { Text = labelText, FontSize = 11, Margin = new Thickness(0, 0, 0, 5) };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            sp.Children.Add(label);
            sp.Children.Add(ctrl);
            return sp;
        }

        private static Border MakeSummaryCard(string title, TextBlock valueBlock, Thickness margin)
        {
            var sp = new StackPanel();
            var label = new TextBlock { Text = title, FontSize = 12 };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            sp.Children.Add(label);
            sp.Children.Add(valueBlock);
            var card = new Border { Margin = margin, Child = sp };
            card.SetResourceReference(StyleProperty, "StatCardStyle");
            card.Padding = new Thickness(20, 14, 20, 14);
            return card;
        }

        // â”€â”€ Process Payroll button handler â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private void PayExportBtn_Click(object sender, RoutedEventArgs e)
        {
            var emp = _payEmpCombo?.SelectedItem as EmployeeInfo;
            var period = _payPeriodCombo?.SelectedItem as PayrollPeriodItem;

            var dialog = new SaveFileDialog
            {
                Title = "Export Payroll Report",
                Filter = "Excel Workbook (*.xlsx)|*.xlsx|CSV File (*.csv)|*.csv",
                DefaultExt = ".xlsx",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = BuildPayrollExportFileName(emp, period)
            };

            if (dialog.ShowDialog(this) != true)
                return;

            try
            {
                if (_payExportBtn != null) _payExportBtn.IsEnabled = false;

                int? periodId = period == null ? (int?)null : period.PeriodId;
                var records = DatabaseHelper.GetPayrollExportRecords(emp?.EmployeeId, periodId);
                if (records.Count == 0)
                {
                    _payStatusBar.Text = "No saved payroll records found for the selected export filters.";
                    MessageBox.Show(
                        "No saved payroll records were found for the selected employee/pay period.",
                        "Nothing to Export",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                PayrollExportService.Export(records, dialog.FileName);

                _payStatusBar.Text = string.Format(
                    "Exported {0} payroll record{1} to {2}.",
                    records.Count,
                    records.Count == 1 ? "" : "s",
                    dialog.FileName);

                DatabaseHelper.LogActivity("Payroll Exported",
                    $"Exported {records.Count} payroll record(s) to {Path.GetFileName(dialog.FileName)}.");

                MessageBox.Show(
                    $"Payroll report exported successfully.\n\n{dialog.FileName}",
                    "Export Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                _payStatusBar.Text = "Export error: " + ex.Message;
                MessageBox.Show("Error exporting payroll report:\n\n" + ex.Message,
                    "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (_payExportBtn != null) _payExportBtn.IsEnabled = true;
            }
        }

        private static string BuildPayrollExportFileName(EmployeeInfo emp, PayrollPeriodItem period)
        {
            string employeePart = emp == null ? "All Employees" : emp.FullName;
            string periodPart = period == null ? "All Periods" : period.PeriodName;
            string raw = $"Payroll Report - {employeePart} - {periodPart}.xlsx";

            foreach (char invalid in Path.GetInvalidFileNameChars())
                raw = raw.Replace(invalid, '_');

            return raw;
        }

        private void PayProcessBtn_Click(object sender, RoutedEventArgs e)
        {
            var emp = _payEmpCombo.SelectedItem as EmployeeInfo;
            if (emp == null)
            {
                MessageBox.Show("Please select an employee.", "Validation",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var period = _payPeriodCombo.SelectedItem as PayrollPeriodItem;
            if (period == null)
            {
                MessageBox.Show("Please select a payroll period.", "Validation",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            decimal allowance, bonus, cashAdv, loanDed;
            decimal.TryParse(_payAllowance.Text, out allowance);
            decimal.TryParse(_payBonus.Text, out bonus);
            decimal.TryParse(_payCashAdv.Text, out cashAdv);
            decimal.TryParse(_payLoanDed.Text, out loanDed);

            _payStatusBar.Text = string.Format("Processing payroll for {0}\u2026", emp.FullName);
            _payProcessBtn.IsEnabled = false;

            try
            {
                var result = DatabaseHelper.ProcessPayrollForEmployee(
                    emp.EmployeeId, period.PeriodId,
                    allowance, bonus, cashAdv, loanDed);

                _payLblGross.Text = string.Format("\u20b1{0:N2}", result.GrossPay);
                _payLblDed.Text = string.Format("\u20b1{0:N2}", result.TotalDeductions);
                _payLblNet.Text = string.Format("\u20b1{0:N2}", result.NetPay);
                _payLblDays.Text = result.DaysPresent.ToString();

                RefreshPayrollWorkflow();

                _payStatusBar.Text = string.Format(
                    "\u2714 Payroll processed for {0} | {1} | Net Pay: \u20b1{2:N2}  \u2014 {3:HH:mm:ss}",
                    emp.FullName, period.PayrollComboLabel, result.NetPay, DateTime.Now);
                if (result.IncompleteLogDays.Count > 0)
                    _payStatusBar.Text += " | " + result.IncompleteLogNote;

                MessageBox.Show(
                    string.Format(
                        "Payroll computed for {0}\n\n" +
                        "  Basic Salary    : \u20b1{1:N2}\n" +
                        "  Overtime Pay    : \u20b1{2:N2}\n" +
                        "  Gross Pay       : \u20b1{3:N2}\n\n" +
                        "  SSS             : \u20b1{4:N2}\n" +
                        "  PhilHealth      : \u20b1{5:N2}\n" +
                        "  Pag-IBIG        : \u20b1{6:N2}\n" +
                        "  Withholding Tax : \u20b1{7:N2}\n" +
                        "  Late / Absent   : \u20b1{8:N2}\n" +
                        "  Total Deductions: \u20b1{9:N2}\n\n" +
                        "  NET PAY         : \u20b1{10:N2}",
                        emp.FullName,
                        result.BasicSalary, result.OvertimePay, result.GrossPay,
                        result.SSSDeduction, result.PhicDeduction, result.HDMFDeduction,
                        result.TaxDeduction,
                        result.LateDeductions + result.AbsenceDeductions,
                        result.TotalDeductions, result.NetPay)
                    + (result.Bonus > 0m
                        ? string.Format("\n\nBonus \u20b1{0:N2}, of which \u20b1{1:N2} is tax-exempt (\u20b1{2:N0} yearly limit).",
                            result.Bonus, result.ExemptBonus, PayrollCalculator.TaxExemptBonusLimit)
                        : "")
                    + (result.IncompleteLogDays.Count > 0 ? "\n\n" + result.IncompleteLogNote : ""),
                    "Payroll Computed",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                _payStatusBar.Text = "Error: " + ex.Message;
                MessageBox.Show("Error processing payroll:\n\n" + ex.Message,
                    "Payroll Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _payProcessBtn.IsEnabled = true;
            }
        }
    }

    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    //  Activity log entry model
    // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public class ActivityEntry
    {
        public string ActivityType { get; set; }
        public string Description { get; set; }
        public string TimeStr { get; set; }
        public string Icon { get; set; }
    }
}
