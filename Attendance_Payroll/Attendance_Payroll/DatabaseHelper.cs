using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;

namespace Attendance_Payroll
{
    // ─────────────────────────────────────────────────────────────────
    //  Employee data model — mirrors employee_infos table
    // ─────────────────────────────────────────────────────────────────
    public class EmployeeInfo
    {
        public string EmployeeId { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Position { get; set; }
        public string Gender { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public DateTime? DateHired { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public decimal MonthlyRate { get; set; }
        public string SssNum { get; set; }
        public string TinNum { get; set; }
        public string PhilhealthNum { get; set; }
        public string HdmfNum { get; set; }
        public bool IsActive { get; set; } = true;
        // Minimum-wage earner: basic, holiday, overtime and night-differential pay are not taxed.
        public bool IsMinimumWageEarner { get; set; }

        public string FullName => $"{FirstName} {LastName}";
        public string StatusStr => IsActive ? "Active" : "Inactive";
        public string Initials
        {
            get
            {
                string f = string.IsNullOrWhiteSpace(FirstName) ? "" : FirstName.Trim().Substring(0, 1);
                string l = string.IsNullOrWhiteSpace(LastName) ? "" : LastName.Trim().Substring(0, 1);
                string i = (f + l).ToUpperInvariant();
                return i.Length == 0 ? "?" : i;
            }
        }
        public string DateHiredStr => DateHired?.ToString("yyyy-MM-dd") ?? "";
        public string DateHiredDisplay => DateHired?.ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? "";
        public string DateOfBirthStr => DateOfBirth?.ToString("yyyy-MM-dd") ?? "";
        public string MonthlyRateStr => MonthlyRate.ToString("N2");
        // Salaries are hidden on the Employees table by default (shoulder-surfing); the toggle flips this.
        public static bool MaskSalary { get; set; } = true;
        public bool HasFingerprint { get; set; }
        public string MonthlyRateDisplay => MaskSalary
            ? "\u20B1 \u2022\u2022\u2022\u2022\u2022\u2022"
            : "\u20B1" + MonthlyRate.ToString("N2", System.Globalization.CultureInfo.InvariantCulture);

        public override string ToString()
            => string.IsNullOrWhiteSpace(FullName) ? EmployeeId : FullName;
    }

    // ─────────────────────────────────────────────────────────────────
    //  Lightweight model used by the Register window employee picker
    // ─────────────────────────────────────────────────────────────────
    public class EmployeeRegistrationItem
    {
        public string EmployeeId { get; set; }
        public string FullName { get; set; }
        public string Position { get; set; }
        public bool HasAccount { get; set; }

        public string DisplayLabel => $"{EmployeeId}  —  {FullName}  ({Position})";
        public string BadgeText => HasAccount ? "Registered" : "Available";
    }

    // ─────────────────────────────────────────────────────────────────
    //  Activity log entry — activity_logs + joined username
    // ─────────────────────────────────────────────────────────────────
    public class StaffBiometricTemplate
    {
        public string EmployeeId { get; set; }
        public byte[] Template { get; set; }
    }

    public class ActivityLogEntry
    {
        public int ActivityId { get; set; }
        public int? UserId { get; set; }
        public string ActivityType { get; set; }
        public string Description { get; set; }
        public string Username { get; set; }
        public string IpAddress { get; set; }
        public DateTime ActivityTime { get; set; }

        public string TimeStr => ActivityTime.ToString("MMM d, yyyy  hh:mm tt");
    }

    // ─────────────────────────────────────────────────────────────────
    //  AttendanceLog — mirrors attendance_logs + joined employee name
    // ─────────────────────────────────────────────────────────────────
    public class AttendanceLog
    {
        public long LogId { get; set; }
        public string EmployeeId { get; set; }
        public string EmployeeName { get; set; }   // joined from employee_infos
        public int DeviceId { get; set; }
        public string LogType { get; set; }   // IN|OUT|BREAK_START|BREAK_END|LATE
        public DateTime LogTime { get; set; }
        public string VerificationMethod { get; set; }   // Biometric|Manual|Card
        public decimal? ConfidenceScore { get; set; }
        public string Notes { get; set; }
        public bool IsVerified { get; set; }
        public string SyncStatus { get; set; }
        public string LateTip { get; set; }
        public string NoClockOutTip { get; set; }
        public string OvertimeTip { get; set; }

        // ── Display helpers ──
        public string LogDateStr => LogTime.ToString("yyyy-MM-dd");
        public string LogTimeStr => LogTime.ToString("HH:mm:ss");
        public string LogDateTimeStr => LogTime.ToString("yyyy-MM-dd HH:mm");
        public string DisplayName => !string.IsNullOrEmpty(EmployeeName) ? EmployeeName : EmployeeId;
        public string Initials
        {
            get
            {
                var parts = (DisplayName ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return "?";
                string first = parts[0].Substring(0, 1);
                string last = parts.Length > 1 ? parts[parts.Length - 1].Substring(0, 1) : "";
                return (first + last).ToUpperInvariant();
            }
        }

        public string LogTypeDisplay
        {
            get
            {
                switch (LogType)
                {
                    case "IN": return "Clock In";
                    case "OUT": return "Clock Out";
                    case "BREAK_START": return "Break Start";
                    case "BREAK_END": return "Break End";
                    case "LATE": return "Late Arrival";
                    default: return LogType ?? "";
                }
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────
    //  Lightweight employee item for attendance combos
    // ─────────────────────────────────────────────────────────────────
    public class AttendanceEmployeeItem
    {
        public string EmployeeId { get; set; }
        public string FullName { get; set; }
        public string Position { get; set; }
        public bool HasTemplate { get; set; }

        public string DisplayLabel =>
            $"{EmployeeId}  —  {FullName}";

        // Fingerprint registration list: marks employees who already have a fingerprint on file
        public string RegistrationLabel =>
            HasTemplate ? DisplayLabel + "  (enrolled)" : DisplayLabel;

        public string FingerprintBadge =>
            HasTemplate ? "✅ Enrolled" : "⬜ Not Enrolled";
    }

    // ─────────────────────────────────────────────────────────────────
    //  Database helper — all DB operations
    // ─────────────────────────────────────────────────────────────────
    public static class DatabaseHelper
    {
        private const string ConnectionName = "TTPDatabase";

        // Reads the connection string from App.config. There is no built-in fallback:
        // a missing or placeholder value is a setup error, reported clearly.
        public static string GetConnectionString()
        {
            string cs = ConfigurationManager.ConnectionStrings[ConnectionName]?.ConnectionString;
            if (string.IsNullOrWhiteSpace(cs) || cs.IndexOf("YOUR_", StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException(
                    "Database connection is not configured.\r\n\r\n" +
                    "Copy App.config.example to App.config (next to the application) and set the " +
                    "\"" + ConnectionName + "\" connection string to your MySQL server, user and password.");
            return cs;
        }

        // Call at startup to fail fast with a clear message.
        public static void EnsureConfigured() => GetConnectionString();

        // ── Session state ──
        public static int CurrentUserId { get; set; }
        public static string CurrentUsername { get; set; }
        public static string CurrentUserRole { get; set; }
        public static string CurrentEmployeeId { get; set; }
        public static string CurrentFullName { get; set; }

        public static MySqlConnection GetConnection()
            => new MySqlConnection(GetConnectionString());

        // ═════════════════════════════════════════
        //  Authentication
        // ═════════════════════════════════════════
        private static readonly string[] DashboardRoles = { "Admin", "HR", "Manager", "Payroll" };

        public static string AuthenticateUser(string username, string password)
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT su.user_id, su.username, su.employee_id, su.user_role,
                               su.password AS stored_password,
                               ei.first_name, ei.last_name
                        FROM   system_users su
                        LEFT JOIN employee_infos ei ON su.employee_id = ei.employee_id
                        WHERE  su.username  = @uname
                          AND  su.is_active = 1
                        LIMIT  1";

                    int userId;
                    string storedPassword;
                    string role;

                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@uname", username.Trim());

                        using (var reader = cmd.ExecuteReader())
                        {
                            if (!reader.Read()) return null;

                            storedPassword = reader.GetString("stored_password");
                            if (!PasswordHasher.Verify(password, storedPassword)) return null;

                            userId = reader.GetInt32("user_id");
                            role = PopulateSessionFromUserReader(reader);
                        }
                    }

                    // Legacy plain-text password: replace it with a BCrypt hash now.
                    if (PasswordHasher.NeedsRehash(storedPassword))
                        UpgradePasswordHash(conn, userId, storedPassword, password);

                    return role;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Login failed: " + ex.Message, ex);
            }
        }

        // Replaces a legacy plain-text password with its BCrypt hash after a successful login.
        // Best effort: a failure (e.g. system_users.password not widened yet) must not block login.
        private static void UpgradePasswordHash(MySqlConnection conn, int userId, string oldStored, string password)
        {
            try
            {
                const string sql = @"
                    UPDATE system_users
                    SET    password = @hash
                    WHERE  user_id  = @uid
                      AND  password = @old";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@hash", PasswordHasher.Hash(password));
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@old", oldStored);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not upgrade a legacy password to a BCrypt hash (login still succeeded)", ex);
            }
        }

        /// <summary>
        /// Establishes the application session after a fingerprint match (staff roles only).
        /// </summary>
        public static string EstablishSessionForEmployee(string employeeId)
        {
            if (string.IsNullOrWhiteSpace(employeeId))
                return null;

            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT su.user_id, su.username, su.employee_id, su.user_role,
                               ei.first_name, ei.last_name
                        FROM   system_users su
                        JOIN   employee_infos ei ON su.employee_id = ei.employee_id
                        WHERE  su.employee_id = @eid
                          AND  su.is_active = 1
                        LIMIT  1";

                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                        using (var reader = cmd.ExecuteReader())
                        {
                            if (!reader.Read()) return null;
                            string role = PopulateSessionFromUserReader(reader);
                            if (role == null) return null;
                            if (!CanSignIn(CurrentUserRole)) return null;
                            return role;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Biometric login failed: " + ex.Message, ex);
            }
        }

        public static string EstablishSessionForUserId(int userId, out string storedPassword)
        {
            storedPassword = null;
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT su.user_id, su.username, su.employee_id, su.user_role,
                           su.password AS stored_password,
                           ei.first_name, ei.last_name
                    FROM   system_users su
                    LEFT JOIN employee_infos ei ON su.employee_id = ei.employee_id
                    WHERE  su.user_id   = @uid
                      AND  su.is_active = 1
                    LIMIT  1";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        string stored = reader.GetString("stored_password");
                        string role = PopulateSessionFromUserReader(reader);
                        if (role == null || !CanSignIn(role))
                        {
                            ClearSession();
                            return null;
                        }
                        storedPassword = stored;
                        return role;
                    }
                }
            }
        }

        public static string GetStoredPassword(int userId)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                using (var cmd = new MySqlCommand("SELECT password FROM system_users WHERE user_id = @uid LIMIT 1", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    object value = cmd.ExecuteScalar();
                    return value == null || value == DBNull.Value ? null : Convert.ToString(value);
                }
            }
        }

        public static bool IsEmployeePortalRole(string role)
            => string.Equals(role, "Employee", StringComparison.OrdinalIgnoreCase)
               && !string.IsNullOrWhiteSpace(CurrentEmployeeId);

        public static bool CanSignIn(string role) => IsDashboardRole(role) || IsEmployeePortalRole(role);

