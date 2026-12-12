# -*- coding: utf-8 -*-
"""Блок-схемы алгоритмов для третьей главы (PNG, по ГОСТ 19.701)."""
import math
import os
from PIL import Image, ImageDraw, ImageFont

FONT = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
FONT_B = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
LINE = (30, 30, 30)
FS = 26


class Flow:
    def __init__(self, w, h):
        self.img = Image.new('RGB', (w, h), 'white')
        self.d = ImageDraw.Draw(self.img)
        self.f = ImageFont.truetype(FONT, FS)
        self.fb = ImageFont.truetype(FONT_B, FS + 1)
        self.w, self.h = w, h
        self.nodes = []

    # ---------------- текст ----------------
    def wrap(self, text, max_w):
        out = []
        for para in text.split('\n'):
            line = ''
            for word in para.split():
                t = (line + ' ' + word).strip()
                if self.d.textlength(t, font=self.f) <= max_w or not line:
                    line = t
                else:
                    out.append(line)
                    line = word
            out.append(line)
        return out

    def put(self, cx, cy, lines):
        hh = (FS + 9) * len(lines)
        y = cy - hh / 2 + 4
        for ln in lines:
            tw = self.d.textlength(ln, font=self.f)
            self.d.text((cx - tw / 2, y), ln, font=self.f, fill=(0, 0, 0))
            y += FS + 9

    # ---------------- фигуры ----------------
    def add(self, kind, text, cx=360, w=580, top=None, gap=95):
        """Добавляет фигуру; по умолчанию — под предыдущей с зазором gap."""
        if top is None:
            top = (self.nodes[-1]['bottom'] + gap) if self.nodes else 70
        if kind == 'dec':
            w = w
            lines = self.wrap(text, w * 0.56)
            h = ((FS + 9) * len(lines) + 40) * 1.55
        elif kind == 'term':
            w = min(w, 360)
            lines = self.wrap(text, w - 70)
            h = (FS + 9) * len(lines) + 46
        else:
            lines = self.wrap(text, w - 95)
            h = (FS + 9) * len(lines) + 42
        cy = top + h / 2
        if kind == 'dec':
            self.d.polygon([(cx, cy - h / 2), (cx + w / 2, cy), (cx, cy + h / 2), (cx - w / 2, cy)],
                           outline=LINE, fill='white')
            self.d.line([(cx, cy - h / 2), (cx + w / 2, cy), (cx, cy + h / 2),
                         (cx - w / 2, cy), (cx, cy - h / 2)], fill=LINE, width=3)
        elif kind == 'term':
            self.d.rounded_rectangle([cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2],
                                     radius=h / 2, outline=LINE, width=3, fill='white')
        else:
            self.d.rectangle([cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2],
                             outline=LINE, width=3, fill='white')
        self.put(cx, cy, lines)
        n = dict(kind=kind, cx=cx, cy=cy, w=w, h=h, top=top, bottom=top + h,
                 left=cx - w / 2, right=cx + w / 2)
        self.nodes.append(n)
        return n

    # ---------------- стрелки ----------------
    def arrow(self, pts, label=None, lpos=None):
        self.d.line([tuple(p) for p in pts], fill=LINE, width=3, joint='curve')
        (x1, y1), (x2, y2) = pts[-2], pts[-1]
        a = math.atan2(y2 - y1, x2 - x1)
        L, wd = 23, 9
        self.d.polygon([(x2, y2),
                        (x2 - L * math.cos(a) + wd * math.sin(a), y2 - L * math.sin(a) - wd * math.cos(a)),
                        (x2 - L * math.cos(a) - wd * math.sin(a), y2 - L * math.sin(a) + wd * math.cos(a))],
                       fill=LINE)
        if label:
            mx, my = lpos if lpos else ((x1 + x2) / 2, (y1 + y2) / 2)
            tw = self.d.textlength(label, font=self.f)
            self.d.rectangle([mx - tw / 2 - 9, my - 19, mx + tw / 2 + 9, my + 19], fill='white')
            self.d.text((mx - tw / 2, my - 15), label, font=self.f, fill=(0, 0, 0))

    def down(self, a, b, label=None):
        self.arrow([(a['cx'], a['bottom']), (b['cx'], b['top'])],
                   label, lpos=(a['cx'] + 54, (a['bottom'] + b['top']) / 2))

    def say(self, a, text, label='нет', w=430):
        """Ветвь вправо на уровне центра a, затем вверх в обход — к первому блоку."""
        box_left = a['cx'] + a['w'] / 2 + 175
        node = self.add('proc', text, cx=box_left + w / 2, w=w, top=a['cy'] - 45, gap=0)
        self.arrow([(a['right'], a['cy']), (node['left'], a['cy'])],
                   label, lpos=((a['right'] + node['left']) / 2, a['cy'] - 30))
        return node

    def save(self, path):
        bbox = self.img.convert('L').point(lambda p: 0 if p > 248 else 255).getbbox()
        if bbox:
            pad = 28
            self.img = self.img.crop((max(0, bbox[0] - pad), max(0, bbox[1] - pad),
                                      min(self.w, bbox[2] + pad), min(self.h, bbox[3] + pad)))
        self.img.save(path, optimize=True)
        return path


