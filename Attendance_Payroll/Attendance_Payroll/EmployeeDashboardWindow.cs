using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Attendance.Shared;

namespace Attendance_Payroll
{
    public class EmployeeDashboardWindow : Window
    {
        private readonly string _empId;
        private readonly string _name;
        private readonly DispatcherTimer _clock;
        private readonly TextBlock _clockText;
        private readonly ContentControl _page;
        private readonly List<Button> _navButtons = new List<Button>();
        private WorkSchedule _schedule;
        private Button _themeButton;
        private TextBlock _themeIcon;
        private TextBlock _pageTitle;
        private Border _leaveBadge;
        private TextBlock _leaveBadgeText;
        private static readonly string[] PageNames = { "My dashboard", "My attendance", "My payslips", "My leave", "Holidays" };
        private List<LeaveTypeItem> _types = new List<LeaveTypeItem>();

        private ComboBox _lvType;
        private DatePicker _lvStart, _lvEnd;
        private TextBox _lvReason;
        private TextBlock _lvDays, _lvError;

        public EmployeeDashboardWindow()
        {
            _empId = DatabaseHelper.CurrentEmployeeId ?? "";
            _name = string.IsNullOrWhiteSpace(DatabaseHelper.CurrentFullName) ? DatabaseHelper.CurrentUsername : DatabaseHelper.CurrentFullName;

            string savedTheme = EmployeeThemeStore.Load(_empId);
            ThemeManager.ApplyTheme(string.IsNullOrWhiteSpace(savedTheme) ? ThemeManager.Dark : savedTheme, persist: false, logActivity: false);

            Title = "TTP Attendance & Payroll";
            Width = 1280;
            Height = 820;
            MinWidth = 1040;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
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
            backdrop.SetResourceReference(StyleProperty, "BackdropShapes");
            Grid.SetRowSpan(backdrop, 2);
            layout.Children.Add(backdrop);
            layout.Children.Add(BuildTitleBar());

            var shell = new Grid();
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(shell, 1);
            layout.Children.Add(shell);

            shell.Children.Add(BuildSidebar());

            var main = new Grid { Margin = new Thickness(12, 16, 24, 16) };
            main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });
            main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(main, 1);
            shell.Children.Add(main);

