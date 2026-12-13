using System;
using System.Collections.Generic;
using System.Configuration;
using Attendance_System.Models;
using MySql.Data.MySqlClient;

namespace Attendance_System.Services;

public sealed class AttendanceDataService
{
    private static readonly string[] AttendanceSequence = ["IN", "BREAK_START", "BREAK_END", "OUT"];

    private const string ConnectionName = "AttendanceDatabase";

    // Reads the connection string from App.config. There is no built-in fallback:
    // a missing or placeholder value is a setup error, reported clearly.
    public static string GetConnectionString()
    {
        var cs = ConfigurationManager.ConnectionStrings[ConnectionName]?.ConnectionString;
        if (string.IsNullOrWhiteSpace(cs) || cs.Contains("YOUR_", StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Database connection is not configured.\r\n\r\n" +
                "Copy App.config.example to App.config (next to the application) and set the " +
                $"\"{ConnectionName}\" connection string to your MySQL server, user and password.");
        return cs;
    }

    // Call at startup to fail fast with a clear message.
    public static void EnsureConfigured() => GetConnectionString();

    public MySqlConnection GetConnection() => new(GetConnectionString());

    public AttendanceDashboardStats GetDashboardStats()
    {
        using var conn = GetConnection();
        conn.Open();

        return new AttendanceDashboardStats
        {
            ActiveEmployees = ExecuteInt(conn, "SELECT COUNT(*) FROM employee_infos WHERE is_active = 1"),
            PresentToday = ExecuteInt(conn, "SELECT COUNT(DISTINCT employee_id) FROM attendance_logs WHERE log_type = 'IN' AND DATE(log_time) = CURDATE()"),
            EnrolledFingerprints = ExecuteInt(conn, "SELECT COUNT(DISTINCT employee_id) FROM biometric_templates WHERE is_active = 1"),
            LogsToday = ExecuteInt(conn, "SELECT COUNT(*) FROM attendance_logs WHERE DATE(log_time) = CURDATE()"),
            LateToday = ExecuteInt(conn, "SELECT COUNT(DISTINCT employee_id) FROM attendance_logs WHERE log_type = 'LATE' AND DATE(log_time) = CURDATE()"),
            OnBreakNow = ExecuteInt(conn, @"
                SELECT COUNT(*) FROM (
                    SELECT al.employee_id
                    FROM attendance_logs al
                    JOIN (SELECT employee_id, MAX(log_time) AS last_time
                          FROM attendance_logs
                          WHERE DATE(log_time) = CURDATE()
                          GROUP BY employee_id) last_log
                      ON last_log.employee_id = al.employee_id AND last_log.last_time = al.log_time
                    WHERE al.log_type = 'BREAK_START'
                    GROUP BY al.employee_id) on_break")
        };
    }

    public List<AttendanceLog> GetAttendanceLogs(DateTime? from, DateTime? to, string? logType, string? search)
    {
        var logs = new List<AttendanceLog>();

        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            SELECT al.log_id, al.employee_id,
                   CONCAT(COALESCE(ei.first_name, ''), ' ', COALESCE(ei.last_name, '')) AS employee_name,
                   al.device_id, al.log_type, al.log_time, al.verification_method,
                   al.confidence_score, al.notes, al.is_verified, al.sync_status
            FROM attendance_logs al
            LEFT JOIN employee_infos ei ON ei.employee_id = al.employee_id
            WHERE (@fromDate IS NULL OR DATE(al.log_time) >= @fromDate)
              AND (@toDate IS NULL OR DATE(al.log_time) <= @toDate)
              AND (@logType IS NULL OR @logType = '' OR al.log_type = @logType)
              AND (
                    @search IS NULL OR @search = ''
                    OR al.employee_id LIKE @searchLike
                    OR ei.first_name LIKE @searchLike
                    OR ei.last_name LIKE @searchLike
                    OR al.notes LIKE @searchLike
                  )
            ORDER BY al.log_time DESC
            LIMIT 500";

        using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@fromDate", (object?)from?.Date ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@toDate", (object?)to?.Date ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@logType", string.IsNullOrWhiteSpace(logType) ? DBNull.Value : logType);
        cmd.Parameters.AddWithValue("@search", string.IsNullOrWhiteSpace(search) ? DBNull.Value : search.Trim());
        cmd.Parameters.AddWithValue("@searchLike", "%" + (search ?? "").Trim() + "%");

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            logs.Add(new AttendanceLog
            {
                LogId = r.GetInt64("log_id"),
                EmployeeId = ReadString(r, "employee_id"),
                EmployeeName = ReadString(r, "employee_name").Trim(),
                DeviceId = ReadInt(r, "device_id"),
                LogType = ReadString(r, "log_type"),
                LogTime = r.GetDateTime("log_time"),
                VerificationMethod = ReadString(r, "verification_method"),
                ConfidenceScore = r.IsDBNull(r.GetOrdinal("confidence_score")) ? null : r.GetDecimal("confidence_score"),
                Notes = ReadString(r, "notes"),
                IsVerified = !r.IsDBNull(r.GetOrdinal("is_verified")) && r.GetBoolean("is_verified"),
                SyncStatus = ReadString(r, "sync_status")
            });
        }

        return logs;
    }

    public List<AttendanceEmployeeItem> GetEmployeesForAttendance()
    {
        var employees = new List<AttendanceEmployeeItem>();

        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            SELECT ei.employee_id, ei.first_name, ei.last_name, ei.position,
                   CASE WHEN bt.employee_id IS NULL THEN 0 ELSE 1 END AS has_template
            FROM employee_infos ei
            LEFT JOIN (
                SELECT DISTINCT employee_id
                FROM biometric_templates
                WHERE is_active = 1
            ) bt ON bt.employee_id = ei.employee_id
            WHERE ei.is_active = 1
            ORDER BY ei.last_name, ei.first_name";

        using var cmd = new MySqlCommand(sql, conn);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var first = ReadString(r, "first_name");
            var last = ReadString(r, "last_name");
            employees.Add(new AttendanceEmployeeItem
            {
                EmployeeId = ReadString(r, "employee_id"),
                FullName = (first + " " + last).Trim(),
                Position = ReadString(r, "position"),
                HasTemplate = ReadInt(r, "has_template") == 1
            });
        }

        return employees;
    }

