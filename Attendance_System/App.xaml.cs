using System.Windows;
using Attendance_System.Services;

namespace Attendance_System;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        ThemeManager.ApplyTheme(ThemeManager.Dark);
        base.OnStartup(e);
    }
}
