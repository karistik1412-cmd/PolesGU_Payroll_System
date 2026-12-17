using System;

namespace PayrollServer.Logic
{
    // Календарь расчётного периода: рабочие дни месяца, границы периода и
    // сколько дней периода уже прошло.
    //
    // Файл подключается и к серверу, и к клиенту (ссылка в PayrollClient.Wpf.csproj):
    // сервер по этим дням считает зарплату, клиент — по ним же показывает норму
    // и предупреждает, что месяц ещё не закончился. Если держать расчёт дней в
    // двух местах, экран и расчёт разойдутся при первой правке.
    //
    // Кроме дат здесь ничего нет: табель, база и SQL живут в TimesheetService.
    public static class PeriodCalendar
    {
        // Рабочие дни месяца: понедельник–пятница
        public static int GetWorkingDaysInMonth(int year, int month)
        {
            if (year < 2000 || year > 2100) year = 2026;
            if (month < 1 || month > 12) month = 1;

            DateTime firstDay = new DateTime(year, month, 1);
            int daysInMonth = DateTime.DaysInMonth(year, month);
            int workDays = 0;

            for (int day = 1; day <= daysInMonth; day++)
            {
                DayOfWeek dow = firstDay.AddDays(day - 1).DayOfWeek;
                if (dow != DayOfWeek.Saturday && dow != DayOfWeek.Sunday)
                    workDays++;
            }

            return workDays;
        }

        // Рабочие дни первой половины месяца (1–15 число)
        public static int GetFirstHalfWorkingDays(int year, int month)
        {
            if (year < 2000 || year > 2100) year = 2026;
            if (month < 1 || month > 12) month = 1;

            DateTime firstDay = new DateTime(year, month, 1);
            int limit = Math.Min(15, DateTime.DaysInMonth(year, month));
            int workDays = 0;

            for (int day = 1; day <= limit; day++)
            {
                DayOfWeek dow = firstDay.AddDays(day - 1).DayOfWeek;
                if (dow != DayOfWeek.Saturday && dow != DayOfWeek.Sunday)
                    workDays++;
            }

            return workDays;
        }

        // Период начался, но ещё не закончился: сегодня внутри месяца.
        // Для будущего месяца возвращает false — там не прошло ни одного дня.
        public static bool IsPeriodInProgress(int year, int month)
        {
            DateTime today = DateTime.Today;
            DateTime firstDay = new DateTime(year, month, 1);
            DateTime lastDay = firstDay.AddMonths(1).AddDays(-1);
            return today >= firstDay && today < lastDay;
        }

        // Период ещё не начался (например, декабрь при сегодняшнем ноябре)
        public static bool IsPeriodInFuture(int year, int month)
        {
            return DateTime.Today < new DateTime(year, month, 1);
        }

        // Сколько рабочих дней периода уже прошло на указанную дату:
        // сегодняшний день считается, будущие — нет. Для будущего периода — 0.
        public static int GetElapsedWorkingDays(int year, int month, DateTime today)
        {
            if (year < 2000 || year > 2100) year = 2026;
            if (month < 1 || month > 12) month = 1;

            DateTime firstDay = new DateTime(year, month, 1);
            DateTime periodEnd = firstDay.AddMonths(1).AddDays(-1);

            // Период ещё не начался — пройдено ноль дней
            if (today < firstDay) return 0;

            // Период уже закончился — пройдены все дни месяца
            DateTime limit = today > periodEnd ? periodEnd : today;

            int workDays = 0;
            for (DateTime day = firstDay; day <= limit; day = day.AddDays(1))
            {
                if (day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday)
                    workDays++;
            }
            return workDays;
        }

        // Сколько дней периода уже прошло вообще (календарных), включая сегодняшний
        public static int GetElapsedCalendarDays(int year, int month, DateTime today)
        {
            DateTime firstDay = new DateTime(year, month, 1);
            DateTime periodEnd = firstDay.AddMonths(1).AddDays(-1);

            if (today < firstDay) return 0;
            DateTime limit = today > periodEnd ? periodEnd : today;
            return (limit - firstDay).Days + 1;
        }
    }
}
