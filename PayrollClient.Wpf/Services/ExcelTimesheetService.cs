using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using PayrollClient.Services;
using Localization = PayrollClient.Services.Localization; // снимает конфликт с System.Windows.Localization

namespace PayrollClient.Services
{
    public class TimesheetEntryDto
    {
        public int EmployeeId { get; set; }
        public string FullName { get; set; }
        public decimal? Rate { get; set; }
        public int DaysWorked { get; set; }
        public int NormDays { get; set; }
        public decimal HoursWorked { get; set; }
        public decimal NormHours { get; set; }
        public bool HasHours { get; set; }
        public int SickDays { get; set; }
        public int VacationDays { get; set; }

        // Удержание за месяц (руб.): штраф, недостача, невозвращённый аванс
        public decimal PenaltyAmount { get; set; }
    }

    public class TimesheetImportRequestDto
    {
        public int Month { get; set; }
        public int Year { get; set; }
        public List<TimesheetEntryDto> Entries { get; set; }
    }

    public class TimesheetImportResultDto
    {
        public int SavedCount { get; set; }
        public int TotalCount { get; set; }
        public List<string> UnmatchedNames { get; set; }
        public string Message { get; set; }
    }

    public class ExcelParseResult
    {
        public List<TimesheetEntryDto> Entries { get; set; } = new List<TimesheetEntryDto>();
        public int? DetectedMonth { get; set; }
        public int? DetectedYear { get; set; }
        public string SheetName { get; set; }
        public bool IsIndividualPlan { get; set; }
        public string InfoMessage { get; set; }
    }

    // Модель расширенной аналитики для вкладки «Графики»
    public class AnalyticsDataDto
    {
        public DataTable DepartmentPayroll { get; set; }
        public int PaidEmployeesCount { get; set; }
        public decimal TotalBaseSalary { get; set; }
        public decimal TotalBonus { get; set; }
        public decimal TotalSickVacationPay { get; set; }
        public decimal TotalTaxDeduction { get; set; }
        public decimal TotalTax { get; set; }
        public decimal TotalFszen { get; set; }
        public decimal TotalUnion { get; set; }
        public decimal TotalNetSalary { get; set; }

        // Удержания за месяц (штрафы, недостачи) — «антинадбавки»
        public decimal TotalPenalty { get; set; }
        public DataTable MonthlyTrend { get; set; }
        public DataTable MonthlyTrendByDepartment { get; set; }
        public DataTable EmployeeHours { get; set; }
    }


    // Разбор чисел из DataTable, полученной с сервера (запятая или точка)
    internal static class NumberTextHelper
    {
        public static bool TryParse(object value, out decimal result)
        {
            result = 0m;
            if (value == null) return false;

            if (value is decimal) { result = (decimal)value; return true; }
            if (value is int) { result = (int)value; return true; }
            if (value is long) { result = (long)value; return true; }
            if (value is double) { result = (decimal)(double)value; return true; }

            string text = value.ToString().Trim();
            if (text.Length == 0) return false;

            if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.CurrentCulture, out result)) return true;

