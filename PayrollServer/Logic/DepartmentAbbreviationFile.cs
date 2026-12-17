using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace PayrollServer.Logic
{
    /// <summary>
    /// Загрузка названий и аббревиатур кафедр из DepartmentAbbreviations.csv.
    ///
    /// Справочник лежит рядом с exe-файлом сервера (копируется при сборке),
    /// поэтому аббревиатуры можно дополнить без пересборки: достаточно
    /// отредактировать CSV и перезапустить сервер. Кодировка — UTF-8.
    ///
    /// Формат строки: «Полное название;АББРЕВИАТУРА».
    /// Строки, начинающиеся с «#», и пустые строки пропускаются.
    /// </summary>
    public static class DepartmentAbbreviationFile
    {
        public const string FileName = "DepartmentAbbreviations.csv";

        private static bool _loaded;

        /// <summary>
        /// Читает справочник из файла рядом с приложением и дополняет
        /// аббревиатуры, зашитые в код. Ошибки не считаются критичными:
        /// при отсутствии файла остаются значения из DepartmentAbbreviations.
        /// </summary>
        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            try
            {
                string path = ResolvePath();
                if (path == null) return;

                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string text = line.Trim();
                    if (text.Length == 0 || text.StartsWith("#", StringComparison.Ordinal)) continue;

                    string[] parts = text.Split(new[] { ';', '\t' }, 2);
                    if (parts.Length < 2) continue;

                    string name = parts[0].Trim();
                    string abbreviation = parts[1].Trim();
                    if (name.Length == 0 || abbreviation.Length == 0) continue;

                    DepartmentAbbreviations.Register(name, abbreviation);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[КАФЕДРЫ] Справочник аббревиатур не прочитан: " + ex.Message);
            }
        }

        // Ищем файл рядом с exe и в каталоге проекта (при запуске из Visual Studio)
        private static string ResolvePath()
        {
            List<string> candidates = new List<string>();

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(baseDir))
            {
                candidates.Add(Path.Combine(baseDir, FileName));
                candidates.Add(Path.Combine(baseDir, "..", "..", FileName));
                candidates.Add(Path.Combine(baseDir, "..", "..", "..", FileName));
            }

            string assemblyDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if (!string.IsNullOrEmpty(assemblyDir)) candidates.Add(Path.Combine(assemblyDir, FileName));

            foreach (string candidate in candidates)
            {
                try
                {
                    if (File.Exists(candidate)) return Path.GetFullPath(candidate);
                }
                catch (Exception)
                {
                    // Некорректный путь — пробуем следующий
                }
            }

            return null;
        }
    }
}
