using System;

namespace Attendance_Payroll
{
    /// <summary>
    /// Ensures only one module (login, attendance session, enrollment) owns the
    /// fingerprint reader at a time to prevent USB/COM conflicts and crashes.
    /// </summary>
    public static class FingerprintDeviceGate
    {
        public const string OwnerLogin = "Login";
        public const string OwnerAttendance = "MainWindow-Attendance";
        public const string OwnerRegistration = "MainWindow-Registration";

        private static readonly object Sync = new object();
        private static string _currentOwner;

        public static bool IsAvailable
        {
            get { lock (Sync) return _currentOwner == null; }
        }

        public static string CurrentOwner
        {
            get { lock (Sync) return _currentOwner; }
        }

        public static bool TryAcquire(string owner)
        {
            if (string.IsNullOrWhiteSpace(owner))
                throw new ArgumentException("Owner name is required.", nameof(owner));

            lock (Sync)
            {
                if (_currentOwner != null && !string.Equals(_currentOwner, owner, StringComparison.Ordinal))
                    return false;

                _currentOwner = owner;
                return true;
            }
        }

        public static void Release(string owner)
        {
            if (string.IsNullOrWhiteSpace(owner)) return;

            lock (Sync)
            {
                if (string.Equals(_currentOwner, owner, StringComparison.Ordinal))
                    _currentOwner = null;
            }
        }

        public static void ForceReleaseAll()
        {
            lock (Sync) _currentOwner = null;
        }
    }
}