    public long AddAttendanceLog(AttendanceLog log)
    {
        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            INSERT INTO attendance_logs
                (employee_id, device_id, log_type, log_time, verification_method,
                 confidence_score, notes, is_verified, sync_status)
            VALUES
                (@employeeId, @deviceId, @logType, @logTime, @method,
                 @confidence, @notes, @verified, @syncStatus)";

        using var cmd = new MySqlCommand(sql, conn);
        AddAttendanceParameters(cmd, log);
        cmd.ExecuteNonQuery();
        return cmd.LastInsertedId;
    }

    public bool UpdateAttendanceLog(AttendanceLog log)
    {
        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            UPDATE attendance_logs
            SET employee_id = @employeeId,
                device_id = @deviceId,
                log_type = @logType,
                log_time = @logTime,
                verification_method = @method,
                confidence_score = @confidence,
                notes = @notes,
                is_verified = @verified,
                sync_status = @syncStatus
            WHERE log_id = @logId";

        using var cmd = new MySqlCommand(sql, conn);
        AddAttendanceParameters(cmd, log);
        cmd.Parameters.AddWithValue("@logId", log.LogId);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool DeleteAttendanceLog(long logId)
    {
        using var conn = GetConnection();
        conn.Open();

        using var cmd = new MySqlCommand("DELETE FROM attendance_logs WHERE log_id = @logId", conn);
        cmd.Parameters.AddWithValue("@logId", logId);
        return cmd.ExecuteNonQuery() > 0;
    }

    public int DeleteAttendanceLogs(IReadOnlyList<long> logIds)
    {
        if (logIds.Count == 0) return 0;

        using var conn = GetConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        var deleted = 0;
        for (var start = 0; start < logIds.Count; start += 200)
        {
            var count = Math.Min(200, logIds.Count - start);
            using var cmd = new MySqlCommand { Connection = conn, Transaction = tx };
            var names = new List<string>();
            for (var i = 0; i < count; i++)
            {
                var name = "@id" + i;
                names.Add(name);
                cmd.Parameters.AddWithValue(name, logIds[start + i]);
            }
            cmd.CommandText = "DELETE FROM attendance_logs WHERE log_id IN (" + string.Join(",", names) + ")";
            deleted += cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return deleted;
    }

    public int DeleteAllAttendanceLogs()
    {
        using var conn = GetConnection();
        conn.Open();

        using var cmd = new MySqlCommand("DELETE FROM attendance_logs", conn);
        return cmd.ExecuteNonQuery();
    }

    public bool SaveBiometricTemplate(string employeeId, byte[] templateData, int qualityScore)
    {
        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            INSERT INTO biometric_templates
                (employee_id, template_type, template_data, template_version,
                 quality_score, registered_at, is_active)
            VALUES
                (@employeeId, 'Fingerprint', @template, '1.0', @quality, NOW(), 1)
            ON DUPLICATE KEY UPDATE
                template_data = @template,
                quality_score = @quality,
                registered_at = NOW(),
                is_active = 1";

        using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@employeeId", employeeId);
        cmd.Parameters.Add("@template", MySqlDbType.Blob).Value = templateData;
        cmd.Parameters.AddWithValue("@quality", qualityScore);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool DeleteBiometricTemplate(string employeeId)
    {
        using var conn = GetConnection();
        conn.Open();

        using var cmd = new MySqlCommand(
            "UPDATE biometric_templates SET is_active = 0 WHERE employee_id = @employeeId",
            conn);
        cmd.Parameters.AddWithValue("@employeeId", employeeId);
        return cmd.ExecuteNonQuery() > 0;
    }

    public List<BiometricTemplate> GetAllBiometricTemplates()
    {
        var templates = new List<BiometricTemplate>();

        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            SELECT employee_id, template_data
            FROM biometric_templates
            WHERE is_active = 1";

        using var cmd = new MySqlCommand(sql, conn);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var length = r.GetBytes(r.GetOrdinal("template_data"), 0, null, 0, 0);
            if (length <= 0) continue;

            var data = new byte[length];
            r.GetBytes(r.GetOrdinal("template_data"), 0, data, 0, (int)length);
            templates.Add(new BiometricTemplate
            {
                EmployeeId = ReadString(r, "employee_id"),
                Template = data
            });
        }

        return templates;
    }

    public List<BiometricTemplate> GetAdminBiometricTemplates()
    {
        var templates = new List<BiometricTemplate>();

        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            SELECT bt.employee_id, bt.template_data
            FROM biometric_templates bt
            INNER JOIN system_users su ON su.employee_id = bt.employee_id
            WHERE bt.is_active = 1
              AND su.is_active = 1
              AND su.user_role = 'Admin'";

        using var cmd = new MySqlCommand(sql, conn);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var length = r.GetBytes(r.GetOrdinal("template_data"), 0, null, 0, 0);
            if (length <= 0) continue;

            var data = new byte[length];
            r.GetBytes(r.GetOrdinal("template_data"), 0, data, 0, (int)length);
            templates.Add(new BiometricTemplate
            {
                EmployeeId = ReadString(r, "employee_id"),
                Template = data
            });
        }

        return templates;
    }

    public bool HasBiometricTemplate(string employeeId)
    {
        using var conn = GetConnection();
        conn.Open();

        using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM biometric_templates WHERE employee_id = @employeeId AND is_active = 1",
            conn);
        cmd.Parameters.AddWithValue("@employeeId", employeeId);
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    public string? GetNextLogTypeForToday(string employeeId)
    {
        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            SELECT log_type
            FROM attendance_logs
            WHERE employee_id = @employeeId
              AND DATE(log_time) = CURDATE()
              AND log_type IN ('IN', 'LATE', 'BREAK_START', 'BREAK_END', 'OUT')
            ORDER BY log_time DESC
            LIMIT 1";

        using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@employeeId", employeeId);
        var lastLog = Convert.ToString(cmd.ExecuteScalar());

        return NormalizeSequenceLogType(lastLog) switch
        {
            null or "" => "IN",
            "IN" => "BREAK_START",
            "BREAK_START" => "BREAK_END",
            "BREAK_END" => "OUT",
            "OUT" => null,
            _ => "IN"
        };
    }

    public bool ValidateAttendanceSequence(AttendanceLog log, long? excludedLogId, out string message)
    {
        var normalizedLogType = NormalizeSequenceLogType(log.LogType);
        if (!AttendanceSequence.Contains(normalizedLogType))
        {
            message = $"'{log.LogType}' is not part of the required attendance sequence.";
            return false;
        }

        using var conn = GetConnection();
        conn.Open();

        const string sql = @"
            SELECT log_id, log_type, log_time
            FROM attendance_logs
            WHERE employee_id = @employeeId
              AND DATE(log_time) = @workDate
              AND log_type IN ('IN', 'LATE', 'BREAK_START', 'BREAK_END', 'OUT')
              AND (@excludedLogId IS NULL OR log_id <> @excludedLogId)
            ORDER BY log_time, log_id";

        using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@employeeId", log.EmployeeId);
        cmd.Parameters.AddWithValue("@workDate", log.LogTime.Date);
        cmd.Parameters.AddWithValue("@excludedLogId", (object?)excludedLogId ?? DBNull.Value);

        var dayLogs = new List<(long LogId, string LogType, DateTime LogTime)>
        {
            (log.LogId, normalizedLogType, log.LogTime)
        };

        using (var r = cmd.ExecuteReader())
        {
            while (r.Read())
            {
                dayLogs.Add((
                    r.GetInt64("log_id"),
                    NormalizeSequenceLogType(ReadString(r, "log_type")),
                    r.GetDateTime("log_time")));
            }
        }

        var ordered = dayLogs
            .OrderBy(x => x.LogTime)
            .ThenBy(x => x.LogId == 0 ? long.MaxValue : x.LogId)
            .ToList();

        for (var i = 0; i < ordered.Count; i++)
        {
            var actual = ordered[i].LogType;
            if (i >= AttendanceSequence.Length)
            {
                message = "Attendance for this workday is already complete. No additional attendance actions can be added.";
                return false;
            }

            var expected = AttendanceSequence[i];
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                message = $"Invalid attendance order for {log.EmployeeId} on {log.LogTime:yyyy-MM-dd}. Expected {ToDisplayLogType(expected)} but found {ToDisplayLogType(actual)}.";
                return false;
            }

            if (i > 0 && string.Equals(actual, ordered[i - 1].LogType, StringComparison.OrdinalIgnoreCase))
            {
                message = $"Duplicate consecutive {ToDisplayLogType(actual)} entries are not allowed.";
                return false;
            }
        }

        message = "";
        return true;
    }

