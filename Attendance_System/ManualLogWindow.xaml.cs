using System;
using System.Windows;
using Attendance_System.ViewModels;

namespace Attendance_System;

public partial class ManualLogWindow : Window
{
    public ManualLogWindow(AttendanceViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not AttendanceViewModel viewModel) return;

        if (!viewModel.IsManualFormOpen)
        {
            DialogResult = true;
            Close();
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
