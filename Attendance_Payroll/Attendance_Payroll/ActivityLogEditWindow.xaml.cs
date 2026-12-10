using Attendance.Shared;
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
            WindowChromeSupport.Attach(this);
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