            bool comma = text.Contains(",");
            bool dot = text.Contains(".");
            if (comma && !dot)
                return decimal.TryParse(text.Replace(',', '.'), NumberStyles.Any,
                    CultureInfo.InvariantCulture, out result);
            if (dot && !comma)
                return decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out result);

            return false;
        }
    }

    // Сервис импорта табеля учета рабочего времени из внешнего Excel-файла
    public static class ExcelTimesheetService
    {
        public static readonly string[] MonthNames =
        {
            "Январь", "Февраль", "Март", "Апрель", "Май", "Июнь",
            "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь"
        };

        private static readonly string[] MonthRoots =
        {
            "январ", "феврал", "март", "апрел", "май", "июн",
            "июл", "август", "сентябр", "октябр", "ноябр", "декабр"
        };

        // Чтение Excel-файла табеля (поддерживает полный табель 1..31, сводный табель и Карточку ИП преподавателя)
        public static ExcelParseResult ParseTimesheetFile(string filePath, int targetMonth, int targetYear)
        {
            List<ExcelParseResult> sheets = ParseTimesheetSheets(filePath, targetMonth, targetYear);

            if (sheets.Count == 0)
            {
                throw new InvalidOperationException(
                    "Не удалось распознать структуру табеля в выбранном Excel-файле.\n" +
                    "Убедитесь, что в таблице есть столбец «ФИО» и столбцы дней (1..31) либо «Отработано дней» / «Отработано часов».");
            }

            return sheets[0];
        }

        // Все листы файла, которые удалось разобрать как табель.
        // Нужно, чтобы не молча брать первый попавшийся лист: в книге могут
        // остаться копии прошлых месяцев со старым списком сотрудников.
        // Порядок: лист выбранного месяца, затем листы с большим числом людей.
        public static List<ExcelParseResult> ParseTimesheetSheets(string filePath, int targetMonth, int targetYear)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Файл табеля не найден.", filePath);

            List<ExcelParseResult> sheets = new List<ExcelParseResult>();

            // FileShare.ReadWrite позволяет импортировать файл даже если он открыт в Excel
            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var workbook = new XLWorkbook(stream))
            {
                // 1. Проверяем, не открыт ли Индивидуальный план преподавателя (лист "Карточка")
                IXLWorksheet cardSheet;
                if (workbook.TryGetWorksheet("Карточка", out cardSheet))
                {
                    sheets.Add(ParseIndividualPlanCard(workbook, cardSheet, filePath, targetMonth, targetYear));
                    return sheets;
                }

                // 2. Разбираем каждый лист книги и запоминаем все удачные
                foreach (IXLWorksheet ws in workbook.Worksheets)
                {
                    ExcelParseResult parsed = TryParseTimesheetWorksheet(ws);
                    if (parsed != null && parsed.Entries.Count > 0)
                        sheets.Add(parsed);
                }
            }

            string monthRoot = (targetMonth >= 1 && targetMonth <= 12) ? MonthRoots[targetMonth - 1] : null;

            // Лист нужного месяца — всегда первым: он и раньше подхватывался
            // автоматически. Остальные сортируем по числу сотрудников, чтобы
            // первой в списке стояла самая полная версия табеля.
            sheets.Sort((a, b) =>
            {
                bool aMonth = monthRoot != null && SheetMatchesMonth(a, monthRoot, targetMonth);
                bool bMonth = monthRoot != null && SheetMatchesMonth(b, monthRoot, targetMonth);
                if (aMonth != bMonth) return aMonth ? -1 : 1;

                bool aSameYear = !a.DetectedYear.HasValue || a.DetectedYear.Value == targetYear;
                bool bSameYear = !b.DetectedYear.HasValue || b.DetectedYear.Value == targetYear;
                if (aSameYear != bSameYear) return aSameYear ? -1 : 1;

                return b.Entries.Count.CompareTo(a.Entries.Count);
            });

            return sheets;
        }

        // Лист подписан нужным месяцем — в названии листа или в его шапке
        private static bool SheetMatchesMonth(ExcelParseResult sheet, string monthRoot, int month)
        {
            if (sheet.DetectedMonth.HasValue && sheet.DetectedMonth.Value == month) return true;

            string name = (sheet.SheetName ?? string.Empty).Trim().ToLowerInvariant();
            if (name.Contains(monthRoot)) return true;
            return month == 5 && (name.Contains("май") || name.Contains("мая"));
        }

        private static IXLWorksheet FindSheetForMonth(IXLWorkbook workbook, int month)
        {
            if (month < 1 || month > 12) return null;
            string root = MonthRoots[month - 1];

            foreach (IXLWorksheet ws in workbook.Worksheets)
            {
                string lower = ws.Name.Trim().ToLowerInvariant();
                if (lower.Contains(root) || (month == 5 && (lower.Contains("май") || lower.Contains("мая"))))
                    return ws;
            }
            return null;
        }

        private static ExcelParseResult TryParseTimesheetWorksheet(IXLWorksheet ws)
        {
            IXLRow lastRowObj = ws.LastRowUsed();
            IXLColumn lastColObj = ws.LastColumnUsed();
            if (lastRowObj == null || lastColObj == null) return null;

            int lastRow = lastRowObj.RowNumber();
            int lastCol = Math.Min(lastColObj.ColumnNumber(), 60);

            int headerRow = -1;
            int idCol = -1;
            int nameCol = -1;
            int rateCol = -1;
            int factDaysCol = -1;
            int normDaysCol = -1;
            int factHoursCol = -1;
            int normHoursCol = -1;
            int sickDaysCol = -1;
            int vacDaysCol = -1;
            var dayCols = new Dictionary<int, int>();

            // Ищем строку заголовков в первых 20 строках
            int scanLimit = Math.Min(lastRow, 20);
            for (int r = 1; r <= scanLimit; r++)
            {
                for (int c = 1; c <= lastCol; c++)
                {
                    string text = NormalizeHeader(ReadText(ws.Cell(r, c)));
                    if (IsNameHeader(text))
                    {
                        headerRow = r;
                        break;
                    }
                }
                if (headerRow > 0) break;
            }

            if (headerRow < 0) return null;

            // Сначала определяем столбец ФИО в найденной строке заголовков
            for (int c = 1; c <= lastCol; c++)
            {
                string topText = NormalizeHeader(ReadText(ws.Cell(headerRow, c)));
                if (nameCol < 0 && IsNameHeader(topText))
                {
                    nameCol = c;
                    break;
                }
            }

            if (nameCol < 0) return null;

            // Двухуровневая шапка есть только если под ячейкой «ФИО» пусто (объединенная ячейка заголовка)
            bool hasSubHeader = (headerRow + 1 <= lastRow)
                                && string.IsNullOrWhiteSpace(ReadText(ws.Cell(headerRow + 1, nameCol)));

            int dataStartRow = headerRow + 1;

            for (int c = 1; c <= lastCol; c++)
            {
                string topText = NormalizeHeader(ReadText(ws.Cell(headerRow, c)));
                string subText = hasSubHeader ? NormalizeHeader(ReadText(ws.Cell(headerRow + 1, c))) : string.Empty;

                MapHeaderColumn(topText, c, ref idCol, ref nameCol, ref rateCol,
                    ref factDaysCol, ref normDaysCol, ref factHoursCol, ref normHoursCol,
                    ref sickDaysCol, ref vacDaysCol, dayCols);

                if (hasSubHeader && !string.IsNullOrEmpty(subText))
                {
                    int dayNum;
                    if (int.TryParse(subText, out dayNum) && dayNum >= 1 && dayNum <= 31 && !dayCols.ContainsKey(dayNum))
                    {
                        dayCols[dayNum] = c;
                        dataStartRow = headerRow + 2;
                    }
                    else
                    {
                        int prevDays = factDaysCol;
                        int prevNormDays = normDaysCol;
                        int prevHours = factHoursCol;
                        int prevNormHours = normHoursCol;
                        int prevSick = sickDaysCol;
                        int prevVac = vacDaysCol;
                        MapHeaderColumn(subText, c, ref idCol, ref nameCol, ref rateCol,
                            ref factDaysCol, ref normDaysCol, ref factHoursCol, ref normHoursCol,
                            ref sickDaysCol, ref vacDaysCol, dayCols);
                        if (factDaysCol != prevDays || normDaysCol != prevNormDays ||
                            factHoursCol != prevHours || normHoursCol != prevNormHours ||
                            sickDaysCol != prevSick || vacDaysCol != prevVac)
                        {
                            dataStartRow = headerRow + 2;
                        }
                    }
                }
            }

            // Проверяем, есть ли вообще столбцы с днями или часами
            if (nameCol < 0 || (dayCols.Count == 0 && factDaysCol < 0 && factHoursCol < 0))
                return null;

            var result = new ExcelParseResult
            {
                SheetName = ws.Name
            };

            // Пытаемся определить месяц и год из шапки и названия листа
            DetectPeriodFromWorksheet(ws, headerRow, lastCol, result);

            // Читаем строки сотрудников
            for (int r = dataStartRow; r <= lastRow; r++)
            {
                string rawName = ReadText(ws.Cell(r, nameCol));
                if (string.IsNullOrWhiteSpace(rawName)) continue;

                string lowerName = rawName.Trim().ToLowerInvariant();

                // Пропускаем техническую строку нумерации столбцов (1, 2, 3...)
                int dummyIndex;
                if (int.TryParse(lowerName, out dummyIndex)) continue;

                // Останавливаемся на итоговой строке или подписях
                if (lowerName.StartsWith("итого") || lowerName.StartsWith("всего") ||
                    lowerName.StartsWith("условные обозначения") || lowerName.StartsWith("заведующий") ||
                    lowerName.StartsWith("ответственный") || lowerName.StartsWith("руководитель") ||
                    lowerName.StartsWith("бухгалтер") || lowerName.StartsWith("декан"))
                {
                    break;
                }

                var entry = new TimesheetEntryDto
                {
                    FullName = rawName.Trim()
                };

                if (idCol > 0)
                {
                    decimal idVal;
                    if (ReadDecimal(ws.Cell(r, idCol), out idVal) && idVal > 0m)
                        entry.EmployeeId = (int)Math.Round(idVal);
                }

                if (rateCol > 0)
                {
                    decimal rateVal;
                    if (ReadDecimal(ws.Cell(r, rateCol), out rateVal) && rateVal > 0m && rateVal <= 3.0m)
                        entry.Rate = Math.Round(rateVal, 2);
                }

                // Считываем дни, часы, больничные (Б) и отпуска (О) по сетке чисел месяца (1..31)
                bool usedDailyGrid = false;
                if (dayCols.Count >= 10)
                {
                    int countedDays = 0;
                    int countedSick = 0;
                    int countedVacation = 0;
                    decimal summedHours = 0m;
                    bool hasAnyDayContent = false;

                    foreach (KeyValuePair<int, int> kv in dayCols)
                    {
                        IXLCell dCell = ws.Cell(r, kv.Value);
                        decimal h;
                        if (ReadDecimal(dCell, out h))
                        {
                            hasAnyDayContent = true;
                            if (h > 0m)
                            {
                                countedDays++;
                                summedHours += h;
                            }
                        }
                        else
                        {
                            string mark = ReadText(dCell);
                            if (!string.IsNullOrWhiteSpace(mark))
                            {
                                hasAnyDayContent = true;
                                string normMark = mark.Trim().ToUpperInvariant();
                                // Явка (Я), больничный (Б / БЛ / Т), оплачиваемый отпуск (О / ОТ / ОТПУСК)
                                if (normMark == "Я")
                                    countedDays++;
                                else if (normMark == "Б" || normMark == "БЛ" || normMark == "Т")
                                    countedSick++;
                                else if (normMark == "О" || normMark == "ОТ" || normMark == "ОТПУСК")
                                    countedVacation++;
                            }
                        }
                    }

                    if (hasAnyDayContent)
                    {
                        entry.DaysWorked = countedDays;
                        entry.SickDays = countedSick;
                        entry.VacationDays = countedVacation;
                        if (summedHours > 0m)
                        {
                            entry.HoursWorked = Math.Round(summedHours, 2);
                            entry.HasHours = true;
                        }
                        else if (countedDays == 0)
                        {
                            entry.HoursWorked = 0m;
                            entry.HasHours = true;
                        }
                        usedDailyGrid = true;
                    }
                }

                // Если отдельных отметок Б/О в сетке нет, но есть итоговые столбцы «Больничный» / «Отпуск» — считываем их
                if (entry.SickDays == 0 && sickDaysCol > 0)
                {
                    decimal sVal;
                    if (ReadDecimal(ws.Cell(r, sickDaysCol), out sVal) && sVal > 0m)
                        entry.SickDays = (int)Math.Round(sVal, MidpointRounding.AwayFromZero);
                }

                if (entry.VacationDays == 0 && vacDaysCol > 0)
                {
                    decimal vVal;
                    if (ReadDecimal(ws.Cell(r, vacDaysCol), out vVal) && vVal > 0m)
                        entry.VacationDays = (int)Math.Round(vVal, MidpointRounding.AwayFromZero);
                }

                // Если сетки по дням нет или она пустая — берем итоговые столбцы
                if (!usedDailyGrid)
                {
                    if (factDaysCol > 0)
                    {
                        decimal dVal;
                        if (ReadDecimal(ws.Cell(r, factDaysCol), out dVal) && dVal >= 0m)
                            entry.DaysWorked = (int)Math.Round(dVal, MidpointRounding.AwayFromZero);
                    }

                    if (factHoursCol > 0)
                    {
                        decimal hVal;
                        if (ReadDecimal(ws.Cell(r, factHoursCol), out hVal) && hVal >= 0m)
                        {
                            entry.HoursWorked = Math.Round(hVal, 2);
                            entry.HasHours = true;
                        }
                    }
                }
                else if (!entry.HasHours && factHoursCol > 0)
                {
                    decimal hVal;
                    if (ReadDecimal(ws.Cell(r, factHoursCol), out hVal) && hVal >= 0m)
                    {
                        entry.HoursWorked = Math.Round(hVal, 2);
                        entry.HasHours = true;
                    }
                }

                if (normDaysCol > 0)
                {
                    decimal ndVal;
                    if (ReadDecimal(ws.Cell(r, normDaysCol), out ndVal) && ndVal > 0m)
                        entry.NormDays = (int)Math.Round(ndVal, MidpointRounding.AwayFromZero);
                }

                if (normHoursCol > 0)
                {
                    decimal nhVal;
                    if (ReadDecimal(ws.Cell(r, normHoursCol), out nhVal) && nhVal > 0m)
                        entry.NormHours = Math.Round(nhVal, 2);
                }

                result.Entries.Add(entry);
            }

            return result;
        }

        // Поддержка импорта часов и дней из листа «Карточка» Индивидуального плана преподавателя ПолесГУ
        private static ExcelParseResult ParseIndividualPlanCard(
            IXLWorkbook workbook,
            IXLWorksheet cardSheet,
            string filePath,
            int targetMonth,
            int targetYear)
        {
            var result = new ExcelParseResult
            {
                SheetName = "Карточка",
                IsIndividualPlan = true,
                DetectedMonth = targetMonth,
                DetectedYear = targetYear
            };

            string teacherName = ExtractTeacherNameFromPlan(workbook, cardSheet, filePath);
            decimal? rate = ExtractRateFromFileName(filePath);

            IXLRow lastRowObj = cardSheet.LastRowUsed();
            int lastRow = lastRowObj != null ? lastRowObj.RowNumber() : 0;

            var matchedDates = new HashSet<DateTime>();
            decimal totalHours = 0m;
            var availablePeriods = new Dictionary<string, decimal>();

            for (int r = 10; r <= lastRow; r++)
            {
                DateTime lessonDate;
                if (!ReadDate(cardSheet.Cell(r, 2), out lessonDate))
                    continue;

                // Столбец Z (26) — «Итого» часов по занятию; если пусто, суммируем G..Y (7..25)
                decimal rowHours = 0m;
                decimal zVal;
                if (ReadDecimal(cardSheet.Cell(r, 26), out zVal) && zVal > 0m)
                {
                    rowHours = zVal;
                }
                else
                {
                    for (int c = 7; c <= 25; c++)
                    {
                        decimal part;
                        if (ReadDecimal(cardSheet.Cell(r, c), out part) && part > 0m)
                            rowHours += part;
                    }
                }

                if (rowHours <= 0m) continue;

                string periodKey = $"{MonthNames[lessonDate.Month - 1]} {lessonDate.Year}";
                if (!availablePeriods.ContainsKey(periodKey))
                    availablePeriods[periodKey] = 0m;
                availablePeriods[periodKey] += rowHours;

                if (lessonDate.Month == targetMonth && lessonDate.Year == targetYear)
                {
                    matchedDates.Add(lessonDate.Date);
                    totalHours += rowHours;
                }
            }

            if (matchedDates.Count == 0)
            {
                string periods = availablePeriods.Count > 0
                    ? string.Join(", ", availablePeriods.Select(p => $"{p.Key} ({p.Value:0.#} ч.)"))
                    : "нет заполненных занятий";

                throw new InvalidOperationException(
                    $"В карточке индивидуального плана нет занятий за {MonthNames[targetMonth - 1]} {targetYear} г.\n" +
                    $"Доступные периоды в файле: {periods}.");
            }

            result.Entries.Add(new TimesheetEntryDto
            {
                FullName = teacherName,
                Rate = rate,
                DaysWorked = matchedDates.Count,
                NormDays = CountWorkingDays(targetYear, targetMonth),
                HoursWorked = Math.Round(totalHours, 2),
                HasHours = true
            });

            result.InfoMessage =
                $"Импортирована карточка учебной работы ({teacherName}): {matchedDates.Count} дн., {totalHours:0.#} ч.";

            return result;
        }

        private static string ExtractTeacherNameFromPlan(IXLWorkbook workbook, IXLWorksheet cardSheet, string filePath)
        {
            // 1. Пробуем строку 4 листа «Карточка»: "преподавателя ___Харитонюк Евгении Николаевны___"
            string row4 = ReadText(cardSheet.Cell(4, 1));
            if (!string.IsNullOrWhiteSpace(row4))
            {
                string cleaned = row4.Replace("преподавателя", "").Replace("_", " ").Trim();
                if (!string.IsNullOrWhiteSpace(cleaned))
                    return cleaned;
            }

            // 2. Пробуем «Титульный лист» (строка 15 — ФИО преподавателя)
            IXLWorksheet titleSheet;
            if (workbook.TryGetWorksheet("Титульный лист", out titleSheet))
            {
                for (int r = 14; r <= 16; r++)
                {
                    for (int c = 1; c <= 5; c++)
                    {
                        string val = ReadText(titleSheet.Cell(r, c));
                        if (!string.IsNullOrWhiteSpace(val) && val.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length >= 2)
                            return val.Trim();
                    }
                }
            }

            // 3. Пробуем подпись преподавателя внизу листа «Карточка»
            IXLRow lastRowObj = cardSheet.LastRowUsed();
            int lastRow = lastRowObj != null ? lastRowObj.RowNumber() : 0;
            for (int r = Math.Max(10, lastRow - 5); r <= lastRow; r++)
            {
                string line = ReadText(cardSheet.Cell(r, 1));
                if (line.IndexOf("Преподаватель", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string after = line.Substring(line.IndexOf("Преподаватель", StringComparison.OrdinalIgnoreCase) + "Преподаватель".Length)
                        .Replace("_", " ").Trim();
                    if (!string.IsNullOrWhiteSpace(after))
                        return after;
                }
            }

            return Path.GetFileNameWithoutExtension(filePath);
        }

        private static decimal? ExtractRateFromFileName(string filePath)
        {
            string name = Path.GetFileNameWithoutExtension(filePath) ?? string.Empty;
            string lower = name.ToLowerInvariant().Replace(',', '.');

            if (lower.Contains("0.25")) return 0.25m;
            if (lower.Contains("0.75")) return 0.75m;
            if (lower.Contains("1.5")) return 1.5m;
            if (lower.Contains("0.5")) return 0.5m;
            if (lower.Contains("1_ставка") || lower.Contains("1 ставка") || lower.Contains("1.0")) return 1.0m;

            return null;
        }

        private static void DetectPeriodFromWorksheet(IXLWorksheet ws, int headerRow, int lastCol, ExcelParseResult result)
        {
            // Проверяем название листа
            int? sheetMonth = TryParseMonthName(ws.Name);
            if (sheetMonth.HasValue) result.DetectedMonth = sheetMonth;

            int? sheetYear = TryExtractYear(ws.Name);
            if (sheetYear.HasValue) result.DetectedYear = sheetYear;

            // Проверяем ячейки шапки над таблицей
            for (int r = 1; r < headerRow; r++)
            {
                for (int c = 1; c <= Math.Min(lastCol, 15); c++)
                {
                    string text = ReadText(ws.Cell(r, c));
                    if (string.IsNullOrWhiteSpace(text)) continue;

                    string lower = text.Trim().ToLowerInvariant();
                    if (lower.StartsWith("месяц"))
                    {
                        string next = c + 1 <= lastCol ? ReadText(ws.Cell(r, c + 1)) : string.Empty;
                        int? m = TryParseMonthName(text) ?? TryParseMonthName(next);
                        if (m.HasValue) result.DetectedMonth = m;
                    }
                    else if (lower.StartsWith("год"))
                    {
                        string next = c + 1 <= lastCol ? ReadText(ws.Cell(r, c + 1)) : string.Empty;
                        int? y = TryExtractYear(text) ?? TryExtractYear(next);
                        if (y.HasValue) result.DetectedYear = y;
                    }
                    else
                    {
                        if (!result.DetectedMonth.HasValue)
                        {
                            int? m = TryParseMonthName(text);
                            if (m.HasValue) result.DetectedMonth = m;
                        }
                        if (!result.DetectedYear.HasValue)
                        {
                            int? y = TryExtractYear(text);
                            if (y.HasValue) result.DetectedYear = y;
                        }
                    }
                }
            }
        }

        private static int? TryParseMonthName(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string[] words = text.ToLowerInvariant().Split(
                new[] { ' ', '\t', '.', ',', ':', ';', '-', '/', '_', '(', ')', '«', '»', '"' },
                StringSplitOptions.RemoveEmptyEntries);

            foreach (string w in words)
            {
                for (int i = 0; i < MonthRoots.Length; i++)
                {
                    if (w.StartsWith(MonthRoots[i]))
                        return i + 1;
                }
                if (w == "мая" || w == "мае")
                    return 5;
            }

            return null;
        }

        private static int? TryExtractYear(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string[] tokens = text.Split(new[] { ' ', '.', ',', ':', ';', '-', '/', '_', 'г', '(', ')' },
                StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
            {
                int y;
                if (token.Length == 4 && int.TryParse(token, out y) && y >= 2020 && y <= 2035)
                    return y;
            }
            return null;
        }

        private static bool IsNameHeader(string h)
        {
            if (string.IsNullOrEmpty(h)) return false;
            return h == "фио" || h.StartsWith("фио ") || h.Contains("ф.и.о") ||
                   h.Contains("фамилия") || h == "сотрудник" || h == "преподаватель" ||
                   h == "fullname";
        }

        private static void MapHeaderColumn(
            string h,
            int col,
            ref int idCol,
            ref int nameCol,
            ref int rateCol,
            ref int factDaysCol,
            ref int normDaysCol,
            ref int factHoursCol,
            ref int normHoursCol,
            ref int sickDaysCol,
            ref int vacDaysCol,
            Dictionary<int, int> dayCols)
        {
            if (string.IsNullOrEmpty(h)) return;

            int dayNum;
            if (int.TryParse(h, out dayNum) && dayNum >= 1 && dayNum <= 31)
            {
                if (!dayCols.ContainsKey(dayNum))
                    dayCols[dayNum] = col;
                return;
            }

            if (idCol < 0 && (h == "employeeid" || h == "id" || h.StartsWith("таб.") || h.StartsWith("таб ") || h.Contains("табельный")))
            {
                idCol = col;
            }
            else if (nameCol < 0 && IsNameHeader(h))
            {
                nameCol = col;
            }
            else if (rateCol < 0 && (h == "ставка" || h.Contains("доля ставки") || h == "rate"))
            {
                rateCol = col;
            }
            else if (sickDaysCol < 0 && (h.Contains("больнич") || h.Contains("нетрудосп") || h == "б" || h == "дни б" || h == "sickdays"))
            {
                sickDaysCol = col;
            }
            else if (vacDaysCol < 0 && (h.Contains("отпуск") || h == "о" || h == "дни о" || h == "vacationdays"))
            {
                vacDaysCol = col;
            }
            else if (normDaysCol < 0 && ((h.Contains("норм") && h.Contains("дн")) || h == "normdays"))
            {
                normDaysCol = col;
            }
            else if (normHoursCol < 0 && ((h.Contains("норм") && (h.Contains("час") || h.EndsWith("ч.") || h.EndsWith(" ч"))) || h == "normhours"))
            {
                normHoursCol = col;
            }
            else if (factDaysCol < 0 && (
                (h.Contains("отраб") && h.Contains("дн")) ||
                (h.Contains("факт") && h.Contains("дн")) ||
                h.Contains("явок") || h == "дни" || h == "дней" ||
                h == "daysworked" || h == "factdays"))
            {
                factDaysCol = col;
            }
            else if (factHoursCol < 0 && (
                (h.Contains("отраб") && (h.Contains("час") || h.EndsWith("ч.") || h.EndsWith(" ч"))) ||
                (h.Contains("факт") && (h.Contains("час") || h.EndsWith("ч."))) ||
                (h.Contains("всего") && h.Contains("час")) ||
                (h.Contains("итого") && h.Contains("час")) ||
                h == "часы" || h == "часов" || h == "hoursworked"))
            {
                factHoursCol = col;
            }
        }

        private static string NormalizeHeader(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string cleaned = text.Replace('\r', ' ').Replace('\n', ' ').Replace('\u00A0', ' ').Trim().ToLowerInvariant();
            string[] parts = cleaned.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", parts);
        }

        private static XLCellValue GetSafeCellValue(IXLCell cell)
        {
            if (cell == null) return Blank.Value;
            if (cell.HasFormula)
            {
                try
                {
                    XLCellValue evaluated = cell.Value;
                    if (!evaluated.IsError && !evaluated.IsBlank)
                        return evaluated;
                }
                catch
                {
                    // Если формула ссылается на внешнюю книгу, используем сохраненное значение
                }
                return cell.CachedValue;
            }
            return cell.Value;
        }

        private static string ReadText(IXLCell cell)
        {
            XLCellValue val = GetSafeCellValue(cell);
            if (val.IsBlank || val.IsError) return string.Empty;
            return val.ToString(CultureInfo.CurrentCulture).Replace('\u00A0', ' ').Trim();
        }

        private static bool ReadDecimal(IXLCell cell, out decimal result)
        {
            result = 0m;
            XLCellValue val = GetSafeCellValue(cell);
            if (val.IsBlank || val.IsError) return false;

            if (val.IsNumber)
            {
                result = Convert.ToDecimal(val.GetUnifiedNumber());
                return true;
            }

            if (val.IsText)
            {
                string s = val.ToString(CultureInfo.InvariantCulture)
                    .Replace(" ", "")
                    .Replace("\u00A0", "")
                    .Replace(',', '.')
                    .Trim();
                if (string.IsNullOrEmpty(s)) return false;
                return decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
            }

            return false;
        }

        private static bool ReadDate(IXLCell cell, out DateTime date)
        {
            date = DateTime.MinValue;
            XLCellValue val = GetSafeCellValue(cell);
            if (val.IsBlank || val.IsError) return false;

            if (val.IsDateTime)
            {
                date = val.GetDateTime();
                return true;
            }

            if (val.IsNumber)
            {
                double oa = val.GetUnifiedNumber();
                if (oa > 30000 && oa < 70000)
                {
                    date = DateTime.FromOADate(oa);
                    return true;
                }
            }

            if (val.IsText)
            {
                string s = val.ToString(CultureInfo.CurrentCulture).Trim();
                if (DateTime.TryParse(s, new CultureInfo("ru-RU"), DateTimeStyles.None, out date))
                    return true;
                if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                    return true;
            }

            return false;
        }

        // =====================================================================
        //  Экспорт: таблица расчёта за месяц и листок одного сотрудника
        // =====================================================================
        // names — «красивые» подписи колонок для листа Excel (индекс = индекс колонки).
        // В интерфейсе имена упрощены (без запятых), поэтому на лист их передают отдельно.
        public static void ExportPayrollTable(System.Data.DataTable table, string filePath,
                                              string[] names = null, int month = 1, int year = 2026)
        {
            if (table == null) throw new System.ArgumentNullException("table");

            Func<int, string> header = c =>
            {
                if (names != null && c < names.Length && !string.IsNullOrWhiteSpace(names[c])) return names[c];
                return table.Columns[c].ColumnName;
            };

            using (XLWorkbook workbook = new XLWorkbook())
            {
                IXLWorksheet sheet = workbook.Worksheets.Add(Localization.T("xls.sheetPayroll"));

                // Заголовок листа: название и период (если период передан в таблице)
                sheet.Cell(1, 1).Value = string.Format(Localization.T("xls.payrollTitle"),
                    MonthName(month), year);
                sheet.Range(1, 1, 1, Math.Max(1, table.Columns.Count)).Merge();
                SetFont(sheet.Cell(1, 1).Style, 15, true);
                sheet.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml(InkColor);
                sheet.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                sheet.Row(1).Height = 26;

                sheet.Cell(2, 1).Value = string.Format(Localization.T("xls.formedAt"),
                    DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
                sheet.Range(2, 1, 2, Math.Max(1, table.Columns.Count)).Merge();
                SetFont(sheet.Cell(2, 1).Style, 9.5);
                sheet.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#5B6770");
                sheet.Row(2).Height = 16;

                // Шапка таблицы
                int headerRow = 4;
                for (int c = 0; c < table.Columns.Count; c++)
                {
                    IXLCell cell = sheet.Cell(headerRow, c + 1);
                    cell.Value = header(c);
                    SetFont(cell.Style, 10, true);
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderFill);
                    cell.Style.Font.FontColor = XLColor.White;
                    cell.Style.Alignment.WrapText = true;
                    cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    cell.Style.Border.OutsideBorderColor = XLColor.FromHtml(HeaderFill);
                }
                sheet.Row(headerRow).Height = 34;

                // Какие колонки числовые, решается по данным, а не по разбору строки:
                // иначе «1-я пол.» превращалось в дату, а «Иванов, Пётр» — в число.
                bool[] numeric = new bool[table.Columns.Count];
                for (int c = 0; c < table.Columns.Count; c++)
                {
                    Type type = table.Columns[c].DataType;
                    numeric[c] = type == typeof(decimal) || type == typeof(double) ||
                                 type == typeof(int) || type == typeof(long) || type == typeof(float);
                }

                // Данные: числа — числом (с двумя знаками), текст — текстом
                for (int r = 0; r < table.Rows.Count; r++)
                {
                    for (int c = 0; c < table.Columns.Count; c++)
                    {
                        IXLCell cell = sheet.Cell(headerRow + 1 + r, c + 1);
                        DrawCell(cell);

                        object value = table.Rows[r][c];
                        if (value == null || value == System.DBNull.Value) continue;

                        decimal number;
                        if (numeric[c] && NumberTextHelper.TryParse(value, out number))
                        {
                            cell.Value = number;
                            cell.Style.NumberFormat.Format = "#,##0.00";
                            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                        }
                        else
                        {
                            cell.Value = value.ToString();
                            cell.Style.Alignment.WrapText = true;
                        }
                    }

                    // Полосатая заливка чётных строк — так таблица читается легче
                    if (r % 2 == 1)
                    {
                        IXLRange band = sheet.Range(headerRow + 1 + r, 1, headerRow + 1 + r, table.Columns.Count);
                        band.Style.Fill.BackgroundColor = XLColor.FromHtml("#FAFBFA");
                        band.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                        band.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                        band.Style.Border.OutsideBorderColor = XLColor.FromHtml("#C7CFD4");
                        band.Style.Border.InsideBorderColor = XLColor.FromHtml("#C7CFD4");
                    }
                }

                int lastRow = headerRow + table.Rows.Count;
                int lastColumn = table.Columns.Count;

                // Итоговая строка: суммы только по денежным колонкам
                if (table.Rows.Count > 0)
                {
                    DrawTotalRow(sheet, lastRow + 1, 1, lastColumn);
                    sheet.Cell(lastRow + 1, 1).Value = Localization.T("xls.total");

                    for (int c = 0; c < table.Columns.Count; c++)
                    {
                        if (!numeric[c]) continue;

                        // Признак «суммируемый» берётся из исходного имени колонки,
                        // а не из подписи: подпись переводится на язык интерфейса,
                        // и поиск слова «руб» в ней перестал бы работать.
                        string name = table.Columns[c].ColumnName;
                        bool summable = name.IndexOf("руб", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        name.IndexOf("дн", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        name.IndexOf("ч.", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!summable) continue;

                        decimal sum = 0m;
                        bool any = false;
                        for (int r = 0; r < table.Rows.Count; r++)
                        {
                            decimal value;
                            if (NumberTextHelper.TryParse(table.Rows[r][c], out value)) { sum += value; any = true; }
                        }
                        if (!any) continue;

                        IXLCell cell = sheet.Cell(lastRow + 1, c + 1);
                        cell.Value = sum;
                        cell.Style.NumberFormat.Format = "#,##0.00";
                        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                    }
                }

                sheet.Columns().AdjustToContents();
                for (int c = 1; c <= lastColumn; c++)
                    if (sheet.Column(c).Width > 32) sheet.Column(c).Width = 32;
                for (int c = 1; c <= lastColumn; c++)
                    if (sheet.Column(c).Width < 9) sheet.Column(c).Width = 9;

                sheet.SheetView.FreezeRows(headerRow);
                sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
                sheet.PageSetup.FitToPages(1, 0);
                sheet.PageSetup.PrintAreas.Add(1, 1, lastRow + 1, lastColumn);

                workbook.SaveAs(filePath);
            }
        }

        // =====================================================================
        //  ОФОРМЛЕНИЕ ТАБЛИЦ (единый стиль для всех выгрузок)
        // =====================================================================
        private const string InkColor = "#1F2933";
        private const string HeaderFill = "#187740";
        private const string SubHeaderFill = "#E8F6ED";
        private const string TotalFill = "#F4F6F5";

        // Шапка таблицы: тёмная заливка, белый жирный шрифт, перенос строк
        private static void DrawHeaderRow(IXLWorksheet sheet, int row, int firstColumn, params string[] titles)
        {
            for (int i = 0; i < titles.Length; i++)
            {
                IXLCell cell = sheet.Cell(row, firstColumn + i);
                cell.Value = titles[i];
                SetFont(cell.Style, 10, true);
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderFill);
                cell.Style.Alignment.WrapText = true;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.OutsideBorderColor = XLColor.FromHtml(HeaderFill);
            }
            sheet.Row(row).Height = 32;
        }

        // Ячейка таблицы: тонкая рамка, шрифт Arial, при необходимости перенос
        private static void DrawCell(IXLCell cell, XLBorderStyleValues border = XLBorderStyleValues.Thin)
        {
            SetFont(cell.Style, 10);
            cell.Style.Border.OutsideBorder = border;
            cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#C7CFD4");
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }

        // Единый шрифт табличных выгрузок. Свойства FontSize/FontName есть
        // у интерфейса IXLFontBase (методов SetFontSize/SetFontName у него нет).
        private static void SetFont(IXLStyle style, double size, bool bold = false)
        {
            style.Font.FontName = "Arial";
            style.Font.FontSize = size;
            style.Font.Bold = bold;
        }

        // Итоговая строка: жирный шрифт и лёгкая заливка
        private static void DrawTotalRow(IXLWorksheet sheet, int row, int firstColumn, int lastColumn)
        {
            IXLRange range = sheet.Range(row, firstColumn, row, lastColumn);
            SetFont(range.Style, 10, true);
            range.Style.Fill.BackgroundColor = XLColor.FromHtml(TotalFill);
            for (int c = firstColumn; c <= lastColumn; c++) DrawCell(sheet.Cell(row, c));
            sheet.Row(row).Height = 20;
        }

        // =====================================================================
        //  РАСЧЁТНЫЙ ЛИСТОК (структура как в бухгалтерской форме:
        //  начисления слева, удержания справа, итоги и налоговая часть снизу)
        // =====================================================================
        public static void ExportPayslip(System.Data.DataRow row, int month, int year,
                                         int halfMode, string filePath)
        {
            if (row == null) throw new System.ArgumentNullException("row");

            using (XLWorkbook workbook = new XLWorkbook())
            {
                IXLWorksheet sheet = workbook.Worksheets.Add(Localization.T("xls.sheetPayslip"));

                string fullName = Text(row, "ФИО");
                string period = string.Format("{0} {1}", MonthName(month), year);

                // Название листка зависит от режима: «за 1-ю половину» / «за месяц»
                string title = halfMode == 1
                    ? string.Format(Localization.T("xls.payslipTitleHalf"), MonthName(month), year)
                    : string.Format(Localization.T("xls.payslipTitleMonth"), MonthName(month), year);

                sheet.Cell(1, 1).Value = title;
                sheet.Range(1, 1, 1, 8).Merge();
                SetFont(sheet.Cell(1, 1).Style, 15, true);
                sheet.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                sheet.Cell(2, 1).Value = string.Format(Localization.T("xls.payslipHeader"),
                    fullName, period, DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
                sheet.Range(2, 1, 2, 8).Merge();
                SetFont(sheet.Cell(2, 1).Style, 9.5);
                sheet.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#5B6770");
                sheet.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                sheet.Row(1).Height = 26;
                sheet.Row(2).Height = 18;

                if (halfMode == 1) DrawPayslipHalf1(sheet, row, month, year);
                else DrawPayslipMonth(sheet, row, month, year);

                // Печать: книжная ориентация, по ширине страницы, повтор шапки
                sheet.PageSetup.PageOrientation = XLPageOrientation.Portrait;
                sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
                sheet.PageSetup.FitToPages(1, 0);
                sheet.PageSetup.Margins.SetLeft(0.4).SetRight(0.4).SetTop(0.5).SetBottom(0.5);

                workbook.SaveAs(filePath);
            }
        }

        // Листок за весь месяц: начисления и удержания рядом, как в форме
        private static void DrawPayslipMonth(IXLWorksheet sheet, System.Data.DataRow row, int month, int year)
        {
            const int firstColumn = 1;
            const int lastColumn = 7;
            int line = 4;

            // --- Начисления ---
            sheet.Cell(line, firstColumn).Value = Localization.T("xls.accrued");
            sheet.Range(line, firstColumn, line, lastColumn).Merge();
            SetFont(sheet.Cell(line, firstColumn).Style, 11, true);
            sheet.Cell(line, firstColumn).Style.Fill.BackgroundColor = XLColor.FromHtml(SubHeaderFill);
            sheet.Cell(line, firstColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            sheet.Row(line).Height = 22;
            line++;

            DrawHeaderRow(sheet, line, firstColumn,
                Localization.T("xls.colAccrual"), Localization.T("xls.colDays"),
                Localization.T("xls.colHours"), Localization.T("xls.colPercent"),
                Localization.T("xls.colSum"), Localization.T("xls.colDeductions"),
                Localization.T("xls.colSum"));
            int headerRow = line;
            int firstDataRow = line + 1;
            line++;

            decimal rate = Number(row, "Ставка");
            decimal days = Number(row, "Дни дн.");
            decimal hours = Number(row, "Часы ч.");
            if (days <= 0) days = Number(row, "Дни (1-я пол.) дн.");

            // Начисления: оклад и надбавка в процентах от оклада
            List<Tuple<string, string, string, string, decimal>> charges =
                new List<Tuple<string, string, string, string, decimal>>();
            decimal baseSalary = Number(row, "Оклад руб.");
            decimal bonus = Number(row, "Надбавка руб.");
            if (baseSalary != 0) charges.Add(Tuple.Create(Localization.T("xls.accrualSalary"), Dec(days), Dec(hours), "100,0", baseSalary));
            if (bonus != 0)
            {
                string percent = baseSalary > 0 ? (bonus / baseSalary * 100m).ToString("0.0", CultureInfo.CurrentCulture) : "—";
                charges.Add(Tuple.Create(Localization.T("xls.accrualBonus"), Dec(days), Dec(hours), percent, bonus));
            }
            decimal sick = Number(row, "Б/О руб.");
            if (sick != 0) charges.Add(Tuple.Create(Localization.T("xls.accrualSick"), "—", "—", "—", sick));

            // Удержания
            List<Tuple<string, decimal>> deductions = new List<Tuple<string, decimal>>();
            decimal tax = Number(row, "НДФЛ руб.");
            decimal fszen = Number(row, "ФСЗН руб.");
            decimal union = Number(row, "Профс. руб.");
            decimal penalty = Number(row, "Удержание руб.");
            if (tax != 0) deductions.Add(Tuple.Create(Localization.T("xls.deductTax"), tax));
            if (fszen != 0) deductions.Add(Tuple.Create(Localization.T("xls.deductFszen"), fszen));
            if (union != 0) deductions.Add(Tuple.Create(Localization.T("xls.deductUnion"), union));
            if (penalty != 0) deductions.Add(Tuple.Create(Localization.T("xls.deductPenalty"), penalty));

            int lines = Math.Max(charges.Count, deductions.Count);
            for (int i = 0; i < lines; i++)
            {
                for (int c = firstColumn; c <= lastColumn; c++) DrawCell(sheet.Cell(line, c));

                if (i < charges.Count)
                {
                    var item = charges[i];
                    sheet.Cell(line, 1).Value = item.Item1;
                    sheet.Cell(line, 2).Value = item.Item2;
                    sheet.Cell(line, 3).Value = item.Item3;
                    sheet.Cell(line, 4).Value = item.Item4;
                    sheet.Cell(line, 5).Value = item.Item5;
                    sheet.Cell(line, 5).Style.NumberFormat.Format = "#,##0.00";
                    sheet.Cell(line, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    sheet.Cell(line, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    sheet.Cell(line, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                }

                if (i < deductions.Count)
                {
                    sheet.Cell(line, 6).Value = deductions[i].Item1;
                    sheet.Cell(line, 7).Value = deductions[i].Item2;
                    sheet.Cell(line, 7).Style.NumberFormat.Format = "#,##0.00";
                }
                line++;
            }

            // Итого начислено / удержано
            decimal gross = baseSalary + bonus + sick;
            decimal held = tax + fszen + union + penalty;

            DrawTotalRow(sheet, line, firstColumn, lastColumn);
            sheet.Cell(line, 1).Value = Localization.T("xls.totalGross");
            sheet.Range(line, 1, line, 4).Merge();
            sheet.Cell(line, 5).Value = gross;
            sheet.Cell(line, 5).Style.NumberFormat.Format = "#,##0.00";
            sheet.Cell(line, 6).Value = Localization.T("xls.totalHeld");
            sheet.Cell(line, 7).Value = held;
            sheet.Cell(line, 7).Style.NumberFormat.Format = "#,##0.00";
            line++;

            // К выплате (крупно, с рамкой)
            decimal net = Number(row, "К выплате руб.");
            sheet.Cell(line, 1).Value = Localization.T("xls.netToPay");
            sheet.Range(line, 1, line, 6).Merge();
            sheet.Cell(line, 7).Value = net;
            sheet.Cell(line, 7).Style.NumberFormat.Format = "#,##0.00";
            IXLRange total = sheet.Range(line, 1, line, lastColumn);
            SetFont(total.Style, 12, true);
            total.Style.Fill.BackgroundColor = XLColor.FromHtml(SubHeaderFill);
            total.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
            total.Style.Border.OutsideBorderColor = XLColor.FromHtml(HeaderFill);
            sheet.Row(line).Height = 26;
            line += 2;

            // Выплата по половинам месяца
            decimal firstHalf = Number(row, "1-я пол. руб.");
            decimal secondHalf = Number(row, "2-я пол. руб.");
            if (firstHalf != 0 || secondHalf != 0)
            {
                DrawHeaderRow(sheet, line, firstColumn,
                    Localization.T("xls.colPayment"), Localization.T("xls.colPeriod"),
                    Localization.T("xls.colSum"));
                sheet.Range(line, 3, line, lastColumn).Merge();
                line++;

                string[,] parts =
                {
                    { Localization.T("xls.halfOne"), Localization.T("xls.halfOneRange") },
                    { Localization.T("xls.halfTwo"), Localization.T("xls.halfTwoRange") }
                };
                decimal[] sums = { firstHalf, secondHalf };
                for (int i = 0; i < 2; i++)
                {
                    for (int c = firstColumn; c <= lastColumn; c++) DrawCell(sheet.Cell(line, c));
                    sheet.Cell(line, 1).Value = parts[i, 0];
                    sheet.Cell(line, 2).Value = parts[i, 1];
                    sheet.Range(line, 3, line, lastColumn).Merge();
                    sheet.Cell(line, 3).Value = sums[i];
                    sheet.Cell(line, 3).Style.NumberFormat.Format = "#,##0.00";
                    line++;
                }
                line++;
            }

            // Налоговая часть
            decimal deduction = Number(row, "Вычет руб.");
            decimal taxable = gross - deduction;
            if (taxable < 0) taxable = 0;

            sheet.Cell(line, 1).Value = string.Format(Localization.T("xls.taxSection"),
                MonthName(month), year);
            sheet.Range(line, 1, line, lastColumn).Merge();
            SetFont(sheet.Cell(line, 1).Style, 10.5, true);
            line++;

            string[,] taxRows =
            {
                { Localization.T("xls.taxGross"), gross.ToString("N2") },
                { Localization.T("xls.taxDeductions"), deduction.ToString("N2") },
                { Localization.T("xls.taxBase"), taxable.ToString("N2") },
                { Localization.T("xls.taxHeld"), tax.ToString("N2") }
            };
            for (int i = 0; i < taxRows.GetLength(0); i++)
            {
                for (int c = firstColumn; c <= lastColumn; c++) DrawCell(sheet.Cell(line, c));
                sheet.Cell(line, 1).Value = taxRows[i, 0];
                sheet.Range(line, 1, line, 4).Merge();
                sheet.Cell(line, 5).Value = taxRows[i, 1];
                sheet.Cell(line, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                line++;
            }

            FinishSheet(sheet, headerRow, firstDataRow, lastColumn);
        }

        // Листок за 1-ю половину: аванс и его состав
        private static void DrawPayslipHalf1(IXLWorksheet sheet, System.Data.DataRow row, int month, int year)
        {
            const int firstColumn = 1;
            const int lastColumn = 5;
            int line = 4;

            DrawHeaderRow(sheet, line, firstColumn, Localization.T("xls.colPaymentKind"),
                Localization.T("xls.colDaysHalf"), Localization.T("xls.colHoursHalf"),
                Localization.T("xls.colPercent"), Localization.T("xls.colSum"));
            int headerRow = line;
            line++;

            decimal days = Number(row, "Дни (1-я пол.) дн.");
            decimal hours = Number(row, "Часы (1-я пол.) ч.");
            decimal salaryHalf = Number(row, "Оклад (50%) руб.");
            decimal bonusHalf = Number(row, "Надбавка (50%) руб.");
            decimal advance = Number(row, "Аванс (1-я пол.) руб.");

            List<Tuple<string, decimal>> rows = new List<Tuple<string, decimal>>();
            if (salaryHalf != 0) rows.Add(Tuple.Create(Localization.T("xls.accrualSalaryHalf"), salaryHalf));
            if (bonusHalf != 0) rows.Add(Tuple.Create(Localization.T("xls.accrualBonusHalf"), bonusHalf));

            foreach (var item in rows)
            {
                for (int c = firstColumn; c <= lastColumn; c++) DrawCell(sheet.Cell(line, c));
                sheet.Cell(line, 1).Value = item.Item1;
                sheet.Cell(line, 2).Value = Dec(days);
                sheet.Cell(line, 3).Value = Dec(hours);
                sheet.Cell(line, 4).Value = "50,0";
                sheet.Cell(line, 5).Value = item.Item2;
                sheet.Cell(line, 5).Style.NumberFormat.Format = "#,##0.00";
                sheet.Cell(line, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                sheet.Cell(line, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                line++;
            }

            DrawTotalRow(sheet, line, firstColumn, lastColumn);
            sheet.Cell(line, 1).Value = Localization.T("xls.advanceTotal");
            sheet.Range(line, 1, line, 4).Merge();
            sheet.Cell(line, 5).Value = advance;
            sheet.Cell(line, 5).Style.NumberFormat.Format = "#,##0.00";
            line++;

            line++;
            sheet.Cell(line, 1).Value = Localization.T("xls.advanceNote");
            sheet.Range(line, 1, line, lastColumn).Merge();
            SetFont(sheet.Cell(line, 1).Style, 9);
            sheet.Cell(line, 1).Style.Font.FontColor = XLColor.FromHtml("#5B6770");
            sheet.Cell(line, 1).Style.Alignment.WrapText = true;

            FinishSheet(sheet, headerRow, headerRow + 1, lastColumn);
        }

        // Название месяца на текущем языке интерфейса — для заголовков листов.
        // MonthNames остаются русскими: по ним распознаётся структура
        // импортируемого табеля, и менять их нельзя.
        private static string MonthName(int month)
        {
            if (month < 1 || month > 12) month = 1;
            string name = Localization.T("month." + month);
            return string.IsNullOrEmpty(name) ? MonthNames[month - 1].ToLower() : name.ToLower();
        }

        // Общая отделка листа: ширины колонок, границы печати, закрепление шапки
        private static void FinishSheet(IXLWorksheet sheet, int headerRow, int firstDataRow, int lastColumn)
        {
            sheet.Column(1).Width = 34;
            for (int c = 2; c <= lastColumn; c++) sheet.Column(c).Width = 15;
            sheet.Column(lastColumn).Width = 16;

            sheet.SheetView.FreezeRows(firstDataRow - 1);

            IXLRow lastUsed = sheet.LastRowUsed();
            int lastRow = lastUsed == null ? firstDataRow : lastUsed.RowNumber();
            sheet.PageSetup.PrintAreas.Add(1, 1, lastRow, lastColumn);
        }

        private static string Text(System.Data.DataRow row, string column)
        {
            if (!row.Table.Columns.Contains(column)) return string.Empty;
            object raw = row[column];
            return raw == null || raw == System.DBNull.Value ? string.Empty : raw.ToString();
        }

        private static decimal Number(System.Data.DataRow row, string column)
        {
            if (!row.Table.Columns.Contains(column)) return 0m;
            decimal value;
            return NumberTextHelper.TryParse(row[column], out value) ? value : 0m;
        }

        // Дни и часы выводятся без лишних нулей
        private static string Dec(decimal value)
        {
            return value == 0m ? "—" : value.ToString("0.#", CultureInfo.CurrentCulture);
        }

        private static int CountWorkingDays(int year, int month)
        {
            int total = DateTime.DaysInMonth(year, month);
            int count = 0;
            for (int d = 1; d <= total; d++)
            {
                DayOfWeek dow = new DateTime(year, month, d).DayOfWeek;
                if (dow != DayOfWeek.Saturday && dow != DayOfWeek.Sunday) count++;
            }
            return count;
        }
    }
}
