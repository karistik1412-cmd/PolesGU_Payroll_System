# -*- coding: utf-8 -*-
"""Сборка презентации по программе «Система расчёта заработной платы».

Простой стиль: белый фон, заголовок сверху, синяя линейка, чёрный текст.
Места под скриншоты — серые рамки с описанием, изображения вставляет автор.

Запуск:  ../../.venv/bin/python build_ppt.py   (из tools/pptx_build)
"""
from pathlib import Path

from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, PP_ALIGN
from pptx.util import Cm, Pt

HERE = Path(__file__).resolve().parent
OUT = HERE.parent.parent / 'Презентация_система_расчёта_ЗП.pptx'

FONT = 'Arial'
BLUE = RGBColor(0x1F, 0x49, 0x7D)
GRAY = RGBColor(0x59, 0x59, 0x59)
LGRAY = RGBColor(0xF2, 0xF2, 0xF2)
MGRAY = RGBColor(0x7F, 0x7F, 0x7F)
BLACK = RGBColor(0, 0, 0)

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
        space_after=8, italic=False, first=False, font=FONT):
    p = tf.paragraphs[0] if first else tf.add_paragraph()
    p.alignment = align
    p.space_after = Pt(space_after)
    r = p.add_run()
    r.text = text
    r.font.name = font
    r.font.size = Pt(size)
    r.font.bold = bold
    r.font.italic = italic
    r.font.color.rgb = color
    return p


def title(slide, text):
    tf = textbox(slide, LM, Cm(0.9), CW, Cm(1.9))
    put(tf, text, size=28, bold=True, color=BLUE, first=True, space_after=0)
    bar = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, LM, Cm(2.75), CW, Cm(0.09))
    bar.fill.solid()
    bar.fill.fore_color.rgb = BLUE
    bar.line.fill.background()


def body(slide, lines, top=Cm(3.5), height=Cm(14.5), size=18):
    """lines: список (текст, уровень) — уровень 0 обычный, 1 — подпункт."""
    tf = textbox(slide, LM, top, CW, height)
    first = True
    for text, lvl in lines:
        p = tf.paragraphs[0] if first else tf.add_paragraph()
        first = False
        p.space_after = Pt(10 if lvl == 0 else 6)
        p.level = lvl
        r = p.add_run()
        r.text = text
        r.font.name = FONT
        r.font.size = Pt(size if lvl == 0 else size - 2)
        r.font.color.rgb = BLACK if lvl == 0 else GRAY
    return tf


def label_body(slide, pairs, top=Cm(3.5), height=Cm(14.5), size=18):
    """Абзацы вида «Жирная метка + обычный текст»."""
    tf = textbox(slide, LM, top, CW, height)
    first = True
    for label, text in pairs:
        p = tf.paragraphs[0] if first else tf.add_paragraph()
        first = False
        p.space_after = Pt(12)
        r1 = p.add_run()
        r1.text = label
        r1.font.name = FONT
        r1.font.size = Pt(size)
        r1.font.bold = True
        r1.font.color.rgb = BLUE
        r2 = p.add_run()
        r2.text = text
        r2.font.name = FONT
        r2.font.size = Pt(size)
        r2.font.color.rgb = BLACK
    return tf


def box(slide, x, y, w, h, header, text, size=17):
    """Простая рамка с заголовком и текстом."""
    sh = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, x, y, w, h)
    sh.fill.solid()
    sh.fill.fore_color.rgb = LGRAY
    sh.line.color.rgb = MGRAY
    sh.line.width = Pt(1)
    tf = sh.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = MSO_ANCHOR.TOP
    tf.margin_left = tf.margin_right = Cm(0.5)
    tf.margin_top = Cm(0.4)
    put(tf, header, size=size + 2, bold=True, color=BLUE,
        align=PP_ALIGN.CENTER, first=True, space_after=8)
    put(tf, text, size=size, color=BLACK, space_after=0)


def shot(slide, num, header, checklist):
    """Рамка-заглушка под скриншот + описание, что на нём должно быть."""
    sh = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, LM, Cm(3.5), CW, Cm(8.6))
    sh.fill.solid()
    sh.fill.fore_color.rgb = LGRAY
    sh.line.color.rgb = MGRAY
    sh.line.width = Pt(1.25)
    tf = sh.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    tf.margin_left = tf.margin_right = Cm(0.8)
    put(tf, f'СКРИНШОТ {num} — вставьте сюда изображение',
        size=20, bold=True, color=MGRAY, align=PP_ALIGN.CENTER,
        first=True, space_after=6)
    put(tf, header, size=15, italic=True, color=MGRAY, align=PP_ALIGN.CENTER,
        space_after=0)
    tf2 = textbox(slide, LM, Cm(12.5), CW, Cm(5.6))
    put(tf2, 'На скриншоте должно быть видно:', size=16, bold=True,
        color=BLUE, first=True, space_after=6)
    for item in checklist:
        p = tf2.add_paragraph()
        p.space_after = Pt(4)
        r = p.add_run()
        r.text = '•  ' + item
        r.font.name = FONT
        r.font.size = Pt(15)
        r.font.color.rgb = BLACK


