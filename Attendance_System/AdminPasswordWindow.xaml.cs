using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Attendance_System;

public partial class AdminPasswordWindow : Window
{
    public AdminPasswordWindow(string operation, string feedback = "")
    {
        InitializeComponent();
        DialogChrome.ApplyRoundedClip(ChromeRoot);
        OperationText.Text = $"Use the administrator password or a registered administrator fingerprint to continue: {operation}.";
        FeedbackText.Text = feedback;
        Loaded += (_, _) => PasswordInput.Focus();
    }

    public string Password => PasswordInput.Password;
    public AdminAuthorizationMethod AuthorizationMethod { get; private set; }
    public Func<Action<string>, Task<(bool Success, string Message)>>? FingerprintAuthorizationAsync { get; set; }

    private void AuthorizeButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(PasswordInput.Password))
        {
            FeedbackText.Text = "Enter the administrator password, or choose fingerprint authorization.";
            PasswordInput.Focus();
            return;
        }

        AuthorizationMethod = AdminAuthorizationMethod.Password;
        DialogResult = true;
        Close();
    }

    private async void FingerprintButton_Click(object sender, RoutedEventArgs e)
    {
        if (FingerprintAuthorizationAsync is null)
        {
            SetFingerprintStatus("Fingerprint authorization is unavailable.", false);
            return;
        }

        PasswordInput.IsEnabled = false;
        FingerprintButton.IsEnabled = false;
        FeedbackText.Text = "";
        SetFingerprintStatus("Waiting for administrator fingerprint...", null);

        var result = await FingerprintAuthorizationAsync(SetFingerprintStatusMessage);
        if (result.Success)
        {
            SetFingerprintStatus(result.Message, true);
            AuthorizationMethod = AdminAuthorizationMethod.Fingerprint;
            DialogResult = true;
            Close();
            return;
        }

        PasswordInput.IsEnabled = true;
        FingerprintButton.IsEnabled = true;
        SetFingerprintStatus(result.Message, false);
        FeedbackText.Text = result.Message;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void PasswordInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        e.Handled = true;
        AuthorizeButton_Click(sender, e);
    }

    private void SetFingerprintStatusMessage(string message)
    {
        Dispatcher.Invoke(() => SetFingerprintStatus(message, null));
    }

    private void SetFingerprintStatus(string message, bool? success)
    {
        FingerprintStatusText.Text = message;
        FingerprintStatusDot.Fill = success switch
        {
            true => new SolidColorBrush(Color.FromRgb(68, 204, 68)),
            false => new SolidColorBrush(Color.FromRgb(217, 83, 79)),
            _ => new SolidColorBrush(Color.FromRgb(230, 167, 0))
        };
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

public enum AdminAuthorizationMethod
{
    Password,
    Fingerprint
}