def finish(f, first, last, ret_nodes, end=None):
    """Возвратные линии от «нет»-блоков к первому блоку и сведение в «Конец»."""
    x_lane = first['right'] + 120
    for n in ret_nodes:
        f.arrow([(n['right'], n['cy']), (x_lane, n['cy']), (x_lane, first['cy']),
                 (first['right'], first['cy'])])


def auth(path):
    f = Flow(1500, 2400)
    a = f.add('term', 'Начало')
    b = f.add('proc', 'Ввод логина и пароля в окне входа', gap=70)
    c = f.add('dec', 'Оба поля заполнены?', gap=75)
    d = f.add('proc', 'Вычисление хеша пароля SHA-256\n(SecurityHelper.ComputeHash)', gap=80)
    e = f.add('proc', 'Запрос к таблицам Users и Roles\nпо логину и вычисленному хешу')
    g = f.add('dec', 'Пользователь найден?', gap=75)
    h = f.add('proc', 'Формирование ответа: роль,\nидентификатор, логин', gap=80)
    i = f.add('proc', 'Открытие главного окна с меню\nпо роли пользователя')
    j = f.add('term', 'Конец', gap=80)

    f.down(a, b)
    f.down(b, c)
    f.down(c, d, 'да')
    f.down(d, e)
    f.down(e, g)
    f.down(g, h, 'да')
    f.down(h, i)
    f.down(i, j)

    n1 = f.say(c, 'Сообщение «Заполните\nвсе поля»')
    n2 = f.say(g, 'Сообщение «Неверный\nлогин или пароль»')
    finish(f, b, j, [n1, n2])
    return f.save(path)


def add_employee(path):
    f = Flow(1580, 2600)
    a = f.add('term', 'Начало')
    b = f.add('proc', 'Ввод данных в карточке\n«Приём на работу»', gap=70)
    c = f.add('dec', 'Обязательные поля заполнены,\nставка допустима?', w=640, gap=80)
    d = f.add('dec', 'Основное место работы\nу лица уже занято?', w=620, gap=80)
    e = f.add('proc', 'Для совместительства льготы\nнаследуются от основной записи', gap=80)
    g = f.add('proc', 'INSERT в таблицу Employees\n(параметризованный запрос)')
    h = f.add('dec', 'Запись добавлена?', gap=80)
    i = f.add('proc', 'Сообщение об успехе, обновление\nтаблицы сотрудников', gap=80)
    j = f.add('term', 'Конец', gap=80)

    for x, y, lab in [(a, b, None), (b, c, None), (c, d, 'да'), (d, e, 'нет'),
                      (e, g, None), (g, h, None), (h, i, 'да'), (i, j, None)]:
        f.down(x, y, lab)

    n1 = f.say(c, 'Сообщение о неверно\nзаполненных полях', w=450)
    n2 = f.say(d, 'Отказ: основная запись\nу сотрудника уже есть', w=450)
    n3 = f.say(h, 'Сообщение об ошибке,\nзапись не сохранена', w=450)
    finish(f, b, j, [n1, n2, n3])
    return f.save(path)


