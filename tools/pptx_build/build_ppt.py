# -*- coding: utf-8 -*-
"""Сборка презентации (19 слайдов) по курсовой «Система расчёта ЗП».

Светлый фон, чёрный текст, минимально текста: диаграммы из tools/staris/fig,
скриншоты приложения из google_drive/shots.

Запуск:  ../../.venv/bin/python build_ppt.py   (из tools/pptx_build)
"""
from pathlib import Path

from lxml import etree
from PIL import Image
from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, PP_ALIGN
from pptx.oxml.ns import qn
from pptx.util import Cm, Pt

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
OUT = ROOT / 'Презентация_система_расчёта_ЗП.pptx'
FIG = HERE.parent / 'staris' / 'fig'
SHOTS = ROOT / 'google_drive' / 'shots'
PDFIMG = ROOT / 'google_drive' / 'pdf_images'

FONT = 'Arial'
MONO = 'Consolas'
BLACK = RGBColor(0, 0, 0)
GRAY = RGBColor(0x59, 0x59, 0x59)
LGRAY = RGBColor(0xF2, 0xF2, 0xF2)
GRID_STYLE = '{5940675A-B579-460E-94D1-54222C63F5DA}'   # No Style, Table Grid

W, H = Cm(33.87), Cm(19.05)          # 16:9
LM, CW = Cm(1.6), Cm(30.6)           # левое поле и ширина контента


def add_slide(prs):
    return prs.slides.add_slide(prs.slide_layouts[6])


def textbox(slide, x, y, w, h):
    tb = slide.shapes.add_textbox(x, y, w, h)
    tf = tb.text_frame
    tf.word_wrap = True
    tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
    return tf


def put(tf, text, size=18, bold=False, color=BLACK, align=PP_ALIGN.LEFT,
        space_after=8, italic=False, first=False, font=FONT, line_spacing=None):
    p = tf.paragraphs[0] if first else tf.add_paragraph()
    p.alignment = align
    p.space_after = Pt(space_after)
    if line_spacing:
        p.line_spacing = line_spacing
    r = p.add_run()
    r.text = text
    r.font.name = font
    r.font.size = Pt(size)
    r.font.bold = bold
    r.font.italic = italic
    r.font.color.rgb = color
    return p


def title(slide, text, size=26):
    tf = textbox(slide, LM, Cm(0.9), CW, Cm(1.7))
    put(tf, text, size=size, bold=True, color=BLACK, first=True,
        space_after=0)
    bar = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, LM, Cm(2.62), CW,
                                 Cm(0.06))
    bar.fill.solid()
    bar.fill.fore_color.rgb = BLACK
    bar.line.fill.background()


def caption(slide, text, x, y, w, size=13):
    tf = textbox(slide, x, y, w, Cm(0.7))
    put(tf, text, size=size, bold=True, align=PP_ALIGN.CENTER, first=True,
        space_after=0)


def fit_image(slide, path, bx, by, bw, bh):
    """Вставляет картинку, вписанную в рамку (bx,by,bw,bh), по центру."""
    path = Path(path)
    if not path.exists():
        raise FileNotFoundError(path)
    iw, ih = Image.open(path).size
    ar = iw / ih
    if bw / bh > ar:
        h, w = bh, bh * ar
    else:
        w, h = bw, bw / ar
    x = bx + (bw - w) / 2
    y = by + (bh - h) / 2
    slide.shapes.add_picture(str(path), int(x), int(y), width=int(w))
    return x, y, w, h


