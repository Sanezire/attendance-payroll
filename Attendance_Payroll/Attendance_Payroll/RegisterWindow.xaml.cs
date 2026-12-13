using System;
using Attendance.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Attendance_Payroll
{
    public partial class RegisterWindow : Window
    {
        /// <summary>Set after a successful registration so the login window can pre-fill the username.</summary>
        public string CreatedUsername { get; private set; }

        // Full unfiltered list loaded once from DB
        private List<EmployeeRegistrationItem> _allEmployees = new List<EmployeeRegistrationItem>();

        public RegisterWindow()
        {
            InitializeComponent();
            WindowChromeSupport.Attach(this);
            TrySetIcon();
            Loaded += OnWindowLoaded;
        }

        private void TrySetIcon()
        {
            try
            {
                var uri = new System.Uri("pack://application:,,,/TTP.png");
                this.Icon = new System.Windows.Media.Imaging.BitmapImage(uri);
            }
            catch { /* TTP.png not yet added as Resource — skip silently */ }
        }

        // ─────────────────────────────────────────
        //  Load employee list on window open
        // ─────────────────────────────────────────
        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            ThemeManager.ApplyToWindow(this);
            LoadEmployeePicker();
        }

        private void LoadEmployeePicker()
        {
            try
            {
                _allEmployees = DatabaseHelper.GetEmployeesForRegistration();
            }
            catch
            {
                _allEmployees = new List<EmployeeRegistrationItem>();
            }

            ApplyEmployeeFilter("");
        }

        // Filters the displayed list while the user types in the editable ComboBox
        private void ApplyEmployeeFilter(string search)
        {
            List<EmployeeRegistrationItem> filtered;

            if (string.IsNullOrWhiteSpace(search))
            {
                filtered = _allEmployees;
            }
            else
            {
                string s = search.Trim().ToUpper();
                filtered = _allEmployees
                    .Where(x => x.EmployeeId.Contains(s)
                             || x.FullName.ToUpper().Contains(s)
                             || x.Position.ToUpper().Contains(s))
                    .ToList();
            }

            // Rebind while preserving typed text
            string currentText = cmbEmployeeId.Text;
            cmbEmployeeId.ItemsSource = filtered;
            cmbEmployeeId.Text        = currentText;

            // Disable already-registered items once containers are generated
            if (cmbEmployeeId.ItemContainerGenerator.Status ==
                System.Windows.Controls.Primitives.GeneratorStatus.ContainersGenerated)
            {
                DisableRegisteredItems();
            }
            else
            {
                cmbEmployeeId.ItemContainerGenerator.StatusChanged += (s2, ev) =>
                {
                    if (cmbEmployeeId.ItemContainerGenerator.Status ==
                        System.Windows.Controls.Primitives.GeneratorStatus.ContainersGenerated)
                        DisableRegisteredItems();
                };
            }
        }

        private void DisableRegisteredItems()
        {
            foreach (var item in _allEmployees.Where(x => x.HasAccount))
            {
                var container = cmbEmployeeId.ItemContainerGenerator
                                             .ContainerFromItem(item) as ComboBoxItem;
                if (container != null)
                    container.IsEnabled = false;
            }
        }

        // ─────────────────────────────────────────
        //  ComboBox — live filter as user types
        // ─────────────────────────────────────────
        private void CmbEmployeeId_KeyUp(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter  ||
                e.Key == System.Windows.Input.Key.Escape ||
                e.Key == System.Windows.Input.Key.Up     ||
                e.Key == System.Windows.Input.Key.Down)
                return;

            string typed = cmbEmployeeId.Text;
            cmbEmployeeId.IsDropDownOpen = true;
            ApplyEmployeeFilter(typed);
        }

        // ─────────────────────────────────────────
        //  ComboBox — update name/status preview on selection
        // ─────────────────────────────────────────
        private void CmbEmployeeId_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = cmbEmployeeId.SelectedItem as EmployeeRegistrationItem;
            if (selected == null)
            {
                EmpCard.Visibility = Visibility.Collapsed;
                return;
            }

            EmpCard.Visibility = Visibility.Visible;
            EmpInitials.Text = InitialsOf(selected.FullName);
            EmpCardName.Text = selected.FullName;
            EmpCardMeta.Text = selected.EmployeeId + "  \u00B7  " + selected.Position;
            EmpNamePreview.Text = selected.HasAccount ? "Already has a login" : "No account yet";
            EmpCardTag.SetResourceReference(Border.BackgroundProperty, selected.HasAccount ? "WarnBgBrush" : "OkBgBrush");
            EmpNamePreview.SetResourceReference(TextBlock.ForegroundProperty, selected.HasAccount ? "WarnFgBrush" : "OkFgBrush");
        }

        private static string InitialsOf(string name)
        {
            var parts = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            string first = parts[0].Substring(0, 1);
            string last = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1) : "";
            return (first + last).ToUpperInvariant();
        }

        private void Password_Changed(object sender, RoutedEventArgs e)
        {
            string pw = txtPassword.Password ?? "";
            int score = 0;
            if (pw.Length >= 6) score++;
            if (pw.Length >= 10) score++;
            if (pw.Any(char.IsLetter) && pw.Any(char.IsDigit)) score++;
            if (pw.Any(c => !char.IsLetterOrDigit(c)) || (pw.Any(char.IsUpper) && pw.Any(char.IsLower))) score++;
            if (pw.Length < 6) score = Math.Min(score, 1);

            string brush = score <= 1 ? "AccentBrush" : score == 2 ? "WarnFgBrush" : "OkFgBrush";
            var bars = new[] { Meter1, Meter2, Meter3, Meter4 };
            for (int i = 0; i < bars.Length; i++)
                bars[i].SetResourceReference(Border.BackgroundProperty, pw.Length > 0 && i < Math.Max(1, score) ? brush : "LineBrush");

            if (pw.Length == 0)
            {
                StrengthText.Text = "At least 6 characters.";
                StrengthText.SetResourceReference(TextBlock.ForegroundProperty, "TextSubtleBrush");
            }
            else
            {
                StrengthText.Text = pw.Length < 6 ? "Too short. At least 6 characters."
                    : score == 2 ? "Fair. Add numbers or symbols."
                    : score == 3 ? "Good." : score >= 4 ? "Strong." : "Weak.";
                StrengthText.SetResourceReference(TextBlock.ForegroundProperty, pw.Length < 6 ? "AccentTextBrush" : brush);
            }

            string confirm = txtConfirmPassword.Password ?? "";
            if (confirm.Length == 0)
            {
                MatchRow.Visibility = Visibility.Hidden;
                return;
            }
            bool match = confirm == pw;
            MatchRow.Visibility = Visibility.Visible;
            MatchText.Text = match ? "Passwords match" : "Passwords don't match yet";
            MatchIcon.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            MatchText.SetResourceReference(TextBlock.ForegroundProperty, match ? "OkFgBrush" : "WarnFgBrush");
        }

        // ─────────────────────────────────────────
        //  Register button
        // ─────────────────────────────────────────
        private void BtnRegister_Click(object sender, RoutedEventArgs e)
        {
            HideError();

            var selectedEmp = cmbEmployeeId.SelectedItem as EmployeeRegistrationItem;
            string employeeId = selectedEmp?.EmployeeId
                                ?? cmbEmployeeId.Text?.Trim().ToUpper()
                                ?? "";

            string username = txtUsername.Text.Trim();
            string password = txtPassword.Password;
            string confirm  = txtConfirmPassword.Password;
            string role     = RolePanel.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true)?.Content?.ToString() ?? "Employee";

            // ── Validation ──────────────────────────
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                ShowError("Please select an Employee ID from the list."); return;
            }
            if (selectedEmp == null)
            {
                ShowError("Please select a valid Employee ID from the dropdown."); return;
            }
            if (selectedEmp.HasAccount)
            {
                ShowError($"Employee '{employeeId}' already has a system account."); return;
            }
            if (string.IsNullOrWhiteSpace(username))
            {
                ShowError("Username is required."); return;
            }
            if (username.Length < 4)
            {
                ShowError("Username must be at least 4 characters."); return;
            }
            if (string.IsNullOrEmpty(password))
            {
                ShowError("Password is required."); return;
            }
            if (password.Length < 6)
            {
                ShowError("Password must be at least 6 characters."); return;
            }
            if (password != confirm)
            {
                ShowError("Passwords do not match."); return;
            }

            // ── DB checks ───────────────────────────
            SetFormEnabled(false);
            try
            {
                if (!DatabaseHelper.EmployeeExists(employeeId))
                {
                    ShowError($"Employee ID '{employeeId}' does not exist in the system.");
                    SetFormEnabled(true); return;
                }
                if (DatabaseHelper.EmployeeHasAccount(employeeId))
                {
                    ShowError($"Employee '{employeeId}' already has a system account.");
                    SetFormEnabled(true); return;
                }
                if (DatabaseHelper.UsernameExists(username))
                {
                    ShowError($"Username '{username}' is already taken. Please choose another.");
                    SetFormEnabled(true); return;
                }

                bool ok = DatabaseHelper.RegisterUser(employeeId, username, password, role);
                if (!ok)
                {
                    ShowError("Registration failed. Please try again.");
                    SetFormEnabled(true); return;
                }

                CreatedUsername = username;

                MessageBox.Show(
                    $"Account for '{username}' ({role}) created successfully!\n\nYou can now log in.",
                    "Registration Successful",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                ShowError("Error: " + ex.Message);
                SetFormEnabled(true);
            }
        }

        // ─────────────────────────────────────────
        //  Back / cancel
        // ─────────────────────────────────────────
        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnPrivacyPolicy_Click(object sender, RoutedEventArgs e)
        {
            var policy = new PrivacyPolicyWindow { Owner = this };
            policy.ShowDialog();
        }

        // ─────────────────────────────────────────
        //  Helpers
        // ─────────────────────────────────────────
        private void ShowError(string msg)
        {
            ErrorText.Text         = msg;
            ErrorBanner.Visibility = Visibility.Visible;
        }

        private void HideError()
        {
            ErrorBanner.Visibility = Visibility.Collapsed;
        }

        private void SetFormEnabled(bool enabled)
        {
            cmbEmployeeId.IsEnabled      = enabled;
            txtUsername.IsEnabled        = enabled;
            txtPassword.IsEnabled        = enabled;
            txtConfirmPassword.IsEnabled = enabled;
            RolePanel.IsEnabled          = enabled;
            btnRegister.IsEnabled        = enabled;
            btnRegister.Content          = enabled ? "Create account" : "Creating…";
        }
    }
}
