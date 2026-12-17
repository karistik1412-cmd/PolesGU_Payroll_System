-- ============================================================
--  Проверка структуры базы PolesGU_Payroll
--  Запускать в SSMS целиком (F5). Если где-то ошибка — присылайте
--  скриншот, по нему сразу видно, чего не хватает.
-- ============================================================

-- ВАЖНО: сначала выбираем базу. Ошибка «Недопустимое имя объекта
-- "dbo.Positions"» чаще всего значит, что запрос ушёл в master:
-- SSMS по умолчанию подключается именно к master, а не к рабочей базе.
USE PolesGU_Payroll;
GO

-- 1. Куда мы попали и какие таблицы вообще есть
SELECT DB_NAME() AS ТекущаяБаза;
GO

SELECT name AS Таблица
FROM sys.tables
ORDER BY name;
GO

-- 2. Какие колонки у таблицы Positions
SELECT c.name AS Колонка, t.name AS Тип
FROM sys.columns c
JOIN sys.types t ON c.user_type_id = t.user_type_id
WHERE c.object_id = OBJECT_ID('dbo.Positions')
ORDER BY c.column_id;
GO

-- 3. Сами должности — как есть, со всеми колонками
SELECT * FROM dbo.Positions;
GO

-- 4. Проба оклада по новой базовой ставке (300 р.), полная норма, ставка 1,0.
--    Выполняется только если колонка Coefficient существует —
--    если её нет, шаг просто пропустится без ошибки.
IF COL_LENGTH('dbo.Positions', 'Coefficient') IS NOT NULL
    EXEC sp_executesql N'
        SELECT e.FullName AS Сотрудник,
               p.PositionName AS Должность,
               p.Coefficient AS Коэффициент,
               ISNULL(e.Rate, 1.0) AS Ставка,
               CAST(300.0 * p.Coefficient * ISNULL(e.Rate, 1.0) AS DECIMAL(10, 2)) AS ОкладЗаПолнуюНорму
        FROM dbo.Employees e
        JOIN dbo.Positions p ON e.PositionID = p.PositionID
        ORDER BY e.FullName;';
ELSE
    PRINT N'Колонки Coefficient в dbo.Positions нет — расчёт оклада её ждёт (PayrollService.cs, строка 162).';
GO

-- 3. Показать коэффициенты должностей, которые клиент выводит на экране
--    «Расчёт зарплаты» (команда GET_POSITION_COEFFICIENTS). Если запрос
--    вернул пустую таблицу — значит справочник не заполнен, и на экране
--    будет подпись «коэффициенты не загружены».
SELECT PositionID, PositionName, Coefficient,
       ROUND(300.0 * Coefficient, 2) AS SalaryForFullNorm
FROM dbo.Positions
WHERE Coefficient IS NOT NULL AND Coefficient > 0
ORDER BY Coefficient;
