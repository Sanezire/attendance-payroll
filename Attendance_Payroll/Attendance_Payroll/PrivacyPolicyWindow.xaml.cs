using System.Windows;
using Attendance.Shared;

namespace Attendance_Payroll
{
    public partial class PrivacyPolicyWindow : Window
    {
        public PrivacyPolicyWindow()
        {
            InitializeComponent();
            WindowChromeSupport.Attach(this);
            Loaded += PrivacyPolicyWindow_Loaded;
        }

        private void PrivacyPolicyWindow_Loaded(object sender, RoutedEventArgs e)
        {
            ThemeManager.ApplyToWindow(this);
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
