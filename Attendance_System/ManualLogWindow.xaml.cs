using System;
using System.Windows;
using System.Windows.Input;
using Attendance_System.ViewModels;

namespace Attendance_System;

public partial class ManualLogWindow : Window
{
    public ManualLogWindow(AttendanceViewModel viewModel)
    {
        InitializeComponent();
        DialogChrome.ApplyRoundedClip(ChromeRoot);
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

    // The window has no title bar: drag it by any empty area, and Esc closes it.
    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The mouse button was released before the drag started; nothing to do.
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;

        e.Handled = true;
        CancelButton_Click(this, new RoutedEventArgs());
    }
}
