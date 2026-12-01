-- ============================================================
--  Диагностика входа в систему. База: PolesGU_Payroll
--
--  КАК ЗАПУСКАТЬ: откройте файл целиком, выделите ВСЁ
--  (Ctrl+A) и нажмите F5. Каждый блок кончается словом GO —
--  SSMS выполняет блоки по очереди и показывает несколько
--  таблиц результатов: шаг 1, шаг 2 и так далее.
--
--  Если скопировать только часть блока (например, строки с
--  FROM), SSMS выдаст «Неправильный синтаксис около ключевого
--  слова 'FROM'»: запрос обязан начинаться со слова SELECT.
-- ============================================================
USE PolesGU_Payroll;
GO

-- ---------- ШАГ 1. Какие учётные записи есть ----------------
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

-- ---------- ШАГ 2. Логины с пробелами или заглавными --------
SELECT  u.UserID,
        '[' + u.Login + ']' AS ЛогинВСкобках,
        LEN(u.Login)        AS Длина,
        DATALENGTH(u.Login) AS Байт
FROM    dbo.Users u
WHERE   u.Login <> LTRIM(RTRIM(u.Login))
   OR   u.Login COLLATE Latin1_General_CS_AS <> LOWER(u.Login);
GO

-- ---------- ШАГ 3. Записи с потерянной ролью ----------------
-- Такая запись не проходит проверку пароля: JOIN Roles не
-- находит строку, и программа пишет «Неверный логин или пароль»,
-- хотя пароль верный. Если шаг вернул строки — выполните
-- Database/Восстановление-доступа.sql
SELECT  u.UserID,
        u.Login,
        u.RoleID,
        'роль не найдена' AS Проблема
FROM    dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
WHERE   r.RoleID IS NULL;
GO

-- ---------- ШАГ 4. Совпадает ли пароль admin123 -------------
SELECT  u.Login,
        r.RoleName,
        CASE WHEN u.PasswordHash = LOWER(CONVERT(varchar(64),
                 HASHBYTES('SHA2_256', N'admin123'), 2))
             THEN N'да, пароль admin123'
             ELSE N'нет, пароль другой' END AS ПарольСовпадает
FROM    dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
WHERE   u.Login = N'admin';
GO

-- ---------- ШАГ 5. Сколько администраторов -----------------
SELECT COUNT(*) AS Администраторов
FROM   dbo.Users u
JOIN   dbo.Roles r ON u.RoleID = r.RoleID
WHERE  r.RoleName = N'Администратор';
GO