    public bool AuthorizeAdminPassword(string password, string operation, out string message)
    {
        if (string.IsNullOrEmpty(password))
        {
            LogAuthorizationAttempt(operation, false, null, null, "password");
            message = "Administrator password is required.";
            return false;
        }

        try
        {
            using var conn = GetConnection();
            conn.Open();

            const string sql = @"
                SELECT user_id, username, password
                FROM system_users
                WHERE user_role = 'Admin'
                  AND is_active = 1";

            var admins = new List<(int UserId, string Username, string Stored)>();
            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    admins.Add((
                        reader.GetInt32("user_id"),
                        ReadString(reader, "username"),
                        ReadString(reader, "password")));
                }
            }

            foreach (var admin in admins)
            {
                if (!PasswordHasher.Verify(password, admin.Stored)) continue;

                // Legacy plain-text password: replace it with a BCrypt hash now.
                if (PasswordHasher.NeedsRehash(admin.Stored))
                    UpgradePasswordHash(conn, admin.UserId, admin.Stored, password);

                LogAuthorizationAttempt(operation, true, admin.UserId, admin.Username, "password");
                message = "Administrator authorization granted.";
                return true;
            }

            LogAuthorizationAttempt(operation, false, null, null, "password");
            message = "Administrator password is incorrect.";
            return false;
        }
        catch (Exception ex)
        {
            LogAuthorizationAttempt(operation, false, null, null, "password");
            message = "Administrator authorization failed: " + ex.Message;
            return false;
        }
    }

    // Replaces a legacy plain-text password with its BCrypt hash after successful verification.
    // Best effort: a failure (e.g. system_users.password not widened yet) must not block authorization.
    private static void UpgradePasswordHash(MySqlConnection conn, int userId, string oldStored, string password)
    {
        try
        {
            const string sql = @"
                UPDATE system_users
                SET password = @hash
                WHERE user_id = @uid
                  AND password = @old";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@hash", PasswordHasher.Hash(password));
            cmd.Parameters.AddWithValue("@uid", userId);
            cmd.Parameters.AddWithValue("@old", oldStored);
            cmd.ExecuteNonQuery();
        }
        catch
        {
        }
    }

    public bool AuthorizeAdminFingerprint(string employeeId, string operation, out string message)
    {
        if (string.IsNullOrWhiteSpace(employeeId))
        {
            LogAuthorizationAttempt(operation, false, null, null, "fingerprint");
            message = "Administrator fingerprint was not recognized.";
            return false;
        }

        try
        {
            using var conn = GetConnection();
            conn.Open();

            const string sql = @"
                SELECT user_id, username
                FROM system_users
                WHERE employee_id = @employeeId
                  AND user_role = 'Admin'
                  AND is_active = 1
                LIMIT 1";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@employeeId", employeeId);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                var userId = reader.GetInt32("user_id");
                var username = ReadString(reader, "username");
                reader.Close();
                LogAuthorizationAttempt(operation, true, userId, username, "fingerprint");
                message = "Administrator fingerprint authorization granted.";
                return true;
            }

            reader.Close();
            LogAuthorizationAttempt(operation, false, null, null, "fingerprint");
            message = "Fingerprint matched a user who is not an active administrator.";
            return false;
        }
        catch (Exception ex)
        {
            LogAuthorizationAttempt(operation, false, null, null, "fingerprint");
            message = "Administrator fingerprint authorization failed: " + ex.Message;
            return false;
        }
    }

    public int? LastAuthorizedUserId { get; private set; }
    public string? LastAuthorizedUsername { get; private set; }

    public void ClearAuthorization()
    {
        LastAuthorizedUserId = null;
        LastAuthorizedUsername = null;
    }

    public void LogApprovedActivity(string type, string description)
    {
        if (LastAuthorizedUserId is null)
        {
            LogAttendanceActivity(type, description);
            return;
        }

        try
        {
            using var conn = GetConnection();
            conn.Open();

            const string sql = @"
                INSERT INTO activity_logs (user_id, employee_id, activity_type, description, ip_address, activity_time)
                VALUES (@userId, NULL, @type, @description, '127.0.0.1', NOW())";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", LastAuthorizedUserId.Value);
            cmd.Parameters.AddWithValue("@type", type);
            cmd.Parameters.AddWithValue("@description", $"{description} Approved by {LastAuthorizedUsername} on the attendance kiosk.");
            cmd.ExecuteNonQuery();
        }
        catch
        {
        }
    }

    public void LogAttendanceActivity(string type, string description)
    {
        try
        {
            using var conn = GetConnection();
            conn.Open();

            const string sql = @"
                INSERT INTO activity_logs (user_id, employee_id, activity_type, description, ip_address, activity_time)
                VALUES (NULL, NULL, @type, @description, '127.0.0.1', NOW())";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@type", type);
            cmd.Parameters.AddWithValue("@description", description);
            cmd.ExecuteNonQuery();
        }
        catch
        {
            // Activity logging is useful, but attendance should not fail if the audit table is absent.
        }
    }

    private void LogAuthorizationAttempt(string operation, bool success, int? userId, string? username, string method)
    {
        if (success)
        {
            LastAuthorizedUserId = userId;
            LastAuthorizedUsername = username;
        }

        try
        {
            using var conn = GetConnection();
            conn.Open();

            const string sql = @"
                INSERT INTO activity_logs (user_id, employee_id, activity_type, description, ip_address, activity_time)
                VALUES (@userId, NULL, @type, @description, '127.0.0.1', NOW())";

            var result = success ? "successful" : "failed";
            var description = success
                ? $"Administrator {method} authorization {result} for {operation} by {username}."
                : $"Administrator {method} authorization {result} for {operation}.";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@userId", (object?)userId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@type", success ? "Admin Authorization Granted" : "Admin Authorization Denied");
            cmd.Parameters.AddWithValue("@description", description);
            cmd.ExecuteNonQuery();
        }
        catch
        {
            // Authorization should not expose secrets or fail unpredictably because audit logging is unavailable.
        }
    }

    private static void AddAttendanceParameters(MySqlCommand cmd, AttendanceLog log)
    {
        cmd.Parameters.AddWithValue("@employeeId", log.EmployeeId);
        cmd.Parameters.AddWithValue("@deviceId", log.DeviceId);
        cmd.Parameters.AddWithValue("@logType", log.LogType);
        cmd.Parameters.AddWithValue("@logTime", log.LogTime);
        cmd.Parameters.AddWithValue("@method", log.VerificationMethod);
        cmd.Parameters.AddWithValue("@confidence", (object?)log.ConfidenceScore ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@notes", log.Notes);
        cmd.Parameters.AddWithValue("@verified", log.IsVerified);
        cmd.Parameters.AddWithValue("@syncStatus", log.SyncStatus);
    }

    private static int ExecuteInt(MySqlConnection conn, string sql)
    {
        using var cmd = new MySqlCommand(sql, conn);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static string ReadString(MySqlDataReader reader, string name)
    {
        var index = reader.GetOrdinal(name);
        return reader.IsDBNull(index) ? "" : reader.GetString(index);
    }

    private static int ReadInt(MySqlDataReader reader, string name)
    {
        var index = reader.GetOrdinal(name);
        return reader.IsDBNull(index) ? 0 : Convert.ToInt32(reader.GetValue(index));
    }

    private static string NormalizeSequenceLogType(string? logType)
    {
        return string.Equals(logType, "LATE", StringComparison.OrdinalIgnoreCase)
            ? "IN"
            : logType?.ToUpperInvariant() ?? "";
    }

    public static string ToDisplayLogType(string logType)
    {
        return NormalizeSequenceLogType(logType) switch
        {
            "IN" => "Clock In",
            "BREAK_START" => "Break Start",
            "BREAK_END" => "Break End",
            "OUT" => "Clock Out",
            _ => logType
        };
    }
}
