using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using PayrollClient.Services;
using Localization = PayrollClient.Services.Localization; // снимает конфликт с System.Windows.Localization

namespace PayrollClient.Views
{
    /// <summary>
    /// Выбор листа Excel-книги при импорте табеля.
    ///
    /// В рабочей книге обычно остаются копии прошлых месяцев со старым
    /// списком сотрудников. Раньше импорт брал первый лист с шапкой «ФИО» —
    /// поэтому в табель попадали фамилии, которых в файле уже нет. Теперь
    /// программа показывает все разобранные листы и просит выбрать нужный.
    /// Окно собирается в коде, отдельного XAML нет.
    /// </summary>
    public class TimesheetSheetPickerWindow : Window
    {
        private readonly List<RadioButton> _radios = new List<RadioButton>();
        private readonly List<ExcelParseResult> _sheets;

        /// <summary>Выбранный лист; null — пользователь закрыл окно без выбора.</summary>
        public ExcelParseResult SelectedSheet { get; private set; }

        public TimesheetSheetPickerWindow(List<ExcelParseResult> sheets, int targetMonth, int targetYear)
        {
            _sheets = sheets ?? new List<ExcelParseResult>();

            Title = Localization.T("ts.sheetPickTitle");
            Width = 560;
            Height = 470;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = (System.Windows.Media.Brush)Application.Current.Resources["CardBg"];
            FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["AppFont"];
            UseLayoutRounding = true;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;

            Grid root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // заголовок
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // подсказка
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // список
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // кнопки

            TextBlock header = new TextBlock
            {
                Text = Localization.T("ts.sheetPickTitle"),
                Style = (Style)Application.Current.Resources["CardTitle"],
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            TextBlock hint = new TextBlock
            {
                Text = Localization.T("ts.sheetPickHint"),
                Style = (Style)Application.Current.Resources["HintText"],
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            Grid.SetRow(hint, 1);
            root.Children.Add(hint);

            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Padding = new Thickness(10)
            };
            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel items = new StackPanel();

            for (int i = 0; i < _sheets.Count; i++)
            {
                ExcelParseResult sheet = _sheets[i];

                RadioButton radio = new RadioButton
                {
                    Content = SheetTitle(sheet, targetMonth, targetYear),
                    GroupName = "TimesheetSheet",
                    Margin = new Thickness(0, 3, 0, 3),
                    Tag = sheet,
                    // Первым в списке идёт лист выбранного месяца — он же по умолчанию
                    IsChecked = i == 0
                };
                _radios.Add(radio);
                items.Children.Add(radio);
            }

            scroll.Content = items;
            card.Child = scroll;
            Grid.SetRow(card, 2);
            root.Children.Add(card);

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            Button cancel = new Button
            {
                Content = Localization.T("common.cancel"),
                Style = (Style)Application.Current.Resources["GhostButton"],
                Margin = new Thickness(0, 0, 8, 0)
            };
            cancel.Click += (s, e) => { DialogResult = false; };
            buttons.Children.Add(cancel);

            Button apply = new Button
            {
                Content = Localization.T("ts.sheetPickApply"),
                Style = (Style)Application.Current.Resources["PrimaryButton"]
            };
            apply.Click += OnApplyClick;
            buttons.Children.Add(apply);

            Grid.SetRow(buttons, 3);
            root.Children.Add(buttons);

            Content = root;
        }

        // Строка списка: что за лист и сколько в нём людей
        private static string SheetTitle(ExcelParseResult sheet, int targetMonth, int targetYear)
        {
            string period;
            if (sheet.DetectedMonth.HasValue)
            {
                period = string.Format("{0} {1}", MonthName(sheet.DetectedMonth.Value),
                    sheet.DetectedYear ?? targetYear);
            }
            else
            {
                period = Localization.T("ts.sheetNoPeriod");
            }

            return string.Format(Localization.T("ts.sheetPickRow"),
                sheet.SheetName, period, sheet.Entries.Count);
        }

        private static string MonthName(int month)
        {
            if (month < 1 || month > 12) return string.Empty;
            return Localization.T("month." + month);
        }

        private void OnApplyClick(object sender, RoutedEventArgs e)
        {
            foreach (RadioButton radio in _radios)
            {
                if (radio.IsChecked == true)
                {
                    SelectedSheet = radio.Tag as ExcelParseResult;
                    DialogResult = true;
                    return;
                }
            }

            DialogResult = false;
        }
    }
}
