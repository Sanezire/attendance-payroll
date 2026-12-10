using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Attendance_Payroll
{
    public partial class MainWindow
    {
        private static string _lastSettingsTab = "General";

        private void SettingsTab_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            var radio = sender as RadioButton;
            if (radio != null && radio.Tag != null)
                _lastSettingsTab = radio.Tag.ToString();
        }

        private void SettingsPanel_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!(bool)e.NewValue) return;
            var tabs = new[] { tabSettingsGeneral, tabSettingsPayroll, tabSettingsHolidays, tabSettingsActivity };
            var wanted = tabs.FirstOrDefault(t => (string)t.Tag == _lastSettingsTab);
            if (wanted != null && wanted.IsChecked != true) wanted.IsChecked = true;
        }
    }
}
