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
                EmpNamePreview.Text       = "";
                EmpNamePreview.Foreground = new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88));
                return;
            }

            if (selected.HasAccount)
            {
                EmpNamePreview.Text       = $"⚠  {selected.FullName} already has a system account.";
                EmpNamePreview.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xAA, 0x00));
            }
            else
            {
                EmpNamePreview.Text       = $"✔  {selected.FullName}  —  {selected.Position}";
                EmpNamePreview.Foreground = new SolidColorBrush(Color.FromRgb(0x44, 0xCC, 0x44));
            }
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
            string role     = (cmbRole.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Employee";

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
            ErrorText.Text         = "⚠  " + msg;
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
            cmbRole.IsEnabled            = enabled;
            btnRegister.IsEnabled        = enabled;
            btnRegister.Content          = enabled ? "CREATE ACCOUNT" : "CREATING…";
        }
    }
}
