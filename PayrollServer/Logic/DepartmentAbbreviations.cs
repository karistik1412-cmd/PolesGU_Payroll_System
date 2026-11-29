using System;
using System.Collections.Generic;
using System.Text;

namespace PayrollServer.Logic
{
    /// <summary>
    /// Аббревиатуры кафедр.
    ///
    /// Полные названия («Информационных технологий и интеллектуальных систем»)
    /// не помещаются ни в выпадающий список, ни в подписи графиков, поэтому в
    /// списках название дополняется аббревиатурой в скобках, а на графиках
    /// выводится только аббревиатура.
    ///
    /// Файл используется и сервером, и клиентом (в клиент добавляется ссылкой
    /// на исходник), поэтому справочник должен оставаться без зависимостей
    /// от SQL и WPF.
    /// </summary>
    public static class DepartmentAbbreviations
    {
        // Пары «как в базе» → «аббревиатура». Сравнение без учёта регистра,
        // «ё» и лишних пробелов, поэтому небольшие расхождения в названии
        // из старой базы не мешают найти аббревиатуру.
        private static readonly Dictionary<string, string> Map =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "банкинга и финансовых рынков", "БиФР" },
                { "маркетинга и международного менеджмента", "МиММ" },
                { "финансового менеджмента", "ФМ" },
                { "экономики и бизнеса", "ЭиБ" },
                { "социально-гуманитарных дисциплин", "СГД" },
                { "биотехнологии", "БТ" },
                { "биохимии и биоинформатики", "БиБ" },
                { "физической культуры и спорта", "ФКиС" },
                { "физической реабилитации и спортивной медицины", "ФРиСМ" },
                { "информационных технологий и интеллектуальных систем", "ИТиИС" },
                { "аквакультуры и дизайна экосреды", "АиДЭ" },
                { "лингвистики и профессиональной коммуникации", "ЛиПК" }
            };

        /// <summary>
        /// Дополняет справочник парой «название → аббревиатура».
        /// Вызывается при чтении DepartmentAbbreviations.csv, если список
        /// кафедр изменился и аббревиатуры правят без пересборки.
        /// </summary>
        public static void Register(string departmentName, string abbreviation)
        {
            string key = Normalize(departmentName);
            if (key.Length == 0) return;
            if (string.IsNullOrWhiteSpace(abbreviation)) return;
            Map[key] = abbreviation.Trim();
        }

        /// <summary>
        /// Аббревиатура кафедры по её полному названию.
        /// Возвращает пустую строку, если кафедры нет в справочнике:
        /// подставлять вместо неё обрезанное название нельзя — на графике
        /// это выглядело бы как ошибка.
        /// </summary>
        public static string For(string departmentName)
        {
            string key = Normalize(departmentName);
            if (key.Length == 0) return string.Empty;

            string abbreviation;
            return Map.TryGetValue(key, out abbreviation) ? abbreviation : string.Empty;
        }

        /// <summary>
        /// Короткая подпись для графика: аббревиатура, а если кафедры нет
        /// в справочнике — полное название (лучше длинная подпись, чем пустая).
        /// </summary>
        public static string ShortLabel(string departmentName)
        {
            string abbreviation = For(departmentName);
            return abbreviation.Length > 0 ? abbreviation : (departmentName ?? string.Empty).Trim();
        }

        /// <summary>
        /// Название для списков выбора: «Банкинга и финансовых рынков (БиФР)».
        /// Если аббревиатуры нет, возвращается название как есть.
        /// </summary>
        public static string WithAbbreviation(string departmentName)
        {
            if (string.IsNullOrWhiteSpace(departmentName)) return string.Empty;

            string name = departmentName.Trim();
            string abbreviation = For(name);
            if (abbreviation.Length == 0) return name;

            // Название уже содержит аббревиатуру — второй раз не добавляем
            if (name.EndsWith("(" + abbreviation + ")", StringComparison.OrdinalIgnoreCase)) return name;
            return name + " (" + abbreviation + ")";
        }

        /// <summary>
        /// Приводит название к виду, по которому ищется аббревиатура:
        /// без слова «кафедра», скобок с аббревиатурой, лишних пробелов и «ё».
        /// </summary>
        private static string Normalize(string departmentName)
        {
            if (string.IsNullOrWhiteSpace(departmentName)) return string.Empty;

            string text = departmentName.Trim();

            // Отрезаем уже добавленную аббревиатуру «(ИТиИС)»
            int bracket = text.LastIndexOf('(');
            if (bracket > 0 && text.EndsWith(")", StringComparison.Ordinal))
                text = text.Substring(0, bracket).Trim();

            const string prefix = "кафедра ";
            if (text.Length > prefix.Length && text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                text = text.Substring(prefix.Length).Trim();

            StringBuilder builder = new StringBuilder(text.Length);
            bool space = false;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    space = true;
                    continue;
                }

                if (space && builder.Length > 0) builder.Append(' ');
                space = false;
                builder.Append(c == 'ё' || c == 'Ё' ? 'е' : c);
            }

            return builder.ToString();
        }
    }
}
