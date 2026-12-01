-- ============================================================
--  ВОССТАНОВЛЕНИЕ ДОСТУПА. База: PolesGU_Payroll
--  Запуск: открыть файл, Ctrl+A, F5. Один блок, GO нет.
--  После запуска: перезапустить сервер и войти  admin / admin123
-- ============================================================
USE PolesGU_Payroll;

-- 1. Роли на месте (если чего-то не хватает — добавляем по имени)
INSERT INTO dbo.Roles (RoleName)
SELECT v.RoleName
FROM (VALUES (N'Администратор'), (N'Бухгалтер'), (N'Экономист')) AS v(RoleName)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Roles r WHERE r.RoleName = v.RoleName);

-- 2. Записи, у которых роль потеряна, — делаем администраторами
UPDATE u
SET    RoleID = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Администратор')
FROM   dbo.Users u
WHERE  NOT EXISTS (SELECT 1 FROM dbo.Roles r WHERE r.RoleID = u.RoleID);

-- 3. Логин admin приводим в порядок и ставим пароль admin123
UPDATE dbo.Users
SET    Login        = N'admin',
       PasswordHash = LOWER(CONVERT(varchar(64), HASHBYTES('SHA2_256', N'admin123'), 2)),
       RoleID       = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Администратор')
WHERE  LTRIM(RTRIM(LOWER(Login))) = N'admin';

-- 4. Если admin вообще нет — создаём
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE LTRIM(RTRIM(LOWER(Login))) = N'admin')
    INSERT INTO dbo.Users (Login, PasswordHash, RoleID)
    VALUES (N'admin',
            LOWER(CONVERT(varchar(64), HASHBYTES('SHA2_256', N'admin123'), 2)),
            (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Администратор'));

-- 5. Результат: должно быть admin / Администратор / да
SELECT  u.UserID,
        u.Login,
        r.RoleName,
        CASE WHEN u.PasswordHash = LOWER(CONVERT(varchar(64),
                  HASHBYTES('SHA2_256', N'admin123'), 2))
             THEN N'да' ELSE N'нет' END AS ПарольAdmin123
FROM    dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
ORDER BY u.UserID;
