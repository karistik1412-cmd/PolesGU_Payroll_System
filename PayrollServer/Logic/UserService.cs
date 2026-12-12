using System;
using System.Data;
using System.Data.SqlClient;
using PayrollServer.Database;

namespace PayrollServer.Logic
{
    public class UserService
    {
        public DataTable GetUsers()
        {
            // Старые учётные записи с ролью «Сотрудник» переводим на «Экономист»:
            // учётные записи нужны для работы с расчётами (бухгалтер считает,
            // экономист подводит итоги), роли «Сотрудник» в системе больше нет.
            MigrateEmployeeRole();

            DataTable dt = new DataTable();
            using (var conn = DbConnection.GetInstance().GetConnection())
            {
                conn.Open();
                string query = @"SELECT u.UserID, u.Login AS [Логин], r.RoleName AS [Роль]
                                 FROM Users u
                                 JOIN Roles r ON u.RoleID = r.RoleID
                                 ORDER BY u.UserID";
                using (var adapter = new SqlDataAdapter(query, conn))
                {
                    adapter.Fill(dt);
                }
            }
            return dt;
        }

        // Однократное приведение старых ролей к актуальному списку
        private void MigrateEmployeeRole()
        {
            try
            {
                using (var conn = DbConnection.GetInstance().GetConnection())
                {
                    conn.Open();

                    int economistId;
                    using (var find = new SqlCommand("SELECT RoleID FROM Roles WHERE RoleName = N'Экономист'", conn))
                    {
                        object value = find.ExecuteScalar();
                        if (value == null || value == DBNull.Value) return;
                        economistId = Convert.ToInt32(value);
                    }

                    // В SQL Server нельзя писать SET u.RoleID при псевдониме:
                    // столбец указывается без префикса, иначе — синтаксическая
                    // ошибка, которую глушил catch и миграция не срабатывала.
                    string sql = @"UPDATE u SET RoleID = @newRole
                                   FROM Users u
                                   JOIN Roles r ON u.RoleID = r.RoleID
                                   WHERE r.RoleName = N'Сотрудник'";
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@newRole", economistId);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception)
            {
                // Миграция не должна мешать открытию списка пользователей
            }
        }

        public bool AddUser(string login, string password, int roleId)
        {
            using (var conn = DbConnection.GetInstance().GetConnection())
            {
                conn.Open();
                string query = "INSERT INTO Users (Login, PasswordHash, RoleID) VALUES (@l, @p, @r)";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@l", login);
                    cmd.Parameters.AddWithValue("@p", SecurityHelper.ComputeHash(password));
                    cmd.Parameters.AddWithValue("@r", roleId);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public bool DeleteUser(int userId, int currentUserId = -1)
        {
            // Запрет удаления собственной учётной записи администратора
            if (currentUserId > 0 && userId == currentUserId)
            {
                throw new InvalidOperationException(
                    "Вы не можете удалить собственную учётную запись, под которой выполнен вход.");
            }

            using (var conn = DbConnection.GetInstance().GetConnection())
            {
                conn.Open();

                // Проверяем, не является ли удаляемый пользователь единственным администратором
                string roleQuery = @"SELECT r.RoleName
                                     FROM Users u
                                     JOIN Roles r ON u.RoleID = r.RoleID
                                     WHERE u.UserID = @id";
                string targetRole = null;
                using (var roleCmd = new SqlCommand(roleQuery, conn))
                {
                    roleCmd.Parameters.AddWithValue("@id", userId);
                    object r = roleCmd.ExecuteScalar();
                    if (r != null && r != DBNull.Value) targetRole = r.ToString();
                }

                if (string.Equals(targetRole, "Администратор", StringComparison.OrdinalIgnoreCase))
                {
                    string countAdminsSql = @"SELECT COUNT(*)
                                              FROM Users u
                                              JOIN Roles r ON u.RoleID = r.RoleID
                                              WHERE r.RoleName = N'Администратор'";
                    using (var cntCmd = new SqlCommand(countAdminsSql, conn))
                    {
                        int adminCount = Convert.ToInt32(cntCmd.ExecuteScalar());
                        if (adminCount <= 1)
                        {
                            throw new InvalidOperationException(
                                "Нельзя удалить единственного администратора системы.");
                        }
                    }
                }

                // Снимаем привязку у сотрудников на случай, если в БД нет ON DELETE SET NULL
                using (var unlinkCmd = new SqlCommand("UPDATE Employees SET UserID = NULL WHERE UserID = @id", conn))
                {
                    unlinkCmd.Parameters.AddWithValue("@id", userId);
                    unlinkCmd.ExecuteNonQuery();
                }

                using (var cmd = new SqlCommand("DELETE FROM Users WHERE UserID = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", userId);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }
    }
}
