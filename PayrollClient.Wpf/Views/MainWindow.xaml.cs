using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Newtonsoft.Json;
using PayrollClient.Controls;
using PayrollClient.Network;
using PayrollClient.Services;
using PayrollServer.Logic;
using System.ComponentModel;
using Localization = PayrollClient.Services.Localization; // снимает конфликт с System.Windows.Localization

namespace PayrollClient.Views
{
    public partial class MainWindow : Window
    {
        // --- Данные авторизованного пользователя ---
        private readonly string _userRole = "Экономист";
        private readonly int _currentUserId = -1;
        private readonly string _currentUserLogin = string.Empty;

        // --- Выбранный расчётный период ---
        private int _selectedMonth = DateTime.Now.Month;
        private int _selectedYear = DateTime.Now.Year >= 2020 && DateTime.Now.Year <= 2035
            ? DateTime.Now.Year
            : 2026;

        // --- Состояние экрана «Сотрудники» ---
        private DataTable _employees;
        private DataView _employeesView;
        private DataGrid _employeesGrid;
        private string _employeesFooter = string.Empty;

        // --- Состояние экрана «Главная» ---
        private string _homeFooter = string.Empty;


        // Данные графиков — нужны для печати (на лист строятся копии)
        private List<BarItem> _deptChartData;
        // Полный список кафедр за месяц: из него строится список выбора и
        // он же нужен, чтобы вернуться к «всем кафедрам».
        private List<BarItem> _deptChartAll;
        private DepartmentBarChart _deptChart;

        // Кафедра, выбранная на первом графике. Пустая строка — все кафедры.
        // Выбор ограничивает и график часов: в списке сотрудников остаются
        // только люди этой кафедры.
        private string _deptFilter = string.Empty;

        // К какой кафедре относился текущий список выбранных сотрудников.
        // Нужно, чтобы при смене кафедры сбросить выбор, а при простой
        // перерисовке — сохранить.
        private string _hoursDeptApplied = string.Empty;

        // Кнопка «Кафедра» в шапке первого графика
        private Button _deptButton;

        // Кнопка выбора сотрудников в шапке графика часов
        private Button _hoursPickButton;

        // График 2 «Структура фонда»: кольцо показывает сразу весь фонд,
        // выбора состава здесь нет — доли всегда все.
        private DoughnutChart _structureChart;
        private List<SliceItem> _structureAll = new List<SliceItem>();
        private List<SliceItem> _structureData;

        // График 3 «Динамика за год».
        //   _trendChart      — сам график;
        //   _trendRows       — годовая динамика по кафедрам (для выбора кафедры);
        //   _trendAllGross   — весь год по всем кафедрам (для «Все кафедры»);
        //   _trendLabels     — какие месяцы подписывать суммой; пусто — только
        //                      выбранный месяц.
        private TrendChart _trendChart;
        private DataTable _trendRows;
        private double[] _trendAllNet = new double[12];
        private double[] _trendAllGross = new double[12];
        private string _trendDeptFilter = string.Empty;
        private List<int> _trendLabels = new List<int>();
        private Button _trendDeptButton;
        private Button _trendButton;
        private double[] _trendNet = new double[12];
        private double[] _trendGross = new double[12];

        // График отработки часов и данные для него (нужны для выбора сотрудников)
        private HoursChart _hoursChart;
        private List<BarItem> _hoursData = new List<BarItem>();

        // Сотрудники, выбранные для графика часов. Пустой список — показывать всех.
        private List<string> _hoursFilter = new List<string>();

        // --- Состояние экрана «Табель» ---
        private DataTable _timesheet;
        private DataView _timesheetView;
        private DataGrid _timesheetGrid;

        // --- Состояние экрана «Расчёт зарплаты» ---
        private DataTable _payrollResult;
        private DataView _payrollView;
        private DataGrid _payrollGrid;
        private int _payrollHalf = 2;

        // Коэффициенты должностей: нужны для подсказки под формулой расчёта.
        // Загружаются один раз: подсказка перестраивается при каждой смене
        // этапа выплаты, и без флага справочник запрашивался бы каждый раз.
        private DataTable _positionCoefficients;
        private bool _positionCoefficientsLoaded;

        // «Сотрудник — должность» для расшифровки оклада в строке расчёта
        private readonly Dictionary<int, string> _employeePositions = new Dictionary<int, string>();

        // --- Состояние экрана «Пользователи» ---
        private DataTable _users;
        private DataView _usersView;
        private DataGrid _usersGrid;

        // Пока окно загружается, обработчики выбора пунктов меню не должны
        // запускать построение экранов (иначе экран строится дважды).
        private bool _ready;

        // Подавление реакции на программную установку периода

        // Текущая подпись выбранного этапа справа от кружков
        private TextBlock _stageHint;

        // Плашка «табеля за месяц нет» над таблицей расчёта
        private Border _payrollNotice;

        // Подсказка под таблицей расчёта. Перестраивается при смене этапа:
        // у аванса и у месяца разные формулы, и подпись должна меняться
        // вместе с таблицей, а не оставаться от предыдущего этапа.
        private StackPanel _formulaHost;

        // Подавление реакции на программную установку этапа выплаты
        private bool _suppressStageChange;

        // Соответствие «безопасное имя -> исходное имя с сервера».
        // Нужно при сохранении в БД: сервер ищет колонки по исходным названиям.
        private readonly Dictionary<string, string> _originalColumns = new Dictionary<string, string>(StringComparer.Ordinal);
        private string _columnScope = string.Empty;

        public MainWindow(string authData)
        {
            InitializeComponent();

            string[] parts = (authData ?? string.Empty).Split('|');
            if (parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0])) _userRole = parts[0].Trim();
            int parsedId;
            if (parts.Length > 1 && int.TryParse(parts[1], out parsedId)) _currentUserId = parsedId;
            if (parts.Length > 2) _currentUserLogin = parts[2];

            ApplyLocalization();
            BuildPeriodSelectors();
            ShowHomeScreen();

            _ready = true;
            navHome.IsChecked = true;

