using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Attendance_Payroll
{
    public sealed class UserAccountWindow : UserDialogBase
    {
        private readonly UserAccountRow _existing;
        private readonly bool _isNew;
        private readonly TextBox _username;
        private readonly ComboBox _role;
        private readonly ComboBox _employee;
        private readonly CheckBox _active;
        private readonly PasswordBox _password;
        private readonly PasswordBox _confirm;
        private readonly bool _employeesLoaded;

        public int? SavedUserId { get; private set; }

        public UserAccountWindow(Window owner, UserAccountRow existing)
            : base(owner, existing == null ? "New User Account" : "Edit User Account", 520)
        {
            _existing = existing;
            _isNew = existing == null;

            AddHeading(_isNew ? "New user account" : "Edit user account",
                       _isNew ? "Create a sign-in account and choose what it can do."
                              : "Update the sign-in details, role and status.");

            var body = AddCard();

            _username = new TextBox
            {
                Height = 38,
                VerticalContentAlignment = VerticalAlignment.Center,
                MaxLength = UserAccountRules.MaxUsernameLength,
                Text = existing == null ? "" : existing.Username
            };
            body.Children.Add(Field("Username", _username));

            _role = new ComboBox
            {
                Height = 38,
                VerticalContentAlignment = VerticalAlignment.Center,
                ItemsSource = UserAccountRules.Roles
            };
            _role.SelectedItem = existing == null ? "Employee" : UserAccountRules.NormalizeRole(existing.Role);
            body.Children.Add(Field("Role", _role));

            _employee = new ComboBox { Height = 38, VerticalContentAlignment = VerticalAlignment.Center };
            try
            {
                var choices = new List<EmployeeChoice> { new EmployeeChoice(null, "None (not linked to an employee)") };
                choices.AddRange(UserAccounts.GetLinkableEmployees(
                    existing == null ? null : existing.EmployeeId,
                    existing == null ? 0 : existing.UserId));
                _employee.ItemsSource = choices;
                string currentEmployee = existing == null ? null : UserAccountRules.NormalizeEmployeeId(existing.EmployeeId);
                _employee.SelectedItem = choices.FirstOrDefault(c => c.EmployeeId == currentEmployee) ?? choices[0];
                _employeesLoaded = true;
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load employees for the account form", ex);
                _employee.IsEnabled = false;
                _employeesLoaded = false;
            }
            body.Children.Add(Field("Linked employee (optional)", _employee));
            body.Children.Add(Hint(_employeesLoaded
                ? "Only active employees without an account are listed."
                : "The employee list could not be loaded. The current link will be kept."));

            _active = new CheckBox
            {
                Content = "Account is active (can sign in)",
                IsChecked = existing == null || existing.IsActive,
                Margin = new Thickness(0, 18, 0, 0)
            };
            _active.SetResourceReference(Control.ForegroundProperty, "TextPrimaryBrush");
            body.Children.Add(_active);

            if (!_isNew && existing.UserId == DatabaseHelper.CurrentUserId)
            {
                _role.IsEnabled = false;
                _active.IsEnabled = false;
                string tip = "You can't change the role or status of your own account.";
                _role.ToolTip = tip;
                _active.ToolTip = tip;
            }

            if (_isNew)
            {
                _password = new PasswordBox { Height = 38, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 128 };
                _confirm = new PasswordBox { Height = 38, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 128 };
                body.Children.Add(Field("Password", _password));
                body.Children.Add(Field("Confirm password", _confirm));
                body.Children.Add(Hint("At least " + UserAccountRules.MinPasswordLength + " characters."));
            }
            else
            {
                body.Children.Add(Hint("To change the password, close this form and use Reset password."));
            }

            AddFooter(_isNew ? "Create account" : "Save changes", Submit);
            Loaded += (s, e) =>
            {
                _username.Focus();
                _username.SelectAll();
            };
        }

        private void Submit()
        {
            HideError();

            string name = _username.Text.Trim();
            string role = _role.SelectedItem as string;
            bool nameChanged = _isNew || !string.Equals(name, _existing.Username, StringComparison.Ordinal);

            string problem = nameChanged ? UserAccountRules.ValidateUsername(name) : null;
            if (problem == null && role == null) problem = "Choose a role.";
            if (problem == null && _isNew) problem = UserAccountRules.ValidatePassword(_password.Password, _confirm.Password);
            if (problem != null)
            {
                ShowError(problem);
                return;
            }

            string employeeId;
            if (_employeesLoaded)
            {
                var choice = _employee.SelectedItem as EmployeeChoice;
                employeeId = choice == null ? null : choice.EmployeeId;
            }
            else
            {
                employeeId = _existing == null ? null : _existing.EmployeeId;
            }
            bool active = _active.IsChecked == true;

            try
            {
                if (_isNew)
                {
                    SavedUserId = UserAccounts.Create(name, _password.Password, role, employeeId, active);
                    DialogResult = true;
                }
                else
                {
                    bool changed = UserAccounts.Update(_existing.UserId, name, role, employeeId, active);
                    SavedUserId = _existing.UserId;
                    DialogResult = changed;
                }
            }
            catch (InvalidOperationException ex)
            {
                ShowError(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                ShowError(ex.Message);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not save user account", ex);
                ShowError("Could not save the account: " + ex.Message);
            }
        }
    }
}
