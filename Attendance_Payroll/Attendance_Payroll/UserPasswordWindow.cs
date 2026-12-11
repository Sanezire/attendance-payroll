using System;
using System.Windows;
using System.Windows.Controls;

namespace Attendance_Payroll
{
    public sealed class UserPasswordWindow : UserDialogBase
    {
        private readonly UserAccountRow _user;
        private readonly PasswordBox _password;
        private readonly PasswordBox _confirm;

        public UserPasswordWindow(Window owner, UserAccountRow user)
            : base(owner, "Reset Password", 480)
        {
            _user = user;

            AddHeading("Reset password", "Set a new password for " + user.Username + ". It takes effect immediately.");

            var body = AddCard();
            _password = new PasswordBox { Height = 38, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 128 };
            _confirm = new PasswordBox { Height = 38, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 128 };
            body.Children.Add(Field("New password", _password));
            body.Children.Add(Field("Confirm new password", _confirm));
            body.Children.Add(Hint("At least " + UserAccountRules.MinPasswordLength + " characters."));

            AddFooter("Reset password", Submit);
            Loaded += (s, e) => _password.Focus();
        }

        private void Submit()
        {
            HideError();

            string problem = UserAccountRules.ValidatePassword(_password.Password, _confirm.Password);
            if (problem != null)
            {
                ShowError(problem);
                return;
            }

            try
            {
                UserAccounts.ResetPassword(_user.UserId, _password.Password);
                DialogResult = true;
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
                Logger.Warn("Could not reset a password", ex);
                ShowError("Could not reset the password: " + ex.Message);
            }
        }
    }
}
