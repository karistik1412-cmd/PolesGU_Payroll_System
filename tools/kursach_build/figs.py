# -*- coding: utf-8 -*-
"""Рисунки, которых не было в исходном файле: ER-модель под фактическую
структуру базы данных и схема алгоритма импорта табеля из Excel."""
import math
import os

from PIL import Image, ImageDraw, ImageFont

FONT = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
FONT_B = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
LINE = (25, 25, 25)
FS = 22
FS_T = 24


class Er:
    """Простая ER-диаграмма: прямоугольник с шапкой и списком атрибутов."""

    def __init__(self, w, h):
        self.img = Image.new('RGB', (w, h), 'white')
        self.d = ImageDraw.Draw(self.img)
        self.f = ImageFont.truetype(FONT, FS)
        self.fb = ImageFont.truetype(FONT_B, FS_T)
        self.boxes = {}

    def entity(self, key, cx, cy, title, rows, w=430):
        h = 62 + (FS + 12) * len(rows)
        d = self.d
        d.rectangle([cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2], outline=LINE, width=3)
        d.line([(cx - w / 2, cy - h / 2 + 54), (cx + w / 2, cy - h / 2 + 54)], fill=LINE, width=3)
        tw = d.textlength(title, font=self.fb)
        d.text((cx - tw / 2, cy - h / 2 + 13), title, font=self.fb, fill=(0, 0, 0))
        y = cy - h / 2 + 64
        for label, mark in rows:
            txt = label if not mark else '%s  %s' % (mark, label)
            d.text((cx - w / 2 + 16, y), txt, font=self.f, fill=(0, 0, 0))
            y += FS + 12
        self.boxes[key] = dict(cx=cx, cy=cy, w=w, h=h,
                               left=cx - w / 2, right=cx + w / 2,
                               top=cy - h / 2, bottom=cy + h / 2)
        return self.boxes[key]

    def _arrow(self, x1, y1, x2, y2, label=None):
        d = self.d
        d.line([(x1, y1), (x2, y2)], fill=LINE, width=2)
        a = math.atan2(y2 - y1, x2 - x1)
        L, wd = 16, 7
        d.polygon([(x2, y2),
                   (x2 - L * math.cos(a) + wd * math.sin(a), y2 - L * math.sin(a) - wd * math.cos(a)),
                   (x2 - L * math.cos(a) - wd * math.sin(a), y2 - L * math.sin(a) + wd * math.cos(a))],
                  fill=LINE)
        if label:
            mx, my = (x1 + x2) / 2, (y1 + y2) / 2
            tw = d.textlength(label, font=self.f)
            d.rectangle([mx - tw / 2 - 7, my - 16, mx + tw / 2 + 7, my + 16], fill='white')
            d.text((mx - tw / 2, my - 13), label, font=self.f, fill=(0, 0, 0))

    def link(self, a, b, label='1 : M', side='top'):
        """Ортогональная связь между сущностями: линия не проходит по блокам."""
        A, B = self.boxes[a], self.boxes[b]
        d = self.d
        if side == 'top':
            self._arrow(A['cx'], A['top'], B['cx'], B['bottom'] + 2, label)
        elif side == 'bottom':
            self._arrow(A['cx'], A['bottom'], B['cx'], B['top'] - 2, label)
        elif side == 'left':
            midx = (A['left'] + B['right']) / 2
            d.line([(A['left'], A['cy']), (midx, A['cy']), (midx, B['cy'])], fill=LINE, width=2)
            self._arrow(midx, B['cy'], B['right'] - 2, B['cy'])
            tw = d.textlength(label, font=self.f)
            d.rectangle([midx - tw / 2 - 7, A['cy'] - 32, midx + tw / 2 + 7, A['cy']], fill='white')
            d.text((midx - tw / 2, A['cy'] - 29), label, font=self.f, fill=(0, 0, 0))
        elif side == 'right':
            midx = (A['right'] + B['left']) / 2
            d.line([(A['right'], A['cy']), (midx, A['cy']), (midx, B['cy'])], fill=LINE, width=2)
            self._arrow(midx, B['cy'], B['left'] + 2, B['cy'])
            tw = d.textlength(label, font=self.f)
            d.rectangle([midx - tw / 2 - 7, A['cy'] - 32, midx + tw / 2 + 7, A['cy']], fill='white')
            d.text((midx - tw / 2, A['cy'] - 29), label, font=self.f, fill=(0, 0, 0))

    def save(self, path):
        bbox = self.img.convert('L').point(lambda p: 0 if p > 248 else 255).getbbox()
        if bbox:
            pad = 26
            self.img = self.img.crop((max(0, bbox[0] - pad), max(0, bbox[1] - pad),
                                      min(self.img.width, bbox[2] + pad),
                                      min(self.img.height, bbox[3] + pad)))
        self.img.save(path, optimize=True)
        return path