def add_table(slide, data, widths_cm, top, size=13, center_cols=(),
              bold_rows=()):
    """Плоская таблица: чёрный текст, серая шапка, тонкая сетка."""
    rows, cols = len(data), len(data[0])
    total = sum(widths_cm)
    gf = slide.shapes.add_table(rows, cols, LM, top, Cm(total),
                                Cm(0.8 * rows))
    tbl = gf.table
    tblPr = tbl._tbl.find(qn('a:tblPr'))
    if tblPr is None:
        tblPr = tbl._tbl.makeelement(qn('a:tblPr'), {})
        tbl._tbl.insert(0, tblPr)
    for el in tblPr.findall(qn('a:tableStyleId')):
        tblPr.remove(el)
    st = etree.SubElement(tblPr, qn('a:tableStyleId'))
    st.text = GRID_STYLE
    tbl.first_row = False
    tbl.horz_banding = False
    for i, wcm in enumerate(widths_cm):
        tbl.columns[i].width = Cm(wcm)
    for r, row in enumerate(data):
        tbl.rows[r].height = Cm(0.75)
        for c, val in enumerate(row):
            cell = tbl.cell(r, c)
            cell.margin_left = cell.margin_right = Cm(0.25)
            cell.margin_top = cell.margin_bottom = Cm(0.08)
            cell.vertical_anchor = MSO_ANCHOR.MIDDLE
            if r == 0:
                cell.fill.solid()
                cell.fill.fore_color.rgb = LGRAY
            tf = cell.text_frame
            tf.word_wrap = True
            p = tf.paragraphs[0]
            if c in center_cols:
                p.alignment = PP_ALIGN.CENTER
            run = p.add_run()
            run.text = str(val)
            run.font.name = FONT
            run.font.size = Pt(size)
            run.font.bold = (r == 0 or r in bold_rows)
            run.font.color.rgb = BLACK
    return tbl


def code(slide, text, top, size=10, height=Cm(14.6)):
    """SQL-листинг моноширинным шрифтом, построчно."""
    tf = textbox(slide, LM, top, CW, height)
    first = True
    for line in text.split('\n'):
        put(tf, line if line else ' ', size=size, font=MONO, first=first,
            space_after=0, line_spacing=1.0)
        first = False
    return tf


def pagenum(slide, n):
    tf = textbox(slide, Cm(31.0), Cm(18.1), Cm(2.2), Cm(0.8))
    put(tf, str(n), size=12, color=GRAY, align=PP_ALIGN.RIGHT, first=True,
        space_after=0)


