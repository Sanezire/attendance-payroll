using System.Windows;
using Attendance_System.ViewModels;

namespace Attendance_System;

public partial class FingerprintWindow : Window
{
    public FingerprintWindow(AttendanceViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
