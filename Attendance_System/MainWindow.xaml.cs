using System.Windows;
using Attendance_System.ViewModels;

namespace Attendance_System;

public partial class MainWindow : Window
{
    private readonly AttendanceViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void ManualLogButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.OpenManualForm();
        var dialog = new ManualLogWindow(_viewModel)
        {
            Owner = this
        };
        dialog.ShowDialog();
    }

    private void FingerprintsButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.OpenFingerprintPanel();
        var dialog = new FingerprintWindow(_viewModel)
        {
            Owner = this
        };
        dialog.ShowDialog();
    }

    private async void EditSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await _viewModel.OpenSelectedLogForEditAsync())
        {
            return;
        }

        var dialog = new ManualLogWindow(_viewModel)
        {
            Owner = this
        };
        dialog.ShowDialog();
    }

    protected override void OnClosed(System.EventArgs e)
    {
        _viewModel.Dispose();
        base.OnClosed(e);
    }
}
