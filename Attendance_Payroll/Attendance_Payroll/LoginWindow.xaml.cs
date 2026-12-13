using System;
using Attendance.Shared;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;

namespace Attendance_Payroll
{
    public partial class LoginWindow : Window
    {
        private bool _passwordVisible;
        private readonly BiometricLoginViewModel _biometricLogin = new BiometricLoginViewModel();
        private bool _autoLogin;

        public LoginWindow()
        {
            InitializeComponent();
            WindowChromeSupport.Attach(this);
            Loaded += LoginWindow_Loaded;
            Closing += LoginWindow_Closing;
            txtUsername.Focus();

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

        private void LoginWindow_Closing(object sender, CancelEventArgs e)
        {
            _biometricLogin.Dispose();
            FingerprintDeviceGate.ForceReleaseAll();
        }

        private void BiometricLogin_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            Dispatcher.Invoke(SyncBiometricUi);
        }

        private void SyncBiometricUi()
        {
            BioDeviceStatusText.Text = _biometricLogin.DeviceStatus;
            BioScanStatusText.Text = _biometricLogin.ScanStatus;
            btnScanFingerprint.IsEnabled = _biometricLogin.CanStartScan;
            btnCancelBioScan.Visibility = _biometricLogin.CanCancelScan
                ? Visibility.Visible : Visibility.Collapsed;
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
                btnShowPwd.Foreground = new SolidColorBrush(Color.FromRgb(0xCC, 0x1C, 0x1C));
            }
            else
            {
                txtPassword.Password = txtPasswordVisible.Text;
                txtPasswordVisible.Visibility = Visibility.Collapsed;
                txtPassword.Visibility = Visibility.Visible;
                txtPassword.Focus();
                btnShowPwd.Foreground = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88));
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
                ShowSuccess("Account created successfully! You can now sign in.");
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
            ErrorText.Text = "⚠  " + msg;
            ErrorBanner.Visibility = Visibility.Visible;
            SuccessBanner.Visibility = Visibility.Collapsed;
        }

        private void ShowSuccess(string msg)
        {
            SuccessText.Text = "✔  " + msg;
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
            btnLogin.Content = enabled ? "SIGN IN" : "SIGNING IN…";
            btnScanFingerprint.IsEnabled = enabled && _biometricLogin.CanStartScan;
        }
    }
}
