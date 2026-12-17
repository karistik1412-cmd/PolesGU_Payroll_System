-- ============================================================
--  Приведение ролей к актуальному списку
--  База: PolesGU_Payroll.  Выполнить один раз в SSMS.
--
--  Роль «Сотрудник» упразднена: учётные записи нужны для работы
--  с расчётами (бухгалтер считает, экономист подводит итоги).
--  Скрипт переводит все старые записи на «Экономист».
-- ============================================================

USE PolesGU_Payroll;
GO

-- 1. Проверить, что нужно исправить (ничего не меняет)
SELECT  u.UserID,
        u.Login,
        r.RoleID,
        r.RoleName
FROM    dbo.Users u
JOIN    dbo.Roles r ON u.RoleID = r.RoleID
ORDER BY u.UserID;
GO

-- 2. Перевести пользователей с ролью «Сотрудник» на «Экономист»
UPDATE  u
SET     u.RoleID = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE RoleName = N'Экономист')
FROM    dbo.Users u
JOIN    dbo.Roles r ON u.RoleID = r.RoleID
WHERE   r.RoleName = N'Сотрудник';
GO

-- 3. Контроль: результат после правки
SELECT  u.UserID,
        u.Login,
        r.RoleName
FROM    dbo.Users u
JOIN    dbo.Roles r ON u.RoleID = r.RoleID
ORDER BY u.UserID;
GO

-- 4. Необязательно: удалить саму запись роли, если на неё никто не ссылается.
--    Если строка ещё используется — запрос ничего не удалит (ошибки не будет).
DELETE FROM dbo.Roles
WHERE   RoleName = N'Сотрудник'
  AND   NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.RoleID = dbo.Roles.RoleID);
GO
