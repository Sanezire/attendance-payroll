using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Attendance_Payroll
{
    public partial class ActivityLogEditWindow : Window
    {
        public string ActivityType { get; private set; }
        public string Description { get; private set; }
        public DateTime ActivityTime { get; private set; }
        public string IpAddress { get; private set; }

        public ActivityLogEditWindow(ActivityLogEntry entry)
        {
            InitializeComponent();
            TrySetIcon();

            if (entry == null)
                throw new ArgumentNullException(nameof(entry));

            LoadActivityTypes();

            ActivityIdText.Text = $"Activity log #{entry.ActivityId}";
            ActivityTypeBox.Text = entry.ActivityType ?? "";
            DescriptionBox.Text = entry.Description ?? "";
            ActivityDatePicker.SelectedDate = entry.ActivityTime.Date;
            ActivityTimeBox.Text = entry.ActivityTime.ToString("h:mm tt");
            IpAddressBox.Text = string.IsNullOrWhiteSpace(entry.IpAddress) || entry.IpAddress == "-"
                ? "127.0.0.1"
                : entry.IpAddress;

            Loaded += ActivityLogEditWindow_Loaded;
        }

        private void ActivityLogEditWindow_Loaded(object sender, RoutedEventArgs e)
        {
            StyleEditableComboText(ActivityTypeBox);
        }

        private void TrySetIcon()
        {
            try
            {
                Icon = new BitmapImage(new Uri("pack://application:,,,/TTP.png"));
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load window icon", ex);
            }
        }

        private void LoadActivityTypes()
        {
            string[] types =
            {
                "Login", "Logout", "Employee Added", "Employee Updated",
                "Employee Activated", "Employee Deactivated",
                "Attendance Added", "Attendance Updated", "Attendance Deleted",
                "Fingerprint Registered", "Fingerprint Removed",
                "Attendance Session Started", "Attendance Session Ended",
                "Payroll View", "Payroll Processed", "Payroll Exported",
                "Theme Changed", "Settings View",
                "Activity Log Created", "Activity Log Updated", "Activity Log Deleted"
            };

            foreach (var type in types)
                ActivityTypeBox.Items.Add(type);
        }

        private static void StyleEditableComboText(ComboBox comboBox)
        {
            comboBox.ApplyTemplate();
            var textBox = comboBox.Template.FindName("PART_EditableTextBox", comboBox) as TextBox
                ?? FindVisualChild<TextBox>(comboBox);

            if (textBox == null) return;

            textBox.Foreground = Brushes.Black;
            textBox.Background = Brushes.White;
            textBox.BorderThickness = new Thickness(0);
            textBox.Padding = new Thickness(8, 0, 8, 0);
            textBox.VerticalContentAlignment = VerticalAlignment.Center;
            textBox.CaretBrush = Brushes.Black;
            textBox.SelectionBrush = new SolidColorBrush(Color.FromRgb(0x9D, 0xCB, 0xEE));
        }

        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match)
                    return match;

                var result = FindVisualChild<T>(child);
                if (result != null)
                    return result;
            }

            return null;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            HideError();

            string type = ActivityTypeBox.Text?.Trim();
            string description = DescriptionBox.Text?.Trim();
            string ip = IpAddressBox.Text?.Trim();

            if (string.IsNullOrWhiteSpace(type))
            {
                ShowError("Activity type is required.");
                return;
            }

            if (string.IsNullOrWhiteSpace(description))
            {
                ShowError("Description is required.");
                return;
            }

            if (!ActivityDatePicker.SelectedDate.HasValue)
            {
                ShowError("Date is required.");
                return;
            }

            DateTime activityTime;
            try
            {
                activityTime = CombineDateAndTime(ActivityDatePicker.SelectedDate.Value, ActivityTimeBox.Text);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
                return;
            }

            ActivityType = type;
            Description = description;
            ActivityTime = activityTime;
            IpAddress = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip;
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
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

        private void ShowError(string message)
        {
            ErrorText.Text = message;
            ErrorBanner.Visibility = Visibility.Visible;
        }

        private void HideError()
        {
            ErrorBanner.Visibility = Visibility.Collapsed;
        }
    }
}
