using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using PayrollClient.Services;
using Localization = PayrollClient.Services.Localization; // снимает конфликт с System.Windows.Localization

namespace PayrollClient.Views
{
    /// <summary>
    /// Небольшой диалог «отметьте нужное» со списком флажков.
    ///
    /// Используется кнопками «Состав» (график 2) и «Месяцы» (график 3),
    /// когда значений больше одного и выбор через меню был бы неудобен.
    /// Окно собирается в коде: отдельного XAML-файла нет, поэтому проект
    /// не обрастает ещё одной парой файлов.
    /// </summary>
    public class ChartValuePickerWindow : Window
    {
        private readonly List<CheckBox> _boxes = new List<CheckBox>();

        /// <summary>Отмеченные значения; пустой список — «показать всё».</summary>
        public List<string> SelectedValues { get; private set; }

        public ChartValuePickerWindow(string title, string hint,
                                      IEnumerable<string> values, IEnumerable<string> selected)
        {
            Title = title;
            Width = 460;
            Height = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = (System.Windows.Media.Brush)Application.Current.Resources["CardBg"];
            FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["AppFont"];
            UseLayoutRounding = true;
            // Диалог модальный, поэтому закрыть его можно только кнопками:
            // «Отмена» и «Применить». Крестик в заголовке оставлял бы выбор
            // неопределённым.
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;

            HashSet<string> chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected != null)
                foreach (string value in selected)
                    if (!string.IsNullOrWhiteSpace(value)) chosen.Add(value);

            bool allChosen = chosen.Count == 0;

            Grid root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // заголовок
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // подсказка
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // кнопки

            TextBlock header = new TextBlock
            {
                Text = title,
                Style = (Style)Application.Current.Resources["CardTitle"],
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            TextBlock hintBlock = new TextBlock
            {
                Text = hint ?? string.Empty,
                Style = (Style)Application.Current.Resources["HintText"],
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            Grid.SetRow(hintBlock, 1);
            root.Children.Add(hintBlock);

            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Padding = new Thickness(10)
            };
            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel items = new StackPanel();

            if (values != null)
            {
                foreach (string value in values)
                {
                    if (string.IsNullOrWhiteSpace(value)) continue;

                    CheckBox box = new CheckBox
                    {
                        Content = value,
                        IsChecked = allChosen || chosen.Contains(value),
                        Style = (Style)Application.Current.Resources["AppCheckBox"],
                        Margin = new Thickness(0, 2, 0, 2)
                    };
                    _boxes.Add(box);
                    items.Children.Add(box);
                }
            }

            scroll.Content = items;
            card.Child = scroll;
            Grid.SetRow(card, 2);
            root.Children.Add(card);

            Grid buttons = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };

            Button all = new Button
            {
                Content = Localization.T("chart.pickAll"),
                Style = (Style)Application.Current.Resources["GhostButton"],
                Margin = new Thickness(0, 0, 8, 0)
            };
            all.Click += (s, e) => { foreach (CheckBox box in _boxes) box.IsChecked = true; };
            left.Children.Add(all);

            Button none = new Button
            {
                Content = Localization.T("chart.pickNone"),
                Style = (Style)Application.Current.Resources["GhostButton"]
            };
            none.Click += (s, e) => { foreach (CheckBox box in _boxes) box.IsChecked = false; };
            left.Children.Add(none);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            Button cancel = new Button
            {
                Content = Localization.T("common.cancel"),
                Style = (Style)Application.Current.Resources["GhostButton"],
                Margin = new Thickness(0, 0, 8, 0)
            };
            cancel.Click += (s, e) => { DialogResult = false; };
            right.Children.Add(cancel);

            Button apply = new Button
            {
                Content = Localization.T("chart.pickApply"),
                Style = (Style)Application.Current.Resources["PrimaryButton"]
            };
            apply.Click += OnApplyClick;
            right.Children.Add(apply);

            buttons.Children.Add(left);
            buttons.Children.Add(right);
            Grid.SetRow(buttons, 3);
            root.Children.Add(buttons);

            SelectedValues = new List<string>(chosen);
            Content = root;
        }

        private void OnApplyClick(object sender, RoutedEventArgs e)
        {
            List<string> values = new List<string>();
            foreach (CheckBox box in _boxes)
                if (box.IsChecked == true)
                    values.Add(Convert.ToString(box.Content));

            // Ничего не выбрано — считаем, что нужно показать всё: график
            // не должен оставаться пустым из-за пустого выбора.
            SelectedValues = values.Count == 0 || values.Count == _boxes.Count
                ? new List<string>()
                : values;

            DialogResult = true;
        }
    }
}