            // При изменении размера окна графики перерисовываются под новую ширину
            SizeChanged += (s, e) =>
            {
                if (_ready && navHome.IsChecked == true) ShowHomeScreen();
            };
        }

        // =====================================================================
        //  Локализация оболочки
        // =====================================================================
        private void ApplyLocalization()
        {
            Title = string.Format("ПолесГУ — {0} | {1} ({2})",
                Localization.T("shell.brandSub"),
                Localization.T("users.role").ToLowerInvariant(),
                Localization.RoleText(_userRole));

            string caption = !string.IsNullOrEmpty(_currentUserLogin)
                ? string.Format("{0} · {1}", _currentUserLogin, Localization.RoleText(_userRole))
                : string.Format("{0}: {1}", Localization.T("users.role"), Localization.RoleText(_userRole));

            Title = string.Format(Localization.T("app.title"), caption);

            lblBrand.Text = Localization.T("shell.brand");
            lblBrandSub.Text = Localization.T("shell.brandSub");
            lblRoleInfo.Text = caption;
            btnLogout.Content = Localization.T("shell.logout");

            navHome.Content = Localization.T("menu.home");
            navEmployees.Content = Localization.T("menu.employees");
            navTimesheet.Content = Localization.T("menu.timesheet");
            navPayroll.Content = Localization.T("menu.payroll");
            navUsers.Content = Localization.T("menu.users");

            // Разделы, доступные только бухгалтеру и администратору
            bool canPayroll = _userRole == "Бухгалтер" || _userRole == "Администратор";
            navTimesheet.Visibility = canPayroll ? Visibility.Visible : Visibility.Collapsed;
            navPayroll.Visibility = canPayroll ? Visibility.Visible : Visibility.Collapsed;
            navUsers.Visibility = _userRole == "Администратор" ? Visibility.Visible : Visibility.Collapsed;

            txtSearch.Tag = Localization.T("common.search"); // подсказка внутри поля
        }

        // Период выбирается в два шага: сначала год, затем месяц.
        // Годы и месяцы, которые ещё не наступили, в списки не попадают,
        // поэтому выбрать будущий период нельзя.
        // Дата выбирается в два шага через меню кнопки:
        //   шаг 1 — нажали кнопку, в меню годы (с текущего и ниже);
        //   шаг 2 — выбрали год, меню сразу открывается снова, но уже
        //           с месяцами этого года;
        //   шаг 3 — выбрали месяц, меню закрывается, на кнопке стоит дата.
        // Будущих годов и месяцев в списках нет.
        private void BuildPeriodSelectors()
        {
            DateTime today = DateTime.Today;
            const int startYear = 2020;

            if (_selectedYear < startYear || _selectedYear > today.Year) _selectedYear = today.Year;
            if (!PeriodExists(_selectedMonth, _selectedYear))
            {
                _selectedYear = today.Year;
                _selectedMonth = today.Month;
            }

            UpdatePeriodText();
        }

        private bool PeriodExists(int month, int year)
        {
            DateTime today = DateTime.Today;
            if (year < 2020 || year > today.Year) return false;
            if (month < 1 || month > 12) return false;
            if (year == today.Year && month > today.Month) return false;
            return true;
        }

        // На кнопке — выбранная дата
        private void UpdatePeriodText()
        {
            lblPeriodText.Text = string.Format("{0} {1}",
                Localization.T("month." + _selectedMonth), _selectedYear);
        }

        // Открывает меню с годами
        private void OnPeriodButtonClick(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = BuildYearMenu();
            menu.PlacementTarget = btnPeriod;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private ContextMenu BuildYearMenu()
        {
            DateTime today = DateTime.Today;
            const int startYear = 2020;

            ContextMenu menu = new ContextMenu();
            foreach (int year in Enumerable.Range(startYear, today.Year - startYear + 1).Reverse())
            {
                int chosen = year;
                MenuItem item = new MenuItem
                {
                    Header = chosen + " г.",
                    FontWeight = chosen == _selectedYear ? FontWeights.SemiBold : FontWeights.Normal
                };
                item.Click += (s, e) =>
                {
                    _selectedYear = chosen;

                    // Сразу показываем месяцы этого года — без лишнего нажатия
                    ContextMenu months = BuildMonthMenu(chosen);
                    months.PlacementTarget = btnPeriod;
                    months.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                    months.IsOpen = true;
                };
                menu.Items.Add(item);
            }
            return menu;
        }

        private ContextMenu BuildMonthMenu(int year)
        {
            DateTime today = DateTime.Today;
            int lastMonth = year == today.Year ? today.Month : (year > today.Year ? 0 : 12);

            ContextMenu menu = new ContextMenu();
            for (int month = 1; month <= lastMonth; month++)
            {
                int chosen = month;
                MenuItem item = new MenuItem
                {
                    Header = Localization.T("month." + chosen),
                    FontWeight = (chosen == _selectedMonth && year == _selectedYear)
                        ? FontWeights.SemiBold : FontWeights.Normal
                };
                item.Click += (s, e) =>
                {
                    bool changed = chosen != _selectedMonth || year != _selectedYear;
                    _selectedMonth = chosen;
                    _selectedYear = year;
                    UpdatePeriodText();
                    if (changed) LoadCurrentScreen();
                };
                menu.Items.Add(item);
            }
            return menu;
        }

        // Перезагрузка открытого раздела после смены периода
        private void LoadCurrentScreen()
        {
            RefreshStageHint();

            // Незавершённая правка ячейки фиксируется до перезагрузки данных,
            // иначе введённое удержание пропадает при смене периода
            CommitTimesheetEdit();

            if (navHome.IsChecked == true) ShowHomeScreen();
            else if (navEmployees.IsChecked == true) LoadEmployees();
            else if (navTimesheet.IsChecked == true) LoadTimesheet();
            else if (navPayroll.IsChecked == true) LoadPayroll();
            else if (navUsers.IsChecked == true) LoadUsers();
        }

        private void OnSearchChanged(object sender, TextChangedEventArgs e)
        {
            if (navEmployees.IsChecked == true) ApplyEmployeeFilter();
            else if (navTimesheet.IsChecked == true) ApplyTimesheetFilter();
            else if (navUsers.IsChecked == true) ApplyUsersFilter();
            else if (navPayroll.IsChecked == true) ApplyPayrollFilter();
        }

        // =====================================================================
        //  Общие помощники разметки
        // =====================================================================
        private static SolidColorBrush Res(string key)
        {
            return (SolidColorBrush)Application.Current.Resources[key];
        }

        private void SetHeader(string title, string subtitle)
        {
            lblPageTitle.Text = title;
            lblPageSubtitle.Text = subtitle ?? string.Empty;
            lblPageSubtitle.Visibility = string.IsNullOrWhiteSpace(subtitle)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private Button AddAction(string text, string styleKey, RoutedEventHandler click)
        {
            Button button = new Button
            {
                Content = text,
                Style = (Style)Application.Current.Resources[styleKey],
                Margin = new Thickness(0, 0, 10, 0),
                MinWidth = ButtonMetrics.Measure(null) // ширина уточняется ниже по тексту
            };
            if (click != null) button.Click += click;
            button.MinWidth = ButtonMetrics.Measure(button);
            actionBar.Children.Add(button);
            return button;
        }

        private void ResetToolbar(bool showSearch = true, bool showPeriod = true)
        {
            actionBar.Children.Clear();

            // Порядок на всех экранах одинаковый: сначала поиск, затем дата.
            // Если поиска нет (например, «Главная»), строка начинается с даты.
            searchPanel.Visibility = showSearch ? Visibility.Visible : Visibility.Collapsed;
            btnPeriod.Visibility = showPeriod ? Visibility.Visible : Visibility.Collapsed;

            // Порядок в строке: сначала поиск, затем дата («Дата:» + поле периода).
            // Подпись стоит прямо перед полем периода, поэтому её ширина входит
            // в колонку с полями и ничего не сдвигает.
            lblMonthCaption.Text = Localization.T("common.date") + ":";
            lblMonthCaption.Visibility = showPeriod ? Visibility.Visible : Visibility.Collapsed;
        }

        private Border CreateCard(string title, string subtitle, out StackPanel body)
        {
            Border card = new Border { Style = (Style)Application.Current.Resources["Card"], Margin = new Thickness(6) };
            Grid inner = new Grid();
            inner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            inner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock titleBlock = new TextBlock { Text = title, Style = (Style)Application.Current.Resources["CardTitle"] };
            Grid.SetColumn(titleBlock, 0);
            header.Children.Add(titleBlock);

            TextBlock subBlock = new TextBlock
            {
                Text = subtitle ?? string.Empty,
                Style = (Style)Application.Current.Resources["HintText"],
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(subBlock, 1);
            header.Children.Add(subBlock);

            body = new StackPanel();
            Grid.SetRow(header, 0);
            Grid.SetRow(body, 1);
            inner.Children.Add(header);
            inner.Children.Add(body);
            card.Child = inner;
            return card;
        }

        // =====================================================================
        //  ЭКРАН 1: ГЛАВНАЯ
        // =====================================================================
        private void ShowHomeScreen()
        {
            SetHeader(Localization.T("home.welcome", Localization.RoleText(_userRole)),
                      Localization.T("home.subtitle"));
            ResetToolbar(showSearch: false);
            AddAction(Localization.T("chart.refresh"), "PrimaryButton", (s, e) => ShowHomeScreen());
            AddAction(Localization.T("chart.print"), "OutlineButton", OnPrintCharts);

            pageHost.Children.Clear();
            pageHost.RowDefinitions.Clear();

            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };

            Grid content = new Grid();
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // KPI
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // справка
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // язык
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // графики

            // --- 1. Показатели ---
            Grid kpi = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            int kpiColumns = _userRole == "Администратор" ? 4 : 3;
            for (int i = 0; i < kpiColumns; i++)
                kpi.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            string empCount = "—";
            string userCount = "—";
            string deptCount = "—";
            string fundText = "0,00";
            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(
                    new NetworkMessage { Command = "GET_DASHBOARD" });
                if (response != null && response.IsSuccess && !string.IsNullOrEmpty(response.Data))
                {
                    string[] stats = response.Data.Split('|');
                    if (stats.Length > 0) empCount = stats[0];
                    if (stats.Length > 1) userCount = stats[1];
                    if (stats.Length > 2)
                    {
                        decimal totalFund;
                        if (decimal.TryParse(stats[2].Replace(',', '.'), NumberStyles.Any,
                                CultureInfo.InvariantCulture, out totalFund))
                            fundText = Math.Round(totalFund, 2).ToString("N2");
                    }
                    if (stats.Length > 3) deptCount = stats[3];
                }
            }
            catch (Exception)
            {
                // Сервер недоступен — показываем прочерки
            }

            // Экономисту раздел «Пользователи» закрыт, поэтому и число учётных
            // записей ему не показывается: карточка собирается только для тех,
            // кому этот раздел доступен, а оставшиеся растягиваются на всю ширину.
            bool canSeeUsers = _userRole == "Администратор";
            var cards = new List<Action<int>>
            {
                col => AddStatCard(kpi, col, Localization.T("home.kpiEmployees"), empCount,
                                   Localization.T("home.kpiEmployeesCap")),
                col => AddStatCard(kpi, col, Localization.T("home.kpiDepts"), deptCount,
                                   Localization.T("home.kpiDeptsCap")),
            };
            if (canSeeUsers)
            {
                cards.Add(col => AddStatCard(kpi, col, Localization.T("home.kpiUsers"), userCount,
                                             Localization.T("home.kpiUsersCap")));
            }
            cards.Add(col => AddStatCard(kpi, col, Localization.T("home.kpiFund"), fundText + " р.",
                                         Localization.T("home.kpiFundCap")));

            for (int i = 0; i < cards.Count; i++)
                cards[i](i);
            Grid.SetRow(kpi, 0);
            content.Children.Add(kpi);

            // --- 2. Справка по периоду ---
            Border info = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Margin = new Thickness(6),
                Padding = new Thickness(20, 14, 20, 14)
            };
            StackPanel infoBody = new StackPanel();
            infoBody.Children.Add(new TextBlock
            {
                Text = Localization.T("home.infoTitle", MonthName(DateTime.Today.Month), DateTime.Today.Year,
                    DateTime.Today.ToString("dd.MM.yyyy")),
                Style = (Style)Application.Current.Resources["CardTitle"],
                Margin = new Thickness(0, 0, 0, 8)
            });
            int workDays = CountWorkingDaysLocal(DateTime.Today.Year, DateTime.Today.Month);
            decimal teacherHours = Math.Round(workDays * 7.2m, 1);
            infoBody.Children.Add(new TextBlock
            {
                Text = Localization.T("home.infoNorm", workDays, teacherHours.ToString("0.#")),
                FontSize = 11.5, Foreground = Res("TextPrimary"), Margin = new Thickness(0, 0, 0, 4)
            });
            infoBody.Children.Add(new TextBlock
            {
                Text = Localization.T("home.infoSchedule", PayoutStageText()),
                FontSize = 11.5, Foreground = Res("TextPrimary"), Margin = new Thickness(0, 0, 0, 4)
            });
            infoBody.Children.Add(new TextBlock
            {
                Text = Localization.T("home.infoRules"),
                FontSize = 11, Foreground = Res("TextSecondary"), TextWrapping = TextWrapping.Wrap
            });
            info.Child = infoBody;
            Grid.SetRow(info, 1);
            content.Children.Add(info);

            // --- 3. Выбор языка ---
            Border langCard = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Margin = new Thickness(6),
                Padding = new Thickness(20, 12, 20, 12)
            };
            Grid langGrid = new Grid();
            langGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            langGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            langGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock langCaption = new TextBlock
            {
                Text = Localization.T("lang.caption"),
                Style = (Style)Application.Current.Resources["FieldLabel"],
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(langCaption, 0);
            langGrid.Children.Add(langCaption);

            ComboBox cmbLanguage = new ComboBox
            {
                Style = (Style)Application.Current.Resources["AppComboBox"],
                Width = 190
            };
            cmbLanguage.Items.Add(new ComboBoxItem { Content = Localization.DisplayName(AppLanguage.Russian), Tag = AppLanguage.Russian });
            cmbLanguage.Items.Add(new ComboBoxItem { Content = Localization.DisplayName(AppLanguage.English), Tag = AppLanguage.English });
            cmbLanguage.Items.Add(new ComboBoxItem { Content = Localization.DisplayName(AppLanguage.Belarusian), Tag = AppLanguage.Belarusian });
            cmbLanguage.SelectedIndex = (int)Localization.Current;
            cmbLanguage.SelectionChanged += OnLanguageChanged;
            Grid.SetColumn(cmbLanguage, 1);
            langGrid.Children.Add(cmbLanguage);

            TextBlock langHint = new TextBlock
            {
                Text = Localization.T("lang.hint"),
                Style = (Style)Application.Current.Resources["HintText"],
                Margin = new Thickness(16, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(langHint, 2);
            langGrid.Children.Add(langHint);

            langCard.Child = langGrid;
            Grid.SetRow(langCard, 2);
            content.Children.Add(langCard);

            // --- 4. Графики 2×2 ---
            Grid chartsGrid = new Grid { Margin = new Thickness(0) };
            chartsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            chartsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            chartsGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(330) });
            chartsGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(330) });

            DepartmentBarChart deptChart = new DepartmentBarChart();
            DoughnutChart structureChart = new DoughnutChart();
            TrendChart trendChart = new TrendChart();
            HoursChart hoursChart = new HoursChart();

            _hoursChart = hoursChart;

            Border card1 = CreateChartCard(Localization.T("chart.title1"), deptChart,
                                           showEmployeePicker: false, showDepartmentPicker: true);
            // У кольца (график 2) выбора нет: структура фонда всегда показана
            // целиком. У динамики (график 3) в шапке две кнопки — кафедра
            // и месяцы, как у первого графика.
            Border card2 = CreateChartCard(Localization.T("chart.title2"), structureChart);
            Border card3 = CreateChartCard(Localization.T("chart.title3"), trendChart,
                                           showTrendDeptPicker: true, showTrendPicker: true);
            Border card4 = CreateChartCard(Localization.T("chart.title4"), hoursChart,
                                           showEmployeePicker: true);

            Grid.SetRow(card1, 0); Grid.SetColumn(card1, 0);
            Grid.SetRow(card2, 0); Grid.SetColumn(card2, 1);
            Grid.SetRow(card3, 1); Grid.SetColumn(card3, 0);
            Grid.SetRow(card4, 1); Grid.SetColumn(card4, 1);
            chartsGrid.Children.Add(card1);
            chartsGrid.Children.Add(card2);
            chartsGrid.Children.Add(card3);
            chartsGrid.Children.Add(card4);

            // Подсказка над графиками: почему часть из них пуста
            _chartHint = new TextBlock
            {
                Style = (Style)Application.Current.Resources["HintText"],
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4, 0, 4, 6),
                Visibility = Visibility.Collapsed
            };

            StackPanel chartsBlock = new StackPanel();
            chartsBlock.Children.Add(_chartHint);
            chartsBlock.Children.Add(chartsGrid);

            Grid.SetRow(chartsBlock, 3);
            content.Children.Add(chartsBlock);

            scroll.Content = content;
            pageHost.Children.Add(scroll);

            // Итоговая строка одна — закреплённая внизу окна (lblFooter).
            // Второй такой же строки под графиками больше нет.
            LoadCharts(deptChart, structureChart, trendChart, hoursChart, lblFooter);
        }

        // Печать дашборда: сначала окно предпросмотра, затем печать.
        // Документ — обычный XPS/Flow-документ, который открывается любым
        // просмотрщиком, поэтому подходит и для сохранения в PDF через
        // «Microsoft Print to PDF», установленный в Windows по умолчанию.
        private void OnPrintCharts(object sender, RoutedEventArgs e)
        {
            try
            {
                FixedDocument document = BuildChartDocument();
                ChartPrintPreviewWindow preview = new ChartPrintPreviewWindow(document);
                preview.Owner = this;
                preview.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.error") + "\n" + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Собирает страницу с графиками: заголовок, период и четыре графика.
        // Размер страницы — A4 в точках (96 dpi).
        private FixedDocument BuildChartDocument()
        {
            // A4 в точках (96 dpi). Поля по 30 pt: лист целиком виден в окне
            // предпросмотра, а четыре графика помещаются на одной странице.
            const double pageWidth = 794;   // 210 мм
            const double pageHeight = 1123; // 297 мм
            const double margin = 30;

            FixedDocument document = new FixedDocument();
            document.DocumentPaginator.PageSize = new Size(pageWidth, pageHeight);

            FixedPage page = new FixedPage
            {
                Width = pageWidth,
                Height = pageHeight,
                Background = Brushes.White
            };

            // Сетка 2×2: два графика в ряд — так они крупнее, чем в колонку
            Grid content = new Grid { Margin = new Thickness(margin) };
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });  // заголовок
            content.RowDefinitions.Add(new RowDefinition());                             // графики
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });  // итог

            // Один заголовок листа: раньше над ним стоял второй («Графики фонда
            // оплаты труда»), который перекрывал дату и дублировал название
            // первого графика.
            StackPanel header = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };

            header.Children.Add(new TextBlock
            {
                Text = string.Format(Localization.T("chart.sheetTitle"),
                    MonthName(_selectedMonth).ToLower(), _selectedYear),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black
            });

            header.Children.Add(new TextBlock
            {
                Text = string.Format(Localization.T("chart.formedAt"),
                    DateTime.Now.ToString("dd.MM.yyyy HH:mm")),
                FontSize = 8.5,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 2, 0, 0)
            });

            Grid.SetRow(header, 0);
            Grid.SetColumnSpan(header, 2);
            content.Children.Add(header);

            Grid charts = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            charts.ColumnDefinitions.Add(new ColumnDefinition());
            charts.ColumnDefinitions.Add(new ColumnDefinition());
            charts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            charts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            int[,] layout = { { 1, 0, 0 }, { 2, 0, 1 }, { 3, 1, 0 }, { 4, 1, 1 } };
            for (int i = 0; i < 4; i++)
            {
                // На листе номер не нужен: заголовок и так подписан,
                // а «1.», «2.» — это нумерация экрана «Главная».
                string title = Localization.T("chart.title" + layout[i, 0])
                    .Replace(layout[i, 0] + ". ", string.Empty);
                Border cell = PrintChartBlock(title, layout[i, 0]);
                Grid.SetRow(cell, layout[i, 1]);
                Grid.SetColumn(cell, layout[i, 2]);
                charts.Children.Add(cell);
            }

            Grid.SetRow(charts, 1);
            Grid.SetColumnSpan(charts, 2);
            content.Children.Add(charts);

            if (!string.IsNullOrWhiteSpace(_homeFooter))
            {
                TextBlock footer = new TextBlock
                {
                    Text = _homeFooter,
                    FontSize = 9,
                    Foreground = Brushes.Black,
                    Margin = new Thickness(0, 10, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                };
                Grid.SetRow(footer, 2);
                Grid.SetColumnSpan(footer, 2);
                content.Children.Add(footer);
            }

            page.Children.Add(content);

            // Размечаем страницу заранее: графики строят рисунок по фактическому
            // размеру, а без Measure/Arrange он нулевой и рисунок не появляется.
            Size pageSize = new Size(pageWidth, pageHeight);
            page.Measure(pageSize);
            page.Arrange(new Rect(pageSize));
            page.UpdateLayout();

            // PageContent наполняется через IAddChild — так же, как в XAML:
            // свойства Child у него нет.
            PageContent pageContent = new PageContent();
            ((System.Windows.Markup.IAddChild)pageContent).AddChild(page);
            document.Pages.Add(pageContent);

            return document;
        }

        // Блок графика для печати: подпись и отдельная копия графика.
        // Копия нужна, чтобы не переносить графики с экрана на лист: они
        // остаются на своих местах, а на бумаге строятся заново в нужном размере.
        private Border PrintChartBlock(string title, int kind)
        {
            // Высота графика на листе фиксированная: страница печати измеряется
            // без ограничения по высоте, и «звёздная» строка схлопнулась бы в 0.
            // 330 pt × 2 ряда + поля + шапка = лист A4 целиком.
            // При 400 pt нижний ряд уходил за край страницы и обрезался.
            const double chartHeight = 330;

            Grid block = new Grid { Margin = new Thickness(4) };
            block.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            block.RowDefinitions.Add(new RowDefinition { Height = new GridLength(chartHeight) });

            TextBlock caption = new TextBlock
            {
                Text = title,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.Black,
                Margin = new Thickness(0, 0, 0, 3),
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(caption, 0);
            block.Children.Add(caption);

            FrameworkElement copy = CreatePrintChartCopy(kind);
            if (copy != null)
            {
                // Копия строится заново в размере ячейки: на экране график
                // мог быть другого размера, а на листе он должен заполнить место.
                copy.HorizontalAlignment = HorizontalAlignment.Stretch;
                copy.VerticalAlignment = VerticalAlignment.Stretch;
                copy.Height = chartHeight;
                Grid.SetRow(copy, 1);
                block.Children.Add(copy);
            }

            return new Border
            {
                BorderBrush = Brushes.Gainsboro,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                Child = block
            };
        }

        // Новый экземпляр того же графика с теми же данными
        // kind: 1 — по кафедрам, 2 — структура фонда, 3 — динамика, 4 — часы.
        // Данные подставляются всегда: если сотрудники для графика часов не
        // выбраны, берутся все, а для 3-го графика — весь год, а не только
        // месяцы, где уже были начисления.
        private FrameworkElement CreatePrintChartCopy(int kind)
        {
            if (kind == 4)
            {
                HoursChart copy = new HoursChart();
                // На лист попадает то же, что видно на экране: с учётом
                // выбранной кафедры и выбранных сотрудников.
                IEnumerable<BarItem> items = _hoursFilter.Count == 0
                    ? HoursSource()
                    : HoursSource().Where(i => _hoursFilter.Any(n =>
                        string.Equals(n, i.Label, StringComparison.OrdinalIgnoreCase)));
                if (items != null && items.Any()) copy.SetData(items);
                return copy;
            }

            if (kind == 1)
            {
                DepartmentBarChart copy = new DepartmentBarChart();
                if (_deptChartData != null && _deptChartData.Count > 0) copy.SetData(_deptChartData);
                return copy;
            }

            if (kind == 2)
            {
                DoughnutChart copy = new DoughnutChart();
                if (_structureData != null && _structureData.Count > 0) copy.SetData(_structureData);
                return copy;
            }

            if (kind == 3)
            {
                TrendChart copy = new TrendChart();
                double[] net = _trendNet ?? new double[12];
                double[] gross = _trendGross ?? new double[12];
                copy.SetData(net, gross, _selectedMonth, _trendLabels, _trendLabels.Count > 1);
                return copy;
            }

            return null;
        }

        private void AddStatCard(Grid host, int column, string title, string value, string caption)
        {
            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Margin = new Thickness(6)
            };
            StackPanel body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = title.ToUpperInvariant(),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = Res("TextSecondary")
            });
            body.Children.Add(new TextBlock
            {
                Text = value,
                Style = (Style)Application.Current.Resources["KpiValue"],
                Margin = new Thickness(0, 6, 0, 2)
            });
            body.Children.Add(new TextBlock
            {
                Text = caption,
                FontSize = 10,
                Foreground = Res("TextSecondary"),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            card.Child = body;

            Grid.SetColumn(card, column);
            host.Children.Add(card);
        }

        // Выбор сотрудников для графика отработки часов.
        // Если на первом графике выбрана кафедра, в списке только её сотрудники.
        private void OnPickChartEmployees(object sender, RoutedEventArgs e)
        {
            if (_hoursData == null || _hoursData.Count == 0)
            {
                MessageBox.Show(Localization.T("chart.emptyEmployees"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Сотрудники группируются по кафедрам: когда кафедр несколько,
            // по фамилии не понять, кто к какой относится.
            List<ChartEmployeeGroup> groups = HoursSource()
                .GroupBy(i => string.IsNullOrWhiteSpace(i.Group) ? string.Empty : i.Group)
                .OrderBy(g => g.Key, StringComparer.CurrentCulture)
                .Select(g => new ChartEmployeeGroup(
                    g.Key,
                    g.Select(i => i.Label)
                     .Where(n => !string.IsNullOrWhiteSpace(n))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(n => n, StringComparer.CurrentCulture)))
                .ToList();

            int totalNames = groups.Sum(g => g.Names.Count);
            if (totalNames == 0)
            {
                MessageBox.Show(Localization.T("chart.deptNoEmployees"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Одна кафедра — список без заголовков, несколько — с группировкой
            EmployeePickerWindow picker = groups.Count == 1
                ? new EmployeePickerWindow(groups[0].Names, _hoursFilter)
                : new EmployeePickerWindow(groups, _hoursFilter);
            picker.Owner = this;
            if (picker.ShowDialog() != true) return;

            List<string> chosen = picker.SelectedNames ?? new List<string>();

            // Ничего не изменилось — не перерисовываем график зря
            if (chosen.Count == _hoursFilter.Count &&
                chosen.All(n => _hoursFilter.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase))))
                return;

            _hoursFilter = chosen;
            ApplyHoursFilter();
        }

        // Подпись кнопки выбора сотрудников сразу показывает, из кого выбираем:
        // при выбранной кафедре — только её сотрудники.
        private string EmployeePickerCaption()
        {
            if (_deptFilter.Length == 0) return Localization.T("chart.pick");

            return string.Format("{0}: {1}", Localization.T("chart.pick"), _deptFilter);
        }

        private void RefreshEmployeePickerCaption()
        {
            if (_hoursPickButton != null) _hoursPickButton.Content = EmployeePickerCaption();
        }

        // Перерисовывает график часов с учётом выбранной кафедры и сотрудников
        private void ApplyHoursFilter()
        {
            RefreshEmployeePickerCaption();

            if (_hoursChart == null) return;

            List<BarItem> source = HoursSource();

            if (_hoursFilter.Count == 0)
            {
                if (source.Count == 0) _hoursChart.ShowEmpty(Localization.T("chart.emptyEmployees"));
                else _hoursChart.SetData(source);
                return;
            }

            HashSet<string> allowed = new HashSet<string>(_hoursFilter, StringComparer.OrdinalIgnoreCase);
            List<BarItem> filtered = source.Where(i => allowed.Contains(i.Label)).ToList();

            if (filtered.Count == 0) _hoursChart.ShowEmpty(Localization.T("chart.pickEmpty"));
            else _hoursChart.SetData(filtered);
        }

        // Сотрудники для графика часов: если на первом графике выбрана
        // кафедра — только люди этой кафедры.
        private List<BarItem> HoursSource()
        {
            if (_deptFilter.Length == 0) return _hoursData;

            return _hoursData
                .Where(i => string.Equals(i.Group ?? string.Empty, _deptFilter, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        // Выбор кафедры для первого графика: меню со списком кафедр за месяц
        private void OnPickChartDepartment(object sender, RoutedEventArgs e)
        {
            List<BarItem> departments = _deptChartAll ?? new List<BarItem>();
            if (departments.Count == 0)
            {
                MessageBox.Show(NoPayrollText("chart.emptyMonth"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            ContextMenu menu = new ContextMenu();

            MenuItem all = new MenuItem
            {
                Header = Localization.T("chart.deptAll"),
                Padding = new Thickness(10, 4, 16, 4),
                FontWeight = _deptFilter.Length == 0 ? FontWeights.SemiBold : FontWeights.Normal
            };
            all.Click += (s, ev) => SetDepartmentFilter(string.Empty);
            menu.Items.Add(all);
            menu.Items.Add(new Separator());

            // Кафедры — от большей суммы к меньшей: так видно, где больше фонд
            foreach (BarItem item in departments.OrderByDescending(d => d.Primary))
            {
                string label = item.Label;
                MenuItem entry = new MenuItem
                {
                    Header = string.Format("{0}  —  {1} р.", label, item.Primary.ToString("N2")),
                    Padding = new Thickness(10, 4, 16, 4),
                    FontWeight = string.Equals(label, _deptFilter, StringComparison.OrdinalIgnoreCase)
                        ? FontWeights.SemiBold : FontWeights.Normal
                };
                entry.Click += (s, ev) => SetDepartmentFilter(label);
                menu.Items.Add(entry);
            }

            Button button = sender as Button;
            menu.PlacementTarget = (UIElement)button ?? (UIElement)_deptChart;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        // Применяет выбранную кафедру к обоим графикам
        private void SetDepartmentFilter(string department)
        {
            string next = department ?? string.Empty;
            if (string.Equals(next, _deptFilter, StringComparison.OrdinalIgnoreCase)) return;

            _deptFilter = next;

            // Сотрудники другой кафедры в графике часов больше не показываются
            if (!string.Equals(_hoursDeptApplied, _deptFilter, StringComparison.OrdinalIgnoreCase))
            {
                _hoursFilter.Clear();
                _hoursDeptApplied = _deptFilter;
            }

            ApplyDepartmentFilter();
            ApplyHoursFilter();
        }

        // График 2 «Структура фонда» показывает фонд целиком: все доли всегда
        // на месте, отдельного выбора состава здесь нет.
        private void ApplyStructureData()
        {
            if (_structureChart == null) return;

            List<SliceItem> all = _structureAll ?? new List<SliceItem>();
            _structureData = all;
            _structureChart.SetData(all);
        }

        // =====================================================================
        //  График 3: какие месяцы подписывать суммой
        // =====================================================================
        private void OnPickTrendMonths(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = new ContextMenu();

            MenuItem current = new MenuItem
            {
                Header = Localization.T("chart.monthsCurrent"),
                Padding = new Thickness(10, 4, 16, 4),
                FontWeight = _trendLabels.Count == 0 ? FontWeights.SemiBold : FontWeights.Normal
            };
            current.Click += (s, ev) => SetTrendLabels(new List<int>());
            menu.Items.Add(current);

            MenuItem allFilled = new MenuItem
            {
                Header = Localization.T("chart.monthsFilled"),
                Padding = new Thickness(10, 4, 16, 4)
            };
            allFilled.Click += (s, ev) => SetTrendLabels(FilledMonths());
            menu.Items.Add(allFilled);

            MenuItem choose = new MenuItem
            {
                Header = Localization.T("chart.monthsPick"),
                Padding = new Thickness(10, 4, 16, 4)
            };
            choose.Click += (s, ev) => PickTrendFromDialog();
            menu.Items.Add(choose);

            menu.Items.Add(new Separator());

            // Отдельные месяцы: отметили один — подпись только у него
            for (int month = 1; month <= 12; month++)
            {
                int chosen = month;
                MenuItem entry = new MenuItem
                {
                    Header = Localization.T("month." + month),
                    Padding = new Thickness(10, 4, 16, 4),
                    FontWeight = _trendLabels.Count == 1 && _trendLabels[0] == month
                        ? FontWeights.SemiBold : FontWeights.Normal
                };
                entry.Click += (s, ev) => SetTrendLabels(new List<int> { chosen });
                menu.Items.Add(entry);
            }

            Button button = sender as Button;
            menu.PlacementTarget = (UIElement)button ?? (UIElement)_trendChart;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private void PickTrendFromDialog()
        {
            List<string> names = new List<string>();
            for (int month = 1; month <= 12; month++) names.Add(Localization.T("month." + month));

            List<string> selected = _trendLabels.Select(m => Localization.T("month." + m)).ToList();

            ChartValuePickerWindow picker = new ChartValuePickerWindow(
                Localization.T("chart.monthsPick"), Localization.T("chart.monthsHint"), names, selected);
            picker.Owner = this;
            if (picker.ShowDialog() != true) return;

            List<string> chosen = picker.SelectedValues ?? new List<string>();
            List<int> months = new List<int>();
            for (int month = 1; month <= 12; month++)
                if (chosen.Any(c => string.Equals(c, Localization.T("month." + month), StringComparison.OrdinalIgnoreCase)))
                    months.Add(month);

            SetTrendLabels(months);
        }

        private void SetTrendLabels(List<int> months)
        {
            _trendLabels = months == null ? new List<int>() : months.Distinct().OrderBy(m => m).ToList();
            ApplyTrendLabels();
        }

        // Месяцы, за которые есть начисления: их и подписываем по умолчанию
        private List<int> FilledMonths()
        {
            List<int> months = new List<int>();
            double[] gross = _trendGross ?? new double[12];
            double[] net = _trendNet ?? new double[12];
            for (int i = 0; i < 12; i++)
                if (gross[i] > 0 || net[i] > 0) months.Add(i + 1);
            return months.Count == 0 ? new List<int> { _selectedMonth } : months;
        }

        // ---------------------------------------------------------------------
        //  Кафедра на графике динамики
        // ---------------------------------------------------------------------

        // Кафедры, которые есть в годовой динамике, — по алфавиту.
        private List<string> TrendDepartments()
        {
            List<string> names = new List<string>();
            if (_trendRows == null) return names;

            DataColumn column = FindColumn(_trendRows, "Кафедра");
            if (column == null) return names;

            foreach (DataRow row in _trendRows.Rows)
            {
                if (row[column] == DBNull.Value) continue;
                string name = DepartmentAbbreviations.ShortLabel(
                    UiNames.CleanDepartment(row[column].ToString()));
                if (!string.IsNullOrWhiteSpace(name) &&
                    !names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
                    names.Add(name);
            }

            names.Sort(StringComparer.CurrentCulture);
            return names;
        }

        // Суммы за год: по всем кафедрам или только по выбранной
        private void TrendTotals(bool allDepartments, out double[] net, out double[] gross)
        {
            net = new double[12];
            gross = new double[12];

            if (allDepartments || _trendDeptFilter.Length == 0 || _trendRows == null)
            {
                Array.Copy(_trendAllNet, net, 12);
                Array.Copy(_trendAllGross, gross, 12);
                return;
            }

            DataColumn deptColumn = FindColumn(_trendRows, "Кафедра");
            if (deptColumn == null) return;

            foreach (DataRow row in _trendRows.Rows)
            {
                if (row[deptColumn] == DBNull.Value) continue;
                string dept = DepartmentAbbreviations.ShortLabel(
                    UiNames.CleanDepartment(row[deptColumn].ToString()));
                if (!string.Equals(dept, _trendDeptFilter, StringComparison.OrdinalIgnoreCase)) continue;

                int m = row.Table.Columns.Contains("Month") && row["Month"] != DBNull.Value
                    ? Convert.ToInt32(row["Month"])
                    : 0;
                if (m < 1 || m > 12) continue;

                gross[m - 1] += ReadDouble(row, "Начислено");
                net[m - 1] += ReadDouble(row, "КВыплате");
            }
        }

        // Перерисовывает динамику под выбранную кафедру. Линии всегда по
        // выбранной кафедре, а подписи сумм — либо по ней же, либо, если
        // кафедра не выбрана, по всем кафедрам вместе.
        private void ApplyTrendDepartment()
        {
            if (_trendChart == null) return;

            // Выбранной кафедры могло не остаться в данных за год
            if (_trendDeptFilter.Length > 0 &&
                !TrendDepartments().Any(d => string.Equals(d, _trendDeptFilter, StringComparison.OrdinalIgnoreCase)))
                _trendDeptFilter = string.Empty;

            double[] net, gross;
            TrendTotals(allDepartments: _trendDeptFilter.Length == 0, out net, out gross);

            _trendNet = net;
            _trendGross = gross;
            ApplyTrendLabels();

            if (_trendDeptButton != null)
            {
                _trendDeptButton.Content = _trendDeptFilter.Length == 0
                    ? Localization.T("chart.deptAll")
                    : string.Format("{0}: {1}", Localization.T("chart.deptPick"), _trendDeptFilter);
            }
        }

        // Меню выбора кафедры у графика динамики — устроено как у первого графика
        private void OnPickTrendDepartment(object sender, RoutedEventArgs e)
        {
            List<string> departments = TrendDepartments();
            if (departments.Count == 0)
            {
                MessageBox.Show(NoPayrollText("chart.emptyYear"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            ContextMenu menu = new ContextMenu();

            MenuItem all = new MenuItem
            {
                Header = Localization.T("chart.deptAll"),
                Padding = new Thickness(10, 4, 16, 4),
                FontWeight = _trendDeptFilter.Length == 0 ? FontWeights.SemiBold : FontWeights.Normal
            };
            all.Click += (s, ev) => SetTrendDepartment(string.Empty);
            menu.Items.Add(all);
            menu.Items.Add(new Separator());

            foreach (string name in departments)
            {
                double[] net, gross;
                TrendTotalsForDepartment(name, out net, out gross);

                string label = name;
                MenuItem entry = new MenuItem
                {
                    Header = string.Format("{0}  —  {1} р.", label, gross.Sum().ToString("N2")),
                    Padding = new Thickness(10, 4, 16, 4),
                    FontWeight = string.Equals(name, _trendDeptFilter, StringComparison.OrdinalIgnoreCase)
                        ? FontWeights.SemiBold : FontWeights.Normal
                };
                entry.Click += (s, ev) => SetTrendDepartment(label);
                menu.Items.Add(entry);
            }

            Button button = sender as Button;
            menu.PlacementTarget = (UIElement)button ?? (UIElement)_trendChart;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        // Суммы за год по одной кафедре — для пунктов меню
        private void TrendTotalsForDepartment(string department, out double[] net, out double[] gross)
        {
            net = new double[12];
            gross = new double[12];

            if (_trendRows == null) return;
            DataColumn deptColumn = FindColumn(_trendRows, "Кафедра");
            if (deptColumn == null) return;

            foreach (DataRow row in _trendRows.Rows)
            {
                if (row[deptColumn] == DBNull.Value) continue;
                string dept = DepartmentAbbreviations.ShortLabel(
                    UiNames.CleanDepartment(row[deptColumn].ToString()));
                if (!string.Equals(dept, department, StringComparison.OrdinalIgnoreCase)) continue;

                int m = row.Table.Columns.Contains("Month") && row["Month"] != DBNull.Value
                    ? Convert.ToInt32(row["Month"])
                    : 0;
                if (m < 1 || m > 12) continue;

                gross[m - 1] += ReadDouble(row, "Начислено");
                net[m - 1] += ReadDouble(row, "КВыплате");
            }
        }

        private void SetTrendDepartment(string department)
        {
            string next = department ?? string.Empty;
            if (string.Equals(next, _trendDeptFilter, StringComparison.OrdinalIgnoreCase)) return;

            _trendDeptFilter = next;
            ApplyTrendDepartment();
        }

        private void ApplyTrendLabels()
        {
            if (_trendChart == null) return;

            double[] net = _trendNet ?? new double[12];
            double[] gross = _trendGross ?? new double[12];

            // «Все месяцы года» дополнительно скрывает пустые месяцы:
            // подписей много, и пустые столбцы только мешают.
            bool onlyFilled = _trendLabels.Count > 1;

            _trendChart.SetData(net, gross, _selectedMonth, _trendLabels, onlyFilled);

            if (_trendButton != null)
            {
                string caption;
                if (_trendLabels.Count == 0)
                    caption = string.Format("{0}: {1}", Localization.T("chart.monthsCount"),
                        Localization.T("month." + _selectedMonth));
                else if (_trendLabels.Count == 1)
                    caption = string.Format("{0}: {1}", Localization.T("chart.monthsCount"),
                        Localization.T("month." + _trendLabels[0]));
                else
                    caption = string.Format("{0}: {1}", Localization.T("chart.monthsCount"), _trendLabels.Count);

                // Чьи это суммы: при выбранной кафедре линии и подписи только
                // по ней, иначе — по всем кафедрам вместе.
                string scope = _trendDeptFilter.Length == 0
                    ? Localization.T("chart.deptAll")
                    : _trendDeptFilter;
                if (caption.IndexOf(scope, StringComparison.OrdinalIgnoreCase) < 0)
                    caption = string.Format("{0} · {1}", scope, caption);

                _trendButton.Content = caption;
            }
        }

        // Первый график: одна выбранная кафедра или все сразу
        private void ApplyDepartmentFilter()
        {
            if (_deptChart == null) return;

            List<BarItem> all = _deptChartAll ?? new List<BarItem>();
            if (all.Count == 0) return;

            List<BarItem> shown = _deptFilter.Length == 0
                ? all
                : all.Where(d => string.Equals(d.Label, _deptFilter, StringComparison.OrdinalIgnoreCase)).ToList();

            _deptChartData = shown;
            _deptChart.SetData(shown);

            if (_deptButton != null)
            {
                _deptButton.Content = _deptFilter.Length == 0
                    ? Localization.T("chart.deptPick")
                    : string.Format("{0}: {1}", Localization.T("chart.deptPick"), _deptFilter);
            }
        }

        // Карточка графика: подпись сверху, сам график занимает всё оставшееся        // Карточка графика: подпись сверху, сам график занимает всё оставшееся
        // место. Высоту задаём явно — StackPanel не растягивает дочерние элементы,
        // из-за чего Canvas получал нулевую высоту и ничего не рисовал.
        private Border CreateChartCard(string title, FrameworkElement chart, bool showEmployeePicker = false,
                                       bool showDepartmentPicker = false, bool showTrendPicker = false,
                                       bool showTrendDeptPicker = false)
        {
            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Margin = new Thickness(6)
            };

            Grid inner = new Grid();
            inner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            inner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Шапка: подпись графика слева, кнопки выбора — справа в один ряд.
            // Раньше все кнопки клались в одну и ту же колонку и накладывались
            // друг на друга («Все кафедры» и «Месяцы: Ноябрь»).
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock titleBlock = new TextBlock
            {
                Text = title,
                Style = (Style)Application.Current.Resources["CardTitle"],
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(titleBlock, 0);
            header.Children.Add(titleBlock);

            // Кнопки справа: кафедра графика, затем месяцы или сотрудники
            StackPanel headerButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(headerButtons, 2);
            header.Children.Add(headerButtons);

            if (showDepartmentPicker)
            {
                _deptButton = new Button
                {
                    Content = Localization.T("chart.deptPick"),
                    Style = (Style)Application.Current.Resources["GhostButton"],
                    FontSize = 11,
                    Height = 24,
                    Padding = new Thickness(8, 0, 8, 0),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = Localization.T("chart.deptPickHint")
                };
                _deptButton.Click += OnPickChartDepartment;
                headerButtons.Children.Add(_deptButton);
            }

            if (showTrendDeptPicker)
            {
                _trendDeptButton = new Button
                {
                    Content = Localization.T("chart.deptAll"),
                    Style = (Style)Application.Current.Resources["GhostButton"],
                    FontSize = 11,
                    Height = 24,
                    Padding = new Thickness(8, 0, 8, 0),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = Localization.T("chart.trendDeptHint")
                };
                _trendDeptButton.Click += OnPickTrendDepartment;
                headerButtons.Children.Add(_trendDeptButton);
            }

            if (showTrendPicker)
            {
                _trendButton = new Button
                {
                    Content = Localization.T("chart.monthsAll"),
                    Style = (Style)Application.Current.Resources["GhostButton"],
                    FontSize = 11,
                    Height = 24,
                    Padding = new Thickness(8, 0, 8, 0),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = Localization.T("chart.monthsHint")
                };
                _trendButton.Click += OnPickTrendMonths;
                headerButtons.Children.Add(_trendButton);
            }

            if (showEmployeePicker)
            {
                Button pick = new Button
                {
                    Content = EmployeePickerCaption(),
                    Style = (Style)Application.Current.Resources["GhostButton"],
                    FontSize = 11,
                    Height = 24,
                    Padding = new Thickness(8, 0, 8, 0),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = Localization.T("chart.pickHintScope")
                };
                pick.Click += OnPickChartEmployees;
                _hoursPickButton = pick;
                headerButtons.Children.Add(pick);
            }

            Grid.SetRow(header, 0);
            inner.Children.Add(header);

            chart.Height = double.NaN;      // растягиваем по ячейке
            chart.Margin = new Thickness(0); // без внешних отступов
            Grid.SetRow(chart, 1);

            if (showEmployeePicker)
            {
                // Если сотрудников много, график становится шире карточки:
                // тогда появляется горизонтальная прокрутка, а ФИО не наезжают.
                ScrollViewer scroller = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Content = chart
                };
                Grid.SetRow(scroller, 1);   // та же строка, что и у самого графика
                inner.Children.Add(scroller);
            }
            else
            {
                inner.Children.Add(chart);
            }

            card.Child = inner;
            return card;
        }

        // Подсказка над графиками: почему часть из них пуста
        private TextBlock _chartHint;

        // Подсказка «нет сохранённых расчётов» адресуется тому, кто может это
        // исправить: бухгалтеру и администратору — с предложением сохранить
        // расчёт, экономисту — с пояснением, что расчёт ещё не сохранён.
        // Раньше все роли получали текст «Сохраните расчёт во вкладке
        // «Расчёт зарплаты»», хотя экономисту эта вкладка недоступна.
        private string NoPayrollText(string key)
        {
            bool canSave = _userRole == "Бухгалтер" || _userRole == "Администратор";
            return Localization.T(canSave ? key : key + "Economist");
        }

        private void ShowChartHint(string text)
        {
            if (_chartHint == null) return;

            _chartHint.Text = text ?? string.Empty;
            _chartHint.Visibility = string.IsNullOrWhiteSpace(text)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void LoadCharts(DepartmentBarChart deptChart, DoughnutChart structureChart,
                                TrendChart trendChart, HoursChart hoursChart, TextBlock footerText)
        {
            int month = _selectedMonth;
            int year = _selectedYear;
            string periodLabel = string.Format("{0} {1} г.", MonthName(month), year);

            try
            {
                var request = new NetworkMessage
                {
                    Command = "GET_ANALYTICS_FULL",
                    Data = string.Format("{0}|{1}", month, year)
                };
                NetworkMessage response = new ServerConnection().SendRequest(request);

                if (response == null || !response.IsSuccess)
                {
                    deptChart.ShowEmpty(NoPayrollText("chart.emptyMonth"));
                    structureChart.ShowEmpty(NoPayrollText("chart.emptyMonth"));
                    trendChart.ShowEmpty(NoPayrollText("chart.emptyYear"));
                    hoursChart.ShowEmpty(Localization.T("chart.emptyEmployees"));
                    footerText.Text = Localization.T("common.errorLoading") +
                                      (response == null ? string.Empty : response.ErrorMessage);
                    return;
                }

                AnalyticsDataDto data = JsonConvert.DeserializeObject<AnalyticsDataDto>(response.Data);
                if (data == null)
                {
                    deptChart.ShowEmpty(NoPayrollText("chart.emptyMonth"));
                    structureChart.ShowEmpty(NoPayrollText("chart.emptyMonth"));
                    trendChart.ShowEmpty(NoPayrollText("chart.emptyYear"));
                    hoursChart.ShowEmpty(Localization.T("chart.emptyEmployees"));
                    footerText.Text = Localization.T("chart.noData");
                    return;
                }

                // График 1: фонд по кафедрам
                List<BarItem> departments = new List<BarItem>();
                if (data.DepartmentPayroll != null)
                {
                    foreach (DataRow row in data.DepartmentPayroll.Rows)
                    {
                        // На графике — только аббревиатура: полное название
                        // не помещается в подпись полосы.
                        string name = row.Table.Columns.Contains("Кафедра") && row["Кафедра"] != DBNull.Value
                            ? DepartmentAbbreviations.ShortLabel(UiNames.CleanDepartment(row["Кафедра"].ToString()))
                            : string.Empty;
                        double gross = ReadDouble(row, "Начислено");
                        double net = ReadDouble(row, "КВыплате");
                        departments.Add(new BarItem(name, net, gross));
                    }
                }
                _deptChartAll = departments;
                _deptChart = deptChart;

                // Выбранная ранее кафедра могла исчезнуть из расчёта — тогда
                // возвращаемся к показу всех кафедр.
                if (_deptFilter.Length > 0 &&
                    !departments.Any(d => string.Equals(d.Label, _deptFilter, StringComparison.OrdinalIgnoreCase)))
                    _deptFilter = string.Empty;

                ApplyDepartmentFilter();
                if (departments.Count == 0) deptChart.ShowEmpty(NoPayrollText("chart.emptyMonth"));

                // График 2: структура фонда
                decimal grossTotal = data.TotalBaseSalary + data.TotalBonus + data.TotalSickVacationPay;
                // Кольцо собирает «начислено = к выплате + налоги + взносы +
                // удержания», поэтому доли складываются в начисленный фонд.
                List<SliceItem> slices = new List<SliceItem>();
                if (grossTotal > 0)
                {
                    slices.Add(new SliceItem
                    {
                        Name = Localization.T("chart.legendNet"),
                        Amount = (double)data.TotalNetSalary,
                        Fill = Res("ChartPrimary"),
                        Tooltip = string.Format("{0}: {1} р.", Localization.T("chart.legendNet"),
                            data.TotalNetSalary.ToString("N2"))
                    });
                    slices.Add(new SliceItem
                    {
                        Name = "НДФЛ (13%)",
                        Amount = (double)data.TotalTax,
                        Fill = Res("ChartSecondary"),
                        Tooltip = string.Format("НДФЛ (13%): {0} р.", data.TotalTax.ToString("N2"))
                    });
                    slices.Add(new SliceItem
                    {
                        Name = "ФСЗН (1%)",
                        Amount = (double)data.TotalFszen,
                        Fill = Res("ChartTertiary"),
                        Tooltip = string.Format("ФСЗН (1%): {0} р.", data.TotalFszen.ToString("N2"))
                    });
                    slices.Add(new SliceItem
                    {
                        Name = "Профсоюз (1%)",
                        Amount = (double)data.TotalUnion,
                        Fill = Res("ChartQuaternary"),
                        Tooltip = string.Format("Профсоюз (1%): {0} р.", data.TotalUnion.ToString("N2"))
                    });
                }

                // Удержания (штрафы, недостачи) — «антинадбавка»: кольцо
                // показывает её отдельной долей, иначе суммы на графике не
                // сходятся с таблицей расчёта.
                if (data.TotalPenalty > 0m)
                {
                    slices.Add(new SliceItem
                    {
                        Name = Localization.T("chart.legendPenalty"),
                        Amount = (double)data.TotalPenalty,
                        Fill = Res("ChartMuted"),
                        Tooltip = string.Format("{0}: {1} р.", Localization.T("chart.legendPenalty"),
                            data.TotalPenalty.ToString("N2"))
                    });
                }
                _structureAll = slices;
                _structureChart = structureChart;
                ApplyStructureData();
                if (slices.Count == 0) structureChart.ShowEmpty(NoPayrollText("chart.emptyMonth"));

                // График 3: годовая динамика.
                // Строки по месяцам и кафедрам нужны кнопке «Кафедра»: при
                // выборе кафедры линии пересчитываются только по её людям.
                _trendRows = data.MonthlyTrendByDepartment ?? new DataTable();
                Array.Clear(_trendAllNet, 0, _trendAllNet.Length);
                Array.Clear(_trendAllGross, 0, _trendAllGross.Length);

                if (data.MonthlyTrendByDepartment != null)
                {
                    foreach (DataRow row in data.MonthlyTrendByDepartment.Rows)
                    {
                        int m = row.Table.Columns.Contains("Month") && row["Month"] != DBNull.Value
                            ? Convert.ToInt32(row["Month"])
                            : 0;
                        if (m < 1 || m > 12) continue;
                        _trendAllGross[m - 1] += ReadDouble(row, "Начислено");
                        _trendAllNet[m - 1] += ReadDouble(row, "КВыплате");
                    }
                }

                _trendChart = trendChart;
                ApplyTrendDepartment();

                // График 4: отработанные часы
                List<BarItem> hours = new List<BarItem>();
                decimal sumHours = 0m;
                decimal sumNorm = 0m;
                if (data.EmployeeHours != null)
                {
                    foreach (DataRow row in data.EmployeeHours.Rows)
                    {
                        string name = row.Table.Columns.Contains("ФИО") && row["ФИО"] != DBNull.Value
                            ? row["ФИО"].ToString()
                            : string.Empty;
                        // Аббревиатура кафедры сотрудника: по ней список в графике
                        // часов ограничивается выбранной на первом графике кафедрой.
                        string dept = row.Table.Columns.Contains("Кафедра") && row["Кафедра"] != DBNull.Value
                            ? DepartmentAbbreviations.ShortLabel(UiNames.CleanDepartment(row["Кафедра"].ToString()))
                            : string.Empty;
                        double fact = ReadDouble(row, "ЧасыФакт");
                        double norm = ReadDouble(row, "ЧасыНорма");
                        sumHours += (decimal)fact;
                        sumNorm += (decimal)norm;
                        hours.Add(new BarItem(name, fact, norm) { Group = dept });
                    }
                }
                _hoursData = hours;

                // Смена кафедры сбрасывает выбранных сотрудников: они могут
                // быть из другой кафедры, и график стал бы пустым без причины.
                if (_hoursDeptApplied != _deptFilter)
                {
                    _hoursFilter.Clear();
                    _hoursDeptApplied = _deptFilter;
                }
                if (hours.Count == 0) hoursChart.ShowEmpty(Localization.T("chart.emptyEmployees"));
                else ApplyHoursFilter();

                // Первые три графика показывают расчёт за месяц (сохранённый, а
                // если его нет — посчитанный сейчас по табелю), четвёртый — табель.
                bool hasPayroll = departments.Count > 0 || slices.Count > 0 ||
                                  _trendNet.Any(v => v > 0) || _trendGross.Any(v => v > 0) ||
                                  _trendAllNet.Any(v => v > 0) || _trendAllGross.Any(v => v > 0);

                // Месяц ещё не закончился: суммы — только за прошедшие дни, и
                // это стоит сказать прямо, иначе они выглядят как итог за месяц.
                // Сохранять такой месяц по-прежнему нельзя, но график теперь его
                // показывает — раньше на месте текущего месяца стоял ноль.
                // Плашка нужна и для месяца, который ещё не начался: в нём
                // начислений нет, и без пояснения пустой график выглядит поломкой.
                bool monthInProgress = PeriodCalendar.IsPeriodInProgress(year, month);
                bool monthInFuture = PeriodCalendar.IsPeriodInFuture(year, month);
                if (monthInFuture)
                    ShowChartHint(Localization.T("chart.monthInFuture"));
                else if (monthInProgress && hasPayroll)
                    ShowChartHint(Localization.T("chart.monthInProgress"));
                else if (!hasPayroll && hours.Count > 0)
                    ShowChartHint(Localization.T("chart.emptyHoursData"));
                else
                    ShowChartHint(null);

                // Итоговая строка
                if (data.PaidEmployeesCount > 0)
                {
                    decimal avgNet = Math.Round(data.TotalNetSalary / data.PaidEmployeesCount, 2);
                    int deptCount = data.DepartmentPayroll != null ? data.DepartmentPayroll.Rows.Count : 0;
                    _homeFooter = Localization.T("home.footerCharts",
                        periodLabel,
                        deptCount,
                        grossTotal.ToString("N2"),
                        (data.TotalTax + data.TotalFszen + data.TotalUnion + data.TotalPenalty).ToString("N2"),
                        data.TotalNetSalary.ToString("N2"),
                        avgNet.ToString("N2"));
                }
                else
                {
                    int empCount = data.EmployeeHours != null ? data.EmployeeHours.Rows.Count : 0;
                    _homeFooter = Localization.T("home.footerHours", periodLabel, empCount)
                        .Replace("|  Часы", string.Format("|  Часы ({0:0.#}/{1:0.#})", sumHours, sumNorm));
                }
                footerText.Text = _homeFooter;
            }
            catch (Exception ex)
            {
                deptChart.ShowEmpty(NoPayrollText("chart.emptyMonth"));
                structureChart.ShowEmpty(NoPayrollText("chart.emptyMonth"));
                trendChart.ShowEmpty(NoPayrollText("chart.emptyYear"));
                hoursChart.ShowEmpty(Localization.T("chart.emptyEmployees"));
                footerText.Text = Localization.T("common.errorNetwork") + ex.Message;
            }
        }

        private static double ReadDouble(DataRow row, string column)
        {
            if (row == null || !row.Table.Columns.Contains(column) || row[column] == DBNull.Value) return 0;
            return (double)ParseNumber(row[column]);
        }

        // Разбор числа из JSON.
        // DataTable, собранная из JSON, приходит в виде строки, причём разделитель
        // дробной части зависит от культуры сервера: «30980,94» или «30980.94».
        // InvariantCulture читает запятую как разделитель РАЗРЯДОВ, поэтому
        // «30 980,94» превращалось в 3098094 — отсюда огромные подписи на графиках.
        internal static decimal ParseNumber(object raw)
        {
            if (raw == null || raw == DBNull.Value) return 0m;

            decimal result;
            if (raw is decimal) return (decimal)raw;
            if (raw is int) return (int)raw;
            if (raw is long) return (long)raw;
            if (raw is double) return (decimal)(double)raw;
            if (raw is float) return (decimal)(float)raw;

            string text = raw.ToString().Trim();
            if (text.Length == 0) return 0m;

            // Сначала «как есть» в текущей культуре
            if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.CurrentCulture, out result)) return result;

            // Затем с явно заданным разделителем дробной части
            if (text.Contains(",") && !text.Contains("."))
            {
                if (decimal.TryParse(text.Replace(',', '.'), NumberStyles.Any,
                        CultureInfo.InvariantCulture, out result)) return result;
            }
            else if (text.Contains(".") && !text.Contains(","))
            {
                if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out result)) return result;
            }
            else
            {
                // Есть и точка, и запятая: последняя из них — десятичная
                int lastComma = text.LastIndexOf(',');
                int lastDot = text.LastIndexOf('.');
                string normalized = lastComma > lastDot
                    ? text.Replace(".", string.Empty).Replace(',', '.')
                    : text.Replace(",", string.Empty);
                if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out result))
                    return result;
            }

            return 0m;
        }

        private string PayoutStageText()
        {
            int day = DateTime.Today.Day;
            if (day < 15) return Localization.T("home.stageEarly");
            if (day < 25) return Localization.T("home.stageMiddle");
            return Localization.T("home.stageFinal");
        }

        private string MonthName(int month)
        {
            if (month < 1 || month > 12) month = 1;
            return Localization.T("month." + month);
        }

        private static int CountWorkingDaysLocal(int year, int month)
        {
            int total = DateTime.DaysInMonth(year, month);
            int working = 0;
            for (int day = 1; day <= total; day++)
            {
                DayOfWeek dow = new DateTime(year, month, day).DayOfWeek;
                if (dow != DayOfWeek.Saturday && dow != DayOfWeek.Sunday) working++;
            }
            return working;
        }

        private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
        {
            ComboBox combo = sender as ComboBox;
            if (combo == null || combo.SelectedItem == null) return;
            ComboBoxItem item = combo.SelectedItem as ComboBoxItem;
            if (item == null) return;

            AppLanguage language = (AppLanguage)item.Tag;
            if (language == Localization.Current) return;

            Localization.Current = language;
            AppSettingsStore.SaveLanguage(Localization.Code);
            RebuildForLanguage();
        }

        // Пересобираем оболочку и открываемый экран уже на новом языке
        // После смены языка перестраиваем текущий экран целиком
        private void RebuildForLanguage()
        {
            ApplyLocalization();
            BuildPeriodSelectors();

            if (navEmployees.IsChecked == true) LoadEmployees();
            else if (navTimesheet.IsChecked == true) LoadTimesheet();
            else if (navPayroll.IsChecked == true) LoadPayroll();
            else if (navUsers.IsChecked == true) LoadUsers();
            else ShowHomeScreen();
        }

        // =====================================================================
        //  ЭКРАН 2: СОТРУДНИКИ
        // =====================================================================
        private void LoadEmployees()
        {
            SetHeader(Localization.T("emp.screen"), Localization.T("emp.subtitle"));
            ResetToolbar(showSearch: true, showPeriod: false);
            actionBar.Children.Clear();

            bool canManage = _userRole == "Администратор" || _userRole == "Бухгалтер";

            if (canManage)
            {
                AddAction(Localization.T("emp.add"), "PrimaryButton", OnAddEmployee);
                AddAction(Localization.T("emp.edit"), "OutlineButton", OnEditEmployee);
                AddAction(Localization.T("emp.fire"), "DangerButton", OnDeleteEmployee);
            }
            AddAction(Localization.T("emp.card"), "OutlineButton", OnShowEmployeeCard);

            Button btnRefresh = new Button
            {
                Content = Localization.T("common.refresh"),
                Style = (Style)Application.Current.Resources["OutlineButton"]
            };
            btnRefresh.MinWidth = ButtonMetrics.Measure(btnRefresh);
            btnRefresh.Click += (s, e) => LoadEmployees();
            actionBar.Children.Add(btnRefresh);

            // --- Таблица ---
            PrepareTableHost(hasHeader: false);

            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Padding = new Thickness(4)
            };

            DataGrid grid = new DataGrid
            {
                Style = (Style)Application.Current.Resources["AppDataGrid"],
                // Просмотровые таблицы: щелчок по ячейке не должен открывать
                // правку. Так ФИО нельзя стереть, пытаясь его выделить и скопировать.
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false
            };
            _employeesGrid = grid;
            EnableWheelScroll(grid);
            EnableSortByHeader(grid);
            BuildEmployeeColumns(grid);

            grid.SelectionChanged += (s, e) => UpdateEmployeeFooter();
            grid.ContextMenu = BuildEmployeeContextMenu(canManage);

            // ПКМ по строке: сначала выделяем её, иначе действия меню
            // относятся к предыдущей выбранной строке.
            grid.PreviewMouseRightButtonDown += OnGridRightButtonDown;
            card.Child = grid;
            PlaceTableCard(card);

            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(
                    new NetworkMessage { Command = "GET_EMPLOYEES" });

                if (response == null || !response.IsSuccess)
                {
                    lblFooter.Text = Localization.T("common.errorLoading") +
                                     (response == null ? string.Empty : response.ErrorMessage);
                    return;
                }

                _employees = JsonConvert.DeserializeObject<DataTable>(response.Data);
                NormalizeColumnNames(_employees, "employees");
                if (_employees != null && _employees.Columns.Contains("Кафедра"))
                {
                    foreach (DataRow row in _employees.Rows)
                        if (row["Кафедра"] != DBNull.Value)
                            row["Кафедра"] = DepartmentAbbreviations.WithAbbreviation(
                                UiNames.CleanDepartment(row["Кафедра"].ToString()));
                }

                _employeesView = _employees == null ? null : _employees.DefaultView;
                BuildEmployeePositionMap();
                grid.ItemsSource = _employeesView;
                ApplyEmployeeFilter();
            }
            catch (Exception ex)
            {
                lblFooter.Text = Localization.T("common.errorNetwork") + ex.Message;
            }
        }

        // Контекстное меню таблицы (ПКМ по строке сотрудника).
        // Пункты те же, что и кнопки на панели, поэтому поведение одинаково.
        private ContextMenu BuildEmployeeContextMenu(bool canManage)
        {
            ContextMenu menu = new ContextMenu();

            if (canManage)
            {
                menu.Items.Add(CreateMenuItem(Localization.T("emp.edit"), OnEditEmployee));
                menu.Items.Add(CreateMenuItem(Localization.T("emp.card"), OnShowEmployeeCard));
                menu.Items.Add(new Separator());
                menu.Items.Add(CreateMenuItem(Localization.T("emp.fire"), OnDeleteEmployee, danger: true));
                menu.Items.Add(new Separator());
            }
            else
            {
                menu.Items.Add(CreateMenuItem(Localization.T("emp.card"), OnShowEmployeeCard));
                menu.Items.Add(new Separator());
            }

            menu.Items.Add(CreateMenuItem(Localization.T("common.refresh"), (s, e) => LoadEmployees()));
            return menu;
        }

        private static MenuItem CreateMenuItem(string header, RoutedEventHandler click, bool danger = false)
        {
            MenuItem item = new MenuItem { Header = header, Padding = new Thickness(10, 4, 16, 4) };
            if (click != null) item.Click += click;
            if (danger) item.Foreground = Res("DangerText");
            return item;
        }

        // ПКМ по строке делает её выделенной — иначе меню действует на чужую запись
        private void OnGridRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DataGrid grid = sender as DataGrid;
            if (grid == null || grid.Items.Count == 0) return;

            System.Windows.Controls.DataGridRow row = FindParentRow(e.OriginalSource as DependencyObject);
            if (row == null) return; // клик по заголовку или пустому месту

            row.IsSelected = true;
            grid.CurrentItem = row.Item;
            row.Focus();
        }

        // Поиск строки таблицы выше по дереву элементов
        private static System.Windows.Controls.DataGridRow FindParentRow(DependencyObject source)
        {
            while (source != null)
            {
                System.Windows.Controls.DataGridRow row = source as System.Windows.Controls.DataGridRow;
                if (row != null) return row;
                source = VisualTreeHelper.GetParent(source);
            }
            return null;
        }

        private void BuildEmployeeColumns(DataGrid grid)
        {
            AddColumn(grid, "ФИО", 1.8);
            AddColumn(grid, "Кафедра", 1.5);
            AddColumn(grid, "Должность", 1.4, useTerm: true);
            AddColumn(grid, "Ставка", 0.6, converter: "Rate");
            AddColumn(grid, "Тип занятости", 1.3, useTerm: true);
            AddColumn(grid, "Стаж, лет", 0.6);
            AddColumn(grid, "Дата приёма", 0.9, dateFormat: "dd.MM.yyyy");
        }

        // Имена колонок с сервера содержат запятые и скобки («Отработано, дн.»).
        // В пути привязки WPF запятая — служебный символ, а экранирование
        // срабатывает не во всех случаях. Поэтому имена колонок приводятся
        // к безопасному виду один раз, сразу после получения таблицы.
        internal static string SafeColumnName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            return name
                .Replace(",", string.Empty)
                .Replace("[", "(")
                .Replace("]", ")")
                .Trim();
        }

        // Переименовывает колонки таблицы в безопасный вид.
        // Вызывается до привязки к DataGrid.
        // После десериализации из JSON все колонки имеют тип «строка».
        // Числовые столбцы переводим в decimal / int: тогда DataGrid показывает
        // числа, сортировка идёт по значению, а не по тексту.
        private static void NormalizeDataTypes(DataTable table, string[] decimals, string[] integers)
        {
            if (table == null || table.Rows.Count == 0) return;

            ConvertToType(table, decimals, typeof(decimal));
            ConvertToType(table, integers, typeof(int));
        }

        private static void ConvertToType(DataTable table, string[] names, Type type)
        {
            if (names == null) return;

            foreach (string name in names)
            {
                DataColumn column = FindColumn(table, name);
                if (column == null || column.DataType == type) continue;

                // Тип колонки меняется до заполнения: DataTable уже содержит строки,
                // поэтому переносим значения вручную.
                try
                {
                    List<object> values = new List<object>();
                    foreach (DataRow row in table.Rows)
                    {
                        object raw = row[column];
                        if (raw == null || raw == DBNull.Value)
                        {
                            values.Add(DBNull.Value);
                            continue;
                        }

                        decimal number = ParseNumber(raw);
                        values.Add(type == typeof(int) ? (object)(int)number : number);
                    }

                    DataTable reshaped = table.Clone();
                    reshaped.Columns[column.ColumnName].DataType = type;

                    for (int r = 0; r < table.Rows.Count; r++)
                    {
                        DataRow source = table.Rows[r];
                        DataRow target = reshaped.NewRow();

                        for (int c = 0; c < table.Columns.Count; c++)
                        {
                            string colName = table.Columns[c].ColumnName;
                            target[colName] = colName == column.ColumnName ? values[r] : source[c];
                        }
                        reshaped.Rows.Add(target);
                    }

                    table.Rows.Clear();
                    table.Merge(reshaped, false, MissingSchemaAction.Ignore);
                    table.AcceptChanges();
                }
                catch (Exception)
                {
                    // Не удалось привести тип — оставляем строкой, значение покажется как текст
                }
            }
        }

        private void NormalizeColumnNames(DataTable table, string scope)
        {
            if (table == null) return;

            _columnScope = scope;
            _originalColumns.Clear();

            foreach (DataColumn column in table.Columns)
            {
                string safe = SafeColumnName(column.ColumnName);
                if (safe == column.ColumnName) continue;

                _originalColumns[safe] = column.ColumnName;
                column.ColumnName = safe;
            }
        }

        // Исходное (серверное) имя колонки — с запятыми и единицами измерения
        private string OriginalColumnName(string safeName)
        {
            string name;
            return _originalColumns.TryGetValue(safeName, out name) ? name : safeName;
        }

        // Возвращает таблице исходные имена колонок — для отправки на сервер
        private DataTable WithOriginalColumns(DataTable table)
        {
            if (table == null || _originalColumns.Count == 0) return table;

            DataTable copy = new DataTable();
            foreach (DataColumn column in table.Columns)
            {
                // Служебные ключи сортировки на сервер не нужны
                if (column.ColumnName == SortFactDaysColumn ||
                    column.ColumnName == SortFactHoursColumn) continue;

                string name;
                if (!_originalColumns.TryGetValue(column.ColumnName, out name)) name = column.ColumnName;
                copy.Columns.Add(name, column.DataType);
            }

            foreach (DataRow row in table.Rows)
            {
                List<object> values = new List<object>();
                foreach (DataColumn column in table.Columns)
                {
                    if (column.ColumnName == SortFactDaysColumn ||
                        column.ColumnName == SortFactHoursColumn) continue;
                    values.Add(row[column]);
                }
                copy.Rows.Add(values.ToArray());
            }

            return copy;
        }

        // Поиск колонки по исходному имени — с учётом переименования
        private static DataColumn FindColumn(DataTable table, string name)
        {
            if (table == null || string.IsNullOrEmpty(name)) return null;
            if (table.Columns.Contains(name)) return table.Columns[name];

            string safe = SafeColumnName(name);
            if (table.Columns.Contains(safe)) return table.Columns[safe];
            return null;
        }

        // Колесо мыши над таблицей прокручивает саму таблицу.
        // На экранах без внешней полосы прокрутки WPF иначе не передаёт
        // событие таблице, и прокрутка «не работает».
        // Колесо мыши над таблицей прокручивает строки.
        // Обработчик ставится один раз на загруженную таблицу: раньше он
        // подписывался повторно, и прокрутка «дёргалась».
        // Экран с таблицей во всю высоту. hasFooter — под таблицей есть ещё
        // полоса (например, формула расчёта).
        //
        // pageHost — это Grid с одной строкой, и её высота равна высоте
        // содержимого. Таблица внутри такой строки растягивалась по всем своим
        // строкам и не получала полосы прокрутки: колесо мыши и ползунок не
        // работали, хотя на «Расчёте зарплаты» (там строка задана как «*»)
        // всё листалось. Поэтому табличным экранам задаём явные строки:
        // верхняя часть по содержимому, таблица — на всё оставшееся место.
        private void PrepareTableHost(bool hasHeader, bool hasFooter = false, int extraRows = 0)
        {
            pageHost.Children.Clear();
            pageHost.RowDefinitions.Clear();
            if (hasHeader)
                pageHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < extraRows; i++)
                pageHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pageHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            if (hasFooter)
                pageHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        // Карточка с таблицей: занимает последнюю строку pageHost
        private void PlaceTableCard(Border card)
        {
            Grid.SetRow(card, Math.Max(0, pageHost.RowDefinitions.Count - 1));
            pageHost.Children.Add(card);
        }

        private static void EnableWheelScroll(DataGrid grid)
        {
            if (grid == null) return;

            grid.Loaded -= OnGridLoadedForWheel;
            grid.Loaded += OnGridLoadedForWheel;
        }

        // Скрытые числовые ключи сортировки для столбцов «факт/норма».
        // В таблице значения выглядят как «18/21», и по тексту «9/21» встало бы
        // после «18/21». Поэтому рядом лежит число факта — по нему и сортируем.
        private const string SortFactDaysColumn = "СортДниФакт";
        private const string SortFactHoursColumn = "СортЧасыФакт";

        private static void PreparePairSortKeys(DataTable table)
        {
            if (table == null) return;

            AddFactSortKey(table, "Дни, дн.", SortFactDaysColumn);
            AddFactSortKey(table, "Часы, ч.", SortFactHoursColumn);
        }

        private static void AddFactSortKey(DataTable table, string source, string keyName)
        {
            DataColumn sourceColumn = FindColumn(table, source);
            if (sourceColumn == null) return;

            if (!table.Columns.Contains(keyName))
                table.Columns.Add(keyName, typeof(double));

            foreach (DataRow row in table.Rows)
            {
                string text = row[sourceColumn] == DBNull.Value ? string.Empty : row[sourceColumn].ToString();
                int slash = text.IndexOf('/');
                if (slash > 0) text = text.Substring(0, slash);

                double number;
                row[keyName] = double.TryParse(text.Replace(',', '.'), NumberStyles.Any,
                    CultureInfo.InvariantCulture, out number) ? number : 0d;
            }
        }

        // Столбец, по которому реально сортируем
        private static string SortFieldFor(string field)
        {
            if (string.Equals(SafeColumnName(field), SafeColumnName("Дни, дн."), StringComparison.OrdinalIgnoreCase))
                return SortFactDaysColumn;
            if (string.Equals(SafeColumnName(field), SafeColumnName("Часы, ч."), StringComparison.OrdinalIgnoreCase))
                return SortFactHoursColumn;
            return field;
        }

        // Сортировка по нажатию на заголовок столбца.
        // Сама DataGrid передаёт в DataView.Sort имя вида «[К выплате руб]»,
        // а привязка в таблице с путём «[К выплате руб.]»; расхождение
        // и приводило к исключению «Тип [] не имеет свойства». Поэтому
        // сортируем сами: повторный клик меняет направление, третий —
        // возвращает исходный порядок строк расчёта.
        private static void EnableSortByHeader(DataGrid grid)
        {
            if (grid == null) return;
            grid.Sorting -= OnGridSorting;
            grid.Sorting += OnGridSorting;
        }

        private static void OnGridSorting(object sender, DataGridSortingEventArgs e)
        {
            DataGrid grid = sender as DataGrid;
            DataView view = grid == null ? null : grid.ItemsSource as DataView;
            if (view == null)
            {
                // Таблица на объектах — пусть сортирует сама DataGrid
                return;
            }

            e.Handled = true;

            DataGridTextColumn textColumn = e.Column as DataGridTextColumn;
            if (textColumn == null) return;

            string field = BindingField(textColumn);
            if (field.Length == 0 || !view.Table.Columns.Contains(field)) return;

            // «Дни, дн.» и «Часы, ч.» сортируем по числу факта, а не по тексту
            string sortField = SortFieldFor(field);
            if (!view.Table.Columns.Contains(sortField)) sortField = field;

            ListSortDirection direction;
            if (e.Column.SortDirection == null) direction = ListSortDirection.Descending;
            else if (e.Column.SortDirection == ListSortDirection.Descending) direction = ListSortDirection.Ascending;
            else
            {
                // Третий клик — исходный порядок: он приходит с сервера
                ClearSort(grid, view);
                return;
            }

            try
            {
                // Имя столбца уже очищено от запятых и скобок, поэтому
                // подставляем его как есть — без экранирования.
                view.Sort = string.Format("[{0}] {1}", sortField,
                    direction == ListSortDirection.Ascending ? "ASC" : "DESC");
            }
            catch (Exception)
            {
                // Значения вида «18/21» сортируются как текст — это нормально,
                // поэтому исключение пользователю не показываем.
                return;
            }

            foreach (DataGridColumn column in grid.Columns)
                column.SortDirection = null;
            e.Column.SortDirection = direction;
        }

        // Снимает сортировку и возвращает исходный порядок строк расчёта
        private static void ClearSort(DataGrid grid, DataView view)
        {
            foreach (DataGridColumn column in grid.Columns) column.SortDirection = null;
            view.Sort = string.Empty;
        }

        // Имя поля из привязки столбца: «[К выплате руб.]» → «К выплате руб.»
        private static string BindingField(DataGridTextColumn column)
        {
            System.Windows.Data.Binding binding = column.Binding as System.Windows.Data.Binding;
            if (binding == null) return string.Empty;

            string path = binding.Path.Path;
            if (string.IsNullOrEmpty(path)) return string.Empty;
            return path.Trim('[', ']');
        }

        private static void OnGridLoadedForWheel(object sender, RoutedEventArgs e)
        {
            DataGrid grid = sender as DataGrid;
            if (grid == null) return;

            grid.PreviewMouseWheel -= GridPreviewMouseWheel;
            grid.PreviewMouseWheel += GridPreviewMouseWheel;
        }

        private static void GridPreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            DataGrid grid = sender as DataGrid;
            if (grid == null) return;

            ScrollViewer viewer = FindScrollViewer(grid);
            if (viewer == null || viewer.ScrollableHeight <= 0) return;

            viewer.ScrollToVerticalOffset(viewer.VerticalOffset - e.Delta);
            e.Handled = true;
        }

        // Полоса прокрутки самой таблицы. Ищем именно прокручиваемый: первым
        // в дереве может попасться ScrollViewer заголовка столбцов — у него
        // ScrollableHeight всегда 0, и колесо мыши переставало работать.
        private static ScrollViewer FindScrollViewer(DependencyObject root)
        {
            if (root == null) return null;

            ScrollViewer direct = root as ScrollViewer;
            if (direct != null)
            {
                if (direct.ScrollableHeight > 0 || direct.ScrollableWidth > 0) return direct;
                ScrollViewer inner = FindScrollViewerInChildren(direct);
                return inner ?? direct;
            }

            return FindScrollViewerInChildren(root);
        }

        private static ScrollViewer FindScrollViewerInChildren(DependencyObject root)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                ScrollViewer found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
                if (found != null && (found.ScrollableHeight > 0 || found.ScrollableWidth > 0))
                    return found;
            }
            return null;
        }

        private static void AddColumn(DataGrid grid, string field, double width,
                                      bool useTerm = false, string converter = null, string dateFormat = null,
                                      bool numeric = false)
        {
            string path = "[" + SafeColumnName(field) + "]";

            System.Windows.Data.Binding binding = new System.Windows.Data.Binding(path);
            Style cellStyle = NumericStyle();

            if (useTerm)
            {
                binding.Converter = (System.Windows.Data.IValueConverter)Application.Current.Resources["Term"];
            }
            else if (converter != null)
            {
                binding.Converter = (System.Windows.Data.IValueConverter)Application.Current.Resources[converter];
            }
            else if (dateFormat != null)
            {
                binding.StringFormat = dateFormat;
            }
            else if (numeric)
            {
                // Числа из JSON приходят строками — приводим к виду «12,5»
                binding.Converter = (System.Windows.Data.IValueConverter)Application.Current.Resources["Money"];
            }
            else
            {
                // Текст: обрезаем длинные значения многоточием, прижимаем влево
                cellStyle = new Style(typeof(TextBlock));
                cellStyle.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
                cellStyle.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
                cellStyle.Setters.Add(new Setter(TextBlock.MarginProperty, new Thickness(0, 0, 6, 0)));
            }

            DataGridTextColumn column = new DataGridTextColumn
            {
                Header = Localization.T("col." + field),
                Binding = binding,
                Width = new DataGridLength(width, DataGridLengthUnitType.Star),
                ElementStyle = cellStyle,
                // Данные приходят с сервера: правка возможна только в столбцах,
                // которые заводятся через AddEditableColumn
                IsReadOnly = true
            };

            grid.Columns.Add(column);
        }

        // Числовые ячейки — по правому краю, как принято в таблицах
        private static Style NumericStyle()
        {
            Style style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            style.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
            style.Setters.Add(new Setter(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Right));
            style.Setters.Add(new Setter(TextBlock.MarginProperty, new Thickness(0, 0, 8, 0)));
            return style;
        }

        private void ApplyEmployeeFilter()
        {
            if (_employeesView == null) return;

            string query = txtSearch == null ? string.Empty : txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(query))
            {
                _employeesView.RowFilter = string.Empty;
            }
            else
            {
                string safe = query.Replace("'", "''");
                _employeesView.RowFilter = string.Format("[ФИО] LIKE '%{0}%'", safe);
            }
            UpdateEmployeeFooter();
        }

        private void UpdateEmployeeFooter()
        {
            if (_employeesView == null)
            {
                lblFooter.Text = string.Empty;
                return;
            }

            DataTable table = _employees;
            int rows = _employeesView.Count;
            HashSet<string> people = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> departments = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            decimal rates = 0m;
            int withBenefits = 0;

            foreach (DataRowView view in _employeesView)
            {
                DataRow row = view.Row;
                string name = row["ФИО"] == DBNull.Value ? string.Empty : row["ФИО"].ToString().Trim();
                people.Add(name);

                if (table.Columns.Contains("Кафедра") && row["Кафедра"] != DBNull.Value)
                    departments.Add(row["Кафедра"].ToString());

                if (table.Columns.Contains("Ставка") && row["Ставка"] != DBNull.Value)
                {
                    decimal rate;
                    if (decimal.TryParse(row["Ставка"].ToString(), NumberStyles.Any,
                            CultureInfo.InvariantCulture, out rate))
                        rates += rate;
                }

                if (table.Columns.Contains("Льготы") && row["Льготы"] != DBNull.Value &&
                    row["Льготы"].ToString() != "Нет")
                    withBenefits++;
            }

            lblFooter.Text = string.Format(
                "{0}: {1}  |  {2}: {3}  |  {4}: {5:0.##}  |  {6}: {7}",
                Localization.T("common.employees"), rows,
                Localization.T("home.kpiDepts"), departments.Count,
                Localization.T("col.Ставка"), rates,
                Localization.T("col.Льготы"), withBenefits);
        }

        // --- Действия над сотрудниками ---
        private void OnAddEmployee(object sender, RoutedEventArgs e)
        {
            EmployeeEditorWindow editor = new EmployeeEditorWindow();
            if (editor.ShowDialog() == true) LoadEmployees();
        }

        private void OnEditEmployee(object sender, RoutedEventArgs e)
        {
            DataRow row = GetSelectedEmployee();
            if (row == null) return;

            EmployeeEditorWindow editor = new EmployeeEditorWindow(row);
            if (editor.ShowDialog() == true) LoadEmployees();
        }

        private void OnDeleteEmployee(object sender, RoutedEventArgs e)
        {
            DataRow row = GetSelectedEmployee();
            if (row == null) return;

            int id = Convert.ToInt32(row["EmployeeID"]);
            string name = row["ФИО"].ToString();
            string empType = Localization.Term(row["Тип занятости"] == DBNull.Value
                ? string.Empty
                : row["Тип занятости"].ToString());

            MessageBoxResult answer = MessageBox.Show(
                Localization.T("emp.confirmDelete", name, empType),
                Localization.T("emp.deleteTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (answer != MessageBoxResult.Yes) return;

            NetworkMessage response = new ServerConnection().SendRequest(
                new NetworkMessage { Command = "DELETE_EMPLOYEE", Data = id.ToString(CultureInfo.InvariantCulture) });

            if (response != null && response.IsSuccess)
            {
                LoadEmployees();
                MessageBox.Show(Localization.T("emp.deleted"), Localization.T("emp.done"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(response == null ? Localization.T("common.error") : response.ErrorMessage,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnShowEmployeeCard(object sender, RoutedEventArgs e)
        {
            DataRow row = GetSelectedEmployee();
            if (row == null) return;

            string name = row["ФИО"].ToString();
            decimal totalRate = 0m;
            if (_employees != null && _employees.Columns.Contains("Ставка"))
            {
                foreach (DataRow r in _employees.Rows)
                {
                    if (string.Equals(r["ФИО"].ToString().Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)
                        && r["Ставка"] != DBNull.Value)
                    {
                        decimal rate;
                        if (decimal.TryParse(r["Ставка"].ToString(), NumberStyles.Any,
                                CultureInfo.InvariantCulture, out rate))
                            totalRate += rate;
                    }
                }
            }

            DateTime hireDate = DateTime.Today;
            if (_employees.Columns.Contains("Дата приёма") && row["Дата приёма"] != DBNull.Value)
                DateTime.TryParse(row["Дата приёма"].ToString(), out hireDate);

            new EmployeeCardWindow(row, totalRate, hireDate).ShowDialog();
        }

        private DataRow GetSelectedEmployee()
        {
            DataGrid grid = _employeesGrid;
            if (grid == null) return null;

            DataRowView view = grid.SelectedItem as DataRowView;
            if (view == null)
            {
                MessageBox.Show(Localization.T("emp.selectRecord"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
            return view.Row;
        }

        // =====================================================================
        //  Навигация
        // =====================================================================
        private void OnNavHome(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
            // Уходим из табеля — фиксируем незавершённую правку удержания
            CommitTimesheetEdit();
            ShowHomeScreen();
        }

        private void OnNavEmployees(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
            // Уходим из табеля — фиксируем незавершённую правку удержания
            CommitTimesheetEdit();
            LoadEmployees();
        }

        private void OnNavTimesheet(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
            LoadTimesheet();
        }

        private void OnNavPayroll(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
            // Уходим из табеля — фиксируем незавершённую правку удержания
            CommitTimesheetEdit();
            LoadPayroll();
        }

        private void OnNavUsers(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
            // Уходим из табеля — фиксируем незавершённую правку удержания
            CommitTimesheetEdit();
            LoadUsers();
        }

        // =====================================================================
        //  ЭКРАН 3: ТАБЕЛЬ
        // =====================================================================
        private void LoadTimesheet()
        {
            SetHeader(Localization.T("ts.screen"), Localization.T("ts.subtitle"));
            ResetToolbar(showSearch: true, showPeriod: true);
            actionBar.Children.Clear();

            Button btnImport = AddAction(Localization.T("ts.import"), "PrimaryButton", OnImportTimesheet);
            Button btnSave = AddAction(Localization.T("ts.saveManual"), "OutlineButton", OnSaveTimesheet);
            AddAction(Localization.T("ts.reset"), "DangerButton", OnClearTimesheet);
            AddAction(Localization.T("common.refresh"), "OutlineButton", (s, e) => RefreshTimesheet());
            ButtonMetrics.AutoSize(new[] { btnImport, btnSave });

            PrepareTableHost(hasHeader: false);

            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Padding = new Thickness(4)
            };

            DataGrid grid = new DataGrid
            {
                Style = (Style)Application.Current.Resources["AppDataGrid"],
                IsReadOnly = false,
                CanUserAddRows = false,
                CanUserDeleteRows = false
            };
            _timesheetGrid = grid;
            EnableWheelScroll(grid);
            EnableSortByHeader(grid);

            BuildTimesheetColumns(grid);
            grid.ContextMenu = BuildTimesheetContextMenu();
            grid.CellEditEnding += OnTimesheetCellEditEnding;
            grid.CellEditEnding += (s, e) => ScheduleTimesheetRecalc();

            // Одиночный клик по ФИО начинает правку ячейки — так пользователь
            // случайно стирал фамилию, пытаясь её выделить и скопировать.
            // Редактирование остаётся только у столбца «Удержание».
            grid.BeginningEdit += (s, e) =>
            {
                int index = grid.Columns.IndexOf(e.Column);
                e.Cancel = index != EditableTimesheetColumnIndex(grid);
            };

            // Delete очищает строки таблицы целиком — в табеле это недопустимо
            grid.PreviewKeyDown += OnTimesheetGridPreviewKeyDown;
            card.Child = grid;
            PlaceTableCard(card);

            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "GET_TIMESHEETS",
                    Data = string.Format("{0}|{1}", _selectedMonth, _selectedYear)
                });

                if (response == null || !response.IsSuccess)
                {
                    lblFooter.Text = Localization.T("common.errorLoading") +
                                     (response == null ? string.Empty : response.ErrorMessage);
                    return;
                }

                _timesheet = JsonConvert.DeserializeObject<DataTable>(response.Data);
                NormalizeColumnNames(_timesheet, "timesheet");
                NormalizeDataTypes(_timesheet,
                    new[] { "Отработано, дн.", "Норма, дн.", "Отработано, ч.", "Норма, ч.",
                            "Больничный (Б), дн.", "Отпуск (О), дн.", "Удержание, руб.", "Rate" }, null);
                _timesheetView = _timesheet == null ? null : _timesheet.DefaultView;
                grid.ItemsSource = _timesheetView;
                ApplyTimesheetFilter();
            }
            catch (Exception ex)
            {
                lblFooter.Text = Localization.T("common.errorNetwork") + ex.Message;
            }
        }

        private void BuildTimesheetColumns(DataGrid grid)
        {
            grid.Columns.Clear();
            AddColumn(grid, "ФИО", 2.0);
            AddColumn(grid, "Отработано, дн.", 0.9, converter: "Number", numeric: true);
            AddColumn(grid, "Норма, дн.", 0.9, converter: "Number", numeric: true);
            AddColumn(grid, "Отработано, ч.", 0.9, converter: "Number", numeric: true);
            AddColumn(grid, "Норма, ч.", 0.8, converter: "Number", numeric: true);
            AddColumn(grid, "Больничный (Б), дн.", 0.9, converter: "Number", numeric: true);
            AddColumn(grid, "Отпуск (О), дн.", 0.9, converter: "Number", numeric: true);

            // «Антинадбавка»: удержание вводится руками прямо в табеле и
            // уменьшает сумму к выплате. Столбец редактируемый — остальные
            // остаются только для чтения, как и было.
            AddEditableColumn(grid, "Удержание, руб.", 0.9);

            AddColumn(grid, "Статус", 1.1, useTerm: true);
        }

        // Единственный редактируемый столбец табеля — «Удержание, руб.»
        private static int EditableTimesheetColumnIndex(DataGrid grid)
        {
            for (int i = 0; i < grid.Columns.Count; i++)
                if (!grid.Columns[i].IsReadOnly) return i;
            return -1;
        }

        // Delete, Backspace и вставка поверх строки стирают данные табеля.
        // ФИО, ставка и дни приходят из базы, поэтому запрещаем их удалять:
        // значения можно менять только в «Удержании».
        private void OnTimesheetGridPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Delete) return;

            DataGrid grid = sender as DataGrid;
            if (grid == null || grid.CurrentCell == null) return;

            int editable = EditableTimesheetColumnIndex(grid);
            if (editable < 0 || grid.Columns.IndexOf(grid.CurrentCell.Column) == editable) return;

            e.Handled = true;
            MessageBox.Show(Localization.T("ts.readOnlyCell"), Localization.T("common.attention"),
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // Числовой столбец, который можно править мышью и с клавиатуры
        private static void AddEditableColumn(DataGrid grid, string field, double width)
        {
            System.Windows.Data.Binding binding =
                new System.Windows.Data.Binding("[" + SafeColumnName(field) + "]");
            binding.Converter = (System.Windows.Data.IValueConverter)Application.Current.Resources["Money"];
            binding.Mode = System.Windows.Data.BindingMode.TwoWay;
            binding.UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.LostFocus;

            DataGridTextColumn column = new DataGridTextColumn
            {
                Header = Localization.T("col." + field),
                Binding = binding,
                Width = new DataGridLength(width, DataGridLengthUnitType.Star),
                ElementStyle = NumericStyle(),
                IsReadOnly = false
            };

            grid.Columns.Add(column);
        }

        private ContextMenu BuildTimesheetContextMenu()
        {
            ContextMenu menu = new ContextMenu();
            menu.Items.Add(CreateMenuItem(Localization.T("ts.import"), OnImportTimesheet));
            menu.Items.Add(CreateMenuItem(Localization.T("ts.saveManual"), OnSaveTimesheet));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateMenuItem(Localization.T("common.refresh"), (s, e) => RefreshTimesheet()));
            return menu;
        }

        // Правка ячейки фиксируется только при уходе из неё. Если нажать
        // «Обновить», не выйдя из поля, введённое значение пропадало:
        // таблица перезагружалась из базы раньше, чем WPF запоминал текст.
        private void RefreshTimesheet()
        {
            CommitTimesheetEdit();
            LoadTimesheet();
        }

        // Удержание записывается в базу сразу после правки ячейки.
        //
        // Раньше сумма жила только в таблице на экране и уходила на сервер по
        // кнопке «Сохранить»: «Обновить» или переход на другую вкладку
        // перечитывали табель из базы, и введённое значение исчезало.
        private void OnTimesheetCellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditAction != DataGridEditAction.Commit) return;

            DataGrid grid = sender as DataGrid;
            if (grid == null || _timesheet == null) return;

            int editable = EditableTimesheetColumnIndex(grid);
            if (editable < 0 || e.Column == null || grid.Columns.IndexOf(e.Column) != editable) return;

            DataRowView rowView = e.Row == null ? null : e.Row.Item as DataRowView;
            if (rowView == null) return;

            DataRow row = rowView.Row;
            object idRaw = GetCell(row, "EmployeeID");
            if (idRaw == null) return;

            int employeeId = (int)ParseNumber(idRaw);

            // Сумма берётся из редактора ячейки: в строке таблицы она появится
            // только после того, как правка будет зафиксирована. Если редактора
            // нет или текст не разобрался — остаётся значение из строки.
            decimal penalty = 0m;
            TextBox editor = e.EditingElement as TextBox;
            if (editor == null || !TryParseMoney(editor.Text, out penalty))
                penalty = ParseNumber(GetCell(row, "Удержание, руб."));

            // Значение в таблицу — сразу, чтобы экран и база совпадали
            DataColumn penaltyColumn = FindColumn(_timesheet, "Удержание, руб.");
            if (penaltyColumn != null) row[penaltyColumn] = penalty;

            SavePenaltyToServer(employeeId, penalty);
        }

        // Отправка удержания на сервер. Строка табеля создаётся при необходимости,
        // поэтому удержание можно ввести и до заполнения табеля за месяц.
        private void SavePenaltyToServer(int employeeId, decimal penalty)
        {
            try
            {
                string data = string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}",
                    _selectedMonth, _selectedYear, employeeId, penalty);

                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "SET_PENALTY",
                    Data = data
                });

                if (response == null || !response.IsSuccess)
                {
                    string reason = response == null
                        ? Localization.T("common.errorNetwork")
                        : response.ErrorMessage;
                    MessageBox.Show(Localization.T("ts.penaltySaveFailed", reason),
                        Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                UpdateTimesheetFooter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("ts.penaltySaveFailed", ex.Message),
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // Разбор суммы, введённой в ячейку: «1 200,50», «1200.5», «1200,5».
        // Пустая ячейка — это ноль: удержание снимается.
        private static bool TryParseMoney(string text, out decimal value)
        {
            value = 0m;
            if (string.IsNullOrWhiteSpace(text)) return true;

            // Пробелы (в том числе неразрывные) — разделители разрядов
            string clean = text.Replace(" ", string.Empty)
                               .Replace("\u00A0", string.Empty)
                               .Replace("\u202F", string.Empty)
                               .Trim();

            if (clean.Length == 0) return true;

            // «1.200,50» / «1,200.50»: последний разделитель — десятичный
            int lastComma = clean.LastIndexOf(',');
            int lastDot = clean.LastIndexOf('.');
            if (lastComma >= 0 && lastDot >= 0)
            {
                if (lastComma > lastDot) clean = clean.Replace(".", string.Empty).Replace(',', '.');
                else clean = clean.Replace(",", string.Empty);
            }
            else
            {
                clean = clean.Replace(',', '.');
            }

            return decimal.TryParse(clean, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private void CommitTimesheetEdit()
        {
            if (_timesheetGrid == null) return;

            try
            {
                _timesheetGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                _timesheetGrid.CommitEdit(DataGridEditingUnit.Row, true);
            }
            catch (Exception)
            {
                // Ошибка разбора ячейки (например, буква вместо числа) — не повод
                // падать: значение останется прежним, пользователь его поправит.
            }
        }

        // Правки в табеле пересчитывают норму и итог в нижней строке
        private void ScheduleTimesheetRecalc()
        {
            Dispatcher.BeginInvoke(new Action(UpdateTimesheetFooter));
        }

        private void ApplyTimesheetFilter()
        {
            if (_timesheetView == null) return;

            string query = txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(query)) _timesheetView.RowFilter = string.Empty;
            else _timesheetView.RowFilter = string.Format("[ФИО] LIKE '%{0}%'", query.Replace("'", "''"));

            UpdateTimesheetFooter();
        }

        private void UpdateTimesheetFooter()
        {
            if (_timesheet == null || _timesheetView == null)
            {
                lblFooter.Text = string.Empty;
                return;
            }

            int rows = _timesheetView.Count;
            decimal days = 0m;
            decimal normDays = 0m;
            decimal hours = 0m;
            int sick = 0;
            int vacation = 0;
            decimal penalty = 0m;

            foreach (DataRowView view in _timesheetView)
            {
                DataRow row = view.Row;
                days += ParseNumber(GetCell(row, "Отработано, дн."));
                normDays += ParseNumber(GetCell(row, "Норма, дн."));
                hours += ParseNumber(GetCell(row, "Отработано, ч."));
                sick += (int)ParseNumber(GetCell(row, "Больничный (Б), дн."));
                vacation += (int)ParseNumber(GetCell(row, "Отпуск (О), дн."));
                penalty += ParseNumber(GetCell(row, "Удержание, руб."));
            }

            lblFooter.Text = string.Format(
                "{0}: {1}  |  {2}: {3:0.##} / {4:0.##}  |  {5}: {6:0.#}  |  {7}: {8}  |  {9}: {10}",
                Localization.T("common.employees"), rows,
                Localization.T("ts.days"), days, normDays,
                Localization.T("ts.hours"), hours,
                Localization.T("ts.sick"), sick,
                Localization.T("ts.vacation"), vacation) +
                (penalty > 0m
                    ? string.Format("  |  {0}: {1:N2}", Localization.T("ts.penalty"), penalty)
                    : string.Empty) +
                // Удержание сохраняется сразу после правки; напоминание о
                // незаконченном месяце относится ко дням и часам
                (PeriodCalendar.IsPeriodInProgress(_selectedYear, _selectedMonth)
                    ? "  •  " + Localization.T("ts.periodInProgress")
                    : string.Empty);
        }

        private static object GetCell(DataRow row, string column)
        {
            if (row == null) return null;
            DataColumn col = FindColumn(row.Table, column);
            if (col == null) return null;
            object value = row[col];
            return value == DBNull.Value ? null : value;
        }

        private void OnImportTimesheet(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = Localization.T("ts.import"),
                Filter = "Excel (*.xlsx;*.xls)|*.xlsx;*.xls|Все файлы (*.*)|*.*"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                // Разбираем все листы книги: в файле часто остаются копии
                // прошлых месяцев, и импорт не должен брать их молча
                List<ExcelParseResult> sheets = ExcelTimesheetService.ParseTimesheetSheets(
                    dialog.FileName, _selectedMonth, _selectedYear);

                if (sheets.Count == 0)
                {
                    MessageBox.Show(Localization.T("ts.noSheet"),
                        Localization.T("common.attention"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                ExcelParseResult parsed = sheets[0];

                // Листов несколько — спрашиваем, какой брать. Признак «лист не
                // подписан выбранным месяцем» виден прямо в списке.
                if (sheets.Count > 1)
                {
                    TimesheetSheetPickerWindow picker =
                        new TimesheetSheetPickerWindow(sheets, _selectedMonth, _selectedYear)
                        {
                            Owner = this
                        };

                    if (picker.ShowDialog() != true || picker.SelectedSheet == null) return;
                    parsed = picker.SelectedSheet;
                }

                if (parsed.Entries == null || parsed.Entries.Count == 0)
                {
                    MessageBox.Show(string.IsNullOrEmpty(parsed.InfoMessage)
                            ? Localization.T("common.noData")
                            : parsed.InfoMessage,
                        Localization.T("common.attention"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // Файл может относиться к другому месяцу — предупредим
                if (parsed.DetectedMonth.HasValue && parsed.DetectedMonth.Value != _selectedMonth)
                {
                    string period = string.Format("{0} {1}", MonthName(parsed.DetectedMonth.Value),
                        parsed.DetectedYear ?? _selectedYear);
                    MessageBox.Show(Localization.T("ts.periodMismatch", period),
                        Localization.T("common.attention"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                TimesheetImportRequestDto request = new TimesheetImportRequestDto
                {
                    Month = _selectedMonth,
                    Year = _selectedYear,
                    Entries = parsed.Entries
                };

                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "IMPORT_TIMESHEETS",
                    Data = JsonConvert.SerializeObject(request)
                });

                if (response == null || !response.IsSuccess)
                {
                    MessageBox.Show(response == null ? Localization.T("common.errorNetwork") : response.ErrorMessage,
                        Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                TimesheetImportResultDto result =
                    JsonConvert.DeserializeObject<TimesheetImportResultDto>(response.Data);

                // В сообщении — какой лист выбран: иначе непонятно, почему
                // импортировались не те сотрудники
                string text = result == null
                    ? Localization.T("ts.importOk")
                    : Localization.T("ts.importResult", result.SavedCount, result.TotalCount);

                if (!string.IsNullOrEmpty(parsed.SheetName))
                    text = Localization.T("ts.importSheet", parsed.SheetName) + "\n" + text;

                if (result != null && result.UnmatchedNames != null && result.UnmatchedNames.Count > 0)
                {
                    text += "\n\n" + Localization.T("ts.unmatched") + "\n• " +
                            string.Join("\n• ", result.UnmatchedNames.Take(10));
                    text += "\n\n" + Localization.T("ts.unmatchedHelp");
                }

                MessageBox.Show(text, Localization.T("common.done"), MessageBoxButton.OK,
                    MessageBoxImage.Information);

                LoadTimesheet();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.error") + "\n" + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnSaveTimesheet(object sender, RoutedEventArgs e)
        {
            if (_timesheet == null || _timesheet.Rows.Count == 0)
            {
                MessageBox.Show(Localization.T("common.noData"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Строки «По норме» — это сотрудники, которых нет в табеле за месяц.
            // При сохранении им запишутся дни по норме, то есть полный месяц,
            // хотя фактически они в табеле не отмечены. Об этом предупреждаем.
            int normRows = 0;
            foreach (DataRow row in _timesheet.Rows)
            {
                object status = GetCell(row, "Статус");
                if (status != null &&
                    string.Equals(Convert.ToString(status).Trim(), "По норме", StringComparison.OrdinalIgnoreCase))
                    normRows++;
            }

            if (normRows > 0 &&
                MessageBox.Show(Localization.T("ts.confirmNormSave", normRows),
                    Localization.T("common.confirm"), MessageBoxButton.YesNo, MessageBoxImage.Question)
                != MessageBoxResult.Yes)
                return;

            try
            {
                List<TimesheetEntryDto> entries = new List<TimesheetEntryDto>();
                foreach (DataRow row in _timesheet.Rows)
                {
                    object idRaw = GetCell(row, "EmployeeID");
                    if (idRaw == null) continue;

                    entries.Add(new TimesheetEntryDto
                    {
                        EmployeeId = (int)ParseNumber(idRaw),
                        FullName = Convert.ToString(GetCell(row, "ФИО")),
                        Rate = ParseNumber(GetCell(row, "Rate")),
                        DaysWorked = (int)ParseNumber(GetCell(row, "Отработано, дн.")),
                        // Норма в базе — за весь месяц: экран показывает её же,
                        // поэтому отправляем как есть, но не меньше нормы месяца
                        NormDays = Math.Max((int)ParseNumber(GetCell(row, "Норма, дн.")),
                            PeriodCalendar.GetWorkingDaysInMonth(_selectedYear, _selectedMonth)),
                        HoursWorked = ParseNumber(GetCell(row, "Отработано, ч.")),
                        NormHours = ParseNumber(GetCell(row, "Норма, ч.")),
                        HasHours = true,
                        SickDays = (int)ParseNumber(GetCell(row, "Больничный (Б), дн.")),
                        VacationDays = (int)ParseNumber(GetCell(row, "Отпуск (О), дн.")),
                        PenaltyAmount = ParseNumber(GetCell(row, "Удержание, руб."))
                    });
                }

                TimesheetImportRequestDto request = new TimesheetImportRequestDto
                {
                    Month = _selectedMonth,
                    Year = _selectedYear,
                    Entries = entries
                };

                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "IMPORT_TIMESHEETS",
                    Data = JsonConvert.SerializeObject(request)
                });

                if (response != null && response.IsSuccess)
                {
                    MessageBox.Show(Localization.T("ts.saved"), Localization.T("common.done"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    LoadTimesheet();
                }
                else
                {
                    MessageBox.Show(response == null ? Localization.T("common.errorNetwork") : response.ErrorMessage,
                        Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.error") + "\n" + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnClearTimesheet(object sender, RoutedEventArgs e)
        {
            string period = string.Format("{0} {1} г.", MonthName(_selectedMonth), _selectedYear);
            if (MessageBox.Show(Localization.T("ts.confirmClear", period),
                    Localization.T("common.confirm"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "CLEAR_TIMESHETS",
                    Data = string.Format("{0}|{1}", _selectedMonth, _selectedYear)
                });

                if (response != null && response.IsSuccess)
                {
                    MessageBox.Show(response.Data, Localization.T("common.done"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    LoadTimesheet();
                }
                else
                {
                    MessageBox.Show(response == null ? Localization.T("common.errorNetwork") : response.ErrorMessage,
                        Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                lblFooter.Text = Localization.T("common.errorNetwork") + ex.Message;
            }
        }

        // =====================================================================
        //  ЭКРАН 4: РАСЧЁТ ЗАРАБОТНОЙ ПЛАТЫ
        // =====================================================================
        private void LoadPayroll()
        {
            // В подзаголовке — выбранный этап: иначе экраны «1-я половина»
            // и «весь месяц» выглядят одинаково.
            SetHeader(Localization.T("payroll.screen"), StageSubtitle());
            ResetToolbar(showSearch: true, showPeriod: true);
            actionBar.Children.Clear();

            // Расчёт выполняется сам при открытии раздела, смене периода и смене
            // этапа, поэтому отдельной кнопки «Рассчитать» нет.
            AddAction(Localization.T("payroll.save"), "PrimaryButton", OnSavePayroll);
            AddAction(Localization.T("payroll.export"), "OutlineButton", OnExportPayroll);
            AddAction(Localization.T("payroll.payslip"), "OutlineButton", OnPayslipPayroll);
            AddAction(Localization.T("common.refresh"), "OutlineButton", (s, e) => LoadPayroll());

            // Строка 0 — этап выплаты, строка 1 — предупреждение о табеле
            PrepareTableHost(hasHeader: true, hasFooter: true, extraRows: 1);

            // --- Выбор этапа выплаты ---
            Border stageCard = new Border
            {
                Style = (Style)Application.Current.Resources["CardTight"],
                Padding = new Thickness(16, 10, 16, 10),
                Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel stageRow = new StackPanel { Orientation = Orientation.Horizontal };
            stageRow.Children.Add(new TextBlock
            {
                Text = Localization.T("payroll.stage") + ":",
                Style = (Style)Application.Current.Resources["FieldLabel"],
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

            // При создании радиокнопки не запускают расчёт: иначе он считался бы
            // несколько раз подряд. Реакция только на выбор пользователя.
            RadioButton firstHalf = StageRadio(Localization.T("payroll.half1"), 1);
            RadioButton wholeMonth = StageRadio(Localization.T("payroll.halfAll"), 2);

            _suppressStageChange = true;
            if (_payrollHalf == 1) firstHalf.IsChecked = true; else wholeMonth.IsChecked = true;
            _suppressStageChange = false;

            stageRow.Children.Add(firstHalf);
            stageRow.Children.Add(wholeMonth);

            _stageHint = new TextBlock
            {
                Text = StageHintText(),
                Style = (Style)Application.Current.Resources["HintText"],
                Margin = new Thickness(20, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            stageRow.Children.Add(_stageHint);

            stageCard.Child = stageRow;
            Grid.SetRow(stageCard, 0);
            pageHost.Children.Add(stageCard);

            // --- Таблица расчёта ---
            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Padding = new Thickness(4)
            };

            DataGrid grid = new DataGrid
            {
                Style = (Style)Application.Current.Resources["AppDataGrid"],
                // Просмотровые таблицы: щелчок по ячейке не должен открывать
                // правку. Так ФИО нельзя стереть, пытаясь его выделить и скопировать.
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false
            };
            _payrollGrid = grid;
            EnableWheelScroll(grid);
            EnableSortByHeader(grid);
            BuildPayrollColumns(grid);
            grid.ContextMenu = BuildPayrollContextMenu();
            // Двойной щелчок по строке — расшифровка оклада с коэффициентом
            // должности этой строки (см. OnPayrollRowDoubleClick).
            grid.MouseDoubleClick += (s2, e2) => OnPayrollRowDoubleClick(grid, e2);
            card.Child = grid;

            // Таблица — средняя строка, под ней строка с формулой
            Grid.SetRow(card, 2);
            pageHost.Children.Add(card);

            // Предупреждение над таблицей: месяц ещё не закончился (суммы —
            // только за прошедшие дни) либо табеля за месяц нет вовсе
            _payrollNotice = PayrollNoticeBar();
            _payrollNotice.Visibility = Visibility.Collapsed;
            Grid.SetRow(_payrollNotice, 1);
            pageHost.Children.Add(_payrollNotice);

            _formulaHost = new StackPanel();
            _formulaHost.Children.Add(PayrollFormulaHint());
            Grid.SetRow(_formulaHost, 3);
            pageHost.Children.Add(_formulaHost);

            // Расчёт выполняется сразу при входе в раздел и при любой смене
            // периода или этапа: таблица никогда не остаётся пустой, а данные
            // всегда соответствуют выбранному периоду. Отдельная кнопка
            // «Рассчитать» не нужна.
            OnCalculatePayroll(null, null);
        }

        // Плашка предупреждения над таблицей расчёта
        private Border PayrollNoticeBar()
        {
            Border bar = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF4, 0xE5)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xF0, 0xC3, 0x6B)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 10)
            };

            TextBlock text = new TextBlock
            {
                Name = "PayrollNoticeText",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12.5,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x5A, 0x00))
            };

            bar.Child = text;
            return bar;
        }

        // Показываем предупреждение, когда табеля за период нет: оклад в этом
        // случае посчитан по норме дней, а не по факту
        private void UpdatePayrollNotice()
        {
            if (_payrollNotice == null) return;

            TextBlock text = _payrollNotice.Child as TextBlock;
            if (_payrollResult == null || !_payrollResult.Columns.Contains("Табель за месяц"))
            {
                _payrollNotice.Visibility = Visibility.Collapsed;
                return;
            }

            bool sectionIncomplete = _payrollResult.Rows.Count > 0 &&
                                     _payrollResult.Columns.Contains("Период не закончен") &&
                                     ToFlag(_payrollResult.Rows[0]["Период не закончен"]);
            bool hasTimesheet = _payrollResult.Rows.Count > 0 &&
                                ToFlag(_payrollResult.Rows[0]["Табель за месяц"]);

            // Период ещё не прошёл — это главное, что нужно сказать про суммы:
            // они посчитаны только за прошедшие дни и не являются итоговыми
            if (sectionIncomplete)
            {
                // Показываем, сколько дней уже вошло в сумму: по этому видно,
                // что расчёт растёт с каждым отработанным днём
                int shownDays = 0, monthDays = 0;
                if (_payrollResult.Columns.Contains("Учтено дней") && _payrollResult.Rows[0]["Учтено дней"] != DBNull.Value)
                    shownDays = Convert.ToInt32(_payrollResult.Rows[0]["Учтено дней"]);
                if (_payrollResult.Columns.Contains("Норма месяца, дн.") && _payrollResult.Rows[0]["Норма месяца, дн."] != DBNull.Value)
                    monthDays = Convert.ToInt32(_payrollResult.Rows[0]["Норма месяца, дн."]);

                string notice = Localization.T("payroll.periodPartialNotice");
                if (shownDays > 0 && monthDays > 0)
                {
                    notice = Localization.T("payroll.periodPartialDays", shownDays, monthDays) +
                             " " + notice;
                }

                if (text != null) text.Text = notice;
                _payrollNotice.Visibility = Visibility.Visible;
                return;
            }

            if (hasTimesheet)
            {
                _payrollNotice.Visibility = Visibility.Collapsed;
                return;
            }

            if (text != null) text.Text = Localization.T("payroll.noTimesheetNotice");
            _payrollNotice.Visibility = Visibility.Visible;
        }

        // Подзаголовок экрана: «Листок за 1-ю половину месяца с учётом ...»
        private string StageSubtitle()
        {
            string stage = _payrollHalf == 1
                ? Localization.T("payroll.mode1")
                : Localization.T("payroll.modeAll");
            return string.Format("{0}  •  {1}", stage, Localization.T("payroll.subtitle"));
        }

        private string StageHintText()
        {
            return string.Format(Localization.T("payroll.periodHint2"),
                MonthName(_selectedMonth), _selectedYear,
                _payrollHalf == 1 ? Localization.T("payroll.mode1") : Localization.T("payroll.modeAll"));
        }

        // Подпись обновляется сразу при смене этапа, а не только по «Обновить»
        private void RefreshStageHint()
        {
            if (_stageHint != null) _stageHint.Text = StageHintText();
            // Заголовок тоже отражает этап: «Листок за 1-ю половину месяца»
            // и «Листок за месяц» больше не выглядят одинаково.
            lblPageSubtitle.Text = StageSubtitle();
            lblPageSubtitle.Visibility = Visibility.Visible;
        }

        // Подсказка с формулой зависит от этапа выплаты: у аванса и у итога
        // за месяц формулы разные. Раньше она строилась один раз при открытии
        // раздела и при переключении этапа оставалась прежней — выглядело так,
        // будто формула одна и та же.
        private void RefreshFormulaHint()
        {
            if (_formulaHost == null) return;

            _formulaHost.Children.Clear();
            double offset = _formulaHost.TranslatePoint(new Point(0, 0), this).Y;
            _formulaHost.Children.Add(PayrollFormulaHint());

            // Подсказка стоит под таблицей: после перестройки она может стать
            // выше прежней, и без прокрутки её нижняя часть осталась бы за
            // краем окна.
            if (offset > 0) _formulaHost.BringIntoView();
        }

        private RadioButton StageRadio(string text, int mode)
        {
            RadioButton radio = new RadioButton
            {
                Content = text,
                GroupName = "PayrollStage",
                FontSize = 12,
                Margin = new Thickness(0, 0, 18, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsChecked = _payrollHalf == mode
            };
            radio.Checked += (s, e) =>
            {
                if (_suppressStageChange) return;

                _payrollHalf = mode;
                RefreshStageHint();
                RefreshFormulaHint();
                OnCalculatePayroll(s, e);
            };
            return radio;
        }

        private void BuildPayrollColumns(DataGrid grid)
        {
            grid.Columns.Clear();
            AddColumn(grid, "ФИО", 1.7);

            if (_payrollHalf == 1)
            {
                // Аванс: только первая половина месяца
                AddColumn(grid, "Ставка", 0.55, converter: "Rate");
                AddColumn(grid, "Дни (1-я пол.), дн.", 0.8, converter: "Number", numeric: true);
                AddColumn(grid, "Часы (1-я пол.), ч.", 0.8, converter: "Number", numeric: true);
                AddColumn(grid, "Оклад (50%), руб.", 0.95, numeric: true);
                AddColumn(grid, "Надбавка (50%), руб.", 0.95, numeric: true);
                AddColumn(grid, "Аванс (1-я пол.), руб.", 1.0, numeric: true);
                AddColumn(grid, "Этап выплаты", 1.1, useTerm: true);
            }
            else
            {
                AddColumn(grid, "Ставка", 0.45, converter: "Rate");
                AddColumn(grid, "Дни, дн.", 0.65, converter: "Number", numeric: true);
                AddColumn(grid, "Часы, ч.", 0.65, converter: "Number", numeric: true);
                AddColumn(grid, "Б / О, дн.", 0.6, converter: "Number", numeric: true);
                AddColumn(grid, "Оклад, руб.", 0.85, numeric: true);
                AddColumn(grid, "Надбавка, руб.", 0.8, numeric: true);
                AddColumn(grid, "Б/О, руб.", 0.7, numeric: true);
                AddColumn(grid, "Удержание, руб.", 0.75, numeric: true);
                AddColumn(grid, "Вычет, руб.", 0.7, numeric: true);
                AddColumn(grid, "НДФЛ, руб.", 0.7, numeric: true);
                AddColumn(grid, "ФСЗН, руб.", 0.7, numeric: true);
                AddColumn(grid, "Профс., руб.", 0.65, numeric: true);
                AddColumn(grid, "1-я пол., руб.", 0.8, numeric: true);
                AddColumn(grid, "2-я пол., руб.", 0.8, numeric: true);
                AddColumn(grid, "К выплате, руб.", 0.9, numeric: true);
            }
        }

        // Подсказка под таблицей расчёта. Показываем только саму формулу —
        // крупно и по центру. Каждая величина в формуле кликабельна: щелчок
        // раскрывает расшифровку именно её (оклад, надбавка, Б/О, НДФЛ, ФСЗН,
        // профсоюз). Ниже, отдельной серой строкой, — пояснение про половины
        // месяца.
        private UIElement PayrollFormulaHint()
        {
            StackPanel body = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(4, 8, 4, 0)
            };

            StackPanel formula = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            // Два этапа считаются по-разному, и подпись это показывает:
            // 1-я половина — аванс по плановому окладу, месяц — итог по факту.
            if (_payrollHalf == 1)
            {
                AddFormulaPart(formula, Localization.T("payroll.partAdvance"), null, "payroll.detailAdvance");
                AddFormulaSign(formula, " = 50% × (");
                AddFormulaPart(formula, Localization.T("payroll.partSalary"), null, "payroll.detailBaseSalary");
                AddFormulaSign(formula, " + ");
                AddFormulaPart(formula, Localization.T("payroll.partBonus"), null, "payroll.detailBonus");
                AddFormulaSign(formula, " − ");
                AddFormulaPart(formula, Localization.T("payroll.partTax"), null, "payroll.detailTax");
                AddFormulaSign(formula, " − ");
                AddFormulaPart(formula, Localization.T("payroll.partFszen"), null, "payroll.detailFszen");
                AddFormulaSign(formula, " − ");
                AddFormulaPart(formula, Localization.T("payroll.partUnion"), null, "payroll.detailUnion");
                AddFormulaSign(formula, ")");
            }
            else
            {
                AddFormulaPart(formula, Localization.T("payroll.partNet"), null, "payroll.detailNet");
                AddFormulaSign(formula, " = (");
                AddFormulaPart(formula, Localization.T("payroll.partSalary"), null, "payroll.detailBaseSalary");
                AddFormulaSign(formula, " + ");
                AddFormulaPart(formula, Localization.T("payroll.partBonus"), null, "payroll.detailBonus");
                AddFormulaSign(formula, " + ");
                AddFormulaPart(formula, Localization.T("payroll.partSick"), null, "payroll.detailSick");
                AddFormulaSign(formula, ") − ");
                // В таблице эта колонка называется «Вычет, руб.»: налоговый
                // вычет, а не удержание. Раньше в формуле стояло «Удержание» —
                // рядом с вычетом это читалось как одна и та же величина.
                AddFormulaPart(formula, Localization.T("payroll.partExemption"), null, "payroll.detailExemption");
                AddFormulaSign(formula, " − ");
                AddFormulaPart(formula, Localization.T("payroll.partTax"), null, "payroll.detailTax");
                AddFormulaSign(formula, " − ");
                AddFormulaPart(formula, Localization.T("payroll.partFszen"), null, "payroll.detailFszen");
                AddFormulaSign(formula, " − ");
                AddFormulaPart(formula, Localization.T("payroll.partUnion"), null, "payroll.detailUnion");
                AddFormulaSign(formula, " − ");
                AddFormulaPart(formula, Localization.T("payroll.partDeduction"), null, "payroll.detailDeduction");
            }

            body.Children.Add(new TextBlock
            {
                Text = Localization.T(_payrollHalf == 1
                        ? "payroll.formulaCaptionAdvance"
                        : "payroll.formulaCaptionMonth"),
                Style = (Style)Application.Current.Resources["FieldLabel"],
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 2)
            });
            body.Children.Add(formula);

            // Справочник коэффициентов грузится один раз; раскрывается он
            // по нажатию на ссылку «Коэффициенты должностей» ниже.
            LoadPositionCoefficients();
            UIElement coefficients = PositionCoefficientsHint();
            if (coefficients != null) body.Children.Add(coefficients);

            // Общее сведение про половины месяца — отдельно, ниже формулы
            TextBlock halves = new TextBlock
            {
                Text = Localization.T("payroll.formulaHalf"),
                Style = (Style)Application.Current.Resources["HintText"],
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0)
            };
            body.Children.Add(halves);

            _formulaDetail = new TextBlock
            {
                Style = (Style)Application.Current.Resources["HintText"],
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = Visibility.Collapsed
            };
            body.Children.Add(_formulaDetail);

            return body;
        }

        // Полное название должности и её коэффициент — для расшифровки оклада
        // в конкретной строке расчёта. Если должность не найдена, подсказка
        // показывает общий порядок расчёта оклада.
        private string PositionDetail(string positionName)
        {
            if (_positionCoefficients != null && !string.IsNullOrWhiteSpace(positionName))
            {
                foreach (DataRow row in _positionCoefficients.Rows)
                {
                    string name = row["PositionName"].ToString();
                    if (!string.Equals(Localization.Term(name),
                                       Localization.Term(positionName.Trim()),
                                       StringComparison.OrdinalIgnoreCase))
                        continue;

                    decimal coefficient = Convert.ToDecimal(row["Coefficient"]);
                    decimal salary = row.Table.Columns.Contains("CalcSalary")
                        ? Convert.ToDecimal(row["CalcSalary"])
                        : Math.Round(300.00m * coefficient, 2);

                    return string.Format(Localization.T("payroll.positionDetail"),
                        Localization.Term(name), coefficient, salary);
                }
            }

            return Localization.T("payroll.formulaBase");
        }

        // Двойной щелчок по строке расчёта: расшифровка оклада с коэффициентом
        // именно той должности, которая стоит в этой строке.
        private void OnPayrollRowDoubleClick(DataGrid grid, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (grid == null) return;

            DataRowView view = grid.SelectedItem as DataRowView;
            if (view == null) return;

            // В таблице расчёта должности нет — её определяем по сотруднику,
            // чтобы показать коэффициент именно его должности.
            string position = string.Empty;
            if (view.Row.Table.Columns.Contains("Должность"))
                position = Convert.ToString(view.Row["Должность"]);
            else if (view.Row.Table.Columns.Contains("EmployeeID")
                     && view.Row["EmployeeID"] != DBNull.Value)
                position = PositionOfEmployee(Convert.ToInt32(view.Row["EmployeeID"]));

            ShowFormulaDetail(PositionDetail(position));
            e.Handled = true;
        }

        // Должность сотрудника по справочнику: в таблице расчёта хранится
        // только EmployeeID, а коэффициент нужен по должности.
        private string PositionOfEmployee(int employeeId)
        {
            if (_employeePositions.Count == 0 && _employees == null) LoadEmployees();

            string position;
            return _employeePositions.TryGetValue(employeeId, out position) ? position : string.Empty;
        }

        // Соответствие «сотрудник — должность»: собирается один раз после
        // загрузки справочника, чтобы двойной щелчок в расчёте не искал
        // должность перебором всех строк таблицы.
        private void BuildEmployeePositionMap()
        {
            _employeePositions.Clear();
            if (_employees == null) return;

            if (!_employees.Columns.Contains("EmployeeID") || !_employees.Columns.Contains("Должность"))
                return;

            foreach (DataRow row in _employees.Rows)
            {
                if (row["EmployeeID"] == DBNull.Value || row["Должность"] == DBNull.Value) continue;
                _employeePositions[Convert.ToInt32(row["EmployeeID"])] = row["Должность"].ToString();
            }
        }

        // Величина в формуле: подчёркнутая, с подсказкой. Щелчок раскрывает
        // расшифровку прямо под формулой, повторный — прячет.
        private void AddFormulaPart(Panel host, string text, string tooltipKey, string detailKey)
        {
            Hyperlink link = new Hyperlink(new Run(text))
            {
                Foreground = Res("PrimaryGreen"),
                TextDecorations = TextDecorations.Underline,
                ToolTip = detailKey == null ? null : Localization.T(detailKey)
            };

            if (detailKey != null)
            {
                string detail = Localization.T(detailKey);
                link.Click += (s, e) =>
                {
                    // Одна и та же панель на все величины: открывается снизу
                    ShowFormulaDetail(detail);
                };
            }

            host.Children.Add(new TextBlock
            {
                Inlines = { link },
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        private void AddFormulaSign(Panel host, string text)
        {
            host.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Res("TextPrimary"),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        // «Коэффициенты должностей» в блоке формулы — подчёркнутая ссылка.
        // По нажатию под ней выпадает окошко со всем справочником должностей:
        // название, коэффициент и оклад за полную норму. Щелчок мимо окошка
        // или повторное нажатие на ссылку его закрывают.
        private UIElement PositionCoefficientsHint()
        {
            TextBlock caption = new TextBlock
            {
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            Hyperlink link = new Hyperlink(new Run(Localization.T("payroll.coefficients")))
            {
                Foreground = Res("PrimaryGreen"),
                TextDecorations = TextDecorations.Underline,
                ToolTip = Localization.T("payroll.coefficientsHint")
            };
            caption.Inlines.Add(link);

            Popup dropdown = new Popup
            {
                PlacementTarget = caption,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                VerticalOffset = 4
            };

            // Щелчок мимо окошка закрывает его раньше, чем срабатывает Click
            // по ссылке: без этого флага ссылка тут же открыла бы его снова.
            bool closedByOutsideClick = false;
            dropdown.Closed += (s, e) =>
            {
                closedByOutsideClick = true;
                // Флаг снимается на следующем проходе диспетчера, уже после
                // того как Click по ссылке (если он был) отработает.
                Dispatcher.BeginInvoke(DispatcherPriority.Input,
                    new Action(() => closedByOutsideClick = false));
            };

            link.Click += (s, e) =>
            {
                if (closedByOutsideClick) return;

                if (dropdown.IsOpen)
                {
                    dropdown.IsOpen = false;
                    return;
                }

                // Окошко собирается при первом открытии, а если при загрузке
                // экрана справочник не пришёл (например, сервер старой сборки) —
                // запрашивается ещё раз.
                if (dropdown.Child == null || _positionCoefficients == null ||
                    _positionCoefficients.Rows.Count == 0)
                {
                    if (_positionCoefficients == null || _positionCoefficients.Rows.Count == 0)
                        LoadPositionCoefficients(force: true);
                    dropdown.Child = BuildCoefficientsPopup();
                }
                dropdown.IsOpen = true;
            };

            StackPanel host = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0)
            };
            host.Children.Add(caption);
            return host;
        }

        // Окошко справочника коэффициентов: таблица из трёх столбцов,
        // при большом числе должностей — с прокруткой.
        private Border BuildCoefficientsPopup()
        {
            StackPanel body = new StackPanel { Orientation = Orientation.Vertical };

            if (_positionCoefficients == null || _positionCoefficients.Rows.Count == 0)
            {
                // Пустое окошко выглядело бы как «не работает», поэтому
                // причина пишется прямо в нём.
                body.Children.Add(new TextBlock
                {
                    Text = Localization.T("payroll.coefficientsEmpty"),
                    Style = (Style)Application.Current.Resources["HintText"],
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 420
                });
            }
            else
            {
                Grid grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });

                AddCoefficientRow(grid, Localization.T("payroll.coeffPosition"),
                    Localization.T("payroll.coeffValue"),
                    Localization.T("payroll.coeffSalary"), true);

                foreach (DataRow row in _positionCoefficients.Rows)
                {
                    decimal coefficient = Convert.ToDecimal(row["Coefficient"]);
                    decimal salary = row.Table.Columns.Contains("CalcSalary")
                        ? Convert.ToDecimal(row["CalcSalary"])
                        : Math.Round(300.00m * coefficient, 2);

                    AddCoefficientRow(grid,
                        Localization.Term(row["PositionName"].ToString()),
                        coefficient.ToString("0.00"),
                        salary.ToString("N2"),
                        false);
                }

                body.Children.Add(new ScrollViewer
                {
                    Content = grid,
                    MaxHeight = 320,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Margin = new Thickness(0, 0, 6, 0)
                });
            }

            Border frame = new Border
            {
                Background = (Brush)Application.Current.Resources["CardBg"],
                BorderBrush = (Brush)Application.Current.Resources["Border"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 6, 0, 0),
                MinWidth = 480,
                MaxWidth = 660,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = body,
                // Тень отделяет окошко от таблицы расчёта
                Effect = new DropShadowEffect
                {
                    BlurRadius = 14,
                    ShadowDepth = 2,
                    Opacity = 0.18,
                    Color = Colors.Black
                }
            };
            return frame;
        }

        // Одна строка окошка коэффициентов. Строка заголовка — полужирная.
        private static void AddCoefficientRow(Grid grid, string position, string coefficient, string salary, bool header)
        {
            int index = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            string[] cells = { position, coefficient, salary };
            for (int i = 0; i < cells.Length; i++)
            {
                TextBlock cell = new TextBlock
                {
                    Text = cells[i],
                    FontSize = 11,
                    Margin = new Thickness(0, header ? 0 : 3, 8, header ? 5 : 3),
                    TextWrapping = i == 0 ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right,
                    FontWeight = header ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = (Brush)Application.Current.Resources[header ? "TextSecondary" : "TextPrimary"],
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (i == 2) cell.ToolTip = Localization.T("payroll.coefficientHint");

                Grid.SetRow(cell, index);
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }
        }

        // Категория персонала, к которой относится расчёт: у профессорско-
        // преподавательского состава коэффициент другой, чем у персонала.
        private int PayrollPositionCategory()
        {
            // Категории должностей, встречающиеся в справочнике сотрудников.
            // Если в расчёте есть обе категории, отбор по категории не делается.
            if (_employees == null || !_employees.Columns.Contains("Category")) return 0;

            int category = 0;
            foreach (DataRow row in _employees.Rows)
            {
                if (row["Category"] == DBNull.Value) continue;
                int value = Convert.ToInt32(row["Category"]);
                if (category == 0) category = value;
                else if (category != value) return 0;
            }
            return category;
        }

        // Справочник коэффициентов: одна команда к серверу, поэтому загрузка
        // выполняется вместе с расчётом и не тормозит открытие раздела.
        private void LoadPositionCoefficients(bool force = false)
        {
            // Справочник нужен только для расшифровки оклада, но подсказка
            // перестраивается при каждой смене этапа — без этой проверки
            // справочник запрашивался бы у сервера на каждый щелчок.
            if (!force && _positionCoefficientsLoaded) return;

            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(
                    new NetworkMessage { Command = "GET_POSITION_COEFFICIENTS" });
                if (response != null && response.IsSuccess && !string.IsNullOrWhiteSpace(response.Data))
                {
                    _positionCoefficients = JsonConvert.DeserializeObject<DataTable>(response.Data);
                    _positionCoefficientsLoaded = true;
                }
            }
            catch
            {
                // Подсказка не критична: без справочника формула выводится как раньше
                _positionCoefficients = null;
            }
        }

        // Расшифровка выбранной величины — под формулой
        private void ShowFormulaDetail(string text)
        {
            if (_formulaDetail == null) return;

            // Повторный щелчок по той же величине закрывает расшифровку
            if (_formulaDetail.Visibility == Visibility.Visible &&
                string.Equals(_formulaDetail.Text, text, StringComparison.Ordinal))
            {
                _formulaDetail.Visibility = Visibility.Collapsed;
                return;
            }

            _formulaDetail.Text = text;
            _formulaDetail.Visibility = Visibility.Visible;
        }

        private TextBlock _formulaDetail;

        private ContextMenu BuildPayrollContextMenu()
        {
            ContextMenu menu = new ContextMenu();
            menu.Items.Add(CreateMenuItem(Localization.T("payroll.save"), OnSavePayroll));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateMenuItem(Localization.T("payroll.export"), OnExportPayroll));
            menu.Items.Add(CreateMenuItem(Localization.T("payroll.payslip"), OnPayslipPayroll));
            return menu;
        }

        private void OnCalculatePayroll(object sender, RoutedEventArgs e)
        {
            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "CALCULATE_PAYROLL",
                    Data = string.Format("{0}|{1}|{2}", _selectedMonth, _selectedYear, _payrollHalf)
                });

                if (response == null || !response.IsSuccess)
                {
                    // Расчёт за период, по которому нет табеля, сервер может
                    // отклонить — тогда показываем причину, а не «ошибка сети»
                    lblFooter.Text = Localization.T("common.errorLoading") +
                                     (response == null ? string.Empty : response.ErrorMessage);
                    _payrollResult = null;
                    _payrollView = null;
                    if (_payrollGrid != null) _payrollGrid.ItemsSource = null;
                    UpdatePayrollNotice();
                    return;
                }

                _payrollResult = JsonConvert.DeserializeObject<DataTable>(response.Data);
                NormalizeColumnNames(_payrollResult, "payroll");
                NormalizeDataTypes(_payrollResult,
                    new[] { "Оклад (50%), руб.", "Надбавка (50%), руб.", "Аванс (1-я пол.), руб.",
                            "Оклад, руб.", "Надбавка, руб.", "Б/О, руб.", "Удержание, руб.", "Вычет, руб.",
                            "НДФЛ, руб.", "ФСЗН, руб.", "Профс., руб.",
                            "1-я пол., руб.", "2-я пол., руб.", "К выплате, руб." },
                    new[] { "Дни (1-я пол.), дн.", "Дни, дн." });
                PreparePairSortKeys(_payrollResult);
                _payrollView = _payrollResult == null ? null : _payrollResult.DefaultView;

                BuildPayrollColumns(_payrollGrid);
                _payrollGrid.ItemsSource = _payrollView;

                UpdatePayrollNotice();
                ApplyPayrollFilter();
            }
            catch (Exception ex)
            {
                lblFooter.Text = Localization.T("common.errorNetwork") + ex.Message;
            }
        }

        // Заголовок столбца на языке интерфейса. Если перевода нет,
        // возвращается исходное (серверное) имя, а не ключ «col.…».
        private static string ColumnHeader(string original)
        {
            string key = "col." + original;
            string text = Localization.T(key);
            return text == key ? original : text;
        }

        // Поиск по ФИО в таблице расчёта
        private void ApplyPayrollFilter()
        {
            if (_payrollView == null) return;

            string query = txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(query)) _payrollView.RowFilter = string.Empty;
            else _payrollView.RowFilter = string.Format("[ФИО] LIKE '%{0}%'", query.Replace("'", "''"));

            UpdatePayrollFooter();
        }

        private void UpdatePayrollFooter()
        {
            if (_payrollResult == null || _payrollView == null || _payrollView.Count == 0)
            {
                lblFooter.Text = string.Format(Localization.T("payroll.periodHint"),
                    MonthName(_selectedMonth), _selectedYear);
                return;
            }

            int count = _payrollView.Count;

            if (_payrollHalf == 1)
            {
                decimal advance = 0m;
                foreach (DataRow row in _payrollResult.Rows)
                    advance += ParseNumber(GetCell(row, "Аванс (1-я пол.), руб."));

                lblFooter.Text = string.Format(Localization.T("payroll.totalsAdvance"),
                    count, advance.ToString("N2"));
            }
            else
            {
                // Итоги считаются по всему расчёту, а не по отфильтрованным
                // строкам: фильтр не должен менять суммы к выплате.
                decimal gross = 0m, tax = 0m, first = 0m, second = 0m, net = 0m;
                foreach (DataRow row in _payrollResult.Rows)
                {
                    decimal basePay = ParseNumber(GetCell(row, "Оклад, руб."));
                    decimal bonus = ParseNumber(GetCell(row, "Надбавка, руб."));
                    decimal sick = ParseNumber(GetCell(row, "Б/О, руб."));
                    gross += basePay + bonus + sick;
                    tax += ParseNumber(GetCell(row, "НДФЛ, руб.")) +
                           ParseNumber(GetCell(row, "ФСЗН, руб.")) +
                           ParseNumber(GetCell(row, "Профс., руб."));
                    first += ParseNumber(GetCell(row, "1-я пол., руб."));
                    second += ParseNumber(GetCell(row, "2-я пол., руб."));
                    net += ParseNumber(GetCell(row, "К выплате, руб."));
                }

                lblFooter.Text = string.Format(Localization.T("payroll.totalsFull"),
                    count, gross.ToString("N2"), tax.ToString("N2"),
                    first.ToString("N2"), second.ToString("N2"), net.ToString("N2"));
            }
        }

        // Признак из таблицы, пришедшей по сети: bool, «true»/«True», 1 или 0
        private static bool ToFlag(object value)
        {
            if (value == null || value == DBNull.Value) return false;
            if (value is bool) return (bool)value;
            if (value is int) return (int)value != 0;

            string text = Convert.ToString(value).Trim();
            return string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(text, "yes", StringComparison.OrdinalIgnoreCase) ||
                   text == "1";
        }

        // Есть ли сохранённый табель за выбранный месяц. Признак приходит в
        // результате расчёта столбцом «Табель за месяц»; старые серверы его не
        // присылают — тогда не мешаем сохранению.
        private bool PayrollPeriodHasTimesheet()
        {
            if (_payrollResult == null || _payrollResult.Rows.Count == 0) return true;
            if (!_payrollResult.Columns.Contains("Табель за месяц")) return true;

            return ToFlag(_payrollResult.Rows[0]["Табель за месяц"]);
        }

        // Расчёт сделан за незаконченный период (дни и часы — только за
        // прошедшую часть месяца). Признак приходит с сервера.
        private bool PayrollPeriodIncomplete()
        {
            if (_payrollResult == null || _payrollResult.Rows.Count == 0) return false;
            if (!_payrollResult.Columns.Contains("Период не закончен")) return false;

            return ToFlag(_payrollResult.Rows[0]["Период не закончен"]);
        }

        private void OnSavePayroll(object sender, RoutedEventArgs e)
        {
            if (_payrollResult == null || _payrollResult.Rows.Count == 0)
            {
                MessageBox.Show(Localization.T("payroll.nothingToSave"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // В базу сохраняется только итог месяца: в авансе нет итоговых сумм
            // («К выплате»), и сервер отклонил бы такой расчёт.
            if (_payrollHalf != 2)
            {
                MessageBox.Show(Localization.T("payroll.saveWholeOnly"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Без табеля расчёт посчитан по норме дней. Если сохранить его в базу,
            // он попадёт в графики как реально начисленная зарплата за месяц,
            // который ещё не отработан.
            if (!PayrollPeriodHasTimesheet())
            {
                MessageBox.Show(Localization.T("payroll.noTimesheet"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Месяц ещё не прошёл: суммы верны только за прошедшие дни, и в
            // графики как «зарплата за месяц» они попасть не должны.
            if (PayrollPeriodIncomplete())
            {
                MessageBox.Show(Localization.T("payroll.periodPartialSave"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                // Формат сервера: месяц|год|json.
                // Имена колонок возвращаем к исходным («К выплате, руб.» и т.д.) —
                // сервер находит нужные столбцы именно по ним.
                string payload = string.Format("{0}|{1}|{2}", _selectedMonth, _selectedYear,
                    JsonConvert.SerializeObject(WithOriginalColumns(_payrollResult)));

                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "SAVE_PAYROLL",
                    Data = payload
                });

                if (response != null && response.IsSuccess)
                {
                    MessageBox.Show(Localization.T("payroll.saved"), Localization.T("common.done"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show(response == null ? Localization.T("common.errorNetwork") : response.ErrorMessage,
                        Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.error") + "\n" + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnExportPayroll(object sender, RoutedEventArgs e)
        {
            if (_payrollView == null || _payrollView.Count == 0)
            {
                MessageBox.Show(Localization.T("payroll.nothingToSave"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = Localization.T("payroll.export"),
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = string.Format("Расчёт_{0}_{1}_{2}.xlsx", MonthName(_selectedMonth), _selectedYear,
                    _payrollHalf == 1 ? "1-я половина" : "месяц")
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                // На лист выводим «красивые» подписи колонок — с запятыми и единицами.
                // Служебные ключи сортировки в файл не попадают.
                List<DataColumn> visible = _payrollResult.Columns.Cast<DataColumn>()
                    .Where(c => c.ColumnName != SortFactDaysColumn &&
                                c.ColumnName != SortFactHoursColumn).ToList();
                // Заголовки — на языке интерфейса: ключ «col.<имя колонки>»
                // есть для всех столбцов расчёта, а исходное имя остаётся
                // запасным вариантом для неизвестных колонок.
                string[] headers = visible.Select(c => ColumnHeader(OriginalColumnName(c.ColumnName))).ToArray();
                DataTable export = _payrollResult.Copy();
                foreach (string service in new[] { SortFactDaysColumn, SortFactHoursColumn })
                    if (export.Columns.Contains(service)) export.Columns.Remove(service);
                ExcelTimesheetService.ExportPayrollTable(export, dialog.FileName, headers,
                    _selectedMonth, _selectedYear);
                MessageBox.Show(Localization.T("payroll.exported"), Localization.T("common.done"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.error") + "\n" + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnPayslipPayroll(object sender, RoutedEventArgs e)
        {
            if (_payrollView == null || _payrollView.Count == 0)
            {
                MessageBox.Show(Localization.T("payroll.nothingToSave"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Нужен выбранный сотрудник — берём строку таблицы
            DataRowView selected = _payrollGrid.SelectedItem as DataRowView;
            if (selected == null)
            {
                MessageBox.Show(Localization.T("payroll.selectEmployee"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = Localization.T("payroll.payslip"),
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = string.Format("{0}_{1}_{2}_{3}.xlsx",
                    Localization.T("xls.sheetPayslip"),
                    Convert.ToString(GetCell(selected.Row, "ФИО")),
                    MonthName(_selectedMonth),
                    _payrollHalf == 1 ? "1-я половина" : "месяц")
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                ExcelTimesheetService.ExportPayslip(selected.Row, _selectedMonth, _selectedYear,
                    _payrollHalf, dialog.FileName);
                MessageBox.Show(Localization.T("payroll.exported"), Localization.T("common.done"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.error") + "\n" + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // =====================================================================
        //  ЭКРАН 5: ПОЛЬЗОВАТЕЛИ
        // =====================================================================
        private void LoadUsers()
        {
            SetHeader(Localization.T("users.screen"), Localization.T("users.subtitle"));
            ResetToolbar(showSearch: true, showPeriod: false);
            actionBar.Children.Clear();

            AddAction(Localization.T("users.add"), "PrimaryButton", OnAddUser);
            AddAction(Localization.T("users.delete"), "DangerButton", OnDeleteUser);
            AddAction(Localization.T("common.refresh"), "OutlineButton", (s, e) => LoadUsers());

            PrepareTableHost(hasHeader: false);

            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Padding = new Thickness(4)
            };

            DataGrid grid = new DataGrid
            {
                Style = (Style)Application.Current.Resources["AppDataGrid"],
                // Просмотровые таблицы: щелчок по ячейке не должен открывать
                // правку. Так ФИО нельзя стереть, пытаясь его выделить и скопировать.
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false
            };
            _usersGrid = grid;
            EnableWheelScroll(grid);
            EnableSortByHeader(grid);
            grid.Columns.Clear();
            AddColumn(grid, "Логин", 1.4);
            AddColumn(grid, "Роль", 1.4, useTerm: true);
            grid.ContextMenu = BuildUsersContextMenu();
            grid.SelectionChanged += (s, e) => UpdateUsersFooter();
            card.Child = grid;
            PlaceTableCard(card);

            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(
                    new NetworkMessage { Command = "GET_USERS" });

                if (response == null || !response.IsSuccess)
                {
                    lblFooter.Text = Localization.T("common.errorLoading") +
                                     (response == null ? string.Empty : response.ErrorMessage);
                    return;
                }

                _users = JsonConvert.DeserializeObject<DataTable>(response.Data);
                NormalizeColumnNames(_users, "users");
                _usersView = _users == null ? null : _users.DefaultView;
                grid.ItemsSource = _usersView;
                ApplyUsersFilter();
            }
            catch (Exception ex)
            {
                lblFooter.Text = Localization.T("common.errorNetwork") + ex.Message;
            }
        }

        private ContextMenu BuildUsersContextMenu()
        {
            ContextMenu menu = new ContextMenu();
            menu.Items.Add(CreateMenuItem(Localization.T("users.add"), OnAddUser));
            menu.Items.Add(CreateMenuItem(Localization.T("users.delete"), OnDeleteUser, danger: true));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateMenuItem(Localization.T("common.refresh"), (s, e) => LoadUsers()));
            return menu;
        }

        private void ApplyUsersFilter()
        {
            if (_usersView == null) return;

            string query = txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(query)) _usersView.RowFilter = string.Empty;
            else _usersView.RowFilter = string.Format("[Логин] LIKE '%{0}%'", query.Replace("'", "''"));

            UpdateUsersFooter();
        }

        private void UpdateUsersFooter()
        {
            if (_usersView == null)
            {
                lblFooter.Text = string.Empty;
                return;
            }

            int total = _usersView.Count;
            int admins = 0, accountants = 0, economists = 0;

            foreach (DataRowView view in _usersView)
            {
                // Считаем по каноническому названию роли: в таблице значение
                // может быть уже переведено («Economist», «Эканаміст»),
                // иначе счётчики показывали нули.
                object roleRaw = GetCell(view.Row, "Роль");
                string role = Localization.RoleFromText(roleRaw == null ? string.Empty : roleRaw.ToString());
                if (role == "Администратор") admins++;
                else if (role == "Бухгалтер") accountants++;
                else if (role == "Экономист" || role == "Сотрудник") economists++;
            }

            lblFooter.Text = string.Format(
                "{0}: {1}  |  {2}: {3}  |  {4}: {5}  |  {6}: {7}",
                Localization.T("users.total"), total,
                Localization.T("users.admins"), admins,
                Localization.T("users.accountants"), accountants,
                Localization.T("users.economists"), economists);
        }

        private void OnAddUser(object sender, RoutedEventArgs e)
        {
            UserEditorWindow editor = new UserEditorWindow();
            if (editor.ShowDialog() != true) return;

            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "ADD_USER",
                    Data = string.Format("{0}|{1}|{2}", editor.Login, editor.Password, editor.RoleId)
                });

                if (response != null && response.IsSuccess)
                {
                    LoadUsers();
                }
                else
                {
                    MessageBox.Show(response == null ? Localization.T("common.errorNetwork") : response.ErrorMessage,
                        Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.errorNetwork") + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnDeleteUser(object sender, RoutedEventArgs e)
        {
            DataRowView selected = _usersGrid == null ? null : _usersGrid.SelectedItem as DataRowView;
            if (selected == null)
            {
                MessageBox.Show(Localization.T("users.selectUser"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            object idRaw = GetCell(selected.Row, "UserID");
            if (idRaw == null) return;
            int userId = (int)ParseNumber(idRaw);

            string login = Convert.ToString(GetCell(selected.Row, "Логин"));
            if (MessageBox.Show(Localization.T("users.confirmDelete", login),
                    Localization.T("common.confirm"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            try
            {
                NetworkMessage response = new ServerConnection().SendRequest(new NetworkMessage
                {
                    Command = "DELETE_USER",
                    Data = string.Format("{0}|{1}", userId, _currentUserId)
                });

                if (response != null && response.IsSuccess)
                {
                    LoadUsers();
                }
                else
                {
                    MessageBox.Show(response == null ? Localization.T("common.errorNetwork") : response.ErrorMessage,
                        Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.errorNetwork") + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Заглушка для экранов, которые переедут в WPF на следующем шаге
        private void ShowPlaceholder(string title, string subtitle)
        {
            SetHeader(title, subtitle);
            ResetToolbar(showSearch: false, showPeriod: false);
            pageHost.Children.Clear();

            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                VerticalAlignment = VerticalAlignment.Top
            };
            StackPanel body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = Localization.T("common.noData"),
                Style = (Style)Application.Current.Resources["CardTitle"],
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 30, 0, 6)
            });
            body.Children.Add(new TextBlock
            {
                Text = "Этот раздел переносится в WPF на следующем шаге.",
                Style = (Style)Application.Current.Resources["HintText"],
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 30)
            });
            card.Child = body;
            pageHost.Children.Add(card);

            lblFooter.Text = string.Empty;
        }

        private void OnLogoutClick(object sender, RoutedEventArgs e)
        {
            LoginWindow login = new LoginWindow();
            Application.Current.MainWindow = login;
            login.Show();
            Close();
        }
    }

    // Небольшой помощник для названий кафедр (перенесён из старой дизайн-системы)
    public static class UiNames
    {
        // Название кафедры без слова «кафедра» — базовая форма для справочника
        // аббревиатур. Высоту полосы в таблице считает она же.
        public static string CleanDepartment(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;

            string trimmed = rawName.Trim();
            const string prefix = "кафедра ";
            if (trimmed.Length > prefix.Length &&
                trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string rest = trimmed.Substring(prefix.Length).TrimStart();
                if (rest.Length == 0) return trimmed;
                if (rest.Length == 1) return rest.ToUpperInvariant();
                return char.ToUpper(rest[0]) + rest.Substring(1);
            }
            return trimmed;
        }
    }
}
