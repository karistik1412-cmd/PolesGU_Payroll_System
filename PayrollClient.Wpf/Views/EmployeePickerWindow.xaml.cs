using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using PayrollClient.Services;
using Localization = PayrollClient.Services.Localization; // снимает конфликт с System.Windows.Localization

namespace PayrollClient.Views
{
    // Выбор сотрудников, которые попадут в график отработки часов.
    // Нужен, когда в штате много людей и подписи на графике не читаются.
    public partial class EmployeePickerWindow : Window
    {
        private readonly List<CheckBox> _boxes = new List<CheckBox>();

        // Выбранные ФИО; пустой список означает «все сотрудники»
        public List<string> SelectedNames { get; private set; }

        public EmployeePickerWindow(IEnumerable<string> allNames, IEnumerable<string> selected)
        {
            InitializeComponent();

            Title = Localization.T("chart.pickTitle");
            lblHeader.Text = Localization.T("chart.pickTitle");
            lblHint.Text = Localization.T("chart.pickHint");

            btnAll.Content = Localization.T("chart.pickAll");
            btnNone.Content = Localization.T("chart.pickNone");
            btnCancel.Content = Localization.T("common.cancel");
            btnApply.Content = Localization.T("chart.pickApply");

            HashSet<string> chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected != null)
                foreach (string name in selected)
                    if (!string.IsNullOrWhiteSpace(name)) chosen.Add(name);

            bool allChosen = chosen.Count == 0;

            if (allNames != null)
            {
                foreach (string name in allNames)
                {
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    CheckBox box = new CheckBox
                    {
                        Content = name,
                        IsChecked = allChosen || chosen.Contains(name),
                        Style = (Style)Application.Current.Resources["AppCheckBox"],
                        Margin = new Thickness(0, 2, 0, 2)
                    };
                    _boxes.Add(box);
                    itemsHost.Children.Add(box);
                }
            }

            SelectedNames = new List<string>(chosen);
        }

        private void OnSelectAllClick(object sender, RoutedEventArgs e)
        {
            foreach (CheckBox box in _boxes) box.IsChecked = true;
        }

        private void OnSelectNoneClick(object sender, RoutedEventArgs e)
        {
            foreach (CheckBox box in _boxes) box.IsChecked = false;
        }

        private void OnApplyClick(object sender, RoutedEventArgs e)
        {
            List<string> names = new List<string>();
            foreach (CheckBox box in _boxes)
                if (box.IsChecked == true)
                    names.Add(Convert.ToString(box.Content));

            if (names.Count == 0)
            {
                MessageBox.Show(Localization.T("chart.pickEmpty"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Все отмечены — значит фильтр не нужен, показываем всех
            SelectedNames = names.Count == _boxes.Count ? new List<string>() : names;
            DialogResult = true;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
