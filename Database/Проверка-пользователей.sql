-- ============================================================
--  Одна проверка: какие учётные записи есть и в каком они виде
--  Запуск: Ctrl+A, затем F5. Запрос начинается со слова SELECT.
-- ============================================================
USE PolesGU_Payroll;
GO

SELECT  u.UserID,
        u.Login,
        u.RoleID,
        ISNULL(r.RoleName, N'РОЛЬ НЕ НАЙДЕНА') AS RoleName,
        CASE WHEN u.Login <> LTRIM(RTRIM(u.Login)) THEN N'есть пробелы'
             WHEN u.Login COLLATE Latin1_General_CS_AS <> LOWER(u.Login) THEN N'есть заглавные'
             ELSE N'ok' END AS ЛогинВПорядке,
        CASE WHEN u.PasswordHash = '240be518fabd2724ddb6f04eeb1da5967448d7e831c08c8fa822809f74c720a9'
             THEN N'пароль admin123' ELSE N'пароль другой' END AS Пароль
FROM    dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
ORDER BY u.UserID;
GO
