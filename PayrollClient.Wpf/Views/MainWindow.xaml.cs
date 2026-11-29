using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Newtonsoft.Json;
using PayrollClient.Controls;
using PayrollClient.Network;
using PayrollClient.Services;
using PayrollServer.Logic;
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
        private List<SliceItem> _structureData;
        private double[] _trendNet;
        private double[] _trendGross;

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

        // Фильтр таблицы расчёта: колонка, условие и значение.
        // Пустая колонка — фильтр выключен и показываются все сотрудники.
        private string _payrollFilterColumn = string.Empty;
        // В _payrollFilterOp лежит готовое выражение для RowFilter, а
        // _payrollFilterCaption — то, что видно на кнопке.
        private string _payrollFilterOp = string.Empty;
        private string _payrollFilterCaption = string.Empty;
        private Button _payrollFilterButton;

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

            // Фильтр таблицы живёт до перезагрузки раздела: после неё
            // действовал бы уже на другом наборе строк.
            ClearPayrollColumnFilter();
            _payrollFilterButton = null;   // кнопка создаётся заново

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
            for (int i = 0; i < 4; i++)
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

            AddStatCard(kpi, 0, Localization.T("home.kpiEmployees"), empCount, Localization.T("home.kpiEmployeesCap"));
            AddStatCard(kpi, 1, Localization.T("home.kpiDepts"), deptCount, Localization.T("home.kpiDeptsCap"));
            AddStatCard(kpi, 2, Localization.T("home.kpiUsers"), userCount, Localization.T("home.kpiUsersCap"));
            AddStatCard(kpi, 3, Localization.T("home.kpiFund"), fundText + " р.", Localization.T("home.kpiFundCap"));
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

            Border card1 = CreateChartCard(Localization.T("chart.title1"), deptChart);
            Border card2 = CreateChartCard(Localization.T("chart.title2"), structureChart);
            Border card3 = CreateChartCard(Localization.T("chart.title3"), trendChart);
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
                Text = string.Format("Графики за {0} {1} г.", MonthName(_selectedMonth).ToLower(), _selectedYear),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black
            });

            header.Children.Add(new TextBlock
            {
                Text = "Сформировано " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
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
                IEnumerable<BarItem> items = _hoursFilter.Count == 0
                    ? _hoursData
                    : _hoursData.Where(i => _hoursFilter.Any(n => string.Equals(n, i.Label, StringComparison.OrdinalIgnoreCase)));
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
                copy.SetData(net, gross, _selectedMonth);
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

        // Выбор сотрудников для графика отработки часов
        private void OnPickChartEmployees(object sender, RoutedEventArgs e)
        {
            if (_hoursData == null || _hoursData.Count == 0)
            {
                MessageBox.Show(Localization.T("chart.emptyEmployees"), Localization.T("common.attention"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            List<string> allNames = _hoursData.Select(i => i.Label).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();

            EmployeePickerWindow picker = new EmployeePickerWindow(allNames, _hoursFilter);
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

        // Перерисовывает график часов с учётом выбранных сотрудников
        private void ApplyHoursFilter()
        {
            if (_hoursChart == null) return;

            if (_hoursFilter.Count == 0)
            {
                _hoursChart.SetData(_hoursData);
                return;
            }

            HashSet<string> allowed = new HashSet<string>(_hoursFilter, StringComparer.OrdinalIgnoreCase);
            List<BarItem> filtered = _hoursData.Where(i => allowed.Contains(i.Label)).ToList();

            if (filtered.Count == 0) _hoursChart.ShowEmpty(Localization.T("chart.pickEmpty"));
            else _hoursChart.SetData(filtered);
        }

        // Карточка графика: подпись сверху, сам график занимает всё оставшееся        // Карточка графика: подпись сверху, сам график занимает всё оставшееся
        // место. Высоту задаём явно — StackPanel не растягивает дочерние элементы,
        // из-за чего Canvas получал нулевую высоту и ничего не рисовал.
        private Border CreateChartCard(string title, FrameworkElement chart, bool showEmployeePicker = false)
        {
            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Margin = new Thickness(6)
            };

            Grid inner = new Grid();
            inner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            inner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Шапка: подпись графика, а для графика часов — кнопка выбора сотрудников
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock titleBlock = new TextBlock
            {
                Text = title,
                Style = (Style)Application.Current.Resources["CardTitle"],
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(titleBlock, 0);
            header.Children.Add(titleBlock);

            if (showEmployeePicker)
            {
                Button pick = new Button
                {
                    Content = Localization.T("chart.pick"),
                    Style = (Style)Application.Current.Resources["GhostButton"],
                    FontSize = 11,
                    Height = 24,
                    Padding = new Thickness(8, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                pick.Click += OnPickChartEmployees;
                Grid.SetColumn(pick, 1);
                header.Children.Add(pick);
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
                    deptChart.ShowEmpty(Localization.T("chart.emptyMonth"));
                    structureChart.ShowEmpty(Localization.T("chart.emptyMonth"));
                    trendChart.ShowEmpty(Localization.T("chart.emptyYear"));
                    hoursChart.ShowEmpty(Localization.T("chart.emptyEmployees"));
                    footerText.Text = Localization.T("common.errorLoading") +
                                      (response == null ? string.Empty : response.ErrorMessage);
                    return;
                }

                AnalyticsDataDto data = JsonConvert.DeserializeObject<AnalyticsDataDto>(response.Data);
                if (data == null)
                {
                    deptChart.ShowEmpty(Localization.T("chart.emptyMonth"));
                    structureChart.ShowEmpty(Localization.T("chart.emptyMonth"));
                    trendChart.ShowEmpty(Localization.T("chart.emptyYear"));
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
                _deptChartData = departments;
                deptChart.SetData(departments);
                if (departments.Count == 0) deptChart.ShowEmpty(Localization.T("chart.emptyMonth"));

                // График 2: структура фонда
                decimal grossTotal = data.TotalBaseSalary + data.TotalBonus + data.TotalSickVacationPay;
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
                _structureData = slices;
                structureChart.SetData(slices);
                if (slices.Count == 0) structureChart.ShowEmpty(Localization.T("chart.emptyMonth"));

                // График 3: годовая динамика
                double[] netByMonth = new double[12];
                double[] grossByMonth = new double[12];
                if (data.MonthlyTrend != null)
                {
                    foreach (DataRow row in data.MonthlyTrend.Rows)
                    {
                        int m = Convert.ToInt32(row["Month"]);
                        if (m < 1 || m > 12) continue;
                        grossByMonth[m - 1] = ReadDouble(row, "Начислено");
                        netByMonth[m - 1] = ReadDouble(row, "КВыплате");
                    }
                }
                _trendNet = netByMonth;
                _trendGross = grossByMonth;
                trendChart.SetData(netByMonth, grossByMonth, month);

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
                        double fact = ReadDouble(row, "ЧасыФакт");
                        double norm = ReadDouble(row, "ЧасыНорма");
                        sumHours += (decimal)fact;
                        sumNorm += (decimal)norm;
                        hours.Add(new BarItem(name, fact, norm));
                    }
                }
                _hoursData = hours;
                if (hours.Count == 0) hoursChart.ShowEmpty(Localization.T("chart.emptyEmployees"));
                else ApplyHoursFilter();

                // Первые три графика живут на сохранённых расчётах, четвёртый —
                // на табеле. Если расчётов за месяц нет, а часы есть, это стоит
                // объяснить, иначе выглядит как ошибка.
                bool hasSavedPayroll = departments.Count > 0 || slices.Count > 0 ||
                                       netByMonth.Any(v => v > 0) || grossByMonth.Any(v => v > 0);
                if (!hasSavedPayroll && hours.Count > 0)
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
                        (data.TotalTax + data.TotalFszen + data.TotalUnion).ToString("N2"),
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
                deptChart.ShowEmpty(Localization.T("chart.emptyMonth"));
                structureChart.ShowEmpty(Localization.T("chart.emptyMonth"));
                trendChart.ShowEmpty(Localization.T("chart.emptyYear"));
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
            pageHost.Children.Clear();

            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Padding = new Thickness(4)
            };

            DataGrid grid = new DataGrid
            {
                Style = (Style)Application.Current.Resources["AppDataGrid"]
            };
            _employeesGrid = grid;
            EnableWheelScroll(grid);
            BuildEmployeeColumns(grid);

            grid.SelectionChanged += (s, e) => UpdateEmployeeFooter();
            grid.ContextMenu = BuildEmployeeContextMenu(canManage);

            // ПКМ по строке: сначала выделяем её, иначе действия меню
            // относятся к предыдущей выбранной строке.
            grid.PreviewMouseRightButtonDown += OnGridRightButtonDown;
            card.Child = grid;
            pageHost.Children.Add(card);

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
                string name;
                if (!_originalColumns.TryGetValue(column.ColumnName, out name)) name = column.ColumnName;
                copy.Columns.Add(name, column.DataType);
            }

            foreach (DataRow row in table.Rows)
            {
                object[] values = new object[table.Columns.Count];
                for (int i = 0; i < table.Columns.Count; i++) values[i] = row[i];
                copy.Rows.Add(values);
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
        private static void EnableWheelScroll(DataGrid grid)
        {
            if (grid == null) return;

            grid.Loaded -= OnGridLoadedForWheel;
            grid.Loaded += OnGridLoadedForWheel;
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

        private static ScrollViewer FindScrollViewer(DependencyObject root)
        {
            if (root == null) return null;

            ScrollViewer direct = root as ScrollViewer;
            if (direct != null) return direct;

            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                ScrollViewer found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
                if (found != null) return found;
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
                ElementStyle = cellStyle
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
            ShowHomeScreen();
        }

        private void OnNavEmployees(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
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
            LoadPayroll();
        }

        private void OnNavUsers(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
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
            AddAction(Localization.T("common.refresh"), "OutlineButton", (s, e) => LoadTimesheet());
            ButtonMetrics.AutoSize(new[] { btnImport, btnSave });

            pageHost.Children.Clear();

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

            BuildTimesheetColumns(grid);
            grid.ContextMenu = BuildTimesheetContextMenu();
            grid.CellEditEnding += (s, e) => ScheduleTimesheetRecalc();
            card.Child = grid;
            pageHost.Children.Add(card);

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
                            "Больничный (Б), дн.", "Отпуск (О), дн.", "Rate" }, null);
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
            AddColumn(grid, "Статус", 1.1, useTerm: true);
        }

        private ContextMenu BuildTimesheetContextMenu()
        {
            ContextMenu menu = new ContextMenu();
            menu.Items.Add(CreateMenuItem(Localization.T("ts.import"), OnImportTimesheet));
            menu.Items.Add(CreateMenuItem(Localization.T("ts.saveManual"), OnSaveTimesheet));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateMenuItem(Localization.T("common.refresh"), (s, e) => LoadTimesheet()));
            return menu;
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

            foreach (DataRowView view in _timesheetView)
            {
                DataRow row = view.Row;
                days += ParseNumber(GetCell(row, "Отработано, дн."));
                normDays += ParseNumber(GetCell(row, "Норма, дн."));
                hours += ParseNumber(GetCell(row, "Отработано, ч."));
                sick += (int)ParseNumber(GetCell(row, "Больничный (Б), дн."));
                vacation += (int)ParseNumber(GetCell(row, "Отпуск (О), дн."));
            }

            lblFooter.Text = string.Format(
                "{0}: {1}  |  {2}: {3:0.##} / {4:0.##}  |  {5}: {6:0.#}  |  {7}: {8}  |  {9}: {10}",
                Localization.T("common.employees"), rows,
                Localization.T("ts.days"), days, normDays,
                Localization.T("ts.hours"), hours,
                Localization.T("ts.sick"), sick,
                Localization.T("ts.vacation"), vacation);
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
                ExcelParseResult parsed = ExcelTimesheetService.ParseTimesheetFile(
                    dialog.FileName, _selectedMonth, _selectedYear);

                if (parsed == null || parsed.Entries == null || parsed.Entries.Count == 0)
                {
                    MessageBox.Show(parsed == null ? Localization.T("common.noData") : parsed.InfoMessage,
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

                string text = result == null
                    ? Localization.T("ts.importOk")
                    : Localization.T("ts.importResult", result.SavedCount, result.TotalCount);

                if (result != null && result.UnmatchedNames != null && result.UnmatchedNames.Count > 0)
                    text += "\n\n" + Localization.T("ts.unmatched") + "\n• " +
                            string.Join("\n• ", result.UnmatchedNames.Take(10));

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
                        NormDays = (int)ParseNumber(GetCell(row, "Норма, дн.")),
                        HoursWorked = ParseNumber(GetCell(row, "Отработано, ч.")),
                        NormHours = ParseNumber(GetCell(row, "Норма, ч.")),
                        HasHours = true,
                        SickDays = (int)ParseNumber(GetCell(row, "Больничный (Б), дн.")),
                        VacationDays = (int)ParseNumber(GetCell(row, "Отпуск (О), дн."))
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
            SetHeader(Localization.T("payroll.screen"), Localization.T("payroll.subtitle"));
            ResetToolbar(showSearch: true, showPeriod: true);
            actionBar.Children.Clear();

            // Расчёт выполняется сам при открытии раздела, смене периода и смене
            // этапа, поэтому отдельной кнопки «Рассчитать» нет.
            AddAction(Localization.T("payroll.save"), "PrimaryButton", OnSavePayroll);
            AddAction(Localization.T("payroll.export"), "OutlineButton", OnExportPayroll);
            AddAction(Localization.T("payroll.payslip"), "OutlineButton", OnPayslipPayroll);
            _payrollFilterButton = AddAction(Localization.T("payroll.filter"),
                _payrollFilterColumn.Length > 0 ? "PrimaryButton" : "OutlineButton", OnPayrollFilterClick);
            AddAction(Localization.T("common.refresh"), "OutlineButton", (s, e) => LoadPayroll());

            pageHost.Children.Clear();
            pageHost.RowDefinitions.Clear();
            pageHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            pageHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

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
                Style = (Style)Application.Current.Resources["AppDataGrid"]
            };
            _payrollGrid = grid;
            EnableWheelScroll(grid);
            BuildPayrollColumns(grid);
            grid.ContextMenu = BuildPayrollContextMenu();
            card.Child = grid;
            Grid.SetRow(card, 1);
            pageHost.Children.Add(card);

            // Расчёт выполняется сразу при входе в раздел и при любой смене
            // периода или этапа: таблица никогда не остаётся пустой, а данные
            // всегда соответствуют выбранному периоду. Отдельная кнопка
            // «Рассчитать» не нужна.
            OnCalculatePayroll(null, null);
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
                AddColumn(grid, "Вычет, руб.", 0.7, numeric: true);
                AddColumn(grid, "НДФЛ, руб.", 0.7, numeric: true);
                AddColumn(grid, "ФСЗН, руб.", 0.7, numeric: true);
                AddColumn(grid, "Профс., руб.", 0.65, numeric: true);
                AddColumn(grid, "1-я пол., руб.", 0.8, numeric: true);
                AddColumn(grid, "2-я пол., руб.", 0.8, numeric: true);
                AddColumn(grid, "К выплате, руб.", 0.9, numeric: true);
            }
        }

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
                    lblFooter.Text = Localization.T("common.errorLoading") +
                                     (response == null ? string.Empty : response.ErrorMessage);
                    return;
                }

                _payrollResult = JsonConvert.DeserializeObject<DataTable>(response.Data);
                NormalizeColumnNames(_payrollResult, "payroll");
                NormalizeDataTypes(_payrollResult,
                    new[] { "Оклад (50%), руб.", "Надбавка (50%), руб.", "Аванс (1-я пол.), руб.",
                            "Оклад, руб.", "Надбавка, руб.", "Б/О, руб.", "Вычет, руб.",
                            "НДФЛ, руб.", "ФСЗН, руб.", "Профс., руб.",
                            "1-я пол., руб.", "2-я пол., руб.", "К выплате, руб." },
                    new[] { "Дни (1-я пол.), дн.", "Дни, дн." });
                _payrollView = _payrollResult == null ? null : _payrollResult.DefaultView;

                BuildPayrollColumns(_payrollGrid);
                _payrollGrid.ItemsSource = _payrollView;

                ApplyPayrollFilter();
            }
            catch (Exception ex)
            {
                lblFooter.Text = Localization.T("common.errorNetwork") + ex.Message;
            }
        }

        // Поиск по ФИО в таблице расчёта.
        // Поиск и фильтр по столбцу складываются: убрав фамилию из поиска,
        // пользователь продолжает видеть отфильтрованные строки.
        private void ApplyPayrollFilter()
        {
            ApplyPayrollColumnFilter();
        }

        // =====================================================================
        //  Фильтр таблицы расчёта
        //
        //  Меню строится по столбцам текущей таблицы, поэтому одинаково
        //  подходит и листку за месяц, и листку за 1-ю половину: в авансе
        //  фильтры «Оклад», «Аванс», «Дни», «Часы», в месячном — «К выплате»,
        //  «1-я пол.», «2-я пол.» и удержания.
        //
        //  Условия: равно, не равно, больше, меньше, «не пусто», плюс
        //  «только с отклонением» (часы/дни меньше нормы, есть Б/О).
        // =====================================================================
        private void OnPayrollFilterClick(object sender, RoutedEventArgs e)
        {
            if (_payrollGrid == null) return;

            ContextMenu menu = new ContextMenu();

            // 1) Сброс
            MenuItem reset = CreateMenuItem(Localization.T("payroll.filterReset"), (s, ev) =>
            {
                ClearPayrollColumnFilter();
                ApplyPayrollColumnFilter();
            });
            reset.IsEnabled = _payrollFilterColumn.Length > 0;
            if (_payrollFilterColumn.Length == 0) reset.FontWeight = FontWeights.SemiBold;
            menu.Items.Add(reset);
            menu.Items.Add(new Separator());

            // 2) Колонки: у каждой — свои условия
            foreach (DataGridColumn column in _payrollGrid.Columns)
            {
                string field = ColumnField(column);
                if (field.Length == 0) continue;

                MenuItem columnItem = new MenuItem
                {
                    Header = PayrollColumnMenuTitle(column.Header == null ? field : column.Header.ToString()),
                    Padding = new Thickness(10, 4, 16, 4),
                    FontWeight = field == _payrollFilterColumn ? FontWeights.SemiBold : FontWeights.Normal
                };
                columnItem.Items.Add(BuildConditionMenu(field));
                menu.Items.Add(columnItem);
            }

            menu.PlacementTarget = _payrollFilterButton != null
                ? (UIElement)_payrollFilterButton
                : (UIElement)_payrollGrid;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        // Условия для одной колонки
        private MenuItem BuildConditionMenu(string field)
        {
            MenuItem conditions = new MenuItem
            {
                Header = Localization.T("payroll.filterLabel") + ": " + ColumnTitle(field),
                Padding = new Thickness(10, 4, 16, 4)
            };

            // Сначала готовые варианты — они закрывают почти все случаи
            // без ввода числа: «только с отклонением», «не пусто».
            foreach (PayrollQuickFilter quick in PayrollQuickFilters(field))
            {
                string title = quick.Title;
                string expression = quick.Expression;
                conditions.Items.Add(CreateMenuItem(title, (s, ev) =>
                {
                    _payrollFilterColumn = field;
                    _payrollFilterOp = expression;
                    _payrollFilterCaption = title;
                    ApplyPayrollColumnFilter();
                }));
            }

            // Затем — значения, которые уже есть в столбце: число вводить
            // вручную не нужно, выбираем из готового списка.
            List<decimal> values = PayrollNumericValues(field);
            if (values.Count == 0) return conditions;

            if (conditions.Items.Count > 0) conditions.Items.Add(new Separator());

            MenuItem byValue = new MenuItem
            {
                Header = Localization.T("payroll.filterByValue"),
                Padding = new Thickness(10, 4, 16, 4)
            };

            foreach (decimal value in values)
            {
                decimal chosen = value;
                byValue.Items.Add(CreateMenuItem(value.ToString("0.##"), (s, ev) =>
                {
                    _payrollFilterColumn = field;
                    _payrollFilterOp = BuildValueExpression(field, chosen);
                    _payrollFilterCaption = string.Format("{0} = {1}",
                        ColumnTitle(field), chosen.ToString("0.##"));
                    ApplyPayrollColumnFilter();
                }));
            }

            conditions.Items.Add(byValue);
            return conditions;
        }

        // В шапке таблицы у парных столбцов стоит «Дни, дн.» — для фильтра
        // выбираем понятное «Дни (факт/норма)».
        private static string PayrollColumnMenuTitle(string header)
        {
            if (FieldIs(header, "Дни, дн.")) return "Дни (факт/норма)";
            if (FieldIs(header, "Часы, ч.")) return "Часы (факт/норма)";
            return header;
        }

        // Уникальные значения столбца для подменю «по значению».
        // В столбцах «факт/норма» («18/21») берётся фактическая часть.
        private List<decimal> PayrollNumericValues(string field)
        {
            List<decimal> values = new List<decimal>();
            if (_payrollView == null) return values;

            bool isNumeric = IsNumericPayrollColumn(field);
            bool isPair = field.EndsWith("дн.") || field.EndsWith("ч.");
            if (!isNumeric && !isPair) return values;

            HashSet<decimal> seen = new HashSet<decimal>();
            foreach (DataRowView view in _payrollView)
            {
                object raw = GetCell(view.Row, field);
                if (raw == null || raw == DBNull.Value) continue;

                string text = raw.ToString().Trim();
                int slash = text.IndexOf('/');
                if (isPair && slash > 0) text = text.Substring(0, slash);
                if (text.Length == 0) continue;

                decimal number;
                if (!decimal.TryParse(text.Replace(',', '.'), NumberStyles.Any,
                        CultureInfo.InvariantCulture, out number)) continue;

                if (seen.Add(number) && values.Count < 30) values.Add(number);
            }

            values.Sort();
            return values;
        }

        // Выражение «равно значению» для столбца
        private static string BuildValueExpression(string field, decimal value)
        {
            string column = "[" + SafeColumnName(field).Replace("]", "\\]") + "]";
            string number = value.ToString(CultureInfo.InvariantCulture);
            // Столбцы «дн.» и «ч.» хранят строку «факт/норма»: ищем по началу,
            // иначе равенство никогда не совпадёт («18» против «18/21»).
            if (field.EndsWith("дн.") || field.EndsWith("ч."))
                return string.Format("{0} LIKE '{1}/%'", column, number);
            return string.Format("{0} = {1}", column, number);
        }

        // Название условия для подписи на кнопке.
        // Для быстрых условий хранится готовое название, для фильтра
        // по значению — «Колонка = значение».
        private string FilterCaption()
        {
            return _payrollFilterColumn.Length == 0 ? string.Empty : _payrollFilterCaption;
        }

        // Снимает фильтр по столбцу. Вызывается при перезагрузке раздела
        // и по пункту «Показать всех» в меню фильтра. Ссылку на кнопку
        // не трогаем: подпись на ней обновляет ApplyPayrollColumnFilter.
        private void ClearPayrollColumnFilter()
        {
            _payrollFilterColumn = string.Empty;
            _payrollFilterOp = string.Empty;
            _payrollFilterCaption = string.Empty;
        }

        // Применяет фильтр по колонке, сохраняя поиск по ФИО
        private void ApplyPayrollColumnFilter()
        {
            if (_payrollView == null) return;

            // После смены этапа набор столбцов другой: фильтр по исчезнувшему
            // столбцу снимаем, иначе DataView не примет условие.
            if (_payrollFilterColumn.Length > 0 && FindColumn(_payrollResult, _payrollFilterColumn) == null)
            {
                _payrollFilterColumn = string.Empty;
                _payrollFilterOp = string.Empty;
                _payrollFilterCaption = string.Empty;
            }

            string search = txtSearch.Text.Trim();
            List<string> parts = new List<string>();

            if (search.Length > 0)
                parts.Add(string.Format("[ФИО] LIKE '%{0}%'", search.Replace("'", "''")));

            if (_payrollFilterColumn.Length > 0 && _payrollFilterOp.Length > 0)
                parts.Add(_payrollFilterOp);

            try
            {
                _payrollView.RowFilter = string.Join(" AND ", parts);
            }
            catch (Exception)
            {
                // Некорректное значение — фильтр не применяем, таблица остаётся полной
                _payrollView.RowFilter = parts.Count > 0 ? parts[0] : string.Empty;
                _payrollFilterColumn = string.Empty;
                _payrollFilterOp = string.Empty;
                _payrollFilterCaption = string.Empty;
            }

            // Подпись на кнопке: видно, что таблица отфильтрована
            if (_payrollFilterButton != null)
            {
                string caption = FilterCaption();
                _payrollFilterButton.Content = caption.Length == 0
                    ? Localization.T("payroll.filter")
                    : string.Format("{0} · {1}", Localization.T("payroll.filter"), caption);
                _payrollFilterButton.Style = (Style)Application.Current.Resources[
                    _payrollFilterColumn.Length > 0 ? "PrimaryButton" : "OutlineButton"];
            }

            UpdatePayrollFooter();
        }

        private bool IsNumericPayrollColumn(string field)
        {
            DataColumn column = FindColumn(_payrollResult, field);
            if (column == null) return false;
            return column.DataType == typeof(decimal) || column.DataType == typeof(int) ||
                   column.DataType == typeof(double);
        }

        // Поле столбца по его подписи: подпись локализована, а фильтр
        // работает с именем колонки таблицы.
        private string ColumnField(DataGridColumn column)
        {
            DataGridTextColumn textColumn = column as DataGridTextColumn;
            if (textColumn == null) return string.Empty;

            System.Windows.Data.Binding binding = textColumn.Binding as System.Windows.Data.Binding;
            if (binding == null) return string.Empty;

            string path = binding.Path.Path;
            if (string.IsNullOrEmpty(path)) return string.Empty;
            return path.Trim('[', ']').Replace("\\]", "]");
        }

        private string ColumnTitle(string field)
        {
            if (_payrollGrid == null) return field;
            foreach (DataGridColumn column in _payrollGrid.Columns)
                if (ColumnField(column) == field)
                    return column.Header == null ? field : column.Header.ToString();
            return field;
        }

        // Имя столбца в таблице очищено от запятых («К выплате руб.»), поэтому
        // сравниваем поля в одном виде — через SafeColumnName.
        private static bool FieldIs(string field, string label)
        {
            return string.Equals(SafeColumnName(field), SafeColumnName(label),
                StringComparison.OrdinalIgnoreCase);
        }

        // Готовые фильтры для столбцов, где число мало о чём говорит
        private static List<PayrollQuickFilter> PayrollQuickFilters(string field)
        {
            List<PayrollQuickFilter> list = new List<PayrollQuickFilter>();

            if (FieldIs(field, "Ставка"))
            {
                list.Add(new PayrollQuickFilter(Localization.T("payroll.filterFullRate"), "[Ставка] = 1"));
                list.Add(new PayrollQuickFilter(Localization.T("payroll.filterPartRate"), "[Ставка] < 1"));
            }

            if (FieldIs(field, "Б / О, дн."))
                list.Add(new PayrollQuickFilter(Localization.T("payroll.filterSick"),
                    "[" + SafeColumnName(field).Replace("]", "\\]") + "] <> '—'"));

            if (FieldIs(field, "К выплате, руб.") || FieldIs(field, "Аванс (1-я пол.), руб."))
            {
                string column = "[" + SafeColumnName(field).Replace("]", "\\]") + "]";
                list.Add(new PayrollQuickFilter(Localization.T("payroll.filterPositive"),
                    string.Format("{0} > 0", column)));
                list.Add(new PayrollQuickFilter(Localization.T("payroll.filterZero"),
                    string.Format("{0} = 0", column)));
            }

            if (FieldIs(field, "НДФЛ, руб.") || FieldIs(field, "ФСЗН, руб.") ||
                FieldIs(field, "Профс., руб.") || FieldIs(field, "Вычет, руб."))
            {
                string column = "[" + SafeColumnName(field).Replace("]", "\\]") + "]";
                list.Add(new PayrollQuickFilter(Localization.T("payroll.filterPositive"),
                    string.Format("{0} > 0", column)));
            }

            return list;
        }

        // Готовый фильтр: подпись + выражение для RowFilter
        private class PayrollQuickFilter
        {
            public readonly string Title;
            public readonly string Expression;

            public PayrollQuickFilter(string title, string expression)
            {
                Title = title;
                Expression = expression;
            }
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
            // Фильтр скрыл часть строк — говорим об этом прямо в итогах,
            // иначе «Сотрудников: 3» при двадцати в таблице выглядит ошибкой.
            string filtered = _payrollFilterColumn.Length > 0
                ? string.Format(Localization.T("payroll.filterCount"), count, _payrollResult.Rows.Count)
                : string.Empty;

            if (_payrollHalf == 1)
            {
                decimal advance = 0m;
                foreach (DataRow row in _payrollResult.Rows)
                    advance += ParseNumber(GetCell(row, "Аванс (1-я пол.), руб."));

                string totalsAdvance = string.Format(Localization.T("payroll.totalsAdvance"),
                    count, advance.ToString("N2"));
                if (filtered.Length > 0) totalsAdvance += "  |  " + filtered;
                lblFooter.Text = totalsAdvance;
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

                string totals = string.Format(Localization.T("payroll.totalsFull"),
                    count, gross.ToString("N2"), tax.ToString("N2"),
                    first.ToString("N2"), second.ToString("N2"), net.ToString("N2"));

                // При фильтре по столбцу дописываем сумму именно по нему:
                // так видно не только «сколько человек», но и «на какую сумму».
                if (filtered.Length > 0) totals += "  |  " + filtered;
                string extra = FilteredColumnTotal();
                if (extra.Length > 0) totals += "  |  " + extra;

                lblFooter.Text = totals;
            }
        }

        // Итог по столбцу, выбранному в фильтре. Для текстовых столбцов
        // (кафедра, этап) суммы нет — возвращается пустая строка.
        private string FilteredColumnTotal()
        {
            if (_payrollFilterColumn.Length == 0 || _payrollView == null) return string.Empty;
            if (!IsNumericPayrollColumn(_payrollFilterColumn)) return string.Empty;

            decimal sum = 0m;
            foreach (DataRowView view in _payrollView)
                sum += ParseNumber(GetCell(view.Row, _payrollFilterColumn));

            return string.Format(Localization.T("payroll.filterTotal"),
                ColumnTitle(_payrollFilterColumn), sum.ToString("N2"));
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
                FileName = string.Format("Расчёт_{0}_{1}.xlsx", MonthName(_selectedMonth), _selectedYear)
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                // На лист выводим «красивые» подписи колонок — с запятыми и единицами
                string[] headers = _payrollResult.Columns.Cast<DataColumn>()
                    .Select(c => OriginalColumnName(c.ColumnName)).ToArray();
                ExcelTimesheetService.ExportPayrollTable(_payrollResult, dialog.FileName, headers,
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
                FileName = string.Format("Листок_{0}.xlsx",
                    Convert.ToString(GetCell(selected.Row, "ФИО")))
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

            pageHost.Children.Clear();

            Border card = new Border
            {
                Style = (Style)Application.Current.Resources["Card"],
                Padding = new Thickness(4)
            };

            DataGrid grid = new DataGrid
            {
                Style = (Style)Application.Current.Resources["AppDataGrid"]
            };
            _usersGrid = grid;
            EnableWheelScroll(grid);
            grid.Columns.Clear();
            AddColumn(grid, "Логин", 1.4);
            AddColumn(grid, "Роль", 1.4, useTerm: true);
            grid.ContextMenu = BuildUsersContextMenu();
            grid.SelectionChanged += (s, e) => UpdateUsersFooter();
            card.Child = grid;
            pageHost.Children.Add(card);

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
