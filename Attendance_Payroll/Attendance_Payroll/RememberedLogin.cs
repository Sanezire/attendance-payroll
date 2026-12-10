using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Attendance_Payroll
{
    internal static class RememberedLogin
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Attendance_Payroll.RememberedLogin.v1");
        private static readonly TimeSpan AdminLifetime = TimeSpan.FromHours(1);
        private static readonly TimeSpan StaffLifetime = TimeSpan.FromDays(30);

        private static string FilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Attendance_Payroll",
                    "remember.dat");
            }
        }

        private static TimeSpan LifetimeFor(string role)
        {
            return string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) ? AdminLifetime : StaffLifetime;
        }

        private static string Stamp(string storedPassword)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(storedPassword));
                return BitConverter.ToString(hash).Replace("-", "").Substring(0, 32);
            }
        }

        public static void Save()
        {
            try
            {
                string stored = DatabaseHelper.GetStoredPassword(DatabaseHelper.CurrentUserId);
                if (string.IsNullOrEmpty(stored)) return;

                string payload = DatabaseHelper.CurrentUserId + "|" + DateTime.UtcNow.Ticks + "|" + Stamp(stored);
                byte[] blob = ProtectedData.Protect(Encoding.UTF8.GetBytes(payload), Entropy, DataProtectionScope.CurrentUser);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllBytes(FilePath, blob);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not save the remembered login", ex);
            }
        }

        public static void Clear()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not remove the remembered login", ex);
            }
        }

        public static bool TryRestore()
        {
            try
            {
                if (!File.Exists(FilePath)) return false;

                byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Entropy, DataProtectionScope.CurrentUser);
                string[] parts = Encoding.UTF8.GetString(plain).Split('|');

                int userId;
                long ticks;
                if (parts.Length != 3 || !int.TryParse(parts[0], out userId) || !long.TryParse(parts[1], out ticks))
                {
                    Clear();
                    return false;
                }

                string stored;
                string role = DatabaseHelper.EstablishSessionForUserId(userId, out stored);
                if (role == null)
                {
                    Clear();
                    return false;
                }

                TimeSpan age = DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc);
                bool valid = age > TimeSpan.FromMinutes(-5)
                             && age <= LifetimeFor(role)
                             && string.Equals(parts[2], Stamp(stored), StringComparison.Ordinal);
                if (!valid)
                {
                    DatabaseHelper.ClearSession();
                    Clear();
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not restore the remembered login", ex);
                DatabaseHelper.ClearSession();
                return false;
            }
        }
    }
}
