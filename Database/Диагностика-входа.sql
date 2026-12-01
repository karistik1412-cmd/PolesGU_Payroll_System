-- ============================================================
--  Диагностика входа в систему. База: PolesGU_Payroll
--  Выполнить в SSMS и посмотреть результаты по шагам.
-- ============================================================
USE PolesGU_Payroll;
GO

-- 1. Какие учётные записи вообще есть и с какими ролями
SELECT  u.UserID,
        u.Login,
        u.RoleID,
        r.RoleName,
        LEN(u.Login)        AS ДлинаЛогина,
        LEN(u.PasswordHash) AS ДлинаХеша
FROM    dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
ORDER BY u.UserID;
GO

-- 2. Есть ли логин, который отличается только пробелом или регистром:
--    «admin» и «admin » в SQL Server — РАЗНЫЕ логины, но выглядят одинаково
SELECT  u.UserID,
        '[' + u.Login + ']' AS ЛогинВСкобках,
        LEN(u.Login)        AS Длина,
        DATALENGTH(u.Login) AS Байт
FROM    dbo.Users u
WHERE   u.Login <> LTRIM(RTRIM(u.Login))     -- пробелы по краям
   OR   u.Login COLLATE Latin1_General_CS_AS <> LOWER(u.Login) -- заглавные буквы
GO

-- 3. Учётки, у которых роль потерялась (RoleID ссылается в пустоту).
--    Такая запись НЕ пройдёт проверку пароля: JOIN Roles не найдёт строку,
--    и программа скажет «Неверный логин или пароль», хотя пароль верный.
SELECT  u.UserID, u.Login, u.RoleID, 'роль не найдена' AS Проблема
FROM    dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
WHERE   r.RoleID IS NULL;
GO

-- 4. Сколько администраторов (последнего удалять нельзя)
SELECT COUNT(*) AS Администраторов
FROM   dbo.Users u
JOIN   dbo.Roles r ON u.RoleID = r.RoleID
WHERE  r.RoleName = N'Администратор';
GO

-- 5. Проверка пароля admin123 для логина admin.
--    Если «Совпадает» = 1, а вход не работает — проблема не в пароле.
SELECT  u.Login,
        CASE WHEN u.PasswordHash = LOWER(CONVERT(varchar(64),
                 HASHBYTES('SHA2_256', N'admin123'), 2))
             THEN 1 ELSE 0 END AS [Совпадает]
FROM    dbo.Users u
WHERE   u.Login = N'admin';
GO