def pagenum(slide, n):
    tf = textbox(slide, Cm(31.0), Cm(18.1), Cm(2.2), Cm(0.8))
    put(tf, str(n), size=12, color=MGRAY, align=PP_ALIGN.RIGHT,
        first=True, space_after=0)


def build():
    prs = Presentation()
    prs.slide_width, prs.slide_height = W, H

    # 1 ------------------------------------------------------------- титул
    s = add_slide(prs)
    tf = textbox(s, Cm(3), Cm(4.2), Cm(27.9), Cm(10.5))
    put(tf, 'Разработка системы расчёта', size=32, bold=True, color=BLUE,
        align=PP_ALIGN.CENTER, first=True, space_after=0)
    put(tf, 'заработной платы', size=32, bold=True, color=BLUE,
        align=PP_ALIGN.CENTER, space_after=26)
    put(tf, 'Курсовая работа', size=20, color=GRAY,
        align=PP_ALIGN.CENTER, space_after=44)
    put(tf, 'Выполнил: студент группы 24ИТ-3 Скриган', size=18,
        align=PP_ALIGN.CENTER, space_after=8)
    put(tf, 'Руководитель: Харитонюк Е. Н.', size=18,
        align=PP_ALIGN.CENTER, space_after=8)
    put(tf, '2026', size=18, color=GRAY, align=PP_ALIGN.CENTER,
        space_after=0)

    # 2 ----------------------------------------------------- цель, задачи
    s = add_slide(prs)
    title(s, 'Цель и задачи работы')
    label_body(s, [
        ('Цель: ',
         'разработать информационную систему, автоматизирующую ведение '
         'табелей и расчёт заработной платы в организации.'),
        ('Задачи: ', ''),
    ])
    body(s, [
        ('•  изучить предметную область и нормативные требования к расчёту '
         'заработной платы;', 1),
        ('•  спроектировать архитектуру системы и структуру базы данных;', 1),
        ('•  реализовать модули кадров, табелей, расчёта, аналитики и '
         'печати;', 1),
        ('•  обеспечить разграничение прав пользователей по ролям;', 1),
        ('•  проверить корректность расчёта на контрольных примерах.', 1),
    ], top=Cm(7.4), height=Cm(10.5))

    # 3 --------------------------------------------- предмет и объект
    s = add_slide(prs)
    title(s, 'Предмет и объект исследования')
    box(s, LM, Cm(3.7), Cm(14.8), Cm(12.0), 'Объект',
        'Процесс начисления и выплаты заработной платы в организации: '
        'ведение табелей рабочего времени, расчёт оклада, надбавок и '
        'удержаний, формирование платёжной ведомости и её печать.')
    box(s, LM + Cm(16.0), Cm(3.7), Cm(14.8), Cm(12.0), 'Предмет',
        'Разработанное программное средство — клиент-серверная '
        'информационная система расчёта заработной платы, автоматизирующая '
        'перечисленные операции и предоставляющая их пользователям в '
        'зависимости от роли.')

    # 4 --------------------------------------------------- архитектура
    s = add_slide(prs)
    title(s, 'Средства разработки и архитектура')
    label_body(s, [
        ('Клиент: ', 'настольное приложение WPF (C#, .NET) — окна входа, '
         'табеля, расчёта и аналитики.'),
        ('Сервер: ', 'принимает команды по TCP в формате JSON (LOGIN, '
         'GET_TIMESHEETS, CALCULATE_PAYROLL и др.).'),
        ('База данных: ', 'MS SQL Server — таблицы Employees, Positions, '
         'Timesheets, PayrollCalculations, Users, Roles.'),
        ('Роли: ', 'Администратор, Бухгалтер, Экономист, Сотрудник — каждая '
         'видит свой набор экранов и действий.'),
        ('Табель: ', 'вводится вручную или импортируется из файла .xlsx '
         '(библиотека ClosedXML) с проверкой структуры столбцов.'),
        ('Печать: ', 'ведомость и графики выводятся на лист A4, сетка '
         'графиков 2 × 2.'),
    ], top=Cm(3.7), height=Cm(14.0), size=17)

    # 5 ------------------------------------------------- формулы: часть 1
    s = add_slide(prs)
    title(s, 'Формулы расчёта (1): начисление')
    label_body(s, [
        ('Оклад: ', 'базовая ставка 300 р. × коэффициент должности × '
         'ставка сотрудника × (отработано / норма). Отработанные дни и часы '
         'берутся из табеля.'),
        ('Надбавка: ', 'оклад × (процент за стаж + отмеченные надбавки). '
         'Процент за стаж: до 5 лет — 10 %, 5–10 лет — 15 %, '
         '10–15 лет — 20 %, от 15 лет — 30 %.'),
        ('Больничный и отпуск: ',
         '(плановый оклад + плановая надбавка) / норма дней × дни. '
         'Больничный: первые 12 дней — 80 %, далее — 100 %. '
         'Отпуск — 100 %.'),
    ], top=Cm(3.7), height=Cm(14.0), size=17)

    # 6 ------------------------------------------------- формулы: часть 2
    s = add_slide(prs)
    title(s, 'Формулы расчёта (2): удержания и выплата')
    label_body(s, [
        ('НДФЛ: ', '(начислено − вычет) × 13 %. Налог берётся со всей '
         'начисленной суммы: оклад, надбавка, больничный и отпускные.'),
        ('ФСЗН и профсоюз: ', '(оклад + надбавка + отпускные) × 1 % каждый. '
         'С больничного взнос не удерживается.'),
        ('Двухэтапная выплата: ',
         '1-я половина месяца — аванс в размере 50 % плановой выплаты; '
         '2-я половина — остаток к выплате по фактически отработанным '
         'дням.'),
        ('Сумма к выплате: ', 'начислено − НДФЛ − ФСЗН − профсоюз − '
         'удержание.'),
    ], top=Cm(3.7), height=Cm(14.0), size=17)

    # 7 ------------------------------------------------- скриншот: вход
    s = add_slide(prs)
    title(s, 'Скриншот: вход в систему')
    shot(s, 1, 'Окно входа в приложение', [
        'поля «Логин» и «Пароль», кнопка «Войти»;',
        'при желании — сообщение об ошибке при неверном пароле;',
        'окно снято на чистом фоне, без лишних программ на рабочем столе.',
    ])

    # 8 ------------------------------------- скриншот: главное окно
    s = add_slide(prs)
    title(s, 'Скриншот: главное окно')
    shot(s, 2, 'Главное окно после входа под ролью «Бухгалтер»', [
        'имя пользователя и роль в верхней части окна;',
        'сводка по фонду оплаты труда за месяц и столбчатые графики;',
        'таблица сотрудников и меню разделов (кадры, табель, расчёт, '
         'аналитика).',
    ])

    # 9 ------------------------------------- скриншот: табель
    s = add_slide(prs)
    title(s, 'Скриншот: ведение табеля')
    shot(s, 3, 'Экран табеля рабочего времени', [
        'сетка «сотрудники × дни месяца» с заполненными днями и часами;',
        'кнопки «Импорт из Excel» и «Сохранить»;',
        'можно дополнительно показать сообщение об ошибке структуры '
         'столбцов при импорте файла.',
    ])

    # 10 ------------------------------------ скриншот: расчёт зарплаты
    s = add_slide(prs)
    title(s, 'Скриншот: расчёт заработной платы')
    shot(s, 4, 'Экран расчёта и печати ведомости', [
        'выбор месяца и этапа выплаты (аванс / окончательный расчёт);',
        'таблица ведомости: оклад, надбавка, НДФЛ, ФСЗН, сумма к выплате;',
        'подсказка с формулой расчёта под таблицей и кнопка «Печать».',
    ])

    # 11 ---------------------------------------------- выводы
    s = add_slide(prs)
    title(s, 'Выводы')
    body(s, [
        ('•  Разработана клиент-серверная система, закрывающая полный цикл: '
         'учёт кадров → табель → расчёт → аналитика → печать ведомости.', 0),
        ('•  Расчёт соответствует нормам: НДФЛ 13 %, ФСЗН и профсоюз '
         'по 1 %, больничный 80 % первые 12 дней, аванс — 50 % плановой '
         'выплаты.', 0),
        ('•  Реализована двухэтапная выплата: аванс за первую половину '
         'месяца и окончательный расчёт за вторую.', 0),
        ('•  Права разграничены по четырём ролям, табель импортируется из '
         'Excel, отчёт печатается на A4.', 0),
        ('•  Перспективы развития: расчёт по подразделениям, дополнительные '
         'отчёты и выгрузки, журнал изменений.', 0),
    ], top=Cm(3.7), height=Cm(14.0), size=18)

    # номера страниц: все слайды, кроме титульного
    for i, slide in enumerate(prs.slides):
        if i > 0:
            pagenum(slide, i + 1)

    prs.save(OUT)
    print('сохранено:', OUT)


if __name__ == '__main__':
    build()
