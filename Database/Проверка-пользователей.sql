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
        CASE WHEN u.PasswordHash = LOWER(CONVERT(varchar(64),
                  HASHBYTES('SHA2_256', N'admin123'), 2))
             THEN N'пароль admin123' ELSE N'пароль другой' END AS Пароль
FROM    dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
ORDER BY u.UserID;
GO
