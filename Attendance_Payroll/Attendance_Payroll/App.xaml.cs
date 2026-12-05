using System;
using Attendance.Shared;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace Attendance_Payroll
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            SharedLog.Warn = Logger.Warn;
            ThemeManager.LoadSavedTheme = () => Attendance_Payroll.Properties.Settings.Default.Theme;
            ThemeManager.SaveTheme = theme =>
            {
                Attendance_Payroll.Properties.Settings.Default.Theme = theme;
                Attendance_Payroll.Properties.Settings.Default.Save();
            };
            ThemeManager.ActivityLogger = (type, description) => DatabaseHelper.LogActivity(type, description);

            try
            {
                DatabaseHelper.EnsureConfigured();
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Configuration error",
                                MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
                return;
            }

            ThemeManager.Initialize();
            base.OnStartup(e);
        }
    }
}