def build():
    prs = Presentation()
    prs.slide_width, prs.slide_height = W, H

    # 1 ------------------------------------------------------------- титул
    s = add_slide(prs)
    tf = textbox(s, Cm(3), Cm(1.4), Cm(27.9), Cm(2.0))
    put(tf, 'Полесский государственный университет', size=17, bold=True,
        align=PP_ALIGN.CENTER, first=True, space_after=0)
    tf = textbox(s, Cm(3), Cm(5.6), Cm(27.9), Cm(10.0))
    put(tf, 'Разработка системы расчёта', size=30, bold=True,
        align=PP_ALIGN.CENTER, first=True, space_after=0)
    put(tf, 'заработной платы', size=30, bold=True, align=PP_ALIGN.CENTER,
        space_after=24)
    put(tf, 'Курсовая работа', size=19, color=GRAY, align=PP_ALIGN.CENTER,
        space_after=40)
    put(tf, 'Выполнил: студент группы 24ИТ-3 Скриган', size=18,
        align=PP_ALIGN.CENTER, space_after=10)
    put(tf, 'Руководитель: Харитонюк Е. Н.', size=18,
        align=PP_ALIGN.CENTER, space_after=10)
    put(tf, '2026', size=16, color=GRAY, align=PP_ALIGN.CENTER,
        space_after=0)

    # 2 ------------------------------------- актуальность, значимость
    s = add_slide(prs)
    title(s, 'Актуальность и практическая значимость')
    tf = textbox(s, LM, Cm(4.4), Cm(28.5), Cm(12.5))
    put(tf, 'Бухгалтерия Полесского государственного университета '
            'ежемесячно обрабатывает данные сотен сотрудников: ручной '
            'расчёт и разрозненные таблицы Excel отнимают рабочее время '
            'и повышают риск ошибок.', size=20, first=True, space_after=18)
    put(tf, 'Готовые комплексы на базе «1С» или «Парус» избыточны по '
            'функциям, сложны в настройке и требуют затрат на лицензии '
            'и обучение, поэтому актуальна собственная разработка, '
            'учитывающая специфику вуза.', size=20, space_after=18)
    put(tf, 'Практическая значимость: единая база и единые правила '
            'расчёта на сервере — меньше ошибок и быстрее закрытие '
            'расчётного периода.', size=20, space_after=0)

    # 3 ------------------------------------------ цель, задачи, объект
    s = add_slide(prs)
    title(s, 'Цель, задачи, объект и предмет')
    tf = textbox(s, LM, Cm(3.6), CW, Cm(14.4))
    put(tf, 'Цель: повысить точность и минимизировать временные затраты '
            'на расчёт заработной платы за счёт разработки '
            'клиент-серверного приложения.',
        size=18, bold=False, first=True, space_after=12)
    p = tf.add_paragraph()
    p.space_after = Pt(5)
    r = p.add_run()
    r.text = 'Задачи:'
    r.font.name, r.font.size, r.font.bold = FONT, Pt(18), True
    for t in ('изучить нормативную базу и специфику расчёта зарплаты '
              'в бюджетных организациях;',
              'выполнить обзор и сравнение программных аналогов;',
              'спроектировать архитектуру, структуру базы данных '
              'и интерфейсы;',
              'разработать алгоритмы авторизации, справочников, импорта '
              'табеля и расчёта;',
              'реализовать средство на C# с СУБД Microsoft SQL Server;',
              'провести тестирование и составить руководство '
              'пользователя.'):
        put(tf, '     •  ' + t, size=16, color=GRAY, space_after=4)
    put(tf, 'Объект: процесс начисления заработной платы в Полесском '
            'государственном университете.', size=18, space_after=12)
    put(tf, 'Предмет: автоматизация расчёта начислений и удержаний, '
            'ведения табеля и формирования отчётности.',
        size=18, space_after=0)

    # 4 ---------------------------------------- сравнительный анализ
    s = add_slide(prs)
    title(s, 'Сравнительный анализ программ-аналогов')
    add_table(s, [
        ['Критерий', '«1С: ЗУП»', '«ИС: БУ»', '«Парус»', '«БЭСТ»'],
        ['Удобство интерфейса', '3', '5', '4', '3'],
        ['Функциональная полнота', '5', '5', '4', '4'],
        ['Поддержка законодательства РБ', '5', '5', '4', '4'],
        ['Стоимость владения', '2', '2', '3', '3'],
        ['Сложность внедрения', '2', '3', '3', '3'],
        ['Итого (из 25)', '17', '20', '18', '17'],
    ], [11.4, 4.8, 4.8, 4.8, 4.8], Cm(3.7), size=14,
        center_cols=(1, 2, 3, 4), bold_rows=(6,))
    tf = textbox(s, LM, Cm(9.4), CW, Cm(1.7))
    put(tf, 'Пятибалльная шкала (5 — отлично, 1 — плохо). Решающие '
            'для бухгалтерии вуза критерии: стоимость владения '
            'и простота внедрения — поэтому выбрана собственная '
            'разработка.', size=14, italic=True, color=GRAY, first=True,
        space_after=0)
    # скриншоты аналогов из пояснительной записки
    cellw = 10.2
    for i, (img, name) in enumerate([
            (PDFIMG / 'p13_04.png', 'ИС: БУ'),
            (PDFIMG / 'p12_03.jpg', 'ПАРУС-Бюджет'),
            (PDFIMG / 'p10_01.jpg', 'БЭСТ-5')]):
        x = LM + i * Cm(cellw)
        fit_image(s, img, x, Cm(11.55), Cm(cellw), Cm(5.95))
        caption(s, name, x, Cm(17.7), Cm(cellw), size=15)

    # 5 ----------------------------------------------- расчётные формулы
    s = add_slide(prs)
    title(s, 'Расчётные формулы')
    add_table(s, [
        ['Формула', 'Пояснение'],
        ['Оклад = 300 × к × с × д / н',
         'базовая ставка 300 р.; к — коэффициент должности, с — ставка '
         'сотрудника, д/н — доля отработанного времени из табеля'],
        ['Надбавка = оклад × p',
         'p — процент за стаж: до 5 лет — 10 %, 5–10 лет — 15 %, '
         '10–15 лет — 20 %, от 15 лет — 30 %'],
        ['Б/О = (оклад + надбавка) / норма × дни',
         'больничный: первые 12 дней — 80 %, далее — 100 %; отпуск — 100 %'],
        ['НДФЛ = (начислено − вычет) × 13 %',
         'налог удерживается со всей начисленной суммы'],
        ['ФСЗН = 1 %, профсоюз = 1 %',
         'с оклада, надбавки и отпускных; с больничного взнос не '
         'удерживается'],
        ['Аванс = 50 % плановой выплаты',
         'выплата первой половины месяца; остаток — при окончательном '
         'расчёте'],
        ['К выплате = начислено − НДФЛ − ФСЗН − профсоюз − удержание',
         'итоговая сумма за месяц'],
    ], [12.4, 18.2], Cm(3.4), size=13)
    tf = textbox(s, LM, Cm(16.2), CW, Cm(1.8))
    put(tf, 'Нормативная основа: Налоговый кодекс РБ (подоходный налог '
            'и вычеты), порядок среднего заработка и пособий, тарифная '
            'сетка бюджетных организаций.', size=13, italic=True,
        color=GRAY, first=True, space_after=0)

    # 6 ------------------------------------------- программные средства
    s = add_slide(prs)
    title(s, 'Программные средства')
    tf = textbox(s, LM, Cm(3.8), CW, Cm(14.0))
    pairs = [
        ('Клиент: ', 'настольное приложение WPF (C#, .NET) — окна входа, '
                     'табеля, расчёта и аналитики.'),
        ('Сервер: ', 'многопоточный TCP-сервер, команды и данные '
                     'в формате JSON; вся бизнес-логика расчёта.'),
        ('База данных: ', 'MS SQL Server, отношения приведены к третьей '
                          'нормальной форме, параметризованные запросы.'),
        ('Импорт табеля: ', 'файлы .xlsx (ClosedXML) с проверкой структуры '
                            'столбцов.'),
        ('Правила расчёта: ', 'вынесены в файл PayrollRules — ставку '
                              'или процент можно изменить без пересборки.'),
        ('Роли: ', 'Администратор, Бухгалтер, Экономист.'),
        ('Печать: ', 'ведомость и графики выводятся на лист A4.'),
    ]
    first = True
    for label, text in pairs:
        p = tf.paragraphs[0] if first else tf.add_paragraph()
        first = False
        p.space_after = Pt(14)
        r1 = p.add_run()
        r1.text = label
        r1.font.name, r1.font.size, r1.font.bold = FONT, Pt(19), True
        r2 = p.add_run()
        r2.text = text
        r2.font.name, r2.font.size = FONT, Pt(19)

    # 7 ------------------------------------------ контекстная диаграмма
    s = add_slide(prs)
    title(s, 'Проектирование: контекстная диаграмма')
    fit_image(s, FIG / 'f17_context.png', LM, Cm(3.3), CW, Cm(14.2))
    tf = textbox(s, LM, Cm(17.7), Cm(28.0), Cm(0.7))
    put(tf, 'Вопрос на защите: какие входные и выходные данные? — '
            'читаем по стрелкам.', size=13, italic=True, color=GRAY,
        first=True, space_after=0)

    # 8 ------------------------------------- бизнес-актеры и обязанности
    s = add_slide(prs)
    title(s, 'Диаграмма бизнес-актеров и их функций')
    add_table(s, [
        ['Актер', 'Функциональные обязанности'],
        ['Табельщик', 'ведение табеля рабочего времени, импорт табеля '
                      'из Excel'],
        ['Бухгалтер-расчётчик', 'расчёт заработной платы, справочник '
                                'сотрудников'],
        ['Экономист', 'аналитика по фонду оплаты труда'],
        ['Главный бухгалтер', 'печать ведомости на A4, выгрузка в Excel'],
        ['Администратор ИС', 'учётные записи и роли пользователей'],
    ], [9.0, 21.6], Cm(3.8), size=15)

    # 9 ------------------------------------- диаграмма вариантов исп.
    s = add_slide(prs)
    title(s, 'Диаграмма вариантов использования')
    fit_image(s, FIG / 'f01_usecase.png', LM, Cm(3.3), CW, Cm(14.0))
    tf = textbox(s, LM, Cm(17.5), Cm(28.0), Cm(0.7))
    put(tf, 'Каждая роль показана отдельным актером.', size=13,
        italic=True, color=GRAY, first=True, space_after=0)

    # 10 ------------------------- деятельность, состояния, посл., кооп.
    s = add_slide(prs)
    title(s, 'Диаграммы деятельности, состояний, '
             'последовательностей и кооперации', size=23)
    cells = [
        (LM, Cm(3.35), FIG / 'f02_activity_payroll.png',
         'Деятельность: расчёт ЗП'),
        (Cm(17.2), Cm(3.35), FIG / 'f09_state_timesheet.png',
         'Состояния: табель'),
        (LM, Cm(10.9), FIG / 'f05_sequence_login.png',
         'Последовательности: вход в систему'),
        (Cm(17.2), Cm(10.9), FIG / 'f07_collab_timesheet.png',
         'Кооперации: ведение табеля'),
    ]
    for x, y, path, cap in cells:
        caption(s, cap, x, y, Cm(15.0))
        fit_image(s, path, x, y + Cm(0.75), Cm(15.0), Cm(6.55))

    # 11 --------------------------------- схема ресурсов и работы
    s = add_slide(prs)
    title(s, 'Схема ресурсов и схема работы программы')
    caption(s, 'Схема ресурсов (размещения)', LM, Cm(3.35), Cm(15.0))
    fit_image(s, FIG / 'f16_deployment.png', LM, Cm(4.1), Cm(15.0),
              Cm(13.6))
    caption(s, 'Схема работы программы (компоненты)', Cm(17.2), Cm(3.35),
            Cm(15.0))
    fit_image(s, FIG / 'f15_components_system.png', Cm(17.2), Cm(4.1),
              Cm(15.0), Cm(13.6))

    # 12 --------------------------------------------------- ER-диаграмма
    s = add_slide(prs)
    title(s, 'Проектирование БД: ER-диаграмма')
    fit_image(s, FIG / 'f18_er.png', LM, Cm(3.3), CW, Cm(14.4))

    # 13 ------------------------------------------- логическая модель
    s = add_slide(prs)
    title(s, 'Проектирование БД: логическая модель')
    add_table(s, [
        ['Таблица', 'Состав (столбцы, типы, ключи)'],
        ['Roles (роли)', 'RoleID INT PK · RoleName NVARCHAR(50)'],
        ['Users (пользователи)',
         'UserID INT PK · Login NVARCHAR(50) · PasswordHash NVARCHAR(64) '
         '· RoleID INT FK → Roles'],
        ['Departments (кафедры)',
         'DepartmentID INT PK · DepartmentName NVARCHAR(100) · '
         'DepartmentType NVARCHAR(50)'],
        ['Positions (должности)',
         'PositionID INT PK · PositionName NVARCHAR(100) · Category INT · '
         'Coefficient DECIMAL(5,2)'],
        ['Employees (сотрудники)',
         'EmployeeID INT PK · FullName NVARCHAR(100) · HireDate DATE · '
         'ExperienceYears INT · PositionID FK → Positions · DepartmentID '
         'FK → Departments · Rate DECIMAL(10,2) · EmploymentType '
         'NVARCHAR(20) · BenefitCategory NVARCHAR(20) · ChildrenBenefit '
         'INT'],
        ['Timesheets (табель)',
         'TimesheetID INT PK · EmployeeID FK → Employees · Month INT · '
         'Year INT · DaysWorked INT · NormDays INT · HoursWorked '
         'DECIMAL(5,1) · NormHours DECIMAL(5,1) · SickDays INT · '
         'VacationDays INT · PenaltyAmount DECIMAL(10,2)'],
        ['PayrollCalculations (начисления)',
         'EmployeeID INT PK, FK → Employees · Month INT · Year INT · '
         'BaseSalary DECIMAL(12,2) · Bonus DECIMAL(12,2) · '
         'SickVacationPay DECIMAL(12,2) · PenaltyAmount DECIMAL(10,2) · '
         'TaxDeduction DECIMAL(12,2) · TaxAmount DECIMAL(12,2) · '
         'FszenAmount DECIMAL(12,2) · UnionAmount DECIMAL(12,2) · '
         'AdvanceAmount DECIMAL(12,2) · NetSalary DECIMAL(12,2)'],
    ], [7.4, 23.2], Cm(3.3), size=11.5)

    # 14 --------------------------------------- физическая модель (1)
    s = add_slide(prs)
    title(s, 'Проектирование БД: физическая модель (1)')
    code(s, """CREATE TABLE Roles (
    RoleID   INT IDENTITY(1,1) PRIMARY KEY,
    RoleName NVARCHAR(50) NOT NULL);

CREATE TABLE Users (
    UserID       INT IDENTITY(1,1) PRIMARY KEY,
    Login        NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(64) NOT NULL,
    RoleID       INT NOT NULL REFERENCES Roles(RoleID));

CREATE TABLE Departments (
    DepartmentID   INT IDENTITY(1,1) PRIMARY KEY,
    DepartmentName NVARCHAR(100) NOT NULL,
    DepartmentType NVARCHAR(50));

CREATE TABLE Positions (
    PositionID   INT IDENTITY(1,1) PRIMARY KEY,
    PositionName NVARCHAR(100) NOT NULL,
    Category     INT,
    Coefficient  DECIMAL(5,2));""", Cm(3.5), size=11)

    # 15 --------------------------------------- физическая модель (2)
    s = add_slide(prs)
    title(s, 'Проектирование БД: физическая модель (2)')
    code(s, """CREATE TABLE Employees (
    EmployeeID INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    HireDate DATE, ExperienceYears INT,
    PositionID INT REFERENCES Positions(PositionID),
    DepartmentID INT REFERENCES Departments(DepartmentID),
    Rate DECIMAL(10,2), EmploymentType NVARCHAR(20),
    BenefitCategory NVARCHAR(20), ChildrenBenefit INT);

CREATE TABLE Timesheets (
    TimesheetID INT IDENTITY(1,1) PRIMARY KEY,
    EmployeeID INT NOT NULL REFERENCES Employees(EmployeeID),
    Month INT, Year INT,
    DaysWorked INT, NormDays INT,
    HoursWorked DECIMAL(5,1), NormHours DECIMAL(5,1),
    SickDays INT, VacationDays INT,
    PenaltyAmount DECIMAL(10,2));

CREATE TABLE PayrollCalculations (
    EmployeeID INT REFERENCES Employees(EmployeeID),
    Month INT NOT NULL, Year INT NOT NULL,
    BaseSalary DECIMAL(12,2), Bonus DECIMAL(12,2),
    SickVacationPay DECIMAL(12,2), PenaltyAmount DECIMAL(10,2),
    TaxDeduction DECIMAL(12,2), TaxAmount DECIMAL(12,2),
    FszenAmount DECIMAL(12,2), UnionAmount DECIMAL(12,2),
    AdvanceAmount DECIMAL(12,2), NetSalary DECIMAL(12,2),
    PRIMARY KEY (EmployeeID, Month, Year));""", Cm(3.5), size=11)

    # 16 ----------------------------------------- блок-схемы алгоритмов
    s = add_slide(prs)
    title(s, 'Блок-схемы алгоритмов')
    caption(s, 'Алгоритм расчёта заработной платы', LM, Cm(3.35),
            Cm(15.0))
    fit_image(s, FIG / 'f20_algo_payroll.png', LM, Cm(4.1), Cm(15.0),
              Cm(13.9))
    caption(s, 'Алгоритм аутентификации', Cm(17.2), Cm(3.35), Cm(15.0))
    fit_image(s, FIG / 'f19_auth.png', Cm(17.2), Cm(4.1), Cm(15.0),
              Cm(13.9))

    # 17 ------------------------------------------------ тестирование
    s = add_slide(prs)
    title(s, 'Тестирование ПО')
    tf = textbox(s, LM, Cm(3.4), CW, Cm(1.4))
    put(tf, 'Виды тестирования: функциональное («чёрный ящик»), '
            'граничных значений, негативное.', size=17, first=True,
        space_after=0)
    add_table(s, [
        ['№', 'Что проверялось', 'Итог'],
        ['1', 'Вход, разграничение разделов по роли, неверный пароль',
         'Пройден'],
        ['2', 'Импорт табеля, сохранение и выгрузка в Excel', 'Пройден'],
        ['3', 'Расчёт с совместительством 1,0 + 0,5 и налоговой льготой',
         'Пройден'],
        ['4', 'Четыре графика, выбор кафедры, предпросмотр печати A4',
         'Пройден'],
        ['5', 'Удержание больше начисленного дохода', 'Пройден'],
        ['6', 'Пустые поля, нулевая ставка, неверный идентификатор',
         'Пройден'],
        ['7', 'Повторное сохранение расчёта за месяц (без дублей)',
         'Пройден'],
    ], [1.6, 22.4, 6.6], Cm(5.3), size=14, center_cols=(0, 2))
    tf = textbox(s, LM, Cm(11.7), CW, Cm(1.0))
    put(tf, 'Все тесты пройдены успешно', size=26, bold=True,
        align=PP_ALIGN.CENTER, first=True, space_after=0)
    # результаты тестов — скриншоты из пояснительной записки
    cellw = 7.65
    for i, (img, name) in enumerate([
            (PDFIMG / 'p46_24.png', 'Тест 1 · вход и меню по ролям'),
            (PDFIMG / 'p48_26.png', 'Тест 2 · импорт табеля'),
            (PDFIMG / 'p48_27.png', 'Тест 3 · расчёт ведомости'),
            (PDFIMG / 'p49_28.png', 'Тест 4 · графики и печать')]):
        x = LM + i * Cm(cellw)
        fit_image(s, img, x, Cm(13.05), Cm(cellw), Cm(4.95))
        caption(s, name, x, Cm(18.05), Cm(cellw), size=13)

    # 18 ----------------------------------------------- скриншоты
    s = add_slide(prs)
    title(s, 'Скриншоты приложения')
    shots = [
        (LM, Cm(3.35), SHOTS / 'shot_1.png', '1 — Вход в систему'),
        (Cm(17.2), Cm(3.35), SHOTS / 'shot_2.png', '2 — Главное окно'),
        (LM, Cm(10.85), SHOTS / 'shot_3.png', '3 — Табель'),
        (Cm(17.2), Cm(10.85), SHOTS / 'shot_4.png', '4 — Расчёт ЗП'),
    ]
    for x, y, path, cap in shots:
        caption(s, cap, x, y, Cm(15.0))
        fit_image(s, path, x, y + Cm(0.7), Cm(15.0), Cm(6.6))

    # 19 ------------------------------------------------ заключение
    s = add_slide(prs)
    title(s, 'Заключение')
    tf = textbox(s, LM, Cm(3.8), CW, Cm(14.0))
    first = True
    for t in ('Цель достигнута, все задачи решены: разработано '
              'клиент-серверное средство, сокращающее время закрытия '
              'расчётного периода.',
              'Выполнен обзор четырёх программных аналогов и их '
              'сравнение по пяти критериям — обоснована необходимость '
              'собственной разработки.',
              'БД спроектирована в три этапа: 7 сущностей → 7 таблиц '
              '(3НФ) → MS SQL Server; разработаны алгоритмы авторизации, '
              'расчёта и импорта табеля.',
              'Тестирование «чёрным ящиком» по семи сценариям и проверки '
              'граничных значений расхождений не выявили.',
              'Перспективы: перенос проверки прав на сервер, защита '
              'канала обмена, электронная отчётность в фонды, сравнение '
              'периодов в аналитике.'):
        put(tf, '•  ' + t, size=18, first=first, space_after=12)
        first = False

    # номера страниц: все слайды, кроме титульного
    for i, slide in enumerate(prs.slides):
        if i > 0:
            pagenum(slide, i + 1)

    prs.save(OUT)
    print('сохранено:', OUT, '| слайдов:', len(prs.slides._sldIdLst))


if __name__ == '__main__':
    build()
