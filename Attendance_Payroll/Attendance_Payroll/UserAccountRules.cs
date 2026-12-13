using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Attendance_Payroll
{
    public sealed class UserAccountRow
    {
        public int UserId { get; set; }
        public string Username { get; set; }
        public string EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string Role { get; set; }
        public bool IsActive { get; set; }
        public DateTime? LastLogin { get; set; }
        public DateTime? CreatedAt { get; set; }

        public string EmployeeDisplay => string.IsNullOrWhiteSpace(EmployeeName) ? "Not linked" : EmployeeName;
        public string DisplayName => string.IsNullOrWhiteSpace(EmployeeName) ? Username : EmployeeName;
        public string EmployeeSubtitle => string.IsNullOrWhiteSpace(EmployeeName) ? "Not linked to an employee" : (EmployeeId ?? "");
        public string Initials
        {
            get
            {
                var parts = (DisplayName ?? "").Split(new[] { ' ', '.', '_' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return "?";
                string first = parts[0].Substring(0, 1);
                string last = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1) : "";
                return (first + last).ToUpperInvariant();
            }
        }
        public string StatusText => IsActive ? "Active" : "Inactive";
        public string LastLoginText => LastLogin.HasValue
            ? LastLogin.Value.ToString("MMM d, yyyy h:mm tt", CultureInfo.CurrentCulture)
            : "Never";
        public string CreatedText => CreatedAt.HasValue
            ? CreatedAt.Value.ToString("MMM d, yyyy", CultureInfo.CurrentCulture)
            : "";
    }

    public sealed class EmployeeChoice
    {
        public string EmployeeId { get; }
        public string Label { get; }

        public EmployeeChoice(string employeeId, string label)
        {
            EmployeeId = employeeId;
            Label = label;
        }

        public override string ToString() => Label;
    }

    public sealed class UserAccountEdit
    {
        public string Username { get; set; }
        public string Role { get; set; }
        public string EmployeeId { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class UserAccountChanges
    {
        public bool UsernameChanged { get; set; }
        public bool RoleChanged { get; set; }
        public bool EmployeeChanged { get; set; }
        public bool ActiveChanged { get; set; }

        public bool Any => UsernameChanged || RoleChanged || EmployeeChanged || ActiveChanged;
    }

    public static class UserAccountRules
    {
        public const int MinUsernameLength = 3;
        public const int MaxUsernameLength = 50;
        public const int MinPasswordLength = 8;
        public const int MaxPasswordBytes = 72;
        public const string AdminRole = "Admin";

        public static readonly string[] Roles = { "Admin", "HR", "Manager", "Payroll", "Employee" };

        public static bool IsAdmin(string role)
        {
            return string.Equals(role, AdminRole, StringComparison.OrdinalIgnoreCase);
        }

        public static string NormalizeRole(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return null;
            string trimmed = role.Trim();
            return Roles.FirstOrDefault(r => string.Equals(r, trimmed, StringComparison.OrdinalIgnoreCase));
        }

        public static string NormalizeEmployeeId(string employeeId)
        {
            return string.IsNullOrWhiteSpace(employeeId) ? null : employeeId.Trim();
        }

        public static string ValidateUsername(string username)
        {
            string name = (username ?? "").Trim();
            if (name.Length < MinUsernameLength || name.Length > MaxUsernameLength)
                return "Username must be " + MinUsernameLength + " to " + MaxUsernameLength + " characters.";
            return null;
        }

        public static string ValidatePassword(string password, string confirmation)
        {
            if (string.IsNullOrEmpty(password))
                return "Enter a password.";
            if (password.Trim().Length == 0)
                return "The password can't be only spaces.";
            if (password.Length < MinPasswordLength)
                return "The password must be at least " + MinPasswordLength + " characters.";
            if (Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes)
                return "The password is too long (" + MaxPasswordBytes + " bytes at most).";
            if (!string.Equals(password, confirmation, StringComparison.Ordinal))
                return "The passwords don't match.";
            return null;
        }

        public static UserAccountChanges Compare(UserAccountRow before, UserAccountEdit after)
        {
            return new UserAccountChanges
            {
                UsernameChanged = !string.Equals(before.Username, (after.Username ?? "").Trim(), StringComparison.Ordinal),
                RoleChanged = !string.Equals(before.Role, after.Role, StringComparison.OrdinalIgnoreCase),
                EmployeeChanged = !string.Equals(NormalizeEmployeeId(before.EmployeeId),
                                                 NormalizeEmployeeId(after.EmployeeId), StringComparison.Ordinal),
                ActiveChanged = before.IsActive != after.IsActive
            };
        }

        public static string CheckChange(UserAccountRow existing, string newRole, bool newActive,
                                         int currentUserId, int activeAdminCount)
        {
            if (existing == null)
                return "That account no longer exists.";

            if (existing.UserId == currentUserId)
            {
                if (!newActive)
                    return "You can't deactivate your own account.";
                if (IsAdmin(existing.Role) && !IsAdmin(newRole))
                    return "You can't remove your own Admin role.";
            }

            bool wasActiveAdmin = existing.IsActive && IsAdmin(existing.Role);
            bool staysActiveAdmin = newActive && IsAdmin(newRole);
            if (wasActiveAdmin && !staysActiveAdmin && activeAdminCount <= 1)
                return "At least one active Admin account is required.";

            return null;
        }

        public static List<UserAccountRow> Filter(IEnumerable<UserAccountRow> rows, string search, string role, string status)
        {
            string term = (search ?? "").Trim();
            string wantedRole = NormalizeRole(role);
            bool onlyActive = string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase);
            bool onlyInactive = string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase);

            return rows.Where(r =>
                    (wantedRole == null || string.Equals(r.Role, wantedRole, StringComparison.OrdinalIgnoreCase))
                    && (!onlyActive || r.IsActive)
                    && (!onlyInactive || !r.IsActive)
                    && (term.Length == 0
                        || Contains(r.Username, term)
                        || Contains(r.EmployeeName, term)
                        || Contains(r.EmployeeId, term)
                        || Contains(r.Role, term)))
                .ToList();
        }

        public static DateTime? ParseSqlDateTime(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            DateTime parsed;
            string[] formats = { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFF", "yyyy-MM-dd" };
            return DateTime.TryParseExact(text.Trim(), formats, CultureInfo.InvariantCulture,
                                          DateTimeStyles.None, out parsed)
                ? parsed
                : (DateTime?)null;
        }

        public static string EmployeeLabel(string employeeId, string firstName, string lastName)
        {
            string name = ((firstName ?? "") + " " + (lastName ?? "")).Trim();
            return name.Length == 0 ? employeeId : employeeId + "  \u2014  " + name;
        }

        private static bool Contains(string value, string term)
        {
            return value != null && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
