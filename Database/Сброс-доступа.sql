-- ============================================================
--  ВОССТАНОВЛЕНИЕ ДОСТУПА. База: PolesGU_Payroll
--  Запуск: открыть файл, Ctrl+A, F5. Один блок, без GO.
--
--  ВАЖНО про кодировку:
--  приложение считает SHA-256 от пароля в UTF-8, а HASHBYTES в SQL Server
--  для N'...' считает его в UTF-16 — хеши получаются РАЗНЫЕ, и вход не
--  работает, хотя проверка «пароль совпадает» показывает «да».
--  Поэтому хеши в этом файле записаны константами (UTF-8), а не считаются
--  через HASHBYTES. Пароли: admin/admin123, buh/buh12345, ekonom/ekonom123.
-- ============================================================
USE PolesGU_Payroll;

-- 1. Роли на месте
INSERT INTO dbo.Roles (RoleName)
SELECT v.RoleName
FROM (VALUES (N'Администратор'), (N'Бухгалтер'), (N'Экономист')) AS v(RoleName)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Roles r WHERE r.RoleName = v.RoleName);

-- 2. Записи с потерянной ролью -> администратор
UPDATE u
SET    RoleID = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Администратор')
FROM   dbo.Users u
WHERE  NOT EXISTS (SELECT 1 FROM dbo.Roles r WHERE r.RoleID = u.RoleID);

-- 3. Администратор: логин admin, пароль admin123 (хеш UTF-8)
UPDATE dbo.Users
SET    Login        = N'admin',
       PasswordHash = '240be518fabd2724ddb6f04eeb1da5967448d7e831c08c8fa822809f74c720a9',
       RoleID       = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Администратор')
WHERE  LTRIM(RTRIM(LOWER(Login))) = N'admin';

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE LTRIM(RTRIM(LOWER(Login))) = N'admin')
    INSERT INTO dbo.Users (Login, PasswordHash, RoleID)
    VALUES (N'admin',
            '240be518fabd2724ddb6f04eeb1da5967448d7e831c08c8fa822809f74c720a9',
            (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Администратор'));

-- 4. Бухгалтер и экономист (создаются, только если таких логинов ещё нет)
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE LTRIM(RTRIM(LOWER(Login))) = N'buh')
    INSERT INTO dbo.Users (Login, PasswordHash, RoleID)
    VALUES (N'buh',
            '65ac7d3cc990613dcf471a6527879c437228978e71c683af353a16e78f8313c4',
            (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Бухгалтер'));

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE LTRIM(RTRIM(LOWER(Login))) = N'ekonom')
    INSERT INTO dbo.Users (Login, PasswordHash, RoleID)
    VALUES (N'ekonom',
            '017db407dc5fd5f853fe3b706f199c007f212f0ca7f135653f2b88aef24c9a5a',
            (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Экономист'));

-- 5. Контроль: у admin должно быть 240be518fabd2724...
SELECT  u.UserID,
        u.Login,
        r.RoleName,
        LEFT(u.PasswordHash, 16) AS НачалоХеша,
        CASE WHEN LEFT(u.PasswordHash, 16) = '240be518fabd2724' THEN N'admin123 — войдёт'
             WHEN LEFT(u.PasswordHash, 16) = '65ac7d3cc990613d' THEN N'buh12345'
             WHEN LEFT(u.PasswordHash, 16) = '017db407dc5fd5f8' THEN N'ekonom123'
             ELSE N'пароль задан вручную' END AS Пароль
FROM    dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
ORDER BY u.UserID;
