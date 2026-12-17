# -*- coding: utf-8 -*-
"""Диаграмма вариантов использования с идентификаторами ВИ-1…ВИ-12.

Рецензент просил подписать каждый вариант номером прямо на диаграмме,
поэтому овалы подписаны «ВИ-N. Название», а актёры подписаны снизу.
"""
import math
import os

from PIL import Image, ImageDraw, ImageFont

FONT = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
FONT_B = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
LINE = (30, 30, 30)
FS = 21


class UseCase:
    def __init__(self, w, h):
        self.img = Image.new('RGB', (w, h), 'white')
        self.d = ImageDraw.Draw(self.img)
        self.f = ImageFont.truetype(FONT, FS)
        self.fb = ImageFont.truetype(FONT_B, FS + 1)
        self.w, self.h = w, h

    # -------------------------------------------------------------- текст --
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

    # ------------------------------------------------------------- фигуры --
    def actor(self, cx, cy, name):
        d = self.d
        d.ellipse([cx - 17, cy - 52, cx + 17, cy - 18], outline=LINE, width=3)
        d.line([(cx, cy - 18), (cx, cy + 22)], fill=LINE, width=3)
        d.line([(cx - 26, cy - 6), (cx + 26, cy - 6)], fill=LINE, width=3)
        d.line([(cx, cy + 22), (cx - 20, cy + 62)], fill=LINE, width=3)
        d.line([(cx, cy + 22), (cx + 20, cy + 62)], fill=LINE, width=3)
        lines = self.wrap(name, 190)
        y = cy + 70
        for ln in lines:
            tw = d.textlength(ln, font=self.fb)
            d.text((cx - tw / 2, y), ln, font=self.fb, fill=(0, 0, 0))
            y += FS + 6

    def usecase(self, cx, cy, text, w=330):
        d = self.d
        lines = self.wrap(text, w * 0.72)
        h = (FS + 8) * len(lines) + 40
        d.ellipse([cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2], outline=LINE, width=3)
        hh = (FS + 8) * len(lines)
        y = cy - hh / 2 + 3
        for ln in lines:
            tw = d.textlength(ln, font=self.f)
            d.text((cx - tw / 2, y), ln, font=self.f, fill=(0, 0, 0))
            y += FS + 8
        return dict(cx=cx, cy=cy, w=w, h=h, left=cx - w / 2, right=cx + w / 2,
                    top=cy - h / 2, bottom=cy + h / 2)

    def link(self, a, b, label=None):
        """Ломаная от актёра к варианту использования с подписью у варианта."""
        d = self.d
        pts = [(a['x'], a['y']), (b['left'] - 4, b['cy'])]
        d.line(pts, fill=LINE, width=2)
        if label:
            tw = d.textlength(label, font=self.f)
            d.rectangle([b['left'] - tw - 22, b['cy'] - 22, b['left'] - 6, b['cy'] + 2], fill='white')
            d.text((b['left'] - tw - 14, b['cy'] - 19), label, font=self.f, fill=(0, 0, 0))

    def save(self, path):
        bbox = self.img.convert('L').point(lambda p: 0 if p > 245 else 255).getbbox()
        if bbox:
            pad = 30
            self.img = self.img.crop((max(0, bbox[0] - pad), max(0, bbox[1] - pad),
                                      min(self.w, bbox[2] + pad), min(self.h, bbox[3] + pad)))
        self.img.save(path, optimize=True)
        return path


def use_cases(path):
    u = UseCase(2080, 1580)
    d = u.d

    d.rectangle([380, 70, 1740, 1380], outline=LINE, width=3)
    title = 'Система начисления заработной платы ПолесГУ'
    tw = d.textlength(title, font=u.fb)
    d.text((1060 - tw / 2, 90), title, font=u.fb, fill=(0, 0, 0))

    u.actor(170, 700, 'Бухгалтер')
    u.actor(170, 1345, 'Администратор')
    u.actor(1980, 520, 'Экономист')

    book = ['ВИ-1. Вход в систему',
            'ВИ-3. Просмотр списка сотрудников',
            'ВИ-4. Приём сотрудника на работу',
            'ВИ-5. Редактирование карточки',
            'ВИ-7. Ведение табеля',
            'ВИ-8. Импорт табеля из Excel',
            'ВИ-9. Ввод удержания за месяц',
            'ВИ-6. Расчёт заработной платы',
            'ВИ-10. Сохранение расчёта',
            'ВИ-12. Формирование документов']
    nodes = {}
    step = 104
    for i, t in enumerate(book):
        nodes[t.split('.')[0]] = u.usecase(650, 200 + i * step, t, w=380)

    nodes['ВИ-11'] = u.usecase(1470, 380, 'ВИ-11. Анализ фонда оплаты труда', w=400)
    nodes['ВИ-14'] = u.usecase(1470, 560, 'ВИ-14. Печать листа с графиками', w=400)
    nodes['ВИ-15'] = u.usecase(1470, 740, 'ВИ-15. Просмотр структуры фонда', w=400)
    nodes['ВИ-2'] = u.usecase(1060, 1300, 'ВИ-2. Выход и смена пользователя', w=380)
    nodes['ВИ-13'] = u.usecase(1520, 1300, 'ВИ-13. Ведение учётных записей', w=370)

    # бухгалтер: линии идут только левее овалов, поэтому не пересекают их
    for key in ('ВИ-1', 'ВИ-3', 'ВИ-4', 'ВИ-5', 'ВИ-7', 'ВИ-8', 'ВИ-9', 'ВИ-6',
                'ВИ-10', 'ВИ-12'):
        n = nodes[key]
        d.line([(205, 690), (440, 690), (440, n['cy']), (n['left'] - 3, n['cy'])],
               fill=LINE, width=2)

    # администратор: горизонтальная линия под колонкой овалов
    d.line([(205, 1335), (330, 1335), (330, 1300), (nodes['ВИ-2']['left'] - 3, 1300)],
           fill=LINE, width=2)
    d.line([(nodes['ВИ-2']['right'], 1300), (nodes['ВИ-13']['left'] - 3, 1300)],
           fill=LINE, width=2)

    # экономист
    for key in ('ВИ-11', 'ВИ-14', 'ВИ-15'):
        n = nodes[key]
        d.line([(1940, 510), (1820, 510), (1820, n['cy']), (n['right'] + 3, n['cy'])],
               fill=LINE, width=2)

    note = ('ВИ-1, ВИ-3…ВИ-10, ВИ-12 — бухгалтер; ВИ-2, ВИ-13 — администратор; '
            'ВИ-11, ВИ-14, ВИ-15 — экономист')
    nw = d.textlength(note, font=u.f)
    d.text((1060 - nw / 2, 1460), note, font=u.f, fill=(70, 70, 70))
    return u.save(path)


def build_all(outdir):
    os.makedirs(outdir, exist_ok=True)
    return [use_cases(os.path.join(outdir, 'usecase.png'))]


if __name__ == '__main__':
    for p in build_all('/tmp/fig3'):
        print(p)
