using System;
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
