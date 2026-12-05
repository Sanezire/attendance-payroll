using System.Security.Cryptography;
using System.Text;

namespace Attendance_System.Services;

/// <summary>
/// BCrypt password hashing. Values in system_users.password that are not BCrypt
/// hashes are legacy plain-text passwords; they are accepted once and then
/// replaced by a hash after the first successful verification.
/// </summary>
public static class PasswordHasher
{
    private const int WorkFactor = 12;

    public static string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }

    public static bool IsHash(string? stored) =>
        !string.IsNullOrEmpty(stored)
        && stored.Length == 60
        && (stored.StartsWith("$2a$", StringComparison.Ordinal)
            || stored.StartsWith("$2b$", StringComparison.Ordinal)
            || stored.StartsWith("$2y$", StringComparison.Ordinal));

    /// <summary>True when the stored value is still a legacy plain-text password.</summary>
    public static bool NeedsRehash(string? stored) => !IsHash(stored);

    public static bool Verify(string? password, string? stored)
    {
        if (password is null || string.IsNullOrEmpty(stored)) return false;

        if (IsHash(stored))
        {
            try { return BCrypt.Net.BCrypt.Verify(password, stored); }
            catch (Exception) { return false; }
        }

        // Legacy plain-text value (migrated on first successful verification).
        var x = Encoding.UTF8.GetBytes(password);
        var y = Encoding.UTF8.GetBytes(stored);
        return x.Length == y.Length && CryptographicOperations.FixedTimeEquals(x, y);
    }
}
