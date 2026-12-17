using System;

namespace PayrollServer.Logic
{
    // Общие правила расчёта зарплаты.
    //
    // Файл подключается и к серверу, и к клиенту (ссылка в PayrollClient.Wpf.csproj):
    // расчёт и подсказки в интерфейсе должны брать проценты из одного места,
    // иначе они разойдутся при первой же правке.
    public static class PayrollRules
    {
        // Процент надбавки за стаж работы в бюджетной организации.
        // Стаж считается от даты приёма, поэтому надбавка «растёт» сама:
        // сотрудник доработал до 5 лет — со следующего расчёта уже 15%.
        public static decimal ExperienceBonusPercent(int experienceYears)
        {
            if (experienceYears >= 15) return 0.30m;
            if (experienceYears >= 10) return 0.20m;
            if (experienceYears >= 5) return 0.15m;
            return 0.10m;
        }

        // Порог стажа для следующей ступени: сколько лет осталось и какой
        // процент будет. Нужен для подсказки в карточке сотрудника.
        // Возвращает пустую строку, если сотрудник уже на верхней ступени.
        public static bool TryNextExperienceStep(int experienceYears,
                                                 out int yearsLeft, out decimal nextPercent)
        {
            int[] steps = { 5, 10, 15 };
            foreach (int step in steps)
            {
                if (experienceYears < step)
                {
                    yearsLeft = step - experienceYears;
                    nextPercent = ExperienceBonusPercent(step);
                    return true;
                }
            }

            yearsLeft = 0;
            nextPercent = ExperienceBonusPercent(experienceYears);
            return false;
        }
    }
}
