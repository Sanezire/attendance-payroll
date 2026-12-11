using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Text;

namespace Attendance_Payroll
{
    public static class UserAccounts
    {
        public static bool CanManage() => DatabaseHelper.IsCurrentUserAdmin();

        private static void RequireAdmin()
        {
            if (!CanManage())
                throw new UnauthorizedAccessException("Only administrators can manage user accounts.");
        }

        public static List<UserAccountRow> GetUsers()
        {
            RequireAdmin();
            var list = new List<UserAccountRow>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT su.user_id, su.employee_id, su.username, su.user_role, su.is_active,
                           CAST(su.last_login AS CHAR) AS last_login_txt,
                           CAST(su.created_at AS CHAR) AS created_txt,
                           ei.first_name, ei.last_name
                    FROM   system_users su
                    LEFT JOIN employee_infos ei ON ei.employee_id = su.employee_id
                    ORDER  BY su.username";
                using (var cmd = new MySqlCommand(sql, conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string first = ReadText(r, "first_name");
                        string last = ReadText(r, "last_name");
                        list.Add(new UserAccountRow
                        {
                            UserId = Convert.ToInt32(r.GetValue(r.GetOrdinal("user_id"))),
                            EmployeeId = ReadText(r, "employee_id"),
                            EmployeeName = ((first ?? "") + " " + (last ?? "")).Trim(),
                            Username = ReadText(r, "username") ?? "",
                            Role = ReadText(r, "user_role") ?? "",
                            IsActive = ReadBool(r, "is_active"),
                            LastLogin = UserAccountRules.ParseSqlDateTime(ReadText(r, "last_login_txt")),
                            CreatedAt = UserAccountRules.ParseSqlDateTime(ReadText(r, "created_txt"))
                        });
                    }
                }
            }
            return list;
        }

