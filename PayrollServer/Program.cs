using System;
using PayrollServer.Database;
using PayrollServer.Logic;
using PayrollServer.Network;

namespace PayrollServer
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== СЕРВЕР СИСТЕМЫ НАЧИСЛЕНИЯ ЗАРПЛАТЫ ПОЛЕСГУ ===");

            // Строка подключения и время сборки печатаются при старте: если на
            // компьютере остался запущенным старый сервер (или собранная ранее
            // копия), клиент подключается к нему, и правки в базе не действуют.
            Console.WriteLine("[СЕРВЕР] База: " + DbConnection.Describe());
            Console.WriteLine("[СЕРВЕР] Порт: 8888, PID: " + System.Diagnostics.Process.GetCurrentProcess().Id);
            Console.WriteLine("[СЕРВЕР] Сборка: " + System.IO.File.GetLastWriteTime(
                System.Reflection.Assembly.GetExecutingAssembly().Location).ToString("dd.MM.yyyy HH:mm"));
            Console.WriteLine("[СЕРВЕР] Журнал входов: " + System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "login.log"));

            if (DbConnection.GetInstance().TestConnection())
            {
                Console.WriteLine("[УСПЕХ] Подключение к БД установлено.");

                // Без учётной записи вход в систему невозможен, а создать её из
                // интерфейса некому (раздел «Пользователи» — только для администратора).
                AccountSeeder.EnsureSeedAccounts();
            }
            else
            {
                Console.WriteLine("[ОШИБКА] Нет подключения к БД. Проверьте строку подключения");
                Console.WriteLine("         в PayrollServer/Database/DbConnection.cs");
                Console.WriteLine("         и выполните Database/SeedAccounts.sql");
            }

            TcpServer server = new TcpServer();
            server.Start(8888); // Запускаем сервер
        }
    }
}