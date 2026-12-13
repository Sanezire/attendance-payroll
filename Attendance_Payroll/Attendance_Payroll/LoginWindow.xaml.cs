using System;
using Attendance.Shared;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Attendance_Payroll
{
    public partial class LoginWindow : Window
    {
        private bool _passwordVisible;
        private readonly BiometricLoginViewModel _biometricLogin = new BiometricLoginViewModel();
        private bool _autoLogin;
        private readonly DispatcherTimer _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };

        public LoginWindow()
        {
            InitializeComponent();
            WindowChromeSupport.Attach(this);
            Loaded += LoginWindow_Loaded;
            Closing += LoginWindow_Closing;
            txtUsername.Focus();
            CopyrightText.Text = "\u00A9 " + DateTime.Now.Year + " Tats Tees and Prints";
            UpdateClock();
            _clock.Tick += (s, e) => UpdateClock();
            _clock.Start();

            _biometricLogin.PropertyChanged += BiometricLogin_PropertyChanged;
            _biometricLogin.LoginCompleted += BiometricLogin_LoginCompleted;
        }

        private void LoginWindow_Loaded(object sender, RoutedEventArgs e)
        {
            ThemeManager.ApplyToWindow(this);
            _biometricLogin.RefreshReadiness();
            SyncBiometricUi();

            if (RememberedLogin.TryRestore())
            {
                _autoLogin = true;
                CompleteLogin(isBiometric: false, 0m);
            }
        }

        private void UpdateClock()
        {
            LoginClock.Text = DateTime.Now.ToString("ddd, MMM d \u00B7 h:mm tt");
        }

        private void SignInTab_Checked(object sender, RoutedEventArgs e)
        {
            if (PasswordPanel == null || FingerprintPanel == null) return;
            bool fingerprint = tabFingerprint.IsChecked == true;
            PasswordPanel.Visibility = fingerprint ? Visibility.Collapsed : Visibility.Visible;
            FingerprintPanel.Visibility = fingerprint ? Visibility.Visible : Visibility.Collapsed;
            HideBanners();
            if (fingerprint)
            {
                _biometricLogin.RefreshReadiness();
                SyncBiometricUi();
            }
            else
            {
                if (_biometricLogin.CanCancelScan)
                {
                    _biometricLogin.CancelScan();
                    SetFormEnabled(true);
                }
                txtUsername.Focus();
            }
        }

        private void UsePassword_Click(object sender, RoutedEventArgs e)
        {
            tabPassword.IsChecked = true;
        }

        private void LoginWindow_Closing(object sender, CancelEventArgs e)
        {
            _clock.Stop();
            _biometricLogin.Dispose();
            FingerprintDeviceGate.ForceReleaseAll();
        }

        private void BiometricLogin_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            Dispatcher.Invoke(SyncBiometricUi);
        }

        private void SyncBiometricUi()
        {
            string device = _biometricLogin.DeviceStatus ?? "";
            BioDeviceStatusText.Text = device;
            BioScanStatusText.Text = _biometricLogin.ScanStatus;
            btnScanFingerprint.IsEnabled = _biometricLogin.CanStartScan;
            btnCancelBioScan.Visibility = _biometricLogin.CanCancelScan
                ? Visibility.Visible : Visibility.Collapsed;

            bool checking = device.StartsWith("Checking", StringComparison.OrdinalIgnoreCase);
            bool ready = _biometricLogin.CanStartScan || _biometricLogin.CanCancelScan;
            string fg = checking ? "TextMutedBrush" : ready ? "OkFgBrush" : "WarnFgBrush";
            string bg = checking ? "HoverBrush" : ready ? "OkBgBrush" : "WarnBgBrush";
            BioDeviceChip.SetResourceReference(Border.BackgroundProperty, bg);
            BioDeviceDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, fg);
            BioDeviceStatusText.SetResourceReference(TextBlock.ForegroundProperty, fg);
            BioScanRing.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, ready ? "AccentBrush" : "LineBrush");
            BioScanIcon.SetResourceReference(Control.ForegroundProperty, ready ? "AccentTextBrush" : "TextMutedBrush");
        }

        private async void BtnScanFingerprint_Click(object sender, RoutedEventArgs e)
        {
            HideBanners();
            SetFormEnabled(false);
            btnCancelBioScan.Visibility = Visibility.Visible;

            try
            {
                await _biometricLogin.StartScanAsync();
            }
            finally
            {
                if (IsVisible)
                {
                    SetFormEnabled(true);
                    btnCancelBioScan.Visibility = Visibility.Collapsed;
                    _biometricLogin.RefreshReadiness();
                    SyncBiometricUi();
                }
            }
        }

        private void BtnCancelBioScan_Click(object sender, RoutedEventArgs e)
        {
            _biometricLogin.CancelScan();
            BioScanStatusText.Text = "Scan cancelled. You can try again or use password sign-in.";
            btnCancelBioScan.Visibility = Visibility.Collapsed;
            SetFormEnabled(true);
        }

        private void BiometricLogin_LoginCompleted(object sender, BiometricLoginResult result)
        {
            if (result.WasCancelled)
            {
                ShowError(result.Message);
                return;
            }

            if (!result.Success)
            {
                ShowError(result.Message);
                return;
            }

            CompleteLogin(isBiometric: true, result.MatchConfidence);
        }

        private void BtnShowPwd_Click(object sender, RoutedEventArgs e)
        {
            _passwordVisible = !_passwordVisible;

            if (_passwordVisible)
            {
                txtPasswordVisible.Text = txtPassword.Password;
                txtPassword.Visibility = Visibility.Collapsed;
                txtPasswordVisible.Visibility = Visibility.Visible;
                txtPasswordVisible.CaretIndex = txtPasswordVisible.Text.Length;
                txtPasswordVisible.Focus();
                btnShowPwd.SetResourceReference(ForegroundProperty, "AccentTextBrush");
            }
            else
            {
                txtPassword.Password = txtPasswordVisible.Text;
                txtPasswordVisible.Visibility = Visibility.Collapsed;
                txtPassword.Visibility = Visibility.Visible;
                txtPassword.Focus();
                btnShowPwd.SetResourceReference(ForegroundProperty, "TextMutedBrush");
            }
        }

        private void TxtInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return) AttemptLogin();
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            AttemptLogin();
        }

        private void AttemptLogin()
        {
            HideBanners();
            _biometricLogin.CancelScan();

            string username = txtUsername.Text.Trim();
            string password = _passwordVisible
                ? txtPasswordVisible.Text
                : txtPassword.Password;

            if (string.IsNullOrWhiteSpace(username))
            {
                ShowError("Username is required.");
                txtUsername.Focus();
                return;
            }
            if (string.IsNullOrEmpty(password))
            {
                ShowError("Password is required.");
                if (_passwordVisible) txtPasswordVisible.Focus();
                else txtPassword.Focus();
                return;
            }

            SetFormEnabled(false);

            string role = null;
            try
            {
                role = DatabaseHelper.AuthenticateUser(username, password);
            }
            catch (Exception ex)
            {
                string detail = ex.InnerException != null
                    ? ex.Message + " → " + ex.InnerException.Message
                    : ex.Message;
                ShowError("Auth error: " + detail);
                SetFormEnabled(true);
                return;
            }

            if (role == null)
            {
                ShowError("Invalid username or password. Please try again.");
                SetFormEnabled(true);
                txtPassword.Clear();
                txtPasswordVisible.Text = string.Empty;
                if (_passwordVisible) txtPasswordVisible.Focus();
                else txtPassword.Focus();
                return;
            }

            if (!DatabaseHelper.CanSignIn(role))
            {
                DatabaseHelper.ClearSession();
                ShowError("This account can't sign in. Employee accounts must be linked to an employee record.");
                SetFormEnabled(true);
                return;
            }

            if (chkRememberMe.IsChecked == true) RememberedLogin.Save();
            else RememberedLogin.Clear();

            CompleteLogin(isBiometric: false, 0m);
        }

        private void CompleteLogin(bool isBiometric, decimal matchConfidence)
        {
            try
            {
                DatabaseHelper.UpdateLastLogin(DatabaseHelper.CurrentUserId);
                if (isBiometric)
                {
                    if (chkRememberMe.IsChecked == true) RememberedLogin.Save();
                    else RememberedLogin.Clear();
                    DatabaseHelper.LogActivity("Biometric Login",
                        $"User {DatabaseHelper.CurrentUsername} signed in via fingerprint " +
                        $"(confidence {matchConfidence:F1}%).");
                }
                else
                {
                    DatabaseHelper.LogActivity("Login", _autoLogin
                        ? "User signed in automatically (remembered login)"
                        : "User logged in to the system");
                }

                _biometricLogin.Dispose();
                FingerprintDeviceGate.ForceReleaseAll();

                Window nextWindow = DatabaseHelper.IsDashboardRole(DatabaseHelper.CurrentUserRole)
                    ? (Window)new MainWindow()
                    : new EmployeeDashboardWindow();
                nextWindow.Show();
                Close();
            }
            catch (Exception ex)
            {
                string trace = ex.StackTrace ?? "";
                string detail = ex.InnerException != null
                    ? ex.Message + " → " + ex.InnerException.Message + "\n" + trace
                    : ex.Message + "\n" + trace;
                ShowError("Window launch error: " + detail);
                SetFormEnabled(true);
            }
        }

        private void BtnRegister_Click(object sender, RoutedEventArgs e)
        {
            var reg = new RegisterWindow();
            reg.Owner = this;
            bool? result = reg.ShowDialog();

            if (result == true)
            {
                ShowSuccess("Account created. You can sign in now.");
                tabPassword.IsChecked = true;
                txtUsername.Text = reg.CreatedUsername ?? string.Empty;
                txtPassword.Clear();
                txtPasswordVisible.Text = string.Empty;
                _biometricLogin.RefreshReadiness();
                SyncBiometricUi();
                txtUsername.Focus();
            }
        }

        private void BtnPrivacyPolicy_Click(object sender, RoutedEventArgs e)
        {
            var policy = new PrivacyPolicyWindow { Owner = this };
            policy.ShowDialog();
        }

        private void ShowError(string msg)
        {
            ErrorText.Text = msg;
            ErrorBanner.Visibility = Visibility.Visible;
            SuccessBanner.Visibility = Visibility.Collapsed;
        }

        private void ShowSuccess(string msg)
        {
            SuccessText.Text = msg;
            SuccessBanner.Visibility = Visibility.Visible;
            ErrorBanner.Visibility = Visibility.Collapsed;
        }

        private void HideBanners()
        {
            ErrorBanner.Visibility = Visibility.Collapsed;
            SuccessBanner.Visibility = Visibility.Collapsed;
        }

        private void SetFormEnabled(bool enabled)
        {
            txtUsername.IsEnabled = enabled;
            txtPassword.IsEnabled = enabled;
            txtPasswordVisible.IsEnabled = enabled;
            btnShowPwd.IsEnabled = enabled;
            btnLogin.IsEnabled = enabled;
            LoginButtonText.Text = enabled ? "Sign in" : "Signing in…";
            tabPassword.IsEnabled = enabled;
            tabFingerprint.IsEnabled = enabled;
            chkRememberMeBio.IsEnabled = enabled;
            btnScanFingerprint.IsEnabled = enabled && _biometricLogin.CanStartScan;
        }
    }
}