        public static bool IsDashboardRole(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return false;
            return DashboardRoles.Any(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsCurrentUserAdmin()
        {
            return string.Equals(CurrentUserRole, "Admin", StringComparison.OrdinalIgnoreCase);
        }

        private static string PopulateSessionFromUserReader(MySqlDataReader reader)
        {
            CurrentUserId = reader.GetInt32("user_id");
            CurrentEmployeeId = reader.IsDBNull(reader.GetOrdinal("employee_id"))
                ? "" : reader.GetString("employee_id");
            CurrentUserRole = reader.IsDBNull(reader.GetOrdinal("user_role"))
                ? "" : reader.GetString("user_role");
            CurrentUsername = reader.IsDBNull(reader.GetOrdinal("username"))
                ? "" : reader.GetString("username");

            int fnOrd = reader.GetOrdinal("first_name");
            int lnOrd = reader.GetOrdinal("last_name");
            string fn = reader.IsDBNull(fnOrd) ? "" : reader.GetString(fnOrd);
            string ln = reader.IsDBNull(lnOrd) ? "" : reader.GetString(lnOrd);
            CurrentFullName = (fn + " " + ln).Trim();
            if (CurrentFullName.Length == 0) CurrentFullName = CurrentUsername;

            if (string.IsNullOrEmpty(CurrentUserRole)) return null;
            return CurrentUserRole;
        }

        /// <summary>
        /// Active fingerprint templates for staff accounts that may use the dashboard.
        /// </summary>
        public static List<StaffBiometricTemplate> GetStaffBiometricTemplatesForLogin()
        {
            var list = new List<StaffBiometricTemplate>();
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT bt.employee_id, bt.template_data
                        FROM   biometric_templates bt
                        INNER JOIN system_users su ON su.employee_id = bt.employee_id
                        WHERE  bt.is_active = 1
                          AND  su.is_active = 1
                          AND  su.user_role IN ('Admin', 'HR', 'Manager', 'Payroll')";

                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string eid = r.GetString("employee_id");
                            long len = r.GetBytes(r.GetOrdinal("template_data"), 0, null, 0, 0);
                            if (len <= 0) continue;
                            var data = new byte[len];
                            r.GetBytes(r.GetOrdinal("template_data"), 0, data, 0, (int)len);
                            list.Add(new StaffBiometricTemplate { EmployeeId = eid, Template = data });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not load the enrolled fingerprints for sign-in. Please sign in with your password.", "Failed to load staff biometric templates for login", ex);
            }

            return list;
        }

        public static void UpdateLastLogin(int userId)
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = "UPDATE system_users SET last_login = NOW() WHERE user_id = @uid";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch { /* non-critical */ }
        }

        // ═════════════════════════════════════════
        //  User / registration helpers
        // ═════════════════════════════════════════
        public static bool UsernameExists(string username)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = "SELECT COUNT(*) FROM system_users WHERE username = @uname";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@uname", username.Trim());
                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public static bool EmployeeHasAccount(string employeeId)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = "SELECT COUNT(*) FROM system_users WHERE employee_id = @eid";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public static bool EmployeeExists(string employeeId)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = "SELECT COUNT(*) FROM employee_infos WHERE employee_id = @eid AND is_active = 1";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
        }

