-- ============================================================
--  Восстановление доступа администратора. База: PolesGU_Payroll
--  Выполнить в SSMS, затем перезапустить сервер и войти: admin / admin123
-- ============================================================
USE PolesGU_Payroll;
GO

-- 1. Убедиться, что роли на месте (иначе вход невозможен при любом пароле)
SET IDENTITY_INSERT dbo.Roles ON;
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleID = 1)
    INSERT INTO dbo.Roles (RoleID, RoleName) VALUES (1, N'Администратор');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleID = 2)
    INSERT INTO dbo.Roles (RoleID, RoleName) VALUES (2, N'Бухгалтер');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleID = 3)
    INSERT INTO dbo.Roles (RoleID, RoleName) VALUES (3, N'Экономист');
SET IDENTITY_INSERT dbo.Roles OFF;
GO

-- 2. Починить записи с потерянной ролью
UPDATE u SET RoleID = 1
FROM   dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID
WHERE  r.RoleID IS NULL;
GO

-- 3. Вернуть пароль администратора к admin123 (логин — без пробелов, в нижнем регистре)
UPDATE dbo.Users
SET    Login = LTRIM(RTRIM(LOWER(Login))),
       PasswordHash = LOWER(CONVERT(varchar(64), HASHBYTES('SHA2_256', N'admin123'), 2)),
       RoleID = 1
WHERE  LTRIM(RTRIM(LOWER(Login))) = N'admin';
GO

-- 4. Если логина admin нет вообще — создать
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE LTRIM(RTRIM(LOWER(Login))) = N'admin')
BEGIN
    INSERT INTO dbo.Users (Login, PasswordHash, RoleID)
    VALUES (N'admin', LOWER(CONVERT(varchar(64), HASHBYTES('SHA2_256', N'admin123'), 2)), 1);
END
GO

-- 5. Контроль
SELECT u.UserID, u.Login, r.RoleName,
       CASE WHEN u.PasswordHash = LOWER(CONVERT(varchar(64),
                 HASHBYTES('SHA2_256', N'admin123'), 2)) THEN 'пароль admin123' ELSE 'другой пароль' END AS Пароль
FROM   dbo.Users u
LEFT JOIN dbo.Roles r ON u.RoleID = r.RoleID;
GO
