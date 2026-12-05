using System.Windows;
using Attendance.Shared;
using Attendance_System.Services;

namespace Attendance_System;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            AttendanceDataService.EnsureConfigured();
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Configuration error",
                            MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        ThemeManager.ApplyTheme(ThemeManager.Dark);
        base.OnStartup(e);
    }
}