        public static List<EmployeeChoice> GetLinkableEmployees(string currentEmployeeId, int editingUserId)
        {
            RequireAdmin();
            var list = new List<EmployeeChoice>();
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                const string sql = @"
                    SELECT ei.employee_id, ei.first_name, ei.last_name
                    FROM   employee_infos ei
                    WHERE  (ei.is_active = 1 OR ei.employee_id = @current)
                      AND  NOT EXISTS (SELECT 1 FROM system_users su
                                       WHERE su.employee_id = ei.employee_id
                                         AND su.user_id <> @uid)
                    ORDER  BY ei.last_name, ei.first_name, ei.employee_id";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@current", UserAccountRules.NormalizeEmployeeId(currentEmployeeId) ?? "");
                    cmd.Parameters.AddWithValue("@uid", editingUserId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string id = ReadText(r, "employee_id");
                            list.Add(new EmployeeChoice(id,
                                UserAccountRules.EmployeeLabel(id, ReadText(r, "first_name"), ReadText(r, "last_name"))));
                        }
                    }
                }
            }
            return list;
        }

        public static int Create(string username, string password, string role, string employeeId, bool isActive)
        {
            RequireAdmin();

            string name = (username ?? "").Trim();
            string problem = UserAccountRules.ValidateUsername(name)
                             ?? UserAccountRules.ValidatePassword(password, password);
            if (problem != null) throw new InvalidOperationException(problem);

            string canonicalRole = UserAccountRules.NormalizeRole(role);
            if (canonicalRole == null) throw new InvalidOperationException("Choose a role.");
            string employee = UserAccountRules.NormalizeEmployeeId(employeeId);

            int newId;
            try
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        EnsureUsernameFree(conn, tx, name, 0);
                        EnsureEmployeeUsable(conn, tx, employee, 0, null);

                        const string sql = @"
                            INSERT INTO system_users
                                (employee_id, username, password, user_role, is_active, created_at, updated_at)
                            VALUES
                                (@eid, @uname, @pwd, @role, @active, NOW(), NOW());
                            SELECT LAST_INSERT_ID();";
                        using (var cmd = new MySqlCommand(sql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@eid", employee == null ? (object)DBNull.Value : employee);
                            cmd.Parameters.AddWithValue("@uname", name);
                            cmd.Parameters.AddWithValue("@pwd", PasswordHasher.Hash(password));
                            cmd.Parameters.AddWithValue("@role", canonicalRole);
                            cmd.Parameters.AddWithValue("@active", isActive ? 1 : 0);
                            newId = Convert.ToInt32(cmd.ExecuteScalar());
                        }
                        tx.Commit();
                    }
                }
            }
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                throw new InvalidOperationException("That username or employee already has an account.");
            }

            DatabaseHelper.LogActivity("User Created",
                $"Created account '{name}' (user {newId}) with role {canonicalRole}, " +
                $"{(isActive ? "active" : "inactive")}, employee {employee ?? "not linked"}.");
            return newId;
        }

        public static bool Update(int userId, string username, string role, string employeeId, bool isActive)
        {
            RequireAdmin();

            string name = (username ?? "").Trim();

            string canonicalRole = UserAccountRules.NormalizeRole(role);
            if (canonicalRole == null) throw new InvalidOperationException("Choose a role.");
            string employee = UserAccountRules.NormalizeEmployeeId(employeeId);

            UserAccountRow before;
            UserAccountChanges changes;
            try
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                    using (var tx = conn.BeginTransaction())
                    {
                        before = LoadUser(conn, tx, userId, true);
                        if (before == null)
                            throw new InvalidOperationException("That account no longer exists.");

                        changes = UserAccountRules.Compare(before, new UserAccountEdit
                        {
                            Username = name,
                            Role = canonicalRole,
                            EmployeeId = employee,
                            IsActive = isActive
                        });
                        if (!changes.Any)
                        {
                            tx.Rollback();
                            return false;
                        }

                        if (changes.UsernameChanged)
                        {
                            string nameProblem = UserAccountRules.ValidateUsername(name);
                            if (nameProblem != null) throw new InvalidOperationException(nameProblem);
                        }

                        int activeAdmins = CountActiveAdmins(conn, tx);
                        string blocked = UserAccountRules.CheckChange(before, canonicalRole, isActive,
                                                                      DatabaseHelper.CurrentUserId, activeAdmins);
                        if (blocked != null) throw new InvalidOperationException(blocked);

                        if (changes.UsernameChanged) EnsureUsernameFree(conn, tx, name, userId);
                        if (changes.EmployeeChanged) EnsureEmployeeUsable(conn, tx, employee, userId, before.EmployeeId);

                        const string sql = @"
                            UPDATE system_users
                            SET    username   = @uname,
                                   user_role  = @role,
                                   employee_id = @eid,
                                   is_active  = @active,
                                   updated_at = NOW()
                            WHERE  user_id = @id";
                        using (var cmd = new MySqlCommand(sql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@uname", name);
                            cmd.Parameters.AddWithValue("@role", canonicalRole);
                            cmd.Parameters.AddWithValue("@eid", employee == null ? (object)DBNull.Value : employee);
                            cmd.Parameters.AddWithValue("@active", isActive ? 1 : 0);
                            cmd.Parameters.AddWithValue("@id", userId);
                            cmd.ExecuteNonQuery();
                        }
                        tx.Commit();
                    }
                }
            }
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                throw new InvalidOperationException("That username or employee already has an account.");
            }

            if (changes.UsernameChanged || changes.EmployeeChanged)
                DatabaseHelper.LogActivity("User Updated",
                    $"Updated account '{before.Username}' (user {userId}): " +
                    $"username '{before.Username}' -> '{name}', " +
                    $"employee {before.EmployeeId ?? "not linked"} -> {employee ?? "not linked"}.");
            if (changes.RoleChanged)
                DatabaseHelper.LogActivity("User Role Changed",
                    $"Changed role of '{name}' (user {userId}) from {before.Role} to {canonicalRole}.");
            if (changes.ActiveChanged)
                DatabaseHelper.LogActivity(isActive ? "User Activated" : "User Deactivated",
                    $"{(isActive ? "Activated" : "Deactivated")} account '{name}' (user {userId}).");
            return true;
        }

        public static bool SetActive(int userId, bool isActive)
        {
            RequireAdmin();
            UserAccountRow current;
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                current = LoadUser(conn, null, userId, false);
            }
            if (current == null) throw new InvalidOperationException("That account no longer exists.");
            return Update(userId, current.Username, current.Role, current.EmployeeId, isActive);
        }

        public static void ResetPassword(int userId, string newPassword)
        {
            RequireAdmin();

            string problem = UserAccountRules.ValidatePassword(newPassword, newPassword);
            if (problem != null) throw new InvalidOperationException(problem);

            string username;
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                UserAccountRow target = LoadUser(conn, null, userId, false);
                if (target == null) throw new InvalidOperationException("That account no longer exists.");
                username = target.Username;

                const string sql = "UPDATE system_users SET password = @pwd, updated_at = NOW() WHERE user_id = @id";
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@pwd", PasswordHasher.Hash(newPassword));
                    cmd.Parameters.AddWithValue("@id", userId);
                    cmd.ExecuteNonQuery();
                }
            }

            DatabaseHelper.LogActivity("User Password Reset",
                $"Reset the password of '{username}' (user {userId}).");
        }

        private static UserAccountRow LoadUser(MySqlConnection conn, MySqlTransaction tx, int userId, bool forUpdate)
        {
            string sql = "SELECT user_id, employee_id, username, user_role, is_active FROM system_users WHERE user_id = @id"
                         + (forUpdate ? " FOR UPDATE" : "");
            using (var cmd = new MySqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@id", userId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new UserAccountRow
                    {
                        UserId = Convert.ToInt32(r.GetValue(r.GetOrdinal("user_id"))),
                        EmployeeId = ReadText(r, "employee_id"),
                        Username = ReadText(r, "username") ?? "",
                        Role = ReadText(r, "user_role") ?? "",
                        IsActive = ReadBool(r, "is_active")
                    };
                }
            }
        }

        private static int CountActiveAdmins(MySqlConnection conn, MySqlTransaction tx)
        {
            const string sql = "SELECT user_id FROM system_users WHERE user_role = 'Admin' AND is_active = 1 FOR UPDATE";
            int count = 0;
            using (var cmd = new MySqlCommand(sql, conn, tx))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) count++;
            }
            return count;
        }

        private static void EnsureUsernameFree(MySqlConnection conn, MySqlTransaction tx, string username, int exceptUserId)
        {
            const string sql = "SELECT COUNT(*) FROM system_users WHERE username = @uname AND user_id <> @id";
            using (var cmd = new MySqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@uname", username);
                cmd.Parameters.AddWithValue("@id", exceptUserId);
                if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
                    throw new InvalidOperationException("That username is already taken.");
            }
        }

        private static void EnsureEmployeeUsable(MySqlConnection conn, MySqlTransaction tx, string employeeId,
                                                 int exceptUserId, string currentEmployeeId)
        {
            if (employeeId == null) return;

            bool isActive;
            using (var cmd = new MySqlCommand("SELECT is_active FROM employee_infos WHERE employee_id = @eid", conn, tx))
            {
                cmd.Parameters.AddWithValue("@eid", employeeId);
                object value = cmd.ExecuteScalar();
                if (value == null || value == DBNull.Value)
                    throw new InvalidOperationException("The selected employee no longer exists.");
                isActive = Convert.ToBoolean(value);
            }

            bool unchanged = string.Equals(employeeId, UserAccountRules.NormalizeEmployeeId(currentEmployeeId),
                                           StringComparison.Ordinal);
            if (!isActive && !unchanged)
                throw new InvalidOperationException("The selected employee is not active.");

            const string sql = "SELECT COUNT(*) FROM system_users WHERE employee_id = @eid AND user_id <> @id";
            using (var cmd = new MySqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@eid", employeeId);
                cmd.Parameters.AddWithValue("@id", exceptUserId);
                if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
                    throw new InvalidOperationException("That employee already has an account.");
            }
        }

        private static string ReadText(MySqlDataReader r, string column)
        {
            object value = r.GetValue(r.GetOrdinal(column));
            if (value == null || value == DBNull.Value) return null;
            byte[] bytes = value as byte[];
            return bytes != null ? Encoding.UTF8.GetString(bytes) : Convert.ToString(value);
        }

        private static bool ReadBool(MySqlDataReader r, string column)
        {
            object value = r.GetValue(r.GetOrdinal(column));
            return value != null && value != DBNull.Value && Convert.ToBoolean(value);
        }
    }
}