def er_model(path):
    """Инфологическая модель: 7 сущностей фактической базы данных."""
    e = Er(1990, 1990)

    e.entity('Employees', 950, 940, 'Employees', [
        ('EmployeeID', 'PK'), ('FullName', ''), ('HireDate', ''), ('ExperienceYears', ''),
        ('Rate', ''), ('EmploymentType', ''), ('BenefitCategory', ''), ('ChildrenBenefit', ''),
        ('PositionID', 'FK'), ('DepartmentID', 'FK'), ('UserID', 'FK'),
    ], w=440)

    e.entity('Departments', 250, 700, 'Departments', [
        ('DepartmentID', 'PK'), ('DepartmentName', ''), ('DepartmentType', ''),
        ('Abbreviation', ''),
    ])
    e.entity('Positions', 1700, 700, 'Positions', [
        ('PositionID', 'PK'), ('PositionName', ''), ('TariffRank', ''),
        ('Coefficient', ''), ('Category', ''),
    ])
    e.entity('Users', 250, 1250, 'Users', [
        ('UserID', 'PK'), ('Login', ''), ('PasswordHash', ''), ('RoleID', 'FK'),
    ])
    e.entity('Timesheets', 950, 260, 'Timesheets', [
        ('TimesheetID', 'PK'), ('EmployeeID', 'FK'), ('Month', ''), ('Year', ''),
        ('DaysWorked / NormDays', ''), ('HoursWorked / NormHours', ''),
        ('SickDays / VacationDays', ''), ('PenaltyAmount', ''),
    ], w=470)
    e.entity('PayrollCalculations', 950, 1690, 'PayrollCalculations', [
        ('PayrollID', 'PK'), ('EmployeeID', 'FK'), ('Month', ''),
        ('BaseSalary / Bonus', ''), ('SickVacationPay', ''), ('PenaltyAmount', ''),
        ('TaxDeduction / TaxAmount', ''), ('FszenAmount / UnionAmount', ''),
        ('AdvanceAmount / NetSalary', ''),
    ], w=490)
    e.entity('Roles', 250, 1720, 'Roles', [
        ('RoleID', 'PK'), ('RoleName', ''),
    ], w=320)

    e.link('Employees', 'Departments', 'M : 1')
    e.link('Employees', 'Positions', 'M : 1')
    e.link('Employees', 'Users', '1 : 1', side='left')
    e.link('Employees', 'Timesheets', '1 : M', side='top')
    e.link('Employees', 'PayrollCalculations', '1 : M', side='bottom')
    e.link('Users', 'Roles', 'M : 1', side='bottom')
    return e.save(path)


# ------------------------------------------------- схема алгоритма импорта --
class Flow:
    def __init__(self, w, h):
        self.img = Image.new('RGB', (w, h), 'white')
        self.d = ImageDraw.Draw(self.img)
        self.f = ImageFont.truetype(FONT, 26)
        self.w, self.h = w, h
        self.nodes = []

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

    def add(self, kind, text, cx=900, w=600, top=None, gap=86):
        if top is None:
            top = (self.nodes[-1]['bottom'] + gap) if self.nodes else 60
        if kind == 'dec':
            lines = self.wrap(text, w * 0.58)
            h = ((26 + 9) * len(lines) + 34) * 1.5
        elif kind == 'term':
            w = min(w, 340)
            lines = self.wrap(text, w - 70)
            h = (26 + 9) * len(lines) + 44
        else:
            lines = self.wrap(text, w - 90)
            h = (26 + 9) * len(lines) + 40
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
        hh = (26 + 9) * len(lines)
        y = cy - hh / 2 + 4
        for ln in lines:
            tw = self.d.textlength(ln, font=self.f)
            self.d.text((cx - tw / 2, y), ln, font=self.f, fill=(0, 0, 0))
            y += 26 + 9
        n = dict(kind=kind, cx=cx, cy=cy, w=w, h=h, top=top, bottom=top + h,
                 left=cx - w / 2, right=cx + w / 2)
        self.nodes.append(n)
        return n

    def arrow(self, pts, label=None, lpos=None):
        self.d.line([tuple(p) for p in pts], fill=LINE, width=3, joint='curve')
        (x1, y1), (x2, y2) = pts[-2], pts[-1]
        a = math.atan2(y2 - y1, x2 - x1)
        L, wd = 22, 9
        self.d.polygon([(x2, y2),
                        (x2 - L * math.cos(a) + wd * math.sin(a), y2 - L * math.sin(a) - wd * math.cos(a)),
                        (x2 - L * math.cos(a) - wd * math.sin(a), y2 - L * math.sin(a) + wd * math.cos(a))],
                       fill=LINE)
        if label:
            mx, my = lpos if lpos else ((x1 + x2) / 2, (y1 + y2) / 2)
            tw = self.d.textlength(label, font=self.f)
            self.d.rectangle([mx - tw / 2 - 8, my - 18, mx + tw / 2 + 8, my + 18], fill='white')
            self.d.text((mx - tw / 2, my - 14), label, font=self.f, fill=(0, 0, 0))

    def down(self, a, b, label=None):
        self.arrow([(a['cx'], a['bottom']), (b['cx'], b['top'])],
                   label, lpos=(a['cx'] + 50, (a['bottom'] + b['top']) / 2))

    def side(self, a, text, label='нет', w=460, side='right'):
        """Ветвь «нет»: блок справа или слева от проверки."""
        if side == 'right':
            left = a['right'] + 130
            node = self.add('proc', text, cx=left + w / 2, w=w, top=a['cy'] - 40, gap=0)
            self.arrow([(a['right'], a['cy']), (node['left'], a['cy'])],
                       label, lpos=((a['right'] + node['left']) / 2, a['cy'] - 28))
        else:
            left = a['left'] - 130 - w
            node = self.add('proc', text, cx=left + w / 2, w=w, top=a['cy'] - 40, gap=0)
            self.arrow([(a['left'], a['cy']), (node['right'], a['cy'])],
                       label, lpos=((a['left'] + node['right']) / 2, a['cy'] - 28))
        return node

    def back(self, node, first, side='right'):
        """Возврат от ветви «нет» к первому блоку (обход снаружи)."""
        if side == 'right':
            lane = node['right'] + 80
            self.arrow([(node['right'], node['cy']), (lane, node['cy']), (lane, first['cy']),
                        (first['right'] - 2, first['cy'])])
        else:
            lane = node['left'] - 80
            self.arrow([(node['left'], node['cy']), (lane, node['cy']), (lane, first['cy']),
                        (first['left'] + 2, first['cy'])])

    def save(self, path):
        bbox = self.img.convert('L').point(lambda p: 0 if p > 248 else 255).getbbox()
        if bbox:
            pad = 28
            self.img = self.img.crop((max(0, bbox[0] - pad), max(0, bbox[1] - pad),
                                      min(self.w, bbox[2] + pad), min(self.h, bbox[3] + pad)))
        self.img.save(path, optimize=True)
        return path


