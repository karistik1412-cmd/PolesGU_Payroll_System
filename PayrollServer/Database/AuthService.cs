using System;
using System.Data.SqlClient;
using PayrollServer.Database;

namespace PayrollServer.Logic
{
    public class AuthService
    {
        // Возвращает строку "Роль|UserID|Логин" при успешном входе, иначе null
        public string Authenticate(string login, string password)
        {
            string passwordHash = SecurityHelper.ComputeHash(password);

            using (var conn = DbConnection.GetInstance().GetConnection())
            {
                conn.Open();
                string query = @"SELECT u.UserID, u.Login, r.RoleName
                                 FROM Users u
                                 JOIN Roles r ON u.RoleID = r.RoleID
                                 WHERE u.Login = @login AND u.PasswordHash = @pass";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@login", login);
                    cmd.Parameters.AddWithValue("@pass", passwordHash);

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            int userId = Convert.ToInt32(reader["UserID"]);
                            string dbLogin = reader["Login"].ToString();
                            string roleName = reader["RoleName"].ToString();
                            return $"{roleName}|{userId}|{dbLogin}";
                        }
                    }
                }
            }

            // Причина отказа пишется в консоль сервера: иначе «Неверный логин
            // или пароль» одинаково выглядит при опечатке в пароле, при
            // лишнем пробеле в логине и при потерянной роли, и найти причину
            // можно только вручную в базе.
            ExplainFailure(login, passwordHash);
            return null;
        }

        private void ExplainFailure(string login, string passwordHash)
        {
            try
            {
                using (var conn = DbConnection.GetInstance().GetConnection())
                {
                    conn.Open();

                    string byLogin = @"SELECT u.UserID, u.PasswordHash, u.RoleID, r.RoleName
                                       FROM Users u
                                       LEFT JOIN Roles r ON u.RoleID = r.RoleID
                                       WHERE u.Login = @login";
                    using (var cmd = new SqlCommand(byLogin, conn))
                    {
                        cmd.Parameters.AddWithValue("@login", login);
                        using (var reader = cmd.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                Console.WriteLine("[ВХОД] Отказ: логина «" + login + "» нет в таблице Users.");
                                reader.Close();
                                PrintKnownLogins(conn);
                                return;
                            }

                            string dbHash = reader["PasswordHash"] == DBNull.Value
                                ? string.Empty
                                : reader["PasswordHash"].ToString().Trim();
                            string role = reader["RoleName"] == DBNull.Value ? null : reader["RoleName"].ToString();
                            reader.Close();

                            bool hashMatches = string.Equals(dbHash, passwordHash, StringComparison.OrdinalIgnoreCase);
                            Console.WriteLine("[ВХОД] Логин «" + login + "» найден.");
                            Console.WriteLine("[ВХОД]   пароль: " + (hashMatches ? "верный" : "НЕ совпадает"));
                            Console.WriteLine("[ВХОД]   роль:   " + (role ?? "не найдена (RoleID указывает в пустоту)"));

                            if (hashMatches && role == null)
                                Console.WriteLine("[ВХОД]   причина отказа: у записи нет роли — выполните Database/Восстановление-доступа.sql");
                            else if (!hashMatches)
                                Console.WriteLine("[ВХОД]   причина отказа: другой пароль — сбросьте его скриптом Database/Восстановление-доступа.sql");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Диагностика не должна мешать ответу клиенту
                Console.WriteLine("[ВХОД] Диагностика недоступна: " + ex.Message);
            }
        }

        private static void PrintKnownLogins(SqlConnection conn)
        {
            try
            {
                using (var cmd = new SqlCommand("SELECT Login FROM Users ORDER BY UserID", conn))
                using (var reader = cmd.ExecuteReader())
                {
                    var list = new System.Text.StringBuilder();
                    while (reader.Read()) list.Append("«").Append(reader.GetString(0)).Append("» ");
                    Console.WriteLine("[ВХОД]   в базе есть логины: " + (list.Length == 0 ? "нет ни одного" : list.ToString()));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ВХОД]   список логинов получить не удалось: " + ex.Message);
            }
        }
    }
}