def delete_employee(path):
    f = Flow(1720, 2650)
    a = f.add('term', 'Начало')
    b = f.add('proc', 'Выбор сотрудника в таблице\n«Сотрудники»', gap=70)
    c = f.add('dec', 'Удаление подтверждено?', gap=80)
    d = f.add('dec', 'Идентификатор корректен?', gap=80)
    e = f.add('proc', 'Открытие транзакции', gap=80, w=500)
    g = f.add('proc', 'Удаление строк из PayrollCalculations', gap=70, w=620)
    h = f.add('proc', 'Удаление строк из Timesheets', gap=60, w=620)
    i = f.add('proc', 'Удаление строки из Employees', gap=60, w=620)
    j = f.add('dec', 'Все операции успешны?', gap=70)
    k = f.add('proc', 'Фиксация транзакции, сообщение\nоб успехе', gap=75)
    m = f.add('term', 'Конец', gap=80)

    for x, y, lab in [(a, b, None), (b, c, None), (c, d, 'да'), (d, e, 'да'),
                      (e, g, None), (g, h, None), (h, i, None), (i, j, None),
                      (j, k, 'да'), (k, m, None)]:
        f.down(x, y, lab)

    n1 = f.say(c, 'Выход без изменений\n(свойства не тронуты)', w=430)
    n2 = f.say(d, 'Сообщение «Некорректный\nсотрудник»', w=430)
    n3 = f.say(j, 'Откат транзакции,\nсообщение об ошибке', w=430)
    # все три ветви завершаются, минуя «Конец»
    lane = n1['right'] + 110
    for n in (n1, n2, n3):
        f.arrow([(n['right'], n['cy']), (lane, n['cy']), (lane, m['cy'] + 6),
                 (m['right'] + 40, m['cy'] + 6)])
    return f.save(path)


def payroll(path):
    f = Flow(1780, 3000)
    a = f.add('term', 'Начало')
    b = f.add('proc', 'Выбор периода и этапа расчёта\n(1-я половина или весь месяц)', gap=70)
    c = f.add('proc', 'Загрузка сотрудников, коэффициентов\nдолжностей и табеля за период')
    d = f.add('proc', 'Определение процента надбавки за стаж\n(PayrollRules.ExperienceBonusPercent)')
    e = f.add('dec', 'Расчёт почасовой?', w=560, gap=75)
    g = f.add('proc', 'Оклад = базовая ставка × коэффициент ×\n(фактические дни : норма дней)', gap=110)
    h = f.add('proc', 'Начисление пособия (80 % за первые 12 дней,\nдалее 100 %) и отпускных (100 %)')
    i = f.add('proc', 'Объединение основного места работы\nи совместительства в одну строку')
    j = f.add('proc', 'Налоговый вычет, подоходный налог 13 %,\nвзносы ФСЗН 1 % и профсоюз 1 %')
    k = f.add('dec', 'Этап — первая половина?', w=560, gap=80)
    m = f.add('proc', 'Сумма к выплате с учётом удержания,\nсохранение строк расчёта', gap=105)
    n = f.add('term', 'Конец', gap=75)

    for x, y, lab in [(a, b, None), (b, c, None), (c, d, None), (d, e, None),
                      (e, g, 'нет'), (g, h, None), (h, i, None), (i, j, None),
                      (j, k, None), (k, m, 'нет'), (m, n, None)]:
        f.down(x, y, lab)

    # почасовая ветвь
    box = f.add('proc', 'Оклад = часы × часовая ставка', w=430, cx=950,
                top=e['cy'] - 45, gap=0)
    f.arrow([(e['right'], e['cy']), (box['left'], e['cy'])], 'да',
            lpos=((e['right'] + box['left']) / 2, e['cy'] - 30))
    f.arrow([(box['cx'], box['bottom']), (box['cx'], g['cy']), (g['right'], g['cy'])])

    # аванс
    box2 = f.add('proc', 'Аванс = 50 % плановой\nчистой выплаты', w=430, cx=950,
                 top=k['cy'] - 60, gap=0)
    f.arrow([(k['right'], k['cy']), (box2['left'], k['cy'])], 'да',
            lpos=((k['right'] + box2['left']) / 2, k['cy'] - 30))
    f.arrow([(box2['cx'], box2['bottom']), (box2['cx'], m['cy']), (m['right'], m['cy'])])
    return f.save(path)


