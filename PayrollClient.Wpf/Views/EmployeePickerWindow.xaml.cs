using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PayrollClient.Services;
using Localization = PayrollClient.Services.Localization; // снимает конфликт с System.Windows.Localization

namespace PayrollClient.Views
{
    // Сотрудники одной кафедры — блок в окне выбора
    public class ChartEmployeeGroup
    {
        public string Department { get; set; }
        public List<string> Names { get; set; }

        public ChartEmployeeGroup(string department, IEnumerable<string> names)
        {
            Department = department ?? string.Empty;
            Names = names == null ? new List<string>() : new List<string>(names);
        }
    }

    // Выбор сотрудников, которые попадут в график отработки часов.
    // Нужен, когда в штате много людей и подписи на графике не читаются.
    public partial class EmployeePickerWindow : Window
    {
        private readonly List<CheckBox> _boxes = new List<CheckBox>();

        // Выбранные ФИО; пустой список означает «все сотрудники»
        public List<string> SelectedNames { get; private set; }

        // Список с группировкой по кафедрам: «Кафедра: ИТиИС» и фамилии под ней.
        // Нужен, когда показываются сотрудники нескольких кафедр — иначе
        // сплошной список не подсказывает, кто откуда.
        private readonly List<CheckBox> _groupBoxes = new List<CheckBox>();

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

        // Группировка по кафедрам. Кафедра — это заголовок с флажком:
        // отметка ставит сразу всех её сотрудников.
        public EmployeePickerWindow(List<ChartEmployeeGroup> groups, IEnumerable<string> selected)
        {
            InitializeComponent();

            Title = Localization.T("chart.pickTitle");
            lblHeader.Text = Localization.T("chart.pickTitle");
            lblHint.Text = Localization.T("chart.pickHintGrouped");

            btnAll.Content = Localization.T("chart.pickAll");
            btnNone.Content = Localization.T("chart.pickNone");
            btnCancel.Content = Localization.T("common.cancel");
            btnApply.Content = Localization.T("chart.pickApply");

            HashSet<string> chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected != null)
                foreach (string name in selected)
                    if (!string.IsNullOrWhiteSpace(name)) chosen.Add(name);

            bool allChosen = chosen.Count == 0;
            SelectedNames = new List<string>(chosen);

            if (groups == null) return;

            foreach (ChartEmployeeGroup group in groups)
            {
                StackPanel block = new StackPanel { Margin = new Thickness(0, 4, 0, 10) };

                // Заголовок кафедры — сам по себе флажок «вся кафедра»
                StackPanel caption = new StackPanel { Orientation = Orientation.Horizontal };
                CheckBox groupBox = new CheckBox
                {
                    Content = string.IsNullOrEmpty(group.Department)
                        ? Localization.T("chart.groupNoDepartment")
                        : string.Format("{0}  ({1})", group.Department, group.Names.Count),
                    Style = (Style)Application.Current.Resources["AppCheckBox"],
                    FontWeight = FontWeights.SemiBold
                };
                _groupBoxes.Add(groupBox);
                caption.Children.Add(groupBox);
                block.Children.Add(caption);

                List<CheckBox> members = new List<CheckBox>();
                foreach (string name in group.Names)
                {
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    CheckBox box = new CheckBox
                    {
                        Content = name,
                        IsChecked = allChosen || chosen.Contains(name),
                        Style = (Style)Application.Current.Resources["AppCheckBox"],
                        Margin = new Thickness(22, 1, 0, 1)
                    };
                    members.Add(box);
                    _boxes.Add(box);
                    block.Children.Add(box);
                }

                // Флажок кафедры отражает состояние своих сотрудников и
                // переключает их все сразу.
                groupBox.IsChecked = members.Count > 0 && members.All(b => b.IsChecked == true);
                bool updating = false;
                groupBox.Checked += (s, e) =>
                {
                    if (updating) return;
                    updating = true;
                    foreach (CheckBox b in members) b.IsChecked = true;
                    updating = false;
                };
                groupBox.Unchecked += (s, e) =>
                {
                    if (updating) return;
                    updating = true;
                    foreach (CheckBox b in members) b.IsChecked = false;
                    updating = false;
                };
                foreach (CheckBox b in members)
                {
                    b.Checked += (s, e) => { if (!updating) groupBox.IsChecked = members.All(x => x.IsChecked == true); };
                    b.Unchecked += (s, e) => { if (!updating) groupBox.IsChecked = false; };
                }

                itemsHost.Children.Add(block);
            }
        }

        private void OnSelectAllClick(object sender, RoutedEventArgs e)
        {
            foreach (CheckBox box in _boxes) box.IsChecked = true;
            foreach (CheckBox box in _groupBoxes) box.IsChecked = true;
        }

        private void OnSelectNoneClick(object sender, RoutedEventArgs e)
        {
            foreach (CheckBox box in _boxes) box.IsChecked = false;
            foreach (CheckBox box in _groupBoxes) box.IsChecked = false;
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

            // Все отмечены — значит фильтр не нужен, показываем всех.
            // Если список был ограничен кафедрой, «все отмечены» означает
            // «все сотрудники этой кафедры», а не все сотрудники вообще.
            SelectedNames = (names.Count == _boxes.Count && _groupBoxes.Count == 0)
                ? new List<string>()
                : names;
            DialogResult = true;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
