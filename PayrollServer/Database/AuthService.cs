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
            // Логин приходит от пользователя: в поле он мог набрать его с пробелом
            // или заглавными буквами. В SQL Server «admin» и «admin » — разные
            // значения, поэтому сравнение идёт и по точному значению, и по
            // приведённому к нижнему регистру без пробелов по краям.
            string loginKey = (login ?? string.Empty).Trim().ToLowerInvariant();
            string passwordHash = SecurityHelper.ComputeHash(password ?? string.Empty);

            Log("попытка входа, логин «" + login + "», свёрнутый ключ «" + loginKey + "»");

            using (var conn = DbConnection.GetInstance().GetConnection())
            {
                conn.Open();

                // Пароль сверяется в коде, а не в WHERE: так отказ можно объяснить
                // точно (нет логина / другой пароль / нет роли), а не гадать по
                // пустому результату запроса.
                string query = @"SELECT TOP 1 u.UserID, u.Login, u.PasswordHash,
                                        u.RoleID, r.RoleName
                                 FROM Users u
                                 LEFT JOIN Roles r ON u.RoleID = r.RoleID
                                 WHERE LTRIM(RTRIM(LOWER(u.Login))) = @key
                                 ORDER BY u.UserID";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@key", loginKey);

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            reader.Close();
                            Log("ОТКАЗ: логина «" + login + "» нет в таблице Users.");
                            PrintKnownLogins(conn);
                            return null;
                        }

                        int userId = Convert.ToInt32(reader["UserID"]);
                        string dbLogin = reader["Login"] == DBNull.Value ? string.Empty : reader["Login"].ToString();
                        string dbHash = reader["PasswordHash"] == DBNull.Value
                            ? string.Empty
                            : reader["PasswordHash"].ToString().Trim();
                        string roleName = reader["RoleName"] == DBNull.Value
                            ? null
                            : reader["RoleName"].ToString();
                        reader.Close();

                        if (!string.Equals(dbHash, passwordHash, StringComparison.OrdinalIgnoreCase))
                        {
                            Log("ОТКАЗ: логин «" + dbLogin + "» найден, но пароль не совпадает.");
                            Log("       в базе хеш: " + (dbHash.Length > 16 ? dbHash.Substring(0, 16) + "…" : dbHash));
                            Log("       введён хеш: " + (passwordHash.Length > 16 ? passwordHash.Substring(0, 16) + "…" : passwordHash));
                            string hint = HintForHash(dbHash);
                            if (hint != null) Log("       " + hint);
                            Log("       смените пароль скриптом Database/Сброс-доступа.sql");
                            return null;
                        }

                        if (string.IsNullOrEmpty(roleName))
                        {
                            Log("ОТКАЗ: у логина «" + dbLogin + "» нет роли (RoleID указывает в пустоту).");
                            Log("       исправьте скриптом Database/Сброс-доступа.sql");
                            return null;
                        }

                        Log("успешный вход: «" + dbLogin + "», роль «" + roleName + "»");
                        return roleName + "|" + userId + "|" + dbLogin;
                    }
                }
            }

            return null;
        }

        // Частая причина расхождения: хеш в базе посчитан не в UTF-8. Приложение
        // считает SHA-256 от UTF-8, а HASHBYTES('SHA2_256', N'...') в SQL Server —
        // от UTF-16, и хеши не совпадают при верном пароле. По началу хеша можно
        // узнать пароль, который заложили скриптом.
        private static string HintForHash(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return null;
            string head = hash.Length > 16 ? hash.Substring(0, 16).ToLowerInvariant() : hash.ToLowerInvariant();

            if (head == "9d39dd891b174041")
                return "в базе хеш UTF-16 от «admin123» (так считает HASHBYTES с N'...') — приложению нужен UTF-8";
            if (head == "240be518fabd2724") return "в базе хеш UTF-8 от «admin123» — пароль должен подходить";
            if (head == "65ac7d3cc990613d") return "в базе хеш «buh12345»";
            if (head == "017db407dc5fd5f8") return "в базе хеш «ekonom123»";
            return null;
        }

        // Сообщения пишутся и в консоль сервера, и в файл: при запуске из Visual
        // Studio консоль видна, но её легко закрыть, а файл остаётся.
        private static void Log(string message)
        {
            string line = "[ВХОД] " + message;
            Console.WriteLine(line);

            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "login.log"),
                    DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + "  " + message + Environment.NewLine);
            }
            catch
            {
                // Журнал вспомогательный: если писать некуда, работаем дальше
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
                    Log("  в базе есть логины: " + (list.Length == 0 ? "нет ни одного" : list.ToString()));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ВХОД]   список логинов получить не удалось: " + ex.Message);
            }
        }
    }
}