            var header = new Grid { Margin = new Thickness(4, 0, 4, 4) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _pageTitle = Text("My dashboard", "TextPrimaryBrush", 30, FontWeights.Bold);
            _pageTitle.VerticalAlignment = VerticalAlignment.Bottom;
            header.Children.Add(_pageTitle);

            var chips = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 2) };
            var clockPill = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 0, 14, 0), Height = 40, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 0) };
            clockPill.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            clockPill.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            var clockRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            dot.SetResourceReference(Shape.FillProperty, "OkFgBrush");
            _clockText = Text("", "TextSecondaryBrush", 13, FontWeights.Normal);
            clockRow.Children.Add(dot);
            clockRow.Children.Add(_clockText);
            clockPill.Child = clockRow;
            chips.Children.Add(clockPill);
            chips.Children.Add(BuildUserChip());
            Grid.SetColumn(chips, 1);
            header.Children.Add(chips);
            main.Children.Add(header);

            _page = new ContentControl { Margin = new Thickness(4, 18, 4, 0) };
            Grid.SetRow(_page, 1);
            main.Children.Add(_page);

            Content = layout;
            WindowChromeSupport.Attach(this);

            _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clock.Tick += (s, e) => UpdateClock();
            UpdateClock();
            _clock.Start();
            Closed += (s, e) =>
            {
                _clock.Stop();
                ThemeManager.Initialize();
            };

            Loaded += (s, e) =>
            {
                ThemeManager.ApplyToWindow(this);
                try { _schedule = DatabaseHelper.GetDefaultSchedule(); }
                catch (Exception ex) { Logger.Warn("Could not load the work schedule", ex); }
                try { _types = LeaveRepository.GetTypes(); }
                catch (Exception ex) { Logger.Warn("Could not load leave types", ex); }
                ShowPage(0);
            };
        }

        private void ToggleTheme()
        {
            string target = ThemeManager.IsDark ? ThemeManager.Light : ThemeManager.Dark;
            ThemeManager.ApplyTheme(target, persist: false, logActivity: false);
            EmployeeThemeStore.Save(_empId, target);
            ThemeManager.ApplyToWindow(this);
            UpdateThemeButton();
            ShowPage(_currentPage);
        }

        private void UpdateThemeButton()
        {
            if (_themeButton == null) return;
            bool dark = ThemeManager.IsDark;
            _themeIcon.Text = dark ? "\uE706" : "\uE708";
            _themeButton.ToolTip = dark ? "Switch to light mode" : "Switch to dark mode";
        }

        private Border BuildUserChip()
        {
            var chip = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(5, 0, 14, 0), Height = 44, BorderThickness = new Thickness(1) };
            chip.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
            chip.SetResourceReference(Border.BorderBrushProperty, "GlassEdgeBrush");
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var avatar = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 0) };
            avatar.SetResourceReference(Border.BackgroundProperty, "DangerBgBrush");
            avatar.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            var initials = Text(Initials(_name), "AccentTextBrush", 12, FontWeights.Bold);
            initials.HorizontalAlignment = HorizontalAlignment.Center;
            initials.VerticalAlignment = VerticalAlignment.Center;
            avatar.Child = initials;
            row.Children.Add(avatar);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 200 };
            var nameText = Text(_name, "TextPrimaryBrush", 13, FontWeights.SemiBold);
            nameText.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(nameText);
            string position = "";
            try { position = EmployeePortalRepository.GetPosition(_empId); }
            catch (Exception ex) { Logger.Warn("Could not load the employee's position", ex); }
            var sub = Text(_empId + (position.Length > 0 ? "  \u00B7  " + position : ""), "TextMutedBrush", 11, FontWeights.Normal);
            sub.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(sub);
            row.Children.Add(text);
            chip.Child = row;
            return chip;
        }

        private static string Greeting()
        {
            int h = DateTime.Now.Hour;
            return h < 12 ? "Good morning" : h < 18 ? "Good afternoon" : "Good evening";
        }

        private static string FirstName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            return name.Trim().Split(' ')[0];
        }

        private void UpdateClock()
        {
            _clockText.Text = DateTime.Now.ToString("ddd, MMM d") + "  -  " + DateTime.Now.ToString("h:mm:ss tt").ToLowerInvariant();
        }

        private Grid BuildTitleBar()
        {
            var bar = new Grid { Height = 40 };
            var line = new Border { BorderThickness = new Thickness(0, 0, 0, 1) };
            line.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            bar.Children.Add(line);
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), IsHitTestVisible = false };
            var logoHost = new Border { Width = 28, Height = 20, CornerRadius = new CornerRadius(5), Background = Brushes.White };
            var logo = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/TTP.png")), Stretch = Stretch.Uniform, Margin = new Thickness(2) };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            logoHost.Child = logo;
            left.Children.Add(logoHost);
            var title = Text(Title, "TextSecondaryBrush", 12, FontWeights.Normal);
            title.Margin = new Thickness(10, 0, 0, 0);
            left.Children.Add(title);
            bar.Children.Add(left);
            var caps = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            caps.Children.Add(Caption("CaptionButton", SystemCommands.MinimizeWindowCommand, "M0,5 H10", null));
            caps.Children.Add(Caption("CaptionButton", SystemCommands.MaximizeWindowCommand, "M0.5,0.5 H9.5 V9.5 H0.5 Z", "MaximizeGlyph"));
            caps.Children.Add(Caption("CaptionCloseButton", SystemCommands.CloseWindowCommand, "M0,0 L10,10 M10,0 L0,10", null));
            bar.Children.Add(caps);
            return bar;
        }

        private Button Caption(string style, ICommand command, string glyph, string name)
        {
            var b = new Button { Command = command };
            b.SetResourceReference(StyleProperty, style);
            var p = new Path { Data = Geometry.Parse(glyph), StrokeThickness = 1, SnapsToDevicePixels = true };
            p.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1) });
            if (name != null) RegisterName(name, p);
            b.Content = p;
            return b;
        }

        private static Style _railStyle;

        private static Style RailStyle()
        {
            if (_railStyle != null) return _railStyle;
            _railStyle = (Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""Button"">
    <Setter Property=""Foreground"" Value=""{DynamicResource TextMutedBrush}""/>
    <Setter Property=""Background"" Value=""Transparent""/>
    <Setter Property=""BorderBrush"" Value=""Transparent""/>
    <Setter Property=""BorderThickness"" Value=""1""/>
    <Setter Property=""Width"" Value=""48""/>
    <Setter Property=""Height"" Value=""48""/>
    <Setter Property=""Margin"" Value=""0,0,0,6""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""FocusVisualStyle"" Value=""{x:Null}""/>
    <Setter Property=""ToolTipService.Placement"" Value=""Right""/>
    <Setter Property=""ToolTipService.InitialShowDelay"" Value=""250""/>
    <Setter Property=""Template"">
        <Setter.Value>
            <ControlTemplate TargetType=""Button"">
                <Border x:Name=""Box"" CornerRadius=""14"" Background=""{TemplateBinding Background}""
                        BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"">
                    <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property=""IsMouseOver"" Value=""True"">
                        <Setter TargetName=""Box"" Property=""Background"" Value=""{DynamicResource HoverBrush}""/>
                        <Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>");
            return _railStyle;
        }

        private Button RailButton(string glyph, string tip, out TextBlock icon)
        {
            var b = new Button { Style = RailStyle(), ToolTip = tip, HorizontalAlignment = HorizontalAlignment.Center };
            var grid = new Grid { Width = 48, Height = 48 };
            icon = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 18,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            icon.SetBinding(TextBlock.ForegroundProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1) });
            grid.Children.Add(icon);
            b.Content = grid;
            return b;
        }

        private Border BuildSidebar()
        {
            var side = new Border { CornerRadius = new CornerRadius(22), Margin = new Thickness(16, 16, 8, 16), Padding = new Thickness(0, 14, 0, 14) };
            side.SetResourceReference(StyleProperty, "GlassCard");
            side.CornerRadius = new CornerRadius(22);
            side.Margin = new Thickness(16, 16, 8, 16);
            side.Padding = new Thickness(0, 14, 0, 14);
            var dock = new DockPanel();

            var logoHost = new Border { Width = 52, Height = 38, CornerRadius = new CornerRadius(11), Background = Brushes.White, Margin = new Thickness(0, 2, 0, 22), HorizontalAlignment = HorizontalAlignment.Center, ToolTip = "TTP Attendance & Payroll" };
            var logo = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/TTP.png")), Stretch = Stretch.Uniform, Margin = new Thickness(4) };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            logoHost.Child = logo;
            DockPanel.SetDock(logoHost, Dock.Top);
            dock.Children.Add(logoHost);

            TextBlock ignored;
            var logout = RailButton("\uE7E8", "Log out", out ignored);
            logout.Click += Logout_Click;
            DockPanel.SetDock(logout, Dock.Bottom);
            dock.Children.Add(logout);

            _themeButton = RailButton("\uE706", "Switch theme", out _themeIcon);
            _themeButton.Click += (s, e) => ToggleTheme();
            DockPanel.SetDock(_themeButton, Dock.Bottom);
            dock.Children.Add(_themeButton);

            var divider = new Border { Height = 1, Width = 40, Margin = new Thickness(0, 4, 0, 10) };
            divider.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            DockPanel.SetDock(divider, Dock.Bottom);
            dock.Children.Add(divider);

            var nav = new StackPanel();
            string[] glyphs = { "\uE80F", "\uE823", "\uE8C7", "\uE787", "\uE734" };
            for (int i = 0; i < PageNames.Length; i++)
            {
                int index = i;
                TextBlock icon;
                var b = RailButton(glyphs[i], PageNames[i], out icon);
                if (i == 3)
                {
                    _leaveBadgeText = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    _leaveBadge = new Border { MinWidth = 16, Height = 16, CornerRadius = new CornerRadius(8), Padding = new Thickness(4, 0, 4, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 5, 0), Visibility = Visibility.Collapsed, Child = _leaveBadgeText };
                    _leaveBadge.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
                    ((Grid)b.Content).Children.Add(_leaveBadge);
                }
                b.Click += (s, e) => ShowPage(index);
                _navButtons.Add(b);
                nav.Children.Add(b);
            }
            dock.Children.Add(nav);
            side.Child = dock;
            UpdateThemeButton();
            return side;
        }

        private void UpdateLeaveBadge()
        {
            if (_leaveBadge == null) return;
            try
            {
                int pending = LeaveRepository.GetRequests("Pending", "", null, null)
                    .Count(r => string.Equals(r.EmployeeId, _empId, StringComparison.OrdinalIgnoreCase));
                _leaveBadgeText.Text = pending > 9 ? "9+" : pending.ToString();
                _leaveBadge.Visibility = pending > 0 ? Visibility.Visible : Visibility.Collapsed;
                _leaveBadge.ToolTip = pending + " pending request(s)";
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not count pending leave for the badge", ex);
                _leaveBadge.Visibility = Visibility.Collapsed;
            }
        }

        private static string Initials(string name)
        {
            var parts = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            string a = parts[0].Substring(0, 1);
            string b = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1) : "";
            return (a + b).ToUpperInvariant();
        }

        private int _currentPage;

        private void ShowPage(int index)
        {
            _currentPage = index;
            for (int i = 0; i < _navButtons.Count; i++)
            {
                var b = _navButtons[i];
                bool on = i == index;
                if (on)
                {
                    b.SetResourceReference(Control.BackgroundProperty, "DangerBgBrush");
                    b.SetResourceReference(Control.BorderBrushProperty, "AccentBrush");
                    b.SetResourceReference(Control.ForegroundProperty, "AccentTextBrush");
                }
                else
                {
                    b.ClearValue(Control.BackgroundProperty);
                    b.ClearValue(Control.BorderBrushProperty);
                    b.ClearValue(Control.ForegroundProperty);
                }
            }
            if (_pageTitle != null && index >= 0 && index < PageNames.Length) _pageTitle.Text = PageNames[index];
            UpdateLeaveBadge();

            FrameworkElement content;
            switch (index)
            {
                case 1: content = BuildAttendancePage(); break;
                case 2: content = BuildPayslipsPage(); break;
                case 3: content = BuildLeavePage(); break;
                case 4: content = BuildHolidaysPage(); break;
                default: content = BuildDashboardPage(); break;
            }
            _page.Content = content;
        }

        private FrameworkElement BuildDashboardPage()
        {
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var root = new StackPanel();
            scroll.Content = root;

            var hello = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            hello.Children.Add(Text(Greeting() + ", " + FirstName(_name), "TextPrimaryBrush", 20, FontWeights.SemiBold));
            var helloSub = Text("Here's your attendance, pay and leave at a glance.", "TextMutedBrush", 13, FontWeights.Normal);
            helloSub.Margin = new Thickness(0, 3, 0, 0);
            hello.Children.Add(helloSub);
            root.Children.Add(hello);

            DateTime cutStart, cutEnd;
            EmployeePortalRepository.CutOff(DateTime.Today, out cutStart, out cutEnd);
            string cutText = cutStart.ToString("MMM d") + " - " + cutEnd.ToString("d") + " cut-off";

            var stats = new UniformGrid { Rows = 1, Columns = 4, Margin = new Thickness(0, 0, 0, 14) };
            int present = 0, late = 0, lateMinutes = 0, absent = 0;
            bool statsOk = true;
            try { CountCutOff(cutStart, cutEnd, out present, out late, out lateMinutes, out absent); }
            catch (Exception ex) { statsOk = false; Logger.Warn("Could not load the employee's attendance summary", ex); }
            stats.Children.Add(StatCard("Days present", statsOk ? present.ToString() : "-", cutText, null, new Thickness(0, 0, 7, 0)));
            stats.Children.Add(StatCard("Late arrivals", statsOk ? late.ToString() : "-", statsOk ? (late == 0 ? "On time so far" : lateMinutes + " minutes in total") : "Unavailable", late > 0 ? "WarnFgBrush" : null, new Thickness(7, 0, 7, 0)));
            stats.Children.Add(StatCard("Absences", statsOk ? absent.ToString() : "-", "This cut-off, up to yesterday", absent > 0 ? "AccentTextBrush" : null, new Thickness(7, 0, 7, 0)));
            string leaveValue = "-", leaveCap = "Unavailable";
            try
            {
                var vac = LeaveRepository.GetBalances(_empId, DateTime.Today.Year, _types)
                    .FirstOrDefault(b => string.Equals(b.LeaveName, "Vacation", StringComparison.OrdinalIgnoreCase));
                if (vac != null && vac.Allowance.HasValue)
                {
                    leaveValue = vac.RemainingText;
                    leaveCap = "of " + vac.AllowanceText + " days in " + DateTime.Today.Year;
                }
            }
            catch (Exception ex) { Logger.Warn("Could not load the employee's leave balance", ex); }
            stats.Children.Add(StatCard("Vacation leave left", leaveValue, leaveCap, "OkFgBrush", new Thickness(7, 0, 0, 0)));
            root.Children.Add(stats);

            var mid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var today = BuildTodayCard();
            today.Margin = new Thickness(0, 0, 7, 0);
            mid.Children.Add(today);
            var slip = BuildLatestPayslipCard();
            slip.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetColumn(slip, 1);
            mid.Children.Add(slip);
            root.Children.Add(mid);

            var lower = new Grid();
            lower.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
            lower.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            lower.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });
            var leaveCard = BuildLeaveListCard(3, true);
            leaveCard.Margin = new Thickness(0, 0, 7, 0);
            lower.Children.Add(leaveCard);
            var balance = BuildBalanceCard();
            balance.Margin = new Thickness(7, 0, 7, 0);
            Grid.SetColumn(balance, 1);
            lower.Children.Add(balance);
            var holidays = BuildHolidayCard(3);
            holidays.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetColumn(holidays, 2);
            lower.Children.Add(holidays);
            root.Children.Add(lower);
            return scroll;
        }

        private void CountCutOff(DateTime start, DateTime end, out int present, out int late, out int lateMinutes, out int absent)
        {
            present = late = lateMinutes = absent = 0;
            var rows = DatabaseHelper.GetDailyAttendanceBreakdown(_empId, start, end);
            var byDay = new Dictionary<DateTime, DailyAttendanceRow>();
            foreach (var r in rows) byDay[r.LogDate.Date] = r;
            TimeSpan lateAfter = _schedule == null ? new TimeSpan(8, 10, 0) : _schedule.ShiftStart.Add(TimeSpan.FromMinutes(_schedule.GracePeriodMinutes));
            TimeSpan shiftStart = _schedule == null ? new TimeSpan(8, 0, 0) : _schedule.ShiftStart;

            foreach (var r in rows)
            {
                if (!r.TimeIn.HasValue) continue;
                present++;
                if (r.TimeIn.Value.TimeOfDay > lateAfter)
                {
                    late++;
                    lateMinutes += (int)(r.TimeIn.Value.TimeOfDay - shiftStart).TotalMinutes;
                }
            }

            DateTime last = DateTime.Today.AddDays(-1) < end ? DateTime.Today.AddDays(-1) : end;
            for (var d = start; d <= last; d = d.AddDays(1))
            {
                if (d.DayOfWeek == DayOfWeek.Sunday) continue;
                DailyAttendanceRow row;
                if (byDay.TryGetValue(d, out row) && row.TimeIn.HasValue) continue;
                string htype;
                if (DatabaseHelper.IsHoliday(d, out htype)) continue;
                bool paid;
                if (DatabaseHelper.HasApprovedLeave(_empId, d, out paid)) continue;
                absent++;
            }
        }

        private Border BuildTodayCard()
        {
            var card = Card();
            var body = new StackPanel();
            card.Child = body;
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            head.Children.Add(Text("Today", "TextPrimaryBrush", 14, FontWeights.SemiBold));
            body.Children.Add(head);

            DailyAttendanceRow row = null;
            try { row = DatabaseHelper.GetDailyAttendanceBreakdown(_empId, DateTime.Today, DateTime.Today).FirstOrDefault(); }
            catch (Exception ex)
            {
                Logger.Warn("Could not load today's attendance", ex);
                body.Children.Add(Text("Could not load today's attendance.", "TextDimBrush", 12, FontWeights.Normal));
                return card;
            }

            string status, bg, fg;
            if (row == null || !row.TimeIn.HasValue) { status = "Not clocked in"; bg = "CardAltBgBrush"; fg = "TextMutedBrush"; }
            else if (row.TimeOut.HasValue) { status = "Clocked out"; bg = "InfoBgBrush"; fg = "InfoFgBrush"; }
            else if (row.BreakStart.HasValue && !row.BreakEnd.HasValue) { status = "On break"; bg = "WarnBgBrush"; fg = "WarnFgBrush"; }
            else { status = "Clocked in"; bg = "OkBgBrush"; fg = "OkFgBrush"; }
            var pill = Pill(status, bg, fg);
            pill.Margin = new Thickness(10, 0, 0, 0);
            head.Children.Add(pill);

            var slots = new UniformGrid { Rows = 2, Columns = 2, VerticalAlignment = VerticalAlignment.Center };
            slots.Children.Add(Slot("Time in", row?.TimeIn, new Thickness(0, 0, 5, 5)));
            slots.Children.Add(Slot("Break start", row?.BreakStart, new Thickness(5, 0, 0, 5)));
            slots.Children.Add(Slot("Break end", row?.BreakEnd, new Thickness(0, 5, 5, 0)));
            slots.Children.Add(Slot("Time out", row?.TimeOut, new Thickness(5, 5, 0, 0)));
            var todayRow = new Grid();
            todayRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            todayRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var ringHost = new Grid { Width = 128, Height = 128, Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center };
            todayRow.Children.Add(ringHost);
            Grid.SetColumn(slots, 1);
            todayRow.Children.Add(slots);
            body.Children.Add(todayRow);

            double shiftHours = _schedule == null ? 8 : Math.Max(1, _schedule.StandardHoursPerDay);
            double worked = 0;
            if (row != null && row.TimeIn.HasValue)
            {
                DateTime endAt = row.TimeOut ?? DateTime.Now;
                worked = (endAt - row.TimeIn.Value).TotalHours;
                if (row.BreakStart.HasValue)
                {
                    DateTime breakEnd = row.BreakEnd ?? (row.TimeOut.HasValue ? row.TimeOut.Value : DateTime.Now);
                    worked -= Math.Max(0, (breakEnd - row.BreakStart.Value).TotalHours);
                }
                worked = Math.Max(0, worked);
            }
            string shiftText = _schedule == null ? "" : " (" + DateTime.Today.Add(_schedule.ShiftStart).ToString("h:mm tt").ToLowerInvariant() + " - " + DateTime.Today.Add(_schedule.ShiftEnd).ToString("h:mm tt").ToLowerInvariant() + ")";
            int wh = (int)worked, wm = (int)((worked - wh) * 60);
            BuildHoursRing(ringHost, Math.Min(1.0, worked / shiftHours), wh + "h " + wm + "m", "of a " + shiftHours.ToString("0.#") + "h shift");
            var hours = Text("Shift" + (shiftText.Length > 0 ? shiftText.Trim() : ": default schedule"), "TextMutedBrush", 12, FontWeights.Normal);
            hours.Margin = new Thickness(0, 12, 0, 0);
            body.Children.Add(hours);
            return card;
        }

        private static void BuildHoursRing(Grid host, double fraction, string value, string caption)
        {
            const double size = 128, stroke = 10;
            double r = (size - stroke) / 2;
            var track = new Ellipse { Width = size, Height = size, StrokeThickness = stroke };
            track.SetResourceReference(Shape.StrokeProperty, "LineBrush");
            host.Children.Add(track);
            if (fraction > 0.001)
            {
                Shape arc;
                if (fraction >= 0.999)
                {
                    arc = new Ellipse { Width = size, Height = size };
                }
                else
                {
                    double a0 = -Math.PI / 2, a1 = a0 + 2 * Math.PI * fraction;
                    double c = size / 2;
                    var fig = new PathFigure { StartPoint = new Point(c + r * Math.Cos(a0), c + r * Math.Sin(a0)), IsClosed = false, IsFilled = false };
                    fig.Segments.Add(new ArcSegment(new Point(c + r * Math.Cos(a1), c + r * Math.Sin(a1)), new Size(r, r), 0, fraction > 0.5, SweepDirection.Clockwise, true));
                    var geo = new PathGeometry();
                    geo.Figures.Add(fig);
                    arc = new Path { Data = geo, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                }
                arc.StrokeThickness = stroke;
                arc.SetResourceReference(Shape.StrokeProperty, "InfoFgBrush");
                host.Children.Add(arc);
            }
            var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var big = Text(value, "TextPrimaryBrush", 19, FontWeights.Bold);
            big.HorizontalAlignment = HorizontalAlignment.Center;
            var cap = Text(caption, "TextMutedBrush", 10.5, FontWeights.Normal);
            cap.HorizontalAlignment = HorizontalAlignment.Center;
            center.Children.Add(big);
            center.Children.Add(cap);
            host.Children.Add(center);
        }

        private Border Slot(string label, DateTime? value, Thickness margin)
        {
            var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(12, 10, 12, 10), Margin = margin };
            b.SetResourceReference(Border.BackgroundProperty, "InputBgBrush");
            b.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            var s = new StackPanel();
            s.Children.Add(Text(label, "TextMutedBrush", 11, FontWeights.Normal));
            var v = value.HasValue
                ? Text(value.Value.ToString("h:mm tt").ToLowerInvariant(), "TextPrimaryBrush", 17, FontWeights.SemiBold)
                : Text("Not yet", "TextDimBrush", 15, FontWeights.Normal);
            v.Margin = new Thickness(0, 4, 0, 0);
            s.Children.Add(v);
            b.Child = s;
            return b;
        }

        private Border BuildLatestPayslipCard()
        {
            var card = Card();
            var body = new StackPanel();
            card.Child = body;
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var link = LinkButton("See all");
            link.Click += (s, e) => ShowPage(2);
            DockPanel.SetDock(link, Dock.Right);
            head.Children.Add(link);
            head.Children.Add(Text("Latest payslip", "TextPrimaryBrush", 14, FontWeights.SemiBold));
            body.Children.Add(head);

            MyPayslipItem latest = null;
            try { latest = EmployeePortalRepository.GetMyPayslips(_empId).FirstOrDefault(); }
            catch (Exception ex)
            {
                Logger.Warn("Could not load the employee's payslips", ex);
                body.Children.Add(Text("Could not load your payslips.", "TextDimBrush", 12, FontWeights.Normal));
                return card;
            }
            if (latest == null)
            {
                body.Children.Add(Text("No approved payslips yet. They appear here once payroll for a period is approved.", "TextDimBrush", 12, FontWeights.Normal, true));
                return card;
            }

            var net = new StackPanel { Orientation = Orientation.Horizontal };
            net.Children.Add(Text(Peso(latest.NetPay), latest.NetPay < 0 ? "AccentTextBrush" : "TextPrimaryBrush", 28, FontWeights.Bold));
            var netCap = Text("Net pay  ·  " + latest.RangeText, "TextMutedBrush", 12, FontWeights.Normal);
            netCap.VerticalAlignment = VerticalAlignment.Bottom;
            netCap.Margin = new Thickness(10, 0, 0, 6);
            net.Children.Add(netCap);
            body.Children.Add(net);

            var rows = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            AddPair(rows, 0, "Gross pay", Peso(latest.GrossPay));
            AddPair(rows, 1, "Total deductions", Peso(latest.TotalDeductions));
            AddPair(rows, 2, "Pay date", latest.PayDate.HasValue ? latest.PayDate.Value.ToString("MMM d, yyyy") : "Not set");
            body.Children.Add(rows);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            var view = SmallButton("View payslip", "AccentButton");
            view.Click += (s, e) => OpenPayslip(latest);
            buttons.Children.Add(view);
            body.Children.Add(buttons);
            return card;
        }

        private static void AddPair(Grid g, int row, string label, string value)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = Text(label, "TextMutedBrush", 13, FontWeights.Normal);
            l.Margin = new Thickness(0, 0, 0, 6);
            var v = Text(value, "TextPrimaryBrush", 13, FontWeights.Normal);
            Grid.SetRow(l, row);
            Grid.SetRow(v, row);
            Grid.SetColumn(v, 1);
            g.Children.Add(l);
            g.Children.Add(v);
        }

        private void OpenPayslip(MyPayslipItem item)
        {
            try
            {
                var slips = PayrollWorkflow.GetPayslips(item.PeriodId, _empId);
                if (slips.Count == 0)
                {
                    MessageBox.Show(this, "That payslip is no longer available.", "Payslip", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                new PayslipWindow(slips, "Payslip — " + item.PeriodName) { Owner = this }.Show();
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not open payslip for period " + item.PeriodId, ex);
                MessageBox.Show(this, "Could not open the payslip: " + ex.Message, "Payslip", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private Border BuildLeaveListCard(int limit, bool compact)
        {
            var card = Card();
            var body = new StackPanel();
            card.Child = body;
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            if (compact)
            {
                var link = LinkButton("New request");
                link.Click += (s, e) => ShowPage(3);
                DockPanel.SetDock(link, Dock.Right);
                head.Children.Add(link);
            }
            head.Children.Add(Text(compact ? "My leave requests" : "Requests", "TextPrimaryBrush", 14, FontWeights.SemiBold));
            body.Children.Add(head);

            List<LeaveRequestRow> rows;
            try
            {
                rows = LeaveRepository.GetRequests("All", "", null, null)
                    .Where(r => string.Equals(r.EmployeeId, _empId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load the employee's leave requests", ex);
                body.Children.Add(Text("Could not load your leave requests.", "TextDimBrush", 12, FontWeights.Normal));
                return card;
            }
            if (rows.Count == 0)
            {
                body.Children.Add(Text("You haven't filed any leave yet.", "TextDimBrush", 12, FontWeights.Normal));
                return card;
            }

            var table = new Grid();
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            if (!compact) table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            var headers = compact ? new[] { "TYPE", "DATES", "DAYS", "STATUS" } : new[] { "TYPE", "DATES", "DAYS", "STATUS", "REASON" };
            AddRow(table, headers.Select(h => (FrameworkElement)Text(h, "TextMutedBrush", 11, FontWeights.SemiBold)).ToArray(), true);
            foreach (var r in rows.Take(limit))
            {
                var cells = new List<FrameworkElement>
                {
                    Text(r.LeaveName, "TextSecondaryBrush", 13, FontWeights.Normal),
                    Text(r.DatesText, "TextSecondaryBrush", 13, FontWeights.Normal),
                    Text(r.DaysText, "TextSecondaryBrush", 13, FontWeights.Normal),
                    StatusPill(r.Status)
                };
                if (!compact)
                {
                    var reason = Text(string.IsNullOrWhiteSpace(r.DecisionReason) ? r.ReasonText : r.ReasonText + "  (" + r.DecisionReason + ")", "TextMutedBrush", 12, FontWeights.Normal);
                    reason.TextTrimming = TextTrimming.CharacterEllipsis;
                    reason.ToolTip = r.ReasonTip;
                    cells.Add(reason);
                }
                AddRow(table, cells.ToArray(), false);
            }
            body.Children.Add(table);
            return card;
        }

        private static void AddRow(Grid table, FrameworkElement[] cells, bool header)
        {
            int row = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var line = new Border { BorderThickness = new Thickness(0, 0, 0, 1) };
            line.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            Grid.SetRow(line, row);
            Grid.SetColumnSpan(line, table.ColumnDefinitions.Count);
            table.Children.Add(line);
            for (int i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                c.Margin = new Thickness(0, header ? 0 : 9, 8, header ? 8 : 9);
                c.VerticalAlignment = VerticalAlignment.Center;
                if (c.HorizontalAlignment == HorizontalAlignment.Stretch) c.HorizontalAlignment = HorizontalAlignment.Left;
                Grid.SetRow(c, row);
                Grid.SetColumn(c, i);
                table.Children.Add(c);
            }
        }

        private Border BuildBalanceCard()
        {
            var card = Card();
            var body = new StackPanel();
            card.Child = body;
            var title = Text("Leave balance  ·  " + DateTime.Today.Year, "TextPrimaryBrush", 14, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 0, 0, 12);
            body.Children.Add(title);
            try
            {
                var balances = LeaveRepository.GetBalances(_empId, DateTime.Today.Year, _types);
                if (balances.Count == 0) body.Children.Add(Text("No leave types are set up.", "TextDimBrush", 12, FontWeights.Normal));
                foreach (var b in balances) body.Children.Add(BalanceLine(b));
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load the employee's leave balances", ex);
                body.Children.Add(Text("Could not load your balance.", "TextDimBrush", 12, FontWeights.Normal));
            }
            return card;
        }

        private FrameworkElement BalanceLine(LeaveBalanceRow b)
        {
            var s = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var top = new DockPanel();
            var right = Text(b.Allowance.HasValue ? b.RemainingText + " left" : "No limit", "TextSecondaryBrush", 12, FontWeights.SemiBold);
            DockPanel.SetDock(right, Dock.Right);
            top.Children.Add(right);
            top.Children.Add(Text(b.LeaveName, "TextPrimaryBrush", 12, FontWeights.SemiBold));
            s.Children.Add(top);
            if (b.Allowance.HasValue && b.Allowance.Value > 0m)
            {
                double total = (double)b.Allowance.Value;
                double used = Math.Min(1.0, Math.Max(0.0, (double)b.Used / total));
                double pending = Math.Min(1.0 - used, Math.Max(0.0, (double)b.Pending / total));
                s.Children.Add(SplitLine(used, pending));
            }
            string detail = b.Allowance.HasValue
                ? b.UsedText + " used, " + b.PendingText + " pending of " + b.AllowanceText
                : b.UsedText + " used, " + b.PendingText + " pending";
            s.Children.Add(Text(detail, "TextMutedBrush", 11, FontWeights.Normal));
            return s;
        }

        private Border BuildHolidayCard(int limit)
        {
            var card = Card();
            var body = new StackPanel();
            card.Child = body;
            var title = Text(limit > 0 ? "Upcoming holidays" : "Holidays", "TextPrimaryBrush", 14, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 0, 0, 10);
            body.Children.Add(title);
            try
            {
                var list = UpcomingHolidays();
                if (limit > 0) list = list.Take(limit).ToList();
                if (list.Count == 0) body.Children.Add(Text("No holidays coming up.", "TextDimBrush", 12, FontWeights.Normal));
                foreach (var h in list)
                {
                    var line = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 8, 0, 8) };
                    line.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
                    var s = new StackPanel();
                    s.Children.Add(Text(h.Name, "TextPrimaryBrush", 13, FontWeights.Normal));
                    s.Children.Add(Text(h.OccursOn.ToString("ddd, MMM d, yyyy") + "  ·  " + h.Type, "TextMutedBrush", 11, FontWeights.Normal));
                    line.Child = s;
                    body.Children.Add(line);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load holidays", ex);
                body.Children.Add(Text("Could not load holidays.", "TextDimBrush", 12, FontWeights.Normal));
            }
            return card;
        }

        private static List<HolidayItem> UpcomingHolidays()
        {
            var today = DateTime.Today;
            return HolidayRepository.GetForYear(today.Year)
                .Concat(HolidayRepository.GetForYear(today.Year + 1))
                .Where(h => h.OccursOn >= today)
                .GroupBy(h => h.OccursOn)
                .Select(g => g.First())
                .OrderBy(h => h.OccursOn)
                .ToList();
        }

        private FrameworkElement BuildAttendancePage()
        {
            var card = Card();
            var body = new DockPanel();
            card.Child = body;

            DateTime cutStart, cutEnd;
            EmployeePortalRepository.CutOff(DateTime.Today, out cutStart, out cutEnd);
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var from = new DatePicker { Width = 140, SelectedDate = cutStart, Margin = new Thickness(0, 0, 8, 0) };
            var to = new DatePicker { Width = 140, SelectedDate = cutEnd };
            var pickers = new StackPanel { Orientation = Orientation.Horizontal };
            pickers.Children.Add(from);
            pickers.Children.Add(to);
            DockPanel.SetDock(pickers, Dock.Right);
            head.Children.Add(pickers);
            head.Children.Add(Text("My attendance", "TextPrimaryBrush", 16, FontWeights.SemiBold));
            DockPanel.SetDock(head, Dock.Top);
            body.Children.Add(head);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            body.Children.Add(scroll);

            Action load = () =>
            {
                var table = new Grid();
                foreach (var w in new[] { 1.4, 1.0, 1.0, 1.0, 1.0, 1.4 })
                    table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
                AddRow(table, new[] { "DATE", "TIME IN", "BREAK START", "BREAK END", "TIME OUT", "NOTE" }
                    .Select(h => (FrameworkElement)Text(h, "TextMutedBrush", 11, FontWeights.SemiBold)).ToArray(), true);
                if (!from.SelectedDate.HasValue || !to.SelectedDate.HasValue || to.SelectedDate < from.SelectedDate)
                {
                    scroll.Content = Text("Choose a valid date range.", "TextDimBrush", 12, FontWeights.Normal);
                    return;
                }
                try
                {
                    var rows = DatabaseHelper.GetDailyAttendanceBreakdown(_empId, from.SelectedDate.Value, to.SelectedDate.Value)
                        .OrderByDescending(r => r.LogDate).ToList();
                    if (rows.Count == 0)
                    {
                        scroll.Content = Text("No attendance records in this range.", "TextDimBrush", 12, FontWeights.Normal);
                        return;
                    }
                    TimeSpan lateAfter = _schedule == null ? new TimeSpan(8, 10, 0) : _schedule.ShiftStart.Add(TimeSpan.FromMinutes(_schedule.GracePeriodMinutes));
                    foreach (var r in rows)
                    {
                        string note = r.IsHoliday ? (r.HolidayType ?? "") + " holiday"
                                    : r.IsApprovedLeave ? (r.IsPaidLeave ? "Paid leave" : "Unpaid leave")
                                    : r.TimeIn.HasValue && r.TimeIn.Value.TimeOfDay > lateAfter ? "Late"
                                    : r.TimeIn.HasValue && !r.TimeOut.HasValue && r.LogDate < DateTime.Today ? "No time out"
                                    : "";
                        FrameworkElement noteCell = note.Length == 0
                            ? (FrameworkElement)Text("", "TextMutedBrush", 12, FontWeights.Normal)
                            : note == "Late" || note == "No time out" ? Pill(note, "WarnBgBrush", "WarnFgBrush")
                            : Pill(note, "InfoBgBrush", "InfoFgBrush");
                        AddRow(table, new FrameworkElement[]
                        {
                            Text(r.LogDate.ToString("ddd, MMM d"), "TextPrimaryBrush", 13, FontWeights.Normal),
                            TimeCell(r.TimeIn), TimeCell(r.BreakStart), TimeCell(r.BreakEnd), TimeCell(r.TimeOut),
                            noteCell
                        }, false);
                    }
                    scroll.Content = table;
                }
                catch (Exception ex)
                {
                    Logger.Warn("Could not load the employee's attendance", ex);
                    scroll.Content = Text("Could not load your attendance.", "TextDimBrush", 12, FontWeights.Normal);
                }
            };
            from.SelectedDateChanged += (s, e) => load();
            to.SelectedDateChanged += (s, e) => load();
            load();
            return card;
        }

        private static TextBlock TimeCell(DateTime? t)
            => t.HasValue
                ? Text(t.Value.ToString("h:mm tt").ToLowerInvariant(), "TextSecondaryBrush", 13, FontWeights.Normal)
                : Text("-", "TextDimBrush", 13, FontWeights.Normal);

        private FrameworkElement BuildPayslipsPage()
        {
            var card = Card();
            var body = new DockPanel();
            card.Child = body;
            var title = Text("My payslips", "TextPrimaryBrush", 16, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 0, 0, 12);
            DockPanel.SetDock(title, Dock.Top);
            body.Children.Add(title);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            body.Children.Add(scroll);
            try
            {
                var slips = EmployeePortalRepository.GetMyPayslips(_empId);
                if (slips.Count == 0)
                {
                    scroll.Content = Text("No approved payslips yet. They appear here once payroll for a period is approved.", "TextDimBrush", 12, FontWeights.Normal, true);
                    return card;
                }
                var table = new Grid();
                foreach (var w in new[] { 1.6, 1.4, 1.0, 1.0, 1.0, 1.0 })
                    table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                AddRow(table, new[] { "PERIOD", "DATES", "PAY DATE", "GROSS", "DEDUCTIONS", "NET PAY", "" }
                    .Select(h => (FrameworkElement)Text(h, "TextMutedBrush", 11, FontWeights.SemiBold)).ToArray(), true);
                foreach (var p in slips)
                {
                    var item = p;
                    var view = SmallButton("View", "GlassButton");
                    view.Click += (s, e) => OpenPayslip(item);
                    AddRow(table, new FrameworkElement[]
                    {
                        Text(p.PeriodName, "TextPrimaryBrush", 13, FontWeights.Normal),
                        Text(p.RangeText, "TextSecondaryBrush", 13, FontWeights.Normal),
                        Text(p.PayDate.HasValue ? p.PayDate.Value.ToString("MMM d, yyyy") : "-", "TextSecondaryBrush", 13, FontWeights.Normal),
                        Text(Peso(p.GrossPay), "TextSecondaryBrush", 13, FontWeights.Normal),
                        Text(Peso(p.TotalDeductions), "TextSecondaryBrush", 13, FontWeights.Normal),
                        Text(Peso(p.NetPay), p.NetPay < 0 ? "AccentTextBrush" : "TextPrimaryBrush", 13, FontWeights.SemiBold),
                        view
                    }, false);
                }
                scroll.Content = table;
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load the employee's payslips", ex);
                scroll.Content = Text("Could not load your payslips.", "TextDimBrush", 12, FontWeights.Normal);
            }
            return card;
        }

        private FrameworkElement BuildLeavePage()
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });

            var leftScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var left = new StackPanel();
            left.Children.Add(BuildLeaveListCard(int.MaxValue, false));
            var bal = BuildBalanceCard();
            bal.Margin = new Thickness(0, 14, 0, 0);
            left.Children.Add(bal);
            leftScroll.Content = left;
            grid.Children.Add(leftScroll);

            var form = Card();
            form.Margin = new Thickness(14, 0, 0, 0);
            form.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(form, 1);
            var f = new StackPanel();
            form.Child = f;
            f.Children.Add(Text("New leave request", "TextPrimaryBrush", 15, FontWeights.SemiBold));
            f.Children.Add(Text("It goes to HR or Payroll for approval.", "TextMutedBrush", 12, FontWeights.Normal));

            _lvError = Text("", "AccentTextBrush", 12, FontWeights.Normal, true);
            _lvError.Margin = new Thickness(0, 10, 0, 0);
            _lvError.Visibility = Visibility.Collapsed;
            f.Children.Add(_lvError);

            _lvType = new ComboBox { Height = 38, DisplayMemberPath = "Name", ItemsSource = _types, SelectedIndex = _types.Count > 0 ? 0 : -1 };
            f.Children.Add(Field("Leave type", _lvType));
            _lvStart = new DatePicker { Height = 38, DisplayDateStart = DateTime.Today };
            _lvEnd = new DatePicker { Height = 38, DisplayDateStart = DateTime.Today };
            var dates = new UniformGrid { Rows = 1, Columns = 2 };
            var sf = Field("Start date", _lvStart);
            sf.Margin = new Thickness(0, 0, 5, 0);
            var ef = Field("End date", _lvEnd);
            ef.Margin = new Thickness(5, 0, 0, 0);
            dates.Children.Add(sf);
            dates.Children.Add(ef);
            f.Children.Add(dates);
            _lvDays = Text("", "TextMutedBrush", 12, FontWeights.Normal, true);
            _lvDays.Margin = new Thickness(0, 8, 0, 0);
            f.Children.Add(_lvDays);
            _lvReason = new TextBox { Height = 90, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MaxLength = 500, VerticalContentAlignment = VerticalAlignment.Top };
            f.Children.Add(Field("Reason", _lvReason));

            var submit = SmallButton("Submit request", "AccentButton");
            submit.Height = 38;
            submit.HorizontalAlignment = HorizontalAlignment.Right;
            submit.Margin = new Thickness(0, 16, 0, 0);
            submit.Click += SubmitLeave_Click;
            f.Children.Add(submit);

            _lvStart.SelectedDateChanged += (s, e) => PreviewLeave();
            _lvEnd.SelectedDateChanged += (s, e) => PreviewLeave();
            _lvType.SelectionChanged += (s, e) => PreviewLeave();
            grid.Children.Add(form);
            return grid;
        }

        private void PreviewLeave()
        {
            _lvDays.Text = "";
            if (!_lvStart.SelectedDate.HasValue || !_lvEnd.SelectedDate.HasValue) return;
            if (_lvEnd.SelectedDate < _lvStart.SelectedDate) { _lvDays.Text = "The end date is before the start date."; return; }
            try
            {
                decimal days = LeaveRepository.CountLeaveDays(_lvStart.SelectedDate.Value, _lvEnd.SelectedDate.Value);
                _lvDays.Text = days.ToString("0.##") + (days == 1m ? " working day" : " working days") + ". Weekends and holidays are not counted.";
            }
            catch (Exception ex) { Logger.Warn("Could not count leave days", ex); }
        }

        private void LeaveError(string message)
        {
            _lvError.Text = message;
            _lvError.Visibility = Visibility.Visible;
        }

        private void SubmitLeave_Click(object sender, RoutedEventArgs e)
        {
            _lvError.Visibility = Visibility.Collapsed;
            var type = _lvType.SelectedItem as LeaveTypeItem;
            var start = _lvStart.SelectedDate;
            var end = _lvEnd.SelectedDate;
            string reason = _lvReason.Text.Trim();
            if (type == null) { LeaveError("Choose a leave type."); return; }
            if (!start.HasValue || !end.HasValue) { LeaveError("Enter both the start and end dates."); return; }
            if (end.Value < start.Value) { LeaveError("The end date cannot be before the start date."); return; }
            if (start.Value.Year != end.Value.Year) { LeaveError("A request cannot span two calendar years. File one request for each year."); return; }
            if (reason.Length == 0) { LeaveError("Enter a short reason."); return; }
            try
            {
                decimal days = LeaveRepository.CountLeaveDays(start.Value, end.Value);
                if (days <= 0m) { LeaveError("That range has no working days."); return; }
                string overlap = LeaveRepository.FindOverlap(_empId, start.Value, end.Value, 0);
                if (overlap != null) { LeaveError(overlap.Replace("This employee already has", "You already have")); return; }
                if (type.IsPaid)
                {
                    var bal = LeaveRepository.GetBalances(_empId, start.Value.Year, _types)
                        .FirstOrDefault(b => string.Equals(b.LeaveName, type.Name, StringComparison.OrdinalIgnoreCase));
                    if (bal != null && bal.Remaining.HasValue && bal.Remaining.Value < days)
                    {
                        LeaveError("This request is " + (days - bal.Remaining.Value).ToString("0.##") + " day(s) over your " +
                                   type.Name.ToLowerInvariant() + " leave balance. Shorten the dates or file it as unpaid leave.");
                        return;
                    }
                }
                LeaveRepository.Insert(_empId, type.Name, type.IsPaid, start.Value, end.Value, days, reason);
                string range = new LeaveRequestRow { StartDate = start.Value, EndDate = end.Value }.DatesText;
                DatabaseHelper.LogActivity("Leave Filed", _name + " (" + _empId + ") | " + type.Name + " | " + range + " | " + days.ToString("0.##") + " day(s) | filed by the employee");
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not file the employee's leave request", ex);
                LeaveError("Could not submit the request: " + ex.Message);
                return;
            }
            MessageBox.Show(this, "Your leave request was submitted and is waiting for approval.", "Leave", MessageBoxButton.OK, MessageBoxImage.Information);
            ShowPage(3);
        }

        private FrameworkElement BuildHolidaysPage()
        {
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var card = BuildHolidayCard(0);
            card.MaxWidth = 640;
            card.HorizontalAlignment = HorizontalAlignment.Left;
            scroll.Content = card;
            return scroll;
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            var ask = MessageBox.Show(this, "Are you sure you want to log out?", "Confirm Logout", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes) return;
            DatabaseHelper.LogActivity("Logout", "User logged out of the system");
            DatabaseHelper.ClearSession();
            RememberedLogin.Clear();
            _clock.Stop();
            ThemeManager.Initialize();
            new LoginWindow().Show();
            Close();
        }

        private static Border Card()
        {
            var b = new Border { Padding = new Thickness(20, 18, 20, 18) };
            b.SetResourceReference(StyleProperty, "CardIn");
            return b;
        }

        private static Border StatCard(string label, string value, string caption, string valueBrush, Thickness margin)
        {
            var card = Card();
            card.Margin = margin;
            var s = new StackPanel();
            s.Children.Add(Text(label, "TextMutedBrush", 12, FontWeights.Normal));
            var v = Text(value, valueBrush ?? "TextPrimaryBrush", 28, FontWeights.Bold);
            v.Margin = new Thickness(0, 4, 0, 2);
            s.Children.Add(v);
            var c = Text(caption, "TextDimBrush", 11, FontWeights.Normal);
            c.TextTrimming = TextTrimming.CharacterEllipsis;
            s.Children.Add(c);
            card.Child = s;
            return card;
        }

        private static Border Pill(string text, string bgKey, string fgKey)
        {
            var b = new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 2, 10, 3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            b.SetResourceReference(Border.BackgroundProperty, bgKey);
            b.Child = Text(text, fgKey, 11, FontWeights.SemiBold);
            return b;
        }

        private static Border StatusPill(string status)
        {
            switch (status)
            {
                case "Pending": return Pill(status, "WarnBgBrush", "WarnFgBrush");
                case "Approved": return Pill(status, "OkBgBrush", "OkFgBrush");
                case "Rejected": return Pill(status, "DangerBgBrush", "AccentTextBrush");
                default: return Pill(status, "CardAltBgBrush", "TextMutedBrush");
            }
        }

        private static FrameworkElement ProgressLine(double fraction, string brushKey)
        {
            var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 6, 0, 0), ClipToBounds = true };
            track.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(fraction, 0.0001), GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1 - fraction, 0.0001), GridUnitType.Star) });
            var fill = new Border();
            fill.SetResourceReference(Border.BackgroundProperty, brushKey);
            g.Children.Add(fill);
            track.Child = g;
            return track;
        }

        private static FrameworkElement SplitLine(double used, double pending)
        {
            var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 6, 0, 4), ClipToBounds = true };
            track.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(used, 0.0001), GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(pending, 0.0001), GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1 - used - pending, 0.0001), GridUnitType.Star) });
            var u = new Border();
            u.SetResourceReference(Border.BackgroundProperty, "InfoFgBrush");
            var p = new Border();
            p.SetResourceReference(Border.BackgroundProperty, "WarnFgBrush");
            Grid.SetColumn(p, 1);
            g.Children.Add(u);
            g.Children.Add(p);
            track.Child = g;
            return track;
        }

        private static StackPanel Field(string label, FrameworkElement input)
        {
            var s = new StackPanel();
            var t = Text(label, "TextSecondaryBrush", 12, FontWeights.Normal);
            t.Margin = new Thickness(0, 14, 0, 6);
            s.Children.Add(t);
            s.Children.Add(input);
            return s;
        }

        private static Button SmallButton(string text, string style)
        {
            var b = new Button { Content = text, Height = 34, Padding = new Thickness(14, 0, 14, 0), FontSize = 12 };
            b.SetResourceReference(StyleProperty, style);
            return b;
        }

        private static Button LinkButton(string text)
        {
            var b = new Button { Content = text, Height = 24, Padding = new Thickness(6, 0, 6, 0), FontSize = 12, FontWeight = FontWeights.Normal };
            b.SetResourceReference(StyleProperty, "QuietDangerButton");
            return b;
        }

        private static TextBlock Text(string text, string brushKey, double size, FontWeight weight, bool wrap = false)
        {
            var t = new TextBlock { Text = text ?? "", FontSize = size, FontWeight = weight, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return t;
        }

        private static string Peso(decimal amount)
            => (amount < 0 ? "-" : "") + "₱" + Math.Abs(amount).ToString("N2");
    }
}