        public static string GetEmployeeName(string employeeId)
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = "SELECT CONCAT(first_name,' ',last_name) FROM employee_infos WHERE employee_id = @eid";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                        var result = cmd.ExecuteScalar();
                        return result?.ToString() ?? string.Empty;
                    }
                }
            }
            catch { return string.Empty; }
        }

        public static List<EmployeeRegistrationItem> GetEmployeesForRegistration()
        {
            var list = new List<EmployeeRegistrationItem>();
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT  ei.employee_id,
                                CONCAT(ei.first_name, ' ', ei.last_name) AS full_name,
                                ei.position,
                                CASE WHEN su.employee_id IS NOT NULL THEN 1 ELSE 0 END AS has_account
                        FROM    employee_infos ei
                        LEFT JOIN system_users su ON su.employee_id = ei.employee_id
                        WHERE   ei.is_active = 1
                        ORDER   BY has_account ASC, ei.employee_id ASC";

                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new EmployeeRegistrationItem
                            {
                                EmployeeId = r.GetString("employee_id"),
                                FullName = r.GetString("full_name"),
                                Position = r.GetString("position"),
                                HasAccount = r.GetInt32("has_account") == 1
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not load the employee list for account registration.", "Failed to load employees for registration", ex);
            }
            return list;
        }

        public static bool RegisterUser(string employeeId, string username, string password, string userRole)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    INSERT INTO system_users
                        (employee_id, username, password, user_role, is_active, created_at, updated_at)
                    VALUES
                        (@eid, @uname, @pwd, @role, 1, NOW(), NOW())";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                    cmd.Parameters.AddWithValue("@uname", username.Trim());
                    cmd.Parameters.AddWithValue("@pwd", PasswordHasher.Hash(password));
                    cmd.Parameters.AddWithValue("@role", userRole);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        // ═════════════════════════════════════════
        //  Activity log
        // ═════════════════════════════════════════
        public static void LogActivity(string activityType, string description)
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        INSERT INTO activity_logs
                            (user_id, employee_id, activity_type, description, ip_address, activity_time)
                        VALUES
                            (@uid, @eid, @type, @desc, '127.0.0.1', NOW())";

                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@uid", CurrentUserId == 0 ? (object)DBNull.Value : CurrentUserId);
                        cmd.Parameters.AddWithValue("@eid", string.IsNullOrEmpty(CurrentEmployeeId) ? (object)DBNull.Value : CurrentEmployeeId);
                        cmd.Parameters.AddWithValue("@type", activityType);
                        cmd.Parameters.AddWithValue("@desc", description);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not write an activity log entry to the database", ex);
            }
        }

        public static List<ActivityLogEntry> GetActivityLogs(
            DateTime? from = null,
            DateTime? to = null,
            string activityTypeFilter = null,
            string search = null,
            int limit = 500)
        {
            var list = new List<ActivityLogEntry>();
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    var sql = @"
                        SELECT al.activity_id, al.user_id, al.activity_type, al.description,
                               al.ip_address, al.activity_time,
                               COALESCE(su.username, 'System') AS username
                        FROM   activity_logs al
                        LEFT JOIN system_users su ON al.user_id = su.user_id
                        WHERE  1 = 1";

                    if (from.HasValue)
                        sql += " AND DATE(al.activity_time) >= @from";
                    if (to.HasValue)
                        sql += " AND DATE(al.activity_time) <= @to";
                    if (!string.IsNullOrWhiteSpace(activityTypeFilter) &&
                        !activityTypeFilter.Equals("All Types", StringComparison.OrdinalIgnoreCase))
                        sql += " AND al.activity_type = @type";
                    if (!string.IsNullOrWhiteSpace(search))
                        sql += @" AND (al.description LIKE @search
                                   OR al.activity_type LIKE @search
                                   OR su.username LIKE @search)";

                    sql += " ORDER BY al.activity_time DESC LIMIT @limit";

                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        if (from.HasValue)
                            cmd.Parameters.AddWithValue("@from", from.Value.Date);
                        if (to.HasValue)
                            cmd.Parameters.AddWithValue("@to", to.Value.Date);
                        if (!string.IsNullOrWhiteSpace(activityTypeFilter) &&
                            !activityTypeFilter.Equals("All Types", StringComparison.OrdinalIgnoreCase))
                            cmd.Parameters.AddWithValue("@type", activityTypeFilter.Trim());
                        if (!string.IsNullOrWhiteSpace(search))
                            cmd.Parameters.AddWithValue("@search", "%" + search.Trim() + "%");
                        cmd.Parameters.AddWithValue("@limit", limit);

                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                list.Add(new ActivityLogEntry
                                {
                                    ActivityId = r.GetInt32("activity_id"),
                                    UserId = r.IsDBNull(r.GetOrdinal("user_id"))
                                        ? (int?)null : r.GetInt32("user_id"),
                                    ActivityType = r.GetString("activity_type"),
                                    Description = r.GetString("description"),
                                    IpAddress = r.IsDBNull(r.GetOrdinal("ip_address"))
                                        ? "" : r.GetString("ip_address"),
                                    Username = r.GetString("username"),
                                    ActivityTime = r.GetDateTime("activity_time")
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not load the activity log.", "Failed to load activity logs", ex);
            }

            return list;
        }

        public static bool UpdateActivityLog(
            int activityId,
            string activityType,
            string description,
            DateTime activityTime,
            string ipAddress = null)
        {
            if (activityId <= 0)
                throw new ArgumentException("Invalid activity log id.");
            if (string.IsNullOrWhiteSpace(activityType))
                throw new ArgumentException("Activity type is required.");
            if (string.IsNullOrWhiteSpace(description))
                throw new ArgumentException("Description is required.");

            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    UPDATE activity_logs
                    SET    activity_type = @type,
                           description   = @desc,
                           ip_address    = @ip,
                           activity_time = @time
                    WHERE  activity_id   = @id";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", activityId);
                    cmd.Parameters.AddWithValue("@type", activityType.Trim());
                    cmd.Parameters.AddWithValue("@desc", description.Trim());
                    cmd.Parameters.AddWithValue("@ip", string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim());
                    cmd.Parameters.AddWithValue("@time", activityTime);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static bool DeleteActivityLog(int activityId)
        {
            if (activityId <= 0)
                throw new ArgumentException("Invalid activity log id.");

            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = "DELETE FROM activity_logs WHERE activity_id = @id";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", activityId);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static int DeleteActivityLogs(IList<int> activityIds)
        {
            if (!IsCurrentUserAdmin())
                throw new UnauthorizedAccessException("Only administrators can delete activity logs.");
            if (activityIds == null || activityIds.Count == 0) return 0;

            int deleted = 0;
            using (var conn = GetConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        for (int start = 0; start < activityIds.Count; start += 200)
                        {
                            int count = Math.Min(200, activityIds.Count - start);
                            var names = new List<string>();
                            using (var cmd = new MySqlCommand { Connection = conn, Transaction = tx })
                            {
                                for (int i = 0; i < count; i++)
                                {
                                    string name = "@id" + i;
                                    names.Add(name);
                                    cmd.Parameters.AddWithValue(name, activityIds[start + i]);
                                }
                                cmd.CommandText = "DELETE FROM activity_logs WHERE activity_id IN (" + string.Join(",", names) + ")";
                                deleted += cmd.ExecuteNonQuery();
                            }
                        }
                        tx.Commit();
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
            return deleted;
        }

        public static int ClearAllActivityLogs()
        {
            if (!IsCurrentUserAdmin())
                throw new UnauthorizedAccessException("Only administrators can clear all activity logs.");

            using (var conn = GetConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        int deletedCount;
                        using (var countCmd = new MySqlCommand("SELECT COUNT(*) FROM activity_logs", conn, tx))
                        {
                            deletedCount = Convert.ToInt32(countCmd.ExecuteScalar());
                        }

                        using (var deleteCmd = new MySqlCommand("DELETE FROM activity_logs", conn, tx))
                        {
                            deleteCmd.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return deletedCount;
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public static void ClearSession()
        {
            CurrentUserId = 0;
            CurrentUsername = null;
            CurrentUserRole = null;
            CurrentEmployeeId = null;
            CurrentFullName = null;
        }

        // ═════════════════════════════════════════
        //  EMPLOYEE CRUD
        // ═════════════════════════════════════════

        public static List<EmployeeInfo> GetAllEmployees(string search = "", string statusFilter = "All")
        {
            var list = new List<EmployeeInfo>();
            using (var conn = GetConnection())
            {
                conn.Open();
                string sql = @"
                    SELECT employee_id, first_name, last_name, position, gender,
                           date_of_birth, date_hired, email, phone_number,
                           monthly_rate, sss_num, tin_num, philhealth_num, hdmf_num, is_active,
                           " + MinimumWageSelect + @"
                    FROM   employee_infos
                    WHERE  1=1";

                if (statusFilter == "Active") sql += " AND is_active = 1";
                if (statusFilter == "Inactive") sql += " AND is_active = 0";

                if (!string.IsNullOrWhiteSpace(search))
                {
                    sql += @" AND (employee_id  LIKE @s
                               OR first_name   LIKE @s
                               OR last_name    LIKE @s
                               OR position     LIKE @s
                               OR phone_number LIKE @s)";
                }

                sql += " ORDER BY employee_id";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    if (!string.IsNullOrWhiteSpace(search))
                        cmd.Parameters.AddWithValue("@s", $"%{search.Trim()}%");

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(MapEmployee(r));
                        }
                    }
                }
            }
            return list;
        }

        private static EmployeeInfo MapEmployee(MySqlDataReader r)
        {
            return new EmployeeInfo
            {
                EmployeeId = r.GetString("employee_id"),
                FirstName = r.GetString("first_name"),
                LastName = r.GetString("last_name"),
                Position = r.GetString("position"),
                Gender = r.IsDBNull(r.GetOrdinal("gender")) ? "" : r.GetString("gender"),
                DateOfBirth = r.IsDBNull(r.GetOrdinal("date_of_birth")) ? (DateTime?)null : r.GetDateTime("date_of_birth"),
                DateHired = r.IsDBNull(r.GetOrdinal("date_hired")) ? (DateTime?)null : r.GetDateTime("date_hired"),
                Email = r.IsDBNull(r.GetOrdinal("email")) ? "" : r.GetString("email"),
                PhoneNumber = r.GetString("phone_number"),
                MonthlyRate = r.GetDecimal("monthly_rate"),
                SssNum = r.GetString("sss_num"),
                TinNum = r.GetString("tin_num"),
                PhilhealthNum = r.GetString("philhealth_num"),
                HdmfNum = r.GetString("hdmf_num"),
                IsActive = r.GetBoolean("is_active"),
                IsMinimumWageEarner = ReaderHasColumn(r, "is_minimum_wage_earner")
                                      && !r.IsDBNull(r.GetOrdinal("is_minimum_wage_earner"))
                                      && Convert.ToInt32(r["is_minimum_wage_earner"]) == 1
            };
        }

        // ── Minimum-wage earner column (added by migrate_minimum_wage_earner.sql) ──
        // Until the migration is run, employees read as "not a minimum-wage earner"
        // and the app keeps working; only ticking the box shows an error.
        private static bool? _hasMinimumWageColumn;

        public static bool HasMinimumWageColumn()
        {
            if (_hasMinimumWageColumn.HasValue) return _hasMinimumWageColumn.Value;
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT COUNT(*) FROM information_schema.columns
                        WHERE  table_schema = DATABASE()
                          AND  table_name   = 'employee_infos'
                          AND  column_name  = 'is_minimum_wage_earner'";
                    using (var cmd = new MySqlCommand(sql, conn))
                        _hasMinimumWageColumn = Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not check for the is_minimum_wage_earner column", ex);
                return false;   // don't cache; try again next time
            }
            return _hasMinimumWageColumn.Value;
        }

        private static string MinimumWageSelect =>
            HasMinimumWageColumn() ? "is_minimum_wage_earner" : "0 AS is_minimum_wage_earner";

        private const string MinimumWageMigrationMessage =
            "The minimum-wage earner setting needs a database update. Ask a database administrator to run " +
            "Attendance_Payroll/migrate_minimum_wage_earner.sql, then restart the app.";

        private static bool ReaderHasColumn(MySqlDataReader r, string column)
        {
            for (int i = 0; i < r.FieldCount; i++)
                if (string.Equals(r.GetName(i), column, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Columns the Employees table may be sorted by (whitelist: never put user text in ORDER BY).
        private static readonly HashSet<string> EmployeeSortColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "employee_id", "full_name", "first_name", "last_name", "position", "gender",
            "date_hired", "phone_number", "monthly_rate", "is_active", "has_fingerprint"
        };

        public static List<EmployeeInfo> GetEmployeesPage(string search, string statusFilter, int page, int pageSize, out int totalCount,
                                                          string sortColumn = null, bool sortDescending = false,
                                                          string fingerprintFilter = null)
        {
            var list = new List<EmployeeInfo>();
            totalCount = 0;
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 10;

            string orderBy = "employee_id";
            if (!string.IsNullOrEmpty(sortColumn) && EmployeeSortColumns.Contains(sortColumn))
            {
                string direction = sortDescending ? " DESC" : " ASC";
                orderBy = string.Equals(sortColumn, "full_name", StringComparison.OrdinalIgnoreCase)
                    ? "first_name" + direction + ", last_name" + direction
                    : sortColumn.ToLowerInvariant() + direction;
                if (!string.Equals(sortColumn, "employee_id", StringComparison.OrdinalIgnoreCase))
                    orderBy += ", employee_id";
            }

            string where = " WHERE 1=1";
            if (statusFilter == "Active") where += " AND is_active = 1";
            if (statusFilter == "Inactive") where += " AND is_active = 0";
            const string enrolledSql = "EXISTS (SELECT 1 FROM biometric_templates bt WHERE bt.employee_id = employee_infos.employee_id AND bt.is_active = 1)";
            if (fingerprintFilter == "Enrolled") where += " AND " + enrolledSql;
            if (fingerprintFilter == "NotEnrolled") where += " AND NOT " + enrolledSql;
            bool hasSearch = !string.IsNullOrWhiteSpace(search);
            if (hasSearch)
            {
                where += @" AND (employee_id  LIKE @s
                           OR first_name   LIKE @s
                           OR last_name    LIKE @s
                           OR CONCAT(first_name, ' ', last_name) LIKE @s
                           OR position     LIKE @s
                           OR phone_number LIKE @s)";
            }

            using (var conn = GetConnection())
            {
                conn.Open();

                using (var countCmd = new MySqlCommand("SELECT COUNT(*) FROM employee_infos" + where, conn))
                {
                    if (hasSearch) countCmd.Parameters.AddWithValue("@s", $"%{search.Trim()}%");
                    totalCount = Convert.ToInt32(countCmd.ExecuteScalar());
                }

                string sql = @"
                    SELECT employee_id, first_name, last_name, position, gender,
                           date_of_birth, date_hired, email, phone_number,
                           monthly_rate, sss_num, tin_num, philhealth_num, hdmf_num, is_active,
                           " + MinimumWageSelect + @",
                           EXISTS (SELECT 1 FROM biometric_templates bt
                                   WHERE bt.employee_id = employee_infos.employee_id
                                     AND bt.is_active = 1) AS has_fingerprint
                    FROM   employee_infos" + where + @"
                    ORDER BY " + orderBy + @"
                    LIMIT @limit OFFSET @offset";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    if (hasSearch) cmd.Parameters.AddWithValue("@s", $"%{search.Trim()}%");
                    cmd.Parameters.AddWithValue("@limit", pageSize);
                    cmd.Parameters.AddWithValue("@offset", (page - 1) * pageSize);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var emp = MapEmployee(r);
                            emp.HasFingerprint = Convert.ToInt32(r["has_fingerprint"]) == 1;
                            list.Add(emp);
                        }
                    }
                }
            }
            return list;
        }

        public static bool AddEmployee(EmployeeInfo emp)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                bool hasMwe = HasMinimumWageColumn();
                if (!hasMwe && emp.IsMinimumWageEarner)
                    throw new InvalidOperationException(MinimumWageMigrationMessage);

                string sql = @"
                    INSERT INTO employee_infos
                        (employee_id, first_name, last_name, position, gender,
                         date_of_birth, date_hired, email, phone_number,
                         monthly_rate, sss_num, tin_num, philhealth_num, hdmf_num,
                         " + (hasMwe ? "is_minimum_wage_earner, " : "") + @"
                         is_active, created_at, updated_at)
                    VALUES
                        (@eid, @fn, @ln, @pos, @gen,
                         @dob, @dh, @email, @phone,
                         @rate, @sss, @tin, @ph, @hdmf,
                         " + (hasMwe ? "@mwe, " : "") + @"
                         1, NOW(), NOW())";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    BindEmployeeParams(cmd, emp);
                    if (hasMwe) cmd.Parameters.AddWithValue("@mwe", emp.IsMinimumWageEarner ? 1 : 0);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static bool UpdateEmployee(EmployeeInfo emp)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                bool hasMwe = HasMinimumWageColumn();
                if (!hasMwe && emp.IsMinimumWageEarner)
                    throw new InvalidOperationException(MinimumWageMigrationMessage);

                string sql = @"
                    UPDATE employee_infos SET
                        " + (hasMwe ? "is_minimum_wage_earner = @mwe," : "") + @"
                        first_name     = @fn,
                        last_name      = @ln,
                        position       = @pos,
                        gender         = @gen,
                        date_of_birth  = @dob,
                        date_hired     = @dh,
                        email          = @email,
                        phone_number   = @phone,
                        monthly_rate   = @rate,
                        sss_num        = @sss,
                        tin_num        = @tin,
                        philhealth_num = @ph,
                        hdmf_num       = @hdmf,
                        is_active      = @active,
                        updated_at     = NOW()
                    WHERE employee_id  = @eid";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    BindEmployeeParams(cmd, emp);
                    cmd.Parameters.AddWithValue("@active", emp.IsActive ? 1 : 0);
                    if (hasMwe) cmd.Parameters.AddWithValue("@mwe", emp.IsMinimumWageEarner ? 1 : 0);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static bool SetEmployeeActive(string employeeId, bool active)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = "UPDATE employee_infos SET is_active = @active, updated_at = NOW() WHERE employee_id = @eid";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@active", active ? 1 : 0);
                    cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public static string GenerateNextEmployeeId()
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT employee_id FROM employee_infos
                        WHERE  employee_id REGEXP '^EMP[0-9]+$'
                        ORDER  BY CAST(SUBSTRING(employee_id,4) AS UNSIGNED) DESC
                        LIMIT  1";

                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        var result = cmd.ExecuteScalar();
                        if (result == null) return "EMP00001";
                        string last = result.ToString();
                        int num = int.Parse(last.Substring(3));
                        return $"EMP{(num + 1):D5}";
                    }
                }
            }
            catch { return "EMP00001"; }
        }

        private static void BindEmployeeParams(MySqlCommand cmd, EmployeeInfo emp)
        {
            cmd.Parameters.AddWithValue("@eid", emp.EmployeeId.Trim().ToUpper());
            cmd.Parameters.AddWithValue("@fn", emp.FirstName.Trim());
            cmd.Parameters.AddWithValue("@ln", emp.LastName.Trim());
            cmd.Parameters.AddWithValue("@pos", emp.Position.Trim());
            cmd.Parameters.AddWithValue("@gen", string.IsNullOrEmpty(emp.Gender) ? (object)DBNull.Value : emp.Gender);
            cmd.Parameters.AddWithValue("@dob", emp.DateOfBirth.HasValue ? (object)emp.DateOfBirth.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@dh", emp.DateHired.HasValue ? (object)emp.DateHired.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@email", string.IsNullOrEmpty(emp.Email) ? (object)DBNull.Value : emp.Email.Trim());
            cmd.Parameters.AddWithValue("@phone", emp.PhoneNumber.Trim());
            cmd.Parameters.AddWithValue("@rate", emp.MonthlyRate);
            cmd.Parameters.AddWithValue("@sss", emp.SssNum.Trim());
            cmd.Parameters.AddWithValue("@tin", emp.TinNum.Trim());
            cmd.Parameters.AddWithValue("@ph", emp.PhilhealthNum.Trim());
            cmd.Parameters.AddWithValue("@hdmf", emp.HdmfNum.Trim());
        }

        // ═════════════════════════════════════════
        //  ATTENDANCE CRUD
        // ═════════════════════════════════════════

        // ─────────────────────────────────────────
        //  Read — list attendance logs with optional filters
        // ─────────────────────────────────────────
        public static List<AttendanceLog> GetAttendanceLogs(
            DateTime? dateFrom = null,
            DateTime? dateTo = null,
            string employeeId = null,
            string logType = null,
            string search = null,
            int limit = 500)
        {
            var list = new List<AttendanceLog>();
            using (var conn = GetConnection())
            {
                conn.Open();
                string sql = @"
                    SELECT al.log_id, al.employee_id,
                           CONCAT(ei.first_name,' ',ei.last_name) AS emp_name,
                           al.device_id, al.log_type, al.log_time,
                           al.verification_method, al.confidence_score,
                           al.notes, al.is_verified, al.sync_status
                    FROM   attendance_logs al
                    JOIN   employee_infos  ei ON ei.employee_id = al.employee_id
                    WHERE  1=1";

                if (dateFrom.HasValue)
                    sql += " AND DATE(al.log_time) >= @df";
                if (dateTo.HasValue)
                    sql += " AND DATE(al.log_time) <= @dt";
                if (!string.IsNullOrWhiteSpace(employeeId))
                    sql += " AND al.employee_id = @eid";
                if (!string.IsNullOrWhiteSpace(logType) && logType != "All")
                    sql += " AND al.log_type = @lt";
                if (!string.IsNullOrWhiteSpace(search))
                    sql += @" AND (al.employee_id LIKE @s
                                OR ei.first_name  LIKE @s
                                OR ei.last_name   LIKE @s)";

                sql += $" ORDER BY al.log_time DESC LIMIT {limit}";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    if (dateFrom.HasValue)
                        cmd.Parameters.AddWithValue("@df", dateFrom.Value.ToString("yyyy-MM-dd"));
                    if (dateTo.HasValue)
                        cmd.Parameters.AddWithValue("@dt", dateTo.Value.ToString("yyyy-MM-dd"));
                    if (!string.IsNullOrWhiteSpace(employeeId))
                        cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                    if (!string.IsNullOrWhiteSpace(logType) && logType != "All")
                        cmd.Parameters.AddWithValue("@lt", logType);
                    if (!string.IsNullOrWhiteSpace(search))
                        cmd.Parameters.AddWithValue("@s", $"%{search.Trim()}%");

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(MapAttendanceLog(r));
                        }
                    }
                }
            }
            return list;
        }

        private static AttendanceLog MapAttendanceLog(MySqlDataReader r)
        {
            return new AttendanceLog
            {
                LogId = r.GetInt64("log_id"),
                EmployeeId = r.GetString("employee_id"),
                EmployeeName = r.IsDBNull(r.GetOrdinal("emp_name")) ? "" : r.GetString("emp_name"),
                DeviceId = r.GetInt32("device_id"),
                LogType = r.GetString("log_type"),
                LogTime = r.GetDateTime("log_time"),
                VerificationMethod = r.IsDBNull(r.GetOrdinal("verification_method")) ? "Manual" : r.GetString("verification_method"),
                ConfidenceScore = r.IsDBNull(r.GetOrdinal("confidence_score")) ? (decimal?)null : r.GetDecimal("confidence_score"),
                Notes = r.IsDBNull(r.GetOrdinal("notes")) ? "" : r.GetString("notes"),
                IsVerified = !r.IsDBNull(r.GetOrdinal("is_verified")) && r.GetBoolean("is_verified"),
                SyncStatus = r.IsDBNull(r.GetOrdinal("sync_status")) ? "Pending" : r.GetString("sync_status")
            };
        }

        private static readonly Dictionary<string, string[]> AttendanceSortColumns =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "log_id", new[] { "al.log_id" } },
                { "employee_id", new[] { "al.employee_id" } },
                { "full_name", new[] { "ei.first_name", "ei.last_name" } },
                { "log_type", new[] { "al.log_type" } },
                { "log_date", new[] { "al.log_time" } },
                { "log_time", new[] { "TIME(al.log_time)" } },
                { "verification_method", new[] { "al.verification_method" } },
                { "notes", new[] { "al.notes" } },
                { "is_verified", new[] { "al.is_verified" } }
            };

        public static List<AttendanceLog> GetAttendancePage(DateTime? dateFrom, DateTime? dateTo, string logType, string method,
            string search, int page, int pageSize, out int totalCount, string sortColumn, bool sortDescending)
        {
            var list = new List<AttendanceLog>();
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 25;

            string[] columns;
            if (string.IsNullOrEmpty(sortColumn) || !AttendanceSortColumns.TryGetValue(sortColumn, out columns))
            {
                columns = AttendanceSortColumns["log_date"];
                sortDescending = true;
            }
            string direction = sortDescending ? " DESC" : " ASC";
            string orderBy = string.Join(", ", columns.Select(c => c + direction)) + ", al.log_time DESC, al.log_id DESC";

            string from = @"
                    FROM   attendance_logs al
                    JOIN   employee_infos  ei ON ei.employee_id = al.employee_id
                    WHERE  1=1";
            var parameters = new Dictionary<string, object>();
            if (dateFrom.HasValue)
            {
                from += " AND al.log_time >= @df";
                parameters["@df"] = dateFrom.Value.Date;
            }
            if (dateTo.HasValue)
            {
                from += " AND al.log_time < @dt";
                parameters["@dt"] = dateTo.Value.Date.AddDays(1);
            }
            if (!string.IsNullOrWhiteSpace(logType))
            {
                from += " AND al.log_type = @lt";
                parameters["@lt"] = logType;
            }
            if (!string.IsNullOrWhiteSpace(method))
            {
                from += " AND COALESCE(al.verification_method, 'Manual') = @vm";
                parameters["@vm"] = method;
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                from += @" AND (al.employee_id LIKE @s
                                OR ei.first_name  LIKE @s
                                OR ei.last_name   LIKE @s)";
                parameters["@s"] = "%" + search.Trim() + "%";
            }

            using (var conn = GetConnection())
            {
                conn.Open();

                using (var countCmd = new MySqlCommand("SELECT COUNT(*)" + from, conn))
                {
                    foreach (var p in parameters) countCmd.Parameters.AddWithValue(p.Key, p.Value);
                    totalCount = Convert.ToInt32(countCmd.ExecuteScalar());
                }

                string sql = @"
                    SELECT al.log_id, al.employee_id,
                           CONCAT(ei.first_name,' ',ei.last_name) AS emp_name,
                           al.device_id, al.log_type, al.log_time,
                           al.verification_method, al.confidence_score,
                           al.notes, al.is_verified, al.sync_status" + from + @"
                    ORDER BY " + orderBy + @"
                    LIMIT @limit OFFSET @offset";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    foreach (var p in parameters) cmd.Parameters.AddWithValue(p.Key, p.Value);
                    cmd.Parameters.AddWithValue("@limit", pageSize);
                    cmd.Parameters.AddWithValue("@offset", (long)(page - 1) * pageSize);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read()) list.Add(MapAttendanceLog(r));
                    }
                }
            }
            return list;
        }

        // ─────────────────────────────────────────
        //  Create — insert a new log entry
        // ─────────────────────────────────────────
        public static long AddAttendanceLog(AttendanceLog log)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                int deviceId = EnsureDefaultDevice(conn);

                const string sql = @"
                    INSERT INTO attendance_logs
                        (employee_id, device_id, log_type, log_time,
                         verification_method, confidence_score, notes,
                         is_verified, sync_status, created_at)
                    VALUES
                        (@eid, @did, @lt, @ltime,
                         @vm, @cs, @notes,
                         @iv, 'Synced', NOW())";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", log.EmployeeId.Trim());
                    cmd.Parameters.AddWithValue("@did", log.DeviceId > 0 ? log.DeviceId : deviceId);
                    cmd.Parameters.AddWithValue("@lt", log.LogType);
                    cmd.Parameters.AddWithValue("@ltime", log.LogTime.ToString("yyyy-MM-dd HH:mm:ss"));
                    cmd.Parameters.AddWithValue("@vm", string.IsNullOrEmpty(log.VerificationMethod) ? "Manual" : log.VerificationMethod);
                    cmd.Parameters.AddWithValue("@cs", log.ConfidenceScore.HasValue ? (object)log.ConfidenceScore.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@notes", string.IsNullOrEmpty(log.Notes) ? (object)DBNull.Value : log.Notes.Trim());
                    cmd.Parameters.AddWithValue("@iv", log.IsVerified ? 1 : 0);

                    cmd.ExecuteNonQuery();
                    return cmd.LastInsertedId;
                }
            }
        }

        // ─────────────────────────────────────────
        //  Update — edit existing log entry
        // ─────────────────────────────────────────
        public static bool UpdateAttendanceLog(AttendanceLog log)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    UPDATE attendance_logs SET
                        employee_id         = @eid,
                        log_type            = @lt,
                        log_time            = @ltime,
                        verification_method = @vm,
                        notes               = @notes,
                        is_verified         = @iv
                    WHERE log_id = @lid";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@lid", log.LogId);
                    cmd.Parameters.AddWithValue("@eid", log.EmployeeId.Trim());
                    cmd.Parameters.AddWithValue("@lt", log.LogType);
                    cmd.Parameters.AddWithValue("@ltime", log.LogTime.ToString("yyyy-MM-dd HH:mm:ss"));
                    cmd.Parameters.AddWithValue("@vm", string.IsNullOrEmpty(log.VerificationMethod) ? "Manual" : log.VerificationMethod);
                    cmd.Parameters.AddWithValue("@notes", string.IsNullOrEmpty(log.Notes) ? (object)DBNull.Value : log.Notes.Trim());
                    cmd.Parameters.AddWithValue("@iv", log.IsVerified ? 1 : 0);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        // ─────────────────────────────────────────
        //  Delete — remove a log entry
        // ─────────────────────────────────────────
        public static bool DeleteAttendanceLog(long logId)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = "DELETE FROM attendance_logs WHERE log_id = @lid";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@lid", logId);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        // ─────────────────────────────────────────
        //  Ensure a default biometric device exists
        //  Returns its device_id
        // ─────────────────────────────────────────
        public static int EnsureDefaultDevice(MySqlConnection conn = null)
        {
            bool ownsConn = conn == null;
            try
            {
                if (ownsConn)
                {
                    conn = GetConnection();
                    conn.Open();
                }

                // Check for existing device
                using (var cmd = new MySqlCommand(
                    "SELECT device_id FROM biometric_devices LIMIT 1", conn))
                {
                    var result = cmd.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                        return Convert.ToInt32(result);
                }

                // Create a default device record
                const string ins = @"
                    INSERT INTO biometric_devices
                        (device_name, device_model, device_serial, device_type,
                         location, is_online, created_at, updated_at)
                    VALUES
                        ('Main Office Scanner','Simulation','SIM-001','Fingerprint',
                         'Main Office', 1, NOW(), NOW())";

                using (var cmd = new MySqlCommand(ins, conn))
                {
                    cmd.ExecuteNonQuery();
                    return (int)cmd.LastInsertedId;
                }
            }
            catch { return 1; }
            finally
            {
                if (ownsConn) conn?.Dispose();
            }
        }

        // ═════════════════════════════════════════
        //  BIOMETRIC TEMPLATE CRUD
        // ═════════════════════════════════════════

        // ─────────────────────────────────────────
        //  Return all active employees with template flag
        // ─────────────────────────────────────────
        public static List<AttendanceEmployeeItem> GetEmployeesForAttendance()
        {
            var list = new List<AttendanceEmployeeItem>();
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT  ei.employee_id,
                                CONCAT(ei.first_name,' ',ei.last_name) AS full_name,
                                ei.position,
                                CASE WHEN bt.employee_id IS NOT NULL THEN 1 ELSE 0 END AS has_template
                        FROM    employee_infos ei
                        LEFT JOIN biometric_templates bt
                                ON bt.employee_id = ei.employee_id AND bt.is_active = 1
                        WHERE   ei.is_active = 1
                        ORDER   BY ei.first_name, ei.last_name";

                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new AttendanceEmployeeItem
                            {
                                EmployeeId = r.GetString("employee_id"),
                                FullName = r.GetString("full_name"),
                                Position = r.GetString("position"),
                                HasTemplate = r.GetInt32("has_template") == 1
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not load the employee list for attendance.", "Failed to load employees for attendance", ex);
            }
            return list;
        }

        // ─────────────────────────────────────────
        //  Save / replace biometric template for an employee
        // ─────────────────────────────────────────
        public static bool SaveBiometricTemplate(string employeeId, byte[] templateData, int qualityScore = 0)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                // Use INSERT … ON DUPLICATE KEY UPDATE (unique key on employee_id)
                const string sql = @"
                    INSERT INTO biometric_templates
                        (employee_id, template_type, template_data, template_version,
                         quality_score, registered_at, is_active)
                    VALUES
                        (@eid, 'Fingerprint', @data, '1.0', @qs, NOW(), 1)
                    ON DUPLICATE KEY UPDATE
                        template_data    = @data,
                        quality_score    = @qs,
                        registered_at    = NOW(),
                        is_active        = 1";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                    cmd.Parameters.Add("@data", MySqlDbType.LongBlob).Value = templateData;
                    cmd.Parameters.AddWithValue("@qs", qualityScore);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        // ─────────────────────────────────────────
        //  Check if an employee already has a template
        // ─────────────────────────────────────────
        public static bool HasBiometricTemplate(string employeeId)
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT COUNT(*) FROM biometric_templates
                        WHERE employee_id = @eid AND is_active = 1";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                    }
                }
            }
            catch { return false; }
        }

        // ─────────────────────────────────────────
        //  Load all active templates for identification
        // ─────────────────────────────────────────
        public static List<(string EmployeeId, byte[] Template)> GetAllBiometricTemplates()
        {
            var list = new List<(string, byte[])>();
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT employee_id, template_data
                        FROM   biometric_templates
                        WHERE  is_active = 1";

                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string eid = r.GetString("employee_id");
                            long len = r.GetBytes(r.GetOrdinal("template_data"), 0, null, 0, 0);
                            var data = new byte[len];
                            r.GetBytes(r.GetOrdinal("template_data"), 0, data, 0, (int)len);
                            list.Add((eid, data));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not load the enrolled fingerprints. The scanner will not recognise anyone until this is fixed.", "Failed to load biometric templates for scanning", ex);
            }
            return list;
        }

        // ─────────────────────────────────────────
        //  Delete (deactivate) a biometric template
        // ─────────────────────────────────────────
        public static bool DeleteBiometricTemplate(string employeeId)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    UPDATE biometric_templates
                    SET    is_active = 0
                    WHERE  employee_id = @eid";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", employeeId.Trim());
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        // ─────────────────────────────────────────
        //  Update device online status
        // ─────────────────────────────────────────
        public static void SetDeviceOnline(int deviceId, bool online)
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        UPDATE biometric_devices
                        SET    is_online = @on, last_sync = NOW(), updated_at = NOW()
                        WHERE  device_id = @did";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@on", online ? 1 : 0);
                        cmd.Parameters.AddWithValue("@did", deviceId);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not update the fingerprint device online status", ex);
            }
        }

        // ═════════════════════════════════════════
        //  WORK SCHEDULE
        // ═════════════════════════════════════════

        public static WorkSchedule GetDefaultSchedule()
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql =
                    "SELECT * FROM work_schedule WHERE is_default = 1 LIMIT 1";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new WorkSchedule
                    {
                        ScheduleId = r.GetInt32("schedule_id"),
                        ScheduleName = r.GetString("schedule_name"),
                        ShiftStart = r.GetTimeSpan("shift_start"),
                        ShiftEnd = r.GetTimeSpan("shift_end"),
                        BreakDurationMinutes = r.GetInt32("break_duration_minutes"),
                        GracePeriodMinutes = r.GetInt32("grace_period_minutes"),
                        OtThresholdMinutes = r.GetInt32("ot_threshold_minutes"),
                        WorkingDaysPerMonth = r.GetInt32("working_days_per_month"),
                        StandardHoursPerDay = r.GetInt32("standard_hours_per_day")
                    };
                }
            }
        }

        // ═════════════════════════════════════════
        //  PAYROLL PERIOD helpers
        // ═════════════════════════════════════════

        public static List<PayrollPeriodItem> GetPayrollPeriods()
        {
            var list = new List<PayrollPeriodItem>();
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT period_id, period_name, start_date, end_date, status
                        FROM   payroll_periods
                        ORDER  BY start_date DESC";
                    using (var cmd = new MySqlCommand(sql, conn))
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            list.Add(new PayrollPeriodItem
                            {
                                PeriodId = r.GetInt32("period_id"),
                                PeriodName = r.IsDBNull(r.GetOrdinal("period_name"))
                                             ? $"Period {r.GetInt32("period_id")}"
                                             : r.GetString("period_name"),
                                StartDate = r.GetDateTime("start_date"),
                                EndDate = r.GetDateTime("end_date"),
                                Status = r.IsDBNull(r.GetOrdinal("status"))
                                             ? "" : r.GetString("status")
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.ErrorAndShow("Could not load the payroll periods.", "Failed to load payroll periods", ex);
            }
            return list;
        }

        public static List<PayrollExportRecord> GetPayrollExportRecords(
            string employeeId = null,
            int? periodId = null)
        {
            var list = new List<PayrollExportRecord>();
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT pc.payroll_id,
                           pc.employee_id,
                           COALESCE(NULLIF(TRIM(CONCAT(COALESCE(ei.first_name, ''), ' ', COALESCE(ei.last_name, ''))), ''), pc.employee_id, 'Unknown') AS employee_name,
                           COALESCE(pp.period_name, CONCAT('Period ', pc.period_id)) AS period_name,
                           pp.start_date,
                           pp.end_date,
                           pc.basic_salary,
                           pc.allowance,
                           pc.bonus,
                           pc.cash_advance,
                           pc.loan_deductions,
                           pc.total_deductions,
                           pc.gross_pay,
                           pc.late_deductions,
                           pc.undertime_deductions,
                           pc.absence_deductions,
                           pc.other_deductions,
                           pc.sss_deduction,
                           pc.phic_deduction,
                           pc.hdmf_deduction,
                           pc.tax_deduction,
                           pc.net_pay
                    FROM   payroll_calculations pc
                    LEFT JOIN employee_infos ei ON pc.employee_id = ei.employee_id
                    LEFT JOIN payroll_periods pp ON pc.period_id = pp.period_id
                    WHERE  (@eid IS NULL OR pc.employee_id = @eid)
                      AND  (@pid IS NULL OR pc.period_id = @pid)
                    ORDER  BY pp.start_date DESC, employee_name ASC, pc.payroll_id ASC";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid",
                        string.IsNullOrWhiteSpace(employeeId) ? (object)DBNull.Value : employeeId.Trim());
                    cmd.Parameters.AddWithValue("@pid", periodId.HasValue ? (object)periodId.Value : DBNull.Value);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var start = GetNullableDateTime(r, "start_date");
                            var end = GetNullableDateTime(r, "end_date");
                            string periodName = GetStringOrEmpty(r, "period_name");

                            list.Add(new PayrollExportRecord
                            {
                                PayrollId = GetInt64OrZero(r, "payroll_id"),
                                EmployeeId = GetStringOrEmpty(r, "employee_id"),
                                EmployeeName = GetStringOrEmpty(r, "employee_name"),
                                PeriodName = periodName,
                                StartDate = start,
                                EndDate = end,
                                PayPeriod = BuildPayrollPeriodLabel(periodName, start, end),
                                BasicSalary = GetDecimalOrZero(r, "basic_salary"),
                                Allowance = GetDecimalOrZero(r, "allowance"),
                                Bonus = GetDecimalOrZero(r, "bonus"),
                                CashAdvance = GetDecimalOrZero(r, "cash_advance"),
                                LoanDeductions = GetDecimalOrZero(r, "loan_deductions"),
                                TotalDeductions = GetDecimalOrZero(r, "total_deductions"),
                                GrossPay = GetDecimalOrZero(r, "gross_pay"),
                                LateDeductions = GetDecimalOrZero(r, "late_deductions"),
                                UndertimeDeductions = GetDecimalOrZero(r, "undertime_deductions"),
                                AbsenceDeductions = GetDecimalOrZero(r, "absence_deductions"),
                                OtherDeductions = GetDecimalOrZero(r, "other_deductions"),
                                SssDeduction = GetDecimalOrZero(r, "sss_deduction"),
                                PhilHealthDeduction = GetDecimalOrZero(r, "phic_deduction"),
                                PagIbigDeduction = GetDecimalOrZero(r, "hdmf_deduction"),
                                TaxDeduction = GetDecimalOrZero(r, "tax_deduction"),
                                NetPay = GetDecimalOrZero(r, "net_pay")
                            });
                        }
                    }
                }
            }

            return list;
        }

        private static string BuildPayrollPeriodLabel(string periodName, DateTime? start, DateTime? end)
        {
            string name = string.IsNullOrWhiteSpace(periodName) ? "Payroll Period" : periodName.Trim();
            if (start.HasValue && end.HasValue)
                return $"{name} ({start.Value:MMM d, yyyy} - {end.Value:MMM d, yyyy})";
            return name;
        }

        private static string GetStringOrEmpty(MySqlDataReader reader, string column)
        {
            int ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? "" : reader.GetValue(ordinal).ToString();
        }

        private static decimal GetDecimalOrZero(MySqlDataReader reader, string column)
        {
            int ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? 0m : reader.GetDecimal(ordinal);
        }

        private static long GetInt64OrZero(MySqlDataReader reader, string column)
        {
            int ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? 0L : Convert.ToInt64(reader.GetValue(ordinal));
        }

        private static DateTime? GetNullableDateTime(MySqlDataReader reader, string column)
        {
            int ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? (DateTime?)null : reader.GetDateTime(ordinal);
        }

        private static (DateTime Start, DateTime End) GetPeriodDates(int periodId)
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql =
                        "SELECT start_date, end_date FROM payroll_periods WHERE period_id = @pid";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@pid", periodId);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (!r.Read()) return (DateTime.MinValue, DateTime.MinValue);
                            return (r.GetDateTime("start_date"), r.GetDateTime("end_date"));
                        }
                    }
                }
            }
            catch { return (DateTime.MinValue, DateTime.MinValue); }
        }

        // ═════════════════════════════════════════
        //  ATTENDANCE AGGREGATION ENGINE
        // ═════════════════════════════════════════

        public static List<DailyAttendanceRow> GetDailyAttendanceBreakdown(
            string empId, DateTime startDate, DateTime endDate)
        {
            var punches = new List<Punch>();
            using (var conn = GetConnection())
            {
                conn.Open();
                // Load the raw punches (a day early, a day late) instead of grouping by calendar date,
                // so a shift that crosses midnight stays one shift. Rows outside the period are dropped below.
                const string sql = @"
                    SELECT log_time, log_type
                    FROM   attendance_logs
                    WHERE  employee_id = @eid
                      AND  is_verified = 1
                      AND  log_time >= @from AND log_time < @to
                    ORDER  BY log_time, log_id";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", empId.Trim());
                    cmd.Parameters.AddWithValue("@from", startDate.Date.AddDays(-1));
                    cmd.Parameters.AddWithValue("@to", endDate.Date.AddDays(2));
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            if (r.IsDBNull(0)) continue;
                            if (Punch.TryParseKind(r.GetString(1), out PunchKind kind))
                                punches.Add(new Punch(r.GetDateTime(0), kind));
                        }
                    }
                }
            }

            var list = ShiftPairing.Pair(punches)
                .Where(shift => shift.LogDate >= startDate.Date && shift.LogDate <= endDate.Date)
                .ToList();

            // Enrich each row with holiday / leave flags
            foreach (var row in list)
            {
                row.IsHoliday = IsHoliday(row.LogDate, out string htype);
                row.HolidayType = htype;
                row.IsApprovedLeave = HasApprovedLeave(empId, row.LogDate, out bool paid);
                row.IsPaidLeave = paid;
            }
            return list;
        }

        public static bool IsHoliday(DateTime date, out string holidayType)
        {
            holidayType = null;
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    // Exact date, or a recurring (fixed-date) holiday from another year
                    var holiday = HolidayRepository.Find(conn, date);
                    if (holiday == null) return false;
                    holidayType = holiday.Type;
                    return true;
                }
            }
            catch { return false; }
        }

        public static bool HasApprovedLeave(string empId, DateTime date, out bool isPaid)
        {
            isPaid = false;
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT is_paid
                        FROM   leave_applications
                        WHERE  employee_id = @eid
                          AND  status      = 'Approved'
                          AND  @d BETWEEN start_date AND end_date
                        LIMIT  1";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@eid", empId.Trim());
                        cmd.Parameters.AddWithValue("@d", date.ToString("yyyy-MM-dd"));
                        var result = cmd.ExecuteScalar();
                        if (result == null || result == DBNull.Value) return false;
                        isPaid = Convert.ToBoolean(result);
                        return true;
                    }
                }
            }
            catch { return false; }
        }

        internal static List<AttendanceReportRecord> GetAttendanceReport(
            DateTime from, DateTime to, List<AttendanceException> exceptionsOut = null)
        {
            var sched = GetDefaultSchedule()
                ?? throw new Exception("No default work schedule is configured.");

            var punches = new Dictionary<string, List<Punch>>(StringComparer.OrdinalIgnoreCase);
            var leaves = new Dictionary<string, List<Tuple<DateTime, DateTime, bool>>>(StringComparer.OrdinalIgnoreCase);
            var holidayTypes = new Dictionary<DateTime, string>();

            using (var conn = GetConnection())
            {
                conn.Open();

                const string punchSql = @"
                    SELECT employee_id, log_time, log_type
                    FROM   attendance_logs
                    WHERE  is_verified = 1
                      AND  log_time >= @from AND log_time < @to
                    ORDER  BY employee_id, log_time, log_id";
                using (var cmd = new MySqlCommand(punchSql, conn))
                {
                    cmd.Parameters.AddWithValue("@from", from.Date.AddDays(-1));
                    cmd.Parameters.AddWithValue("@to", to.Date.AddDays(2));
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            if (r.IsDBNull(0) || r.IsDBNull(1)) continue;
                            if (!Punch.TryParseKind(r.GetString(2), out PunchKind kind)) continue;
                            string id = r.GetString(0).Trim();
                            if (!punches.TryGetValue(id, out List<Punch> list))
                                punches[id] = list = new List<Punch>();
                            list.Add(new Punch(r.GetDateTime(1), kind));
                        }
                    }
                }

                const string leaveSql = @"
                    SELECT employee_id, start_date, end_date, is_paid
                    FROM   leave_applications
                    WHERE  status = 'Approved'
                      AND  start_date <= @to AND end_date >= @from";
                using (var cmd = new MySqlCommand(leaveSql, conn))
                {
                    cmd.Parameters.AddWithValue("@from", from.Date);
                    cmd.Parameters.AddWithValue("@to", to.Date);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string id = r.GetString(0).Trim();
                            if (!leaves.TryGetValue(id, out List<Tuple<DateTime, DateTime, bool>> list))
                                leaves[id] = list = new List<Tuple<DateTime, DateTime, bool>>();
                            list.Add(Tuple.Create(r.GetDateTime(1).Date, r.GetDateTime(2).Date,
                                                  !r.IsDBNull(3) && Convert.ToBoolean(r.GetValue(3))));
                        }
                    }
                }

                for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
                {
                    var holiday = HolidayRepository.Find(conn, d);
                    if (holiday != null) holidayTypes[d] = holiday.Type;
                }
            }

            var records = new List<AttendanceReportRecord>();
            foreach (var emp in GetAllEmployees())
            {
                string id = emp.EmployeeId.Trim();
                bool hasPunches = punches.TryGetValue(id, out List<Punch> own);
                var days = hasPunches
                    ? ShiftPairing.Pair(own)
                        .Where(shift => shift.LogDate >= from.Date && shift.LogDate <= to.Date)
                        .ToList()
                    : new List<DailyAttendanceRow>();

                if (emp.DateHired.HasValue && emp.DateHired.Value.Date > to.Date) continue;
                if (!emp.IsActive && days.Count == 0) continue;

                leaves.TryGetValue(id, out List<Tuple<DateTime, DateTime, bool>> ownLeaves);
                var found = exceptionsOut != null ? new List<AttendanceException>() : null;

                var totals = ComputeAttendance(
                    from, to, sched, emp.DateHired, days,
                    (DateTime date, out string type) => holidayTypes.TryGetValue(date, out type),
                    (DateTime date, out bool paid) =>
                    {
                        var leave = ownLeaves?.FirstOrDefault(l => date >= l.Item1 && date <= l.Item2);
                        paid = leave != null && leave.Item3;
                        return leave != null;
                    },
                    0m, null, null, found);

                if (found != null)
                {
                    foreach (var item in found)
                    {
                        item.EmployeeId = emp.EmployeeId;
                        item.FullName = emp.FullName;
                        exceptionsOut.Add(item);
                    }
                }

                records.Add(new AttendanceReportRecord { EmployeeId = emp.EmployeeId, FullName = emp.FullName, Totals = totals });
            }

            return records.OrderBy(r => r.FullName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static List<AttendanceException> GetAttendanceExceptions(DateTime from, DateTime to)
        {
            var found = new List<AttendanceException>();
            GetAttendanceReport(from, to, found);
            return found
                .OrderBy(x => x.Date)
                .ThenBy(x => x.FullName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x => x.Kind, StringComparer.Ordinal)
                .ToList();
        }

        internal static AttendanceTotals ComputeAttendance(
            DateTime start, DateTime end,
            WorkSchedule sched,
            DateTime? hireDate,
            List<DailyAttendanceRow> days,
            HolidayLookup holidayLookup,
            LeaveLookup leaveLookup,
            decimal monthlyRate,
            PayrollRules rules,
            List<DateTime> incompleteDays,
            List<AttendanceException> exceptions = null)
        {
            decimal unpaidLeaveDays = 0m;
            int futureWorkDays = 0;
            int coveredRegularHolidays = 0;
            int coveredSpecialHolidays = 0;
            DateTime today = DateTime.Today;
            rules = rules ?? PayrollRules.Defaults();
            decimal dailyRate = sched.WorkingDaysPerMonth > 0
                ? PayrollCalculator.DailyRate(monthlyRate, sched.WorkingDaysPerMonth) : 0m;
            decimal hourlyRate = sched.StandardHoursPerDay > 0
                ? PayrollCalculator.HourlyRate(dailyRate, sched.StandardHoursPerDay) : 0m;
            decimal regularHolidayPay = 0m;
            decimal specialHolidayPay = 0m;
            decimal restDayPay = 0m;
            decimal restDayOtPay = 0m;
            decimal regularHolidayOtPay = 0m;
            decimal specialHolidayOtPay = 0m;
            int nightMinutes = 0;

            int totalWorkDays = 0;
            int daysPresent = 0;
            int daysAbsent = 0;
            int lateMinutes = 0;
            int earlyDeptMinutes = 0;
            int otMinutes = 0;
            decimal regularHours = 0m;
            decimal overtimeHours = 0m;
            decimal leaveDays = 0m;
            int holidays = 0;
            int lateDays = 0;
            int missingOutDays = 0;

            for (var d = start.Date; d <= end.Date; d = d.AddDays(1))
            {
                if (hireDate.HasValue && d < hireDate.Value.Date) continue;

                bool isRestDay = d.DayOfWeek == DayOfWeek.Sunday;

                bool isHoliday = holidayLookup(d, out string holidayType);
                bool isLeave = leaveLookup(d, out bool leavePaid);

                var row = days.FirstOrDefault(r => r.LogDate.Date == d);
                bool hasIn = row != null && row.TimeIn != null;
                bool hasOut = row != null && row.TimeOut != null;
                
                if (hasIn && !hasOut && (isHoliday || isRestDay || (!isLeave && d <= today))) missingOutDays++;

                if (isHoliday)
                {
                    bool workedHoliday = hasIn || hasOut;
                    if (!workedHoliday && (isRestDay || d > today)) continue;
                    holidays++;
                    if (!isRestDay)
                    {
                        // Holidays on working days are inside a monthly salary (Task 10)
                        if (holidayType != "Special") coveredRegularHolidays++;
                        else if (workedHoliday) coveredSpecialHolidays++;
                    }
                    if (holidayType == "Special")
                        specialHolidayPay += PayrollCalculator.SpecialHolidayPay(dailyRate, workedHoliday, rules, isRestDay);
                    else
                        regularHolidayPay += PayrollCalculator.RegularHolidayPay(dailyRate, workedHoliday, rules, isRestDay);

                    if (hasIn && hasOut)
                    {
                        nightMinutes += PayrollCalculator.NightMinutes(row.TimeIn.Value, row.TimeOut.Value, row.BreakStart, row.BreakEnd);
                        int holidayOtMins = Math.Max(0, NetWorkedMinutes(row, sched) - sched.StandardHoursPerDay * 60);
                        if (holidayOtMins >= sched.OtThresholdMinutes)
                        {
                            decimal holidayOtHours = (decimal)holidayOtMins / 60m;
                            if (holidayType == "Special")
                                specialHolidayOtPay += PayrollCalculator.OvertimePay(hourlyRate, holidayOtHours, isRestDay ? "SpecialHolidayRestDay" : "SpecialHoliday", rules);
                            else
                                regularHolidayOtPay += PayrollCalculator.OvertimePay(hourlyRate, holidayOtHours, isRestDay ? "RegularHolidayRestDay" : "RegularHoliday", rules);
                        }
                    }
                    else if (workedHoliday && incompleteDays != null)
                    {
                        incompleteDays.Add(d);
                    }
                    continue;
                }

                if (isRestDay)
                {
                    if (hasIn && hasOut)
                    {
                        nightMinutes += PayrollCalculator.NightMinutes(row.TimeIn.Value, row.TimeOut.Value, row.BreakStart, row.BreakEnd);
                        int restNetMins = NetWorkedMinutes(row, sched);
                        int restStdMins = sched.StandardHoursPerDay * 60;
                        restDayPay += PayrollCalculator.RestDayPay(hourlyRate, (decimal)Math.Min(restNetMins, restStdMins) / 60m, rules);
                        int restOtMins = Math.Max(0, restNetMins - restStdMins);
                        if (restOtMins >= sched.OtThresholdMinutes)
                            restDayOtPay += PayrollCalculator.OvertimePay(hourlyRate, (decimal)restOtMins / 60m, "RestDay", rules);
                    }
                    else if (hasIn || hasOut)
                    {
                        restDayPay += PayrollCalculator.RestDayPay(hourlyRate, sched.StandardHoursPerDay, rules);
                        if (incompleteDays != null) incompleteDays.Add(d);
                    }
                    continue;
                }

                if (isLeave)
                {
                    if (leavePaid) leaveDays++;
                    else unpaidLeaveDays++;
                    continue;
                }

                if (d > today) { futureWorkDays++; continue; }

                totalWorkDays++;

                if (!hasIn && !hasOut)
                {
                    daysAbsent++;
                    exceptions?.Add(new AttendanceException(d, "Absent", null, null, null));
                    continue;
                }

                if (!hasIn || !hasOut)
                {
                    daysPresent++;
                    regularHours += sched.StandardHoursPerDay;
                    exceptions?.Add(new AttendanceException(
                        d, hasIn ? "Missing clock-out" : "Missing clock-in", row.TimeIn, row.TimeOut, null));
                    if (incompleteDays != null) incompleteDays.Add(d);
                    continue;
                }

                daysPresent++;
                nightMinutes += PayrollCalculator.NightMinutes(row.TimeIn.Value, row.TimeOut.Value, row.BreakStart, row.BreakEnd);

                int netMins = NetWorkedMinutes(row, sched);
                int stdMins = sched.StandardHoursPerDay * 60;

                regularHours += (decimal)Math.Min(netMins, stdMins) / 60m;

                int otMins = Math.Max(0, netMins - stdMins);
                if (otMins >= sched.OtThresholdMinutes)
                {
                    otMinutes += otMins;
                    overtimeHours += (decimal)otMins / 60m;
                }

                // Late: arrival after shift_start + grace period.
                // Not judged for a night shift: it starts after the (only) day schedule ends.
                var expectedIn = d + sched.ShiftStart
                               + TimeSpan.FromMinutes(sched.GracePeriodMinutes);
                if (!ShiftPairing.IsNightShift(row, sched.ShiftEnd) && row.TimeIn.Value > expectedIn)
                {
                    int late = (int)(row.TimeIn.Value - expectedIn).TotalMinutes
                             - ScheduledBreakMinutes(d, expectedIn, row.TimeIn.Value, sched);
                    lateMinutes += late;
                    if (late > 0)
                    {
                        lateDays++;
                        exceptions?.Add(new AttendanceException(d, "Late", row.TimeIn, row.TimeOut, late));
                    }
                }

                // Early departure: left before shift_end
                var expectedOut = d + sched.ShiftEnd;
                if (row.TimeOut.Value < expectedOut)
                {
                    int early = (int)(expectedOut - row.TimeOut.Value).TotalMinutes
                              - ScheduledBreakMinutes(d, row.TimeOut.Value, expectedOut, sched);
                    earlyDeptMinutes += early;
                    if (early > 0)
                        exceptions?.Add(new AttendanceException(d, "Undertime", row.TimeIn, row.TimeOut, early));
                }
            }

            decimal nightDifferential = PayrollCalculator.NightDifferential(hourlyRate, nightMinutes / 60m, rules);

            return new AttendanceTotals
            {
                UnpaidLeaveDays = unpaidLeaveDays,
                FutureWorkDays = futureWorkDays,
                CoveredRegularHolidays = coveredRegularHolidays,
                CoveredSpecialHolidays = coveredSpecialHolidays,
                TotalWorkDays = totalWorkDays,
                DaysPresent = daysPresent,
                DaysAbsent = daysAbsent,
                LateMinutes = lateMinutes,
                EarlyDeptMinutes = earlyDeptMinutes,
                OtMinutes = otMinutes,
                RegularHours = regularHours,
                OvertimeHours = overtimeHours,
                LeaveDays = leaveDays,
                Holidays = holidays,
                RegularHolidayPay = regularHolidayPay,
                SpecialHolidayPay = specialHolidayPay,
                NightDifferential = nightDifferential,
                RestDayPay = restDayPay,
                RestDayOtPay = restDayOtPay,
                RegularHolidayOtPay = regularHolidayOtPay,
                SpecialHolidayOtPay = specialHolidayOtPay,
                LateDays = lateDays,
                MissingOutDays = missingOutDays,
            };
        }

        /// <summary>
        /// Aggregates raw attendance_logs for one employee + period into
        /// attendance_summary.  Returns true if saved successfully.
        /// </summary>
        public static bool BuildAttendanceSummary(
            string empId, int periodId,
            DateTime start, DateTime end,
            WorkSchedule sched,
            DateTime? hireDate = null,
            List<DateTime> incompleteDays = null,
            decimal monthlyRate = 0m,
            PayrollRules rules = null,
            AttendanceSummaryData extras = null)
        {
            var days = GetDailyAttendanceBreakdown(empId, start, end);
            var totals = ComputeAttendance(
                start, end, sched, hireDate, days,
                IsHoliday,
                (DateTime date, out bool paid) => HasApprovedLeave(empId, date, out paid),
                monthlyRate, rules, incompleteDays);

            if (extras != null)
            {
                extras.UnpaidLeaveDays = totals.UnpaidLeaveDays;
                extras.FutureWorkDays = totals.FutureWorkDays;
                extras.SalaryCoveredRegularHolidays = totals.CoveredRegularHolidays;
                extras.SalaryCoveredSpecialHolidays = totals.CoveredSpecialHolidays;
            }

            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    INSERT INTO attendance_summary
                      (employee_id, period_id,
                       total_working_days, days_present, days_absent,
                       late_minutes, early_departure_minutes, overtime_minutes,
                       regular_hours, overtime_hours, leave_days, holidays,
                       regular_holiday_pay, special_holiday_pay, night_differential,
                       rest_day_pay, rest_day_ot_pay, regular_holiday_ot_pay, special_holiday_ot_pay)
                    VALUES
                      (@eid,@pid,@twd,@dp,@da,@lm,@ed,@otm,@rh,@oh,@ld,@h,@rhp,@shp,@nd,@rdp,@rdo,@rho,@sho)
                    ON DUPLICATE KEY UPDATE
                      total_working_days      = @twd,
                      days_present            = @dp,
                      days_absent             = @da,
                      late_minutes            = @lm,
                      early_departure_minutes = @ed,
                      overtime_minutes        = @otm,
                      regular_hours           = @rh,
                      overtime_hours          = @oh,
                      leave_days              = @ld,
                      holidays                = @h,
                      regular_holiday_pay     = @rhp,
                      special_holiday_pay     = @shp,
                      night_differential      = @nd,
                      rest_day_pay            = @rdp,
                      rest_day_ot_pay         = @rdo,
                      regular_holiday_ot_pay  = @rho,
                      special_holiday_ot_pay  = @sho,
                      updated_at              = NOW()";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", empId);
                    cmd.Parameters.AddWithValue("@pid", periodId);
                    cmd.Parameters.AddWithValue("@twd", totals.TotalWorkDays);
                    cmd.Parameters.AddWithValue("@dp", totals.DaysPresent);
                    cmd.Parameters.AddWithValue("@da", totals.DaysAbsent);
                    cmd.Parameters.AddWithValue("@lm", totals.LateMinutes);
                    cmd.Parameters.AddWithValue("@ed", totals.EarlyDeptMinutes);
                    cmd.Parameters.AddWithValue("@otm", totals.OtMinutes);
                    cmd.Parameters.AddWithValue("@rh", totals.RegularHours);
                    cmd.Parameters.AddWithValue("@oh", totals.OvertimeHours);
                    cmd.Parameters.AddWithValue("@ld", totals.LeaveDays);
                    cmd.Parameters.AddWithValue("@h", totals.Holidays);
                    cmd.Parameters.AddWithValue("@rhp", Math.Round(totals.RegularHolidayPay, 2));
                    cmd.Parameters.AddWithValue("@shp", Math.Round(totals.SpecialHolidayPay, 2));
                    cmd.Parameters.AddWithValue("@nd", Math.Round(totals.NightDifferential, 2));
                    cmd.Parameters.AddWithValue("@rdp", Math.Round(totals.RestDayPay, 2));
                    cmd.Parameters.AddWithValue("@rdo", Math.Round(totals.RestDayOtPay, 2));
                    cmd.Parameters.AddWithValue("@rho", Math.Round(totals.RegularHolidayOtPay, 2));
                    cmd.Parameters.AddWithValue("@sho", Math.Round(totals.SpecialHolidayOtPay, 2));
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        private static int NetWorkedMinutes(DailyAttendanceRow row, WorkSchedule sched)
        {
            int grossMins = (int)(row.TimeOut.Value - row.TimeIn.Value).TotalMinutes;
            int breakMins;
            if (row.BreakStart.HasValue && row.BreakEnd.HasValue)
                breakMins = (int)(row.BreakEnd.Value - row.BreakStart.Value).TotalMinutes;
            else if (grossMins >= sched.StandardHoursPerDay * 60)
                breakMins = sched.BreakDurationMinutes;
            else
                breakMins = ScheduledBreakMinutes(row.LogDate, row.TimeIn.Value, row.TimeOut.Value, sched);
            return Math.Max(0, grossMins - breakMins);
        }

        private static int ScheduledBreakMinutes(DateTime day, DateTime from, DateTime to, WorkSchedule sched)
        {
            DateTime breakStart = day.Date + sched.ShiftStart + TimeSpan.FromHours(sched.StandardHoursPerDay / 2d);
            DateTime breakEnd = breakStart.AddMinutes(sched.BreakDurationMinutes);
            DateTime overlapStart = from > breakStart ? from : breakStart;
            DateTime overlapEnd = to < breakEnd ? to : breakEnd;
            return overlapEnd > overlapStart ? (int)(overlapEnd - overlapStart).TotalMinutes : 0;
        }

        /// <summary>
        /// Reads back the saved attendance_summary row into AttendanceSummaryData.
        /// </summary>
        public static AttendanceSummaryData GetAttendanceSummaryData(
            string empId, int periodId)
        {
            try
            {
                using (var conn = GetConnection())
                {
                    conn.Open();
                    const string sql = @"
                        SELECT days_present, days_absent, late_minutes,
                               early_departure_minutes, overtime_minutes,
                               regular_hours, overtime_hours, leave_days,
                               regular_holiday_pay, special_holiday_pay, night_differential,
                               rest_day_pay, rest_day_ot_pay, regular_holiday_ot_pay, special_holiday_ot_pay
                        FROM   attendance_summary
                        WHERE  employee_id = @eid AND period_id = @pid";
                    using (var cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@eid", empId);
                        cmd.Parameters.AddWithValue("@pid", periodId);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (!r.Read()) return null;
                            return new AttendanceSummaryData
                            {
                                DaysPresent = r.GetInt32("days_present"),
                                DaysAbsent = r.GetInt32("days_absent"),
                                LateMinutes = r.GetInt32("late_minutes"),
                                EarlyDeptMinutes = r.GetInt32("early_departure_minutes"),
                                OvertimeHours = r.GetDecimal("overtime_hours"),
                                RegularHours = r.GetDecimal("regular_hours"),
                                LeaveDays = r.GetDecimal("leave_days"),
                                RegularHolidayPay = r.GetDecimal("regular_holiday_pay"),
                                SpecialHolidayPay = r.GetDecimal("special_holiday_pay"),
                                NightDifferential = r.GetDecimal("night_differential"),
                                RestDayPay = r.GetDecimal("rest_day_pay"),
                                RestDayOvertimePay = r.GetDecimal("rest_day_ot_pay"),
                                RegularHolidayOvertimePay = r.GetDecimal("regular_holiday_ot_pay"),
                                SpecialHolidayOvertimePay = r.GetDecimal("special_holiday_ot_pay")
                            };
                        }
                    }
                }
            }
            catch { return null; }
        }

        // ═════════════════════════════════════════
        //  SAVE PAYROLL TO DATABASE
        // ═════════════════════════════════════════

        public static long SavePayrollCalculation(
            int userId, string employeeId, int periodId, PayrollResult r)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    INSERT INTO payroll_calculations
                      (user_id, employee_id, period_id,
                       basic_salary, monthly_rate, daily_rate,
                       overtime_hours, overtime_pay,
                       regular_holiday_pay, special_holiday_pay,
                       rest_day_pay, rest_day_ot_pay, regular_holiday_ot_pay, special_holiday_ot_pay,
                       night_differential, allowance, bonus,
                       gross_pay,
                       tax_deduction, cash_advance, late_deductions,
                       absence_deductions, undertime_deductions,
                       loan_deductions, other_deductions, total_deductions,
                       employee_contribution, sss_deduction, phic_deduction, hdmf_deduction,
                       net_pay, days_present, days_absent, hours_worked,
                       payment_status, processed_date, processed_by, created_at, updated_at)
                    VALUES
                      (@uid,@eid,@pid,
                       @bs,@mr,@dr,
                       @oh,@op,
                       @rhp,@shp,
                       @rdp,@rdo,@rho,@sho,
                       @nd,@al,@bo,
                       @gp,
                       @tax,@ca,@ld,
                       @ad,@ud,
                       @loan,@od,@td,
                       @ec,@sss,@ph,@hdmf,
                       @np,@dp,@da,@hw,
                       'Pending',NOW(),@pb,NOW(),NOW())
                    ON DUPLICATE KEY UPDATE
                       user_id                 = @uid,
                       basic_salary            = @bs,
                       monthly_rate            = @mr,
                       daily_rate              = @dr,
                       overtime_hours          = @oh,
                       overtime_pay            = @op,
                       regular_holiday_pay     = @rhp,
                       special_holiday_pay     = @shp,
                       rest_day_pay            = @rdp,
                       rest_day_ot_pay         = @rdo,
                       regular_holiday_ot_pay  = @rho,
                       special_holiday_ot_pay  = @sho,
                       night_differential      = @nd,
                       allowance               = @al,
                       bonus                   = @bo,
                       gross_pay               = @gp,
                       tax_deduction           = @tax,
                       cash_advance            = @ca,
                       late_deductions         = @ld,
                       absence_deductions      = @ad,
                       undertime_deductions    = @ud,
                       loan_deductions         = @loan,
                       other_deductions        = @od,
                       total_deductions        = @td,
                       employee_contribution   = @ec,
                       sss_deduction           = @sss,
                       phic_deduction          = @ph,
                       hdmf_deduction          = @hdmf,
                       net_pay                 = @np,
                       days_present            = @dp,
                       days_absent             = @da,
                       hours_worked            = @hw,
                       processed_date          = NOW(),
                       updated_at              = NOW()";

                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@eid", employeeId);
                    cmd.Parameters.AddWithValue("@pid", periodId);
                    cmd.Parameters.AddWithValue("@bs", r.BasicSalary);
                    cmd.Parameters.AddWithValue("@mr", r.MonthlyRate);
                    cmd.Parameters.AddWithValue("@dr", r.DailyRate);
                    cmd.Parameters.AddWithValue("@oh", r.OvertimeHours);
                    cmd.Parameters.AddWithValue("@op", r.OvertimePay);
                    cmd.Parameters.AddWithValue("@rhp", r.RegularHolidayPay);
                    cmd.Parameters.AddWithValue("@shp", r.SpecialHolidayPay);
                    cmd.Parameters.AddWithValue("@rdp", r.RestDayPay);
                    cmd.Parameters.AddWithValue("@rdo", r.RestDayOvertimePay);
                    cmd.Parameters.AddWithValue("@rho", r.RegularHolidayOvertimePay);
                    cmd.Parameters.AddWithValue("@sho", r.SpecialHolidayOvertimePay);
                    cmd.Parameters.AddWithValue("@nd", r.NightDifferential);
                    cmd.Parameters.AddWithValue("@al", r.Allowance);
                    cmd.Parameters.AddWithValue("@bo", r.Bonus);
                    cmd.Parameters.AddWithValue("@gp", r.GrossPay);
                    cmd.Parameters.AddWithValue("@tax", r.TaxDeduction);
                    cmd.Parameters.AddWithValue("@ca", r.CashAdvance);
                    cmd.Parameters.AddWithValue("@ld", r.LateDeductions);
                    cmd.Parameters.AddWithValue("@ad", r.AbsenceDeductions);
                    cmd.Parameters.AddWithValue("@ud", r.UndertimeDeductions);
                    cmd.Parameters.AddWithValue("@loan", r.LoanDeductions);
                    cmd.Parameters.AddWithValue("@od", r.OtherDeductions);
                    cmd.Parameters.AddWithValue("@td", r.TotalDeductions);
                    cmd.Parameters.AddWithValue("@ec", r.EmployeeContribution);
                    cmd.Parameters.AddWithValue("@sss", r.SSSDeduction);
                    cmd.Parameters.AddWithValue("@ph", r.PhicDeduction);
                    cmd.Parameters.AddWithValue("@hdmf", r.HDMFDeduction);
                    cmd.Parameters.AddWithValue("@np", r.NetPay);
                    cmd.Parameters.AddWithValue("@dp", r.DaysPresent);
                    cmd.Parameters.AddWithValue("@da", r.DaysAbsent);
                    cmd.Parameters.AddWithValue("@hw", r.HoursWorked);
                    cmd.Parameters.AddWithValue("@pb",
                        CurrentFullName ?? CurrentUsername ?? "System");
                    cmd.ExecuteNonQuery();
                    return cmd.LastInsertedId;
                }
            }
        }

        public static decimal GetBonusPaidEarlierInYear(
            string employeeId, int periodId, DateTime periodStart, DateTime periodEnd)
        {
            using (var conn = GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT COALESCE(SUM(pc.bonus), 0)
                    FROM   payroll_calculations pc
                    JOIN   payroll_periods pp ON pp.period_id = pc.period_id
                    WHERE  pc.employee_id = @eid
                      AND  pc.period_id <> @pid
                      AND  pc.payment_status <> 'Failed'
                      AND  YEAR(pp.end_date) = @year
                      AND  pp.end_date < @start";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@eid", employeeId);
                    cmd.Parameters.AddWithValue("@pid", periodId);
                    cmd.Parameters.AddWithValue("@year", periodEnd.Year);
                    cmd.Parameters.AddWithValue("@start", periodStart.Date);
                    return Convert.ToDecimal(cmd.ExecuteScalar());
                }
            }
        }

        // ═════════════════════════════════════════
        //  PAYROLL PROCESSING ORCHESTRATOR
        // ═════════════════════════════════════════

        /// <summary>
        /// Full pipeline: attendance_logs → attendance_summary
        ///                → PayrollResult  → payroll_calculations
        /// </summary>
        public static PayrollResult ProcessPayrollForEmployee(
            string employeeId,
            int periodId,
            decimal allowance = 0m,
            decimal bonus = 0m,
            decimal cashAdvance = 0m,
            decimal loanDed = 0m,
            decimal otherDed = 0m)
        {
            // 1. Load employee
            var emp = GetAllEmployees()
                      .FirstOrDefault(e => e.EmployeeId == employeeId);
            if (emp == null)
                throw new Exception($"Employee '{employeeId}' not found.");

            // 2. Load period dates
            var (startDate, endDate) = GetPeriodDates(periodId);
            if (startDate == DateTime.MinValue)
                throw new Exception($"Payroll period {periodId} not found.");

            // 2b. Approved or locked periods are read-only
            PayrollWorkflow.EnsureEditable(periodId);

            // 3. Load work schedule
            var sched = GetDefaultSchedule()
                ?? throw new Exception("No default work schedule is configured.");

            var rules = PayrollRulesRepository.GetRulesFor(endDate);

            // 4. Build (or refresh) attendance_summary from raw logs
            var incompleteDays = new List<DateTime>();
            var extras = new AttendanceSummaryData();
            BuildAttendanceSummary(employeeId, periodId, startDate, endDate, sched, emp.DateHired,
                                   incompleteDays, emp.MonthlyRate, rules, extras);

            // 5. Read back the saved summary
            var att = GetAttendanceSummaryData(employeeId, periodId)
                ?? throw new Exception("Could not build attendance summary.");
            att.ContributionRatio = PayrollCalculator.ContributionRatio(startDate, endDate);

            // Task 10: monthly / semi-monthly periods pay the salary share; weekly and
            // custom periods pay per day. Days before the hire date are unpaid too.
            att.SalaryShare = PayrollCalculator.SalaryShare(startDate, endDate);
            att.UnpaidLeaveDays = extras.UnpaidLeaveDays;
            att.FutureWorkDays = extras.FutureWorkDays;
            att.SalaryCoveredRegularHolidays = extras.SalaryCoveredRegularHolidays;
            att.SalaryCoveredSpecialHolidays = extras.SalaryCoveredSpecialHolidays;
            if (att.SalaryShare.HasValue && emp.DateHired.HasValue && emp.DateHired.Value.Date > startDate.Date)
                att.SalaryShare = null;   // joined mid-period: pay the days actually worked

            // 6. Compute payroll with the rules in effect at the end of the period
            decimal bonusEarlier = bonus > 0m
                ? GetBonusPaidEarlierInYear(employeeId, periodId, startDate, endDate)
                : 0m;
            var result = PayrollCalculator.Compute(
                emp, att, sched, allowance, bonus, cashAdvance, loanDed, otherDed, rules, bonusEarlier);
            result.IncompleteLogDays = incompleteDays;

            // 7. Persist
            SavePayrollCalculation(CurrentUserId, employeeId, periodId, result);

            // 8. Audit
            LogActivity("Payroll Processed",
                $"Employee: {employeeId} | Period: {periodId} " +
                $"| Gross: ₱{result.GrossPay:N2} | Net: ₱{result.NetPay:N2}");

            return result;
        }
    }

    internal delegate bool HolidayLookup(DateTime date, out string holidayType);

    internal delegate bool LeaveLookup(DateTime date, out bool isPaid);

    internal class AttendanceTotals
    {
        public decimal UnpaidLeaveDays { get; set; }
        public int FutureWorkDays { get; set; }
        public int CoveredRegularHolidays { get; set; }
        public int CoveredSpecialHolidays { get; set; }
        public int TotalWorkDays { get; set; }
        public int DaysPresent { get; set; }
        public int DaysAbsent { get; set; }
        public int LateMinutes { get; set; }
        public int EarlyDeptMinutes { get; set; }
        public int OtMinutes { get; set; }
        public decimal RegularHours { get; set; }
        public decimal OvertimeHours { get; set; }
        public decimal LeaveDays { get; set; }
        public int Holidays { get; set; }
        public decimal RegularHolidayPay { get; set; }
        public decimal SpecialHolidayPay { get; set; }
        public decimal NightDifferential { get; set; }
        public decimal RestDayPay { get; set; }
        public decimal RestDayOtPay { get; set; }
        public decimal RegularHolidayOtPay { get; set; }
        public decimal SpecialHolidayOtPay { get; set; }
        public int LateDays { get; set; }
        public int MissingOutDays { get; set; }
    }

    internal class AttendanceException
    {
        public DateTime Date { get; set; }
        public string Kind { get; set; }
        public DateTime? TimeIn { get; set; }
        public DateTime? TimeOut { get; set; }
        public int? Minutes { get; set; }
        public string EmployeeId { get; set; }
        public string FullName { get; set; }

        public AttendanceException(DateTime date, string kind, DateTime? timeIn, DateTime? timeOut, int? minutes)
        {
            Date = date.Date;
            Kind = kind;
            TimeIn = timeIn;
            TimeOut = timeOut;
            Minutes = minutes;
        }
    }

    internal class AttendanceReportRecord
    {
        public string EmployeeId { get; set; }
        public string FullName { get; set; }
        public AttendanceTotals Totals { get; set; }
    }

    // ─────────────────────────────────────────────────────────────────
    //  WorkSchedule — loaded from work_schedule table
    // ─────────────────────────────────────────────────────────────────
    public class WorkSchedule
    {
        public int ScheduleId { get; set; }
        public string ScheduleName { get; set; }
        public TimeSpan ShiftStart { get; set; }
        public TimeSpan ShiftEnd { get; set; }
        public int BreakDurationMinutes { get; set; }
        public int GracePeriodMinutes { get; set; }
        public int OtThresholdMinutes { get; set; }
        public int WorkingDaysPerMonth { get; set; }
        public int StandardHoursPerDay { get; set; }
    }

    // ─────────────────────────────────────────────────────────────────
    //  DailyAttendanceRow — one calendar day pivoted from attendance_logs
    // ─────────────────────────────────────────────────────────────────
    public class DailyAttendanceRow
    {
        public DateTime LogDate { get; set; }
        public DateTime? TimeIn { get; set; }
        public DateTime? BreakStart { get; set; }
        public DateTime? BreakEnd { get; set; }
        public DateTime? TimeOut { get; set; }
        public bool IsHoliday { get; set; }
        public string HolidayType { get; set; }  // "Regular","Special","Legal" or null
        public bool IsApprovedLeave { get; set; }
        public bool IsPaidLeave { get; set; }
    }

    // ─────────────────────────────────────────────────────────────────
    //  PayrollPeriodItem — used in combo boxes
    // ─────────────────────────────────────────────────────────────────
    public class PayrollPeriodItem
    {
        public int PeriodId { get; set; }
        public string PeriodName { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string Status { get; set; }

        public string DisplayLabel =>
            $"{PeriodName}  ({StartDate:MMM d} – {EndDate:MMM d, yyyy})";
        public string PayrollComboLabel =>
            $"{PeriodName} ({StartDate:MMM d, yyyy} - {EndDate:MMM d, yyyy})";

        public override string ToString()
            => PayrollComboLabel;
    }

    public class PayrollExportRecord
    {
        public long PayrollId { get; set; }
        public string EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string PeriodName { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string PayPeriod { get; set; }
        public decimal BasicSalary { get; set; }
        public decimal Allowance { get; set; }
        public decimal Bonus { get; set; }
        public decimal CashAdvance { get; set; }
        public decimal LoanDeductions { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal GrossPay { get; set; }
        public decimal LateDeductions { get; set; }
        public decimal UndertimeDeductions { get; set; }
        public decimal AbsenceDeductions { get; set; }
        public decimal OtherDeductions { get; set; }
        public decimal SssDeduction { get; set; }
        public decimal PhilHealthDeduction { get; set; }
        public decimal PagIbigDeduction { get; set; }
        public decimal TaxDeduction { get; set; }
        public decimal NetPay { get; set; }
    }
}
