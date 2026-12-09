using System.Windows;
using System.Windows.Media;
using Attendance_System.ViewModels;

namespace Attendance_System;

public partial class MainWindow : Window
{
    private readonly AttendanceViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        StateChanged += (_, _) => UpdateWindowState();
        SourceInitialized += (_, _) => UpdateWindowState();
    }

    private void UpdateWindowState()
    {
        var maximized = WindowState == WindowState.Maximized;
        RootLayout.Margin = maximized ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
        MaximizeGlyph.Data = Geometry.Parse(maximized
            ? "M2.5,0.5 H9.5 V7.5 M0.5,2.5 H7.5 V9.5 H0.5 Z"
            : "M0.5,0.5 H9.5 V9.5 H0.5 Z");
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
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
