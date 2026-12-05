using System;
using System.Text;

namespace Attendance_Payroll
{
    /// <summary>
    /// BCrypt password hashing. Values in system_users.password that are not BCrypt
    /// hashes are legacy plain-text passwords; they are accepted once and then
    /// replaced by a hash after the first successful login.
    /// </summary>
    public static class PasswordHasher
    {
        private const int WorkFactor = 12;

        public static string Hash(string password)
        {
            if (password == null) throw new ArgumentNullException(nameof(password));
            return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
        }

        public static bool IsHash(string stored)
        {
            return !string.IsNullOrEmpty(stored)
                && stored.Length == 60
                && (stored.StartsWith("$2a$", StringComparison.Ordinal)
                    || stored.StartsWith("$2b$", StringComparison.Ordinal)
                    || stored.StartsWith("$2y$", StringComparison.Ordinal));
        }

        /// <summary>True when the stored value is still a legacy plain-text password.</summary>
        public static bool NeedsRehash(string stored)
        {
            return !IsHash(stored);
        }

        public static bool Verify(string password, string stored)
        {
            if (password == null || string.IsNullOrEmpty(stored)) return false;

            if (IsHash(stored))
            {
                try { return BCrypt.Net.BCrypt.Verify(password, stored); }
                catch (Exception) { return false; }
            }

            // Legacy plain-text value (migrated on first successful login).
            return FixedTimeEquals(password, stored);
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            byte[] x = Encoding.UTF8.GetBytes(a);
            byte[] y = Encoding.UTF8.GetBytes(b);
            int diff = x.Length ^ y.Length;
            for (int i = 0; i < x.Length && i < y.Length; i++)
                diff |= x[i] ^ y[i];
            return diff == 0;
        }
    }
}