def arch(path):
    """Взаимодействие компонентов (раздел 3.5)."""
    img = Image.new('RGB', (1500, 1200), 'white')
    d = ImageDraw.Draw(img)
    f = ImageFont.truetype(FONT, FS)
    fb = ImageFont.truetype(FONT_B, FS + 1)

    def box(cx, cy, title, rows, w=520):
        h = 66 + 36 * len(rows)
        d.rectangle([cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2], outline=LINE, width=3)
        d.line([(cx - w / 2, cy - h / 2 + 56), (cx + w / 2, cy - h / 2 + 56)], fill=LINE, width=3)
        tw = d.textlength(title, font=fb)
        d.text((cx - tw / 2, cy - h / 2 + 15), title, font=fb, fill=(0, 0, 0))
        y = cy - h / 2 + 66
        for r in rows:
            d.text((cx - w / 2 + 22, y), r, font=f, fill=(0, 0, 0))
            y += 36
        return dict(cx=cx, cy=cy, w=w, h=h, top=cy - h / 2, bottom=cy + h / 2)

    def arr(pts):
        d.line(pts, fill=LINE, width=3, joint='curve')
        (x1, y1), (x2, y2) = pts[-2], pts[-1]
        a = math.atan2(y2 - y1, x2 - x1)
        L, wd = 22, 9
        d.polygon([(x2, y2),
                   (x2 - L * math.cos(a) + wd * math.sin(a), y2 - L * math.sin(a) - wd * math.cos(a)),
                   (x2 - L * math.cos(a) - wd * math.sin(a), y2 - L * math.sin(a) + wd * math.cos(a))],
                  fill=LINE)

    cl = box(400, 200, 'Клиент PayrollClient.Wpf', [
        'LoginWindow, MainWindow',
        'HomePage, EmployeesPage, TimesheetPage,',
        'PayrollPage, UsersPage',
        'ExcelTimesheetReader, ChartBuilder,',
        'ReportPrinter, LocalizationService'], w=600)
    net = box(400, 560, 'Сетевой канал', [
        'NetworkMessage { Command, Data,',
        'IsSuccess, ErrorMessage }',
        'JSON, префикс длины 4 байта (LE)',
        'TCP, порт 8888'], w=600)
    srv = box(400, 930, 'Сервер PayrollServer', [
        'Server, ClientHandler (поток на соединение)',
        'CommandDispatcher',
        'AuthService, EmployeeService,',
        'TimesheetService, PayrollService,',
        'AnalyticsService, UserService'], w=600)
    db = box(1180, 930, 'MS SQL Server', [
        'PolesGU_Payroll: Employees,',
        'Positions, Departments, Timesheets,',
        'PayrollCalculations, Users, Roles'], w=430)
    xls = box(1180, 200, 'MS Excel', [
        'импорт табеля (ClosedXML)',
        'экспорт ведомостей'], w=430)
    prn = box(1180, 560, 'Печать (WPF)', [
        'FixedDocument, A4',
        'сетка 2 × 2', 'листки на языке UI'], w=430)

    arr([(400, cl['bottom']), (400, net['top'])])
    arr([(400, net['bottom']), (400, srv['top'])])
    arr([(srv['cx'] + 300, srv['cy']), (db['cx'] - 215, db['cy'])])
    arr([(1180, xls['bottom']), (1180, prn['top'])])
    arr([(1180, prn['bottom']), (1180, db['top'] - 40), (700, db['top'] - 40), (700, srv['top'])])
    arr([(cl['cx'] + 300, cl['cy'] - 40), (xls['cx'] - 215, xls['cy'] - 40)])

    img = img.crop(img.convert('L').point(lambda p: 0 if p > 248 else 255).getbbox())
    img.save(path, optimize=True)
    return path


def build_all(outdir):
    os.makedirs(outdir, exist_ok=True)
    return [auth(os.path.join(outdir, 'alg_auth.png')),
            add_employee(os.path.join(outdir, 'alg_add.png')),
            delete_employee(os.path.join(outdir, 'alg_delete.png')),
            payroll(os.path.join(outdir, 'alg_payroll.png')),
            arch(os.path.join(outdir, 'arch.png'))]


if __name__ == '__main__':
    for p in build_all('/tmp/fig'):
        print(p)