def import_flow(path):
    """Схема импорта табеля из Excel."""
    f = Flow(2150, 2500)
    a = f.add('term', 'Начало')
    b = f.add('proc', 'Выбор периода и нажатие «Импорт из Excel»', gap=64)
    c = f.add('dec', 'Файл выбран и существует?', gap=70)
    d = f.add('proc', 'Открытие книги ClosedXML\n(доступ на чтение, даже если файл открыт)', gap=74)
    e = f.add('dec', 'Есть лист «Карточка»\n(индивидуальный план)?', gap=70)
    g = f.add('proc', 'Поиск листа по названию месяца,\nзатем разбор строк табеля', gap=80)
    h = f.add('dec', 'Найдена строка заголовков\n(ФИО, дни, часы)?', gap=70)
    i = f.add('proc', 'Чтение дней, часов, «Б» и «О»\nпо каждому сотруднику', gap=80)
    j = f.add('proc', 'Сопоставление ФИО со справочником\n(без различия регистра и пробелов)', gap=80)
    k = f.add('proc', 'Заполнение таблицы табеля\nи вывод предупреждений о ненайденных', gap=80)
    m = f.add('term', 'Конец', gap=60)

    for x, y, lab in [(a, b, None), (b, c, None), (c, d, 'да'), (d, e, None),
                      (e, g, 'нет'), (g, h, None), (h, i, 'да'), (i, j, None),
                      (j, k, None), (k, m, None)]:
        f.down(x, y, lab)

    # ветви ошибок — слева, возврат по внешней левой линии к первому блоку
    n1 = f.side(c, 'Сообщение «Файл табеля\nне найден»', w=420, side='left')
    n2 = f.side(h, 'Сообщение «Не удалось\nраспознать структуру»', w=430, side='left')
    f.back(n1, b, side='left')
    f.back(n2, b, side='left')

    # ветвь «Карточка» — разбор индивидуального плана, справа
    card = f.add('proc', 'Разбор «Карточки» индивидуального плана:\nчасы по дисциплинам и видам занятий',
                 w=560, cx=e['cx'] + e['w'] / 2 + 430, top=e['cy'] - 60, gap=0)
    f.arrow([(e['right'], e['cy']), (card['left'], card['cy'])], 'да',
            lpos=((e['right'] + card['left']) / 2, e['cy'] - 28))
    f.arrow([(card['cx'], card['bottom']), (card['cx'], i['cy']), (i['right'], i['cy'])])
    return f.save(path)


def build_all(outdir):
    os.makedirs(outdir, exist_ok=True)
    return [er_model(os.path.join(outdir, 'er_model.png')),
            import_flow(os.path.join(outdir, 'alg_import.png'))]


if __name__ == '__main__':
    for p in build_all('/tmp/fig2'):
        print(p)
