# -*- coding: utf-8 -*-
"""Примитивы для рисования UML-схем в стиле методички (UML и Rational Rose).

Стиль взят из методички: чёрные линии на белом, без заливок и теней,
подписи шрифтом с засечками, рамки прямоугольные. У каждого элемента есть
bbox, а каждый соединитель запоминает свои отрезки, чтобы можно было
проверить, что линии не пересекаются (см. `crossings`).

Единицы координат — условные «пункты»: фигура 1500×950 пунктов печатается
шириной 16 см, поэтому 1 пункт ≈ 0,1 мм.
"""

import itertools
import math

import matplotlib

matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import (Circle, Ellipse, FancyBboxPatch, Polygon,
                                Rectangle)
from matplotlib.text import Text

SERIF = 'DejaVu Serif'
PRINT_MM = 160.0    # ширина схемы на листе, мм
FS = 0.80           # кегль на листе = size * FS (схема плотная, 16 см)
LINE = 1.15          # толщина основных линий
GREY = '#555555'


# ----------------------------------------------------------------- утилиты --
def wrap_text(s, width_chars):
    """Перенос по словам под заданную ширину в символах."""
    words = s.split()
    lines, cur = [], ''
    for w in words:
        cand = (cur + ' ' + w).strip()
        if len(cand) <= width_chars or not cur:
            cur = cand
        else:
            lines.append(cur)
            cur = w
    if cur:
        lines.append(cur)
    return lines


def seg_intersect(a, b, c, d, eps=1e-6):
    """Собственное пересечение отрезков ab и cd (касание концами не в счёт)."""
    def cross(o, p, q):
        return (p[0] - o[0]) * (q[1] - o[1]) - (p[1] - o[1]) * (q[0] - o[0])

    d1, d2 = cross(c, d, a), cross(c, d, b)
    d3, d4 = cross(a, b, c), cross(a, b, d)
    if abs(d1) < eps or abs(d2) < eps or abs(d3) < eps or abs(d4) < eps:
        return False
    return (d1 > 0) != (d2 > 0) and (d3 > 0) != (d4 > 0)


class Fig:
    """Одна схема: холст, элементы и проверка пересечений."""

    def __init__(self, width, height, dpi=200):
        self.w, self.h = width, height
        self.fig = plt.figure(figsize=(width / 100.0, height / 100.0), dpi=dpi)
        # схема печатается шириной PRINT_MM, поэтому всё, что нарисовано
        # «в пунктах», пришлось бы уменьшать. Вместо этого рисунок рисуется
        # крупно, а в save() кегли и толщины линий делятся на sx — тогда
        # размер в text() равен реальному кеглю на листе.
        self.sx = (width / 100.0) / (PRINT_MM / 25.4)
        # сколько единиц холста приходится на 1 pt на листе
        self.upp = self.w / (PRINT_MM / 25.4 * 72.0)
        self.ax = self.fig.add_axes([0, 0, 1, 1])
        self.ax.set_xlim(0, width)
        self.ax.set_ylim(0, height)
        self.ax.set_aspect('equal')
        self.ax.axis('off')
        self.edges = []      # (имя, [точки])
        self.boxes = {}      # имя -> (x0, y0, x1, y1) — для проверки линий
        self.tboxes = {}
        self.soft = {}       # ключ -> вписанная область для надписей
        # tboxes: имя -> (x0, y0, x1, y1) — рамки «своих» надписей
        self.text_items = [] # (artist, owner) — надписи и их владельцы
        self._rend = None

    # ------------------------------------------------------------ текст --
    def text(self, x, y, s, size=9, ha='center', va='center', weight='normal',
             italic=False, color='black', rotation=0, zorder=6, wrap=None,
             bbox=None, owner=None):
        """Надпись. size — кегль в пунктах на листе (схема печатается
        шириной PRINT_MM, см. __init__). owner — ключ рамки, которой эта
        надпись принадлежит (её пересечение с этой рамкой не считается
        ошибкой)."""
        if wrap:
            s = '\n'.join(wrap_text(s, wrap))
        art = self.ax.text(x, y, s, fontsize=size * FS, ha=ha, va=va,
                           fontweight=weight,
                           fontstyle='italic' if italic else 'normal',
                           color=color, rotation=rotation, zorder=zorder,
                           family=SERIF, linespacing=1.25, bbox=bbox)
        self.text_items.append((art, owner))
        return art

    def lh(self, size, k=1.30):
        """Высота строки в единицах холста для кегля size (pt на листе)."""
        return size * FS * self.upp * k

    # ------------------------------------------------- измерение текста --
    def _renderer(self):
        if self._rend is None:
            self.fig.canvas.draw()
            self._rend = self.fig.canvas.get_renderer()
        return self._rend

    def text_width(self, s, size=9, weight='normal'):
        """Ширина строки в единицах холста (по реальным метрикам шрифта)."""
        # save() увеличивает кегль в sx раз — меряем так, как будет на листе
        t = Text(0, 0, s, fontsize=size * FS * self.sx, family=SERIF,
                 fontweight=weight)
        t.set_figure(self.fig)
        bb = t.get_window_extent(renderer=self._renderer())
        px_per_unit = (self.fig.get_size_inches()[0] * self.fig.dpi) / self.w
        return bb.width / px_per_unit

    def wrap_measured(self, s, width_units, size=9, weight='normal'):
        """Перенос по словам с проверкой фактической ширины строки.
        Явные переводы строки в исходной надписи сохраняются."""
        if '\n' in s:
            out = []
            for part in s.split('\n'):
                out.extend(self.wrap_measured(part, width_units, size, weight))
            return out
        lines, cur = [], ''
        for word in s.split():
            cand = (cur + ' ' + word).strip()
            if not cur or self.text_width(cand, size, weight) <= width_units:
                cur = cand
            else:
                lines.append(cur)
                cur = word
        if cur:
            lines.append(cur)
        return lines

    def fit_label(self, label, w, h, size, weight='normal', extra=0.0,
                  min_size=5.2, pad_w=16, pad_h=10):
        """Подбор кегля и переносов: надпись обязана влезть в рамку.
        Возвращает (строки, кегль). h — высота рамки, extra — сколько
        строк занято служебным текстом (стереотип, действия)."""
        cur = size
        while True:
            lines = self.wrap_measured(label, w - pad_w, cur, weight)
            step = self.lh(cur)
            need = (len(lines) + extra) * step
            widest = max(self.text_width(ln, cur, weight) for ln in lines)
            if (need <= h - pad_h and widest <= w - pad_w) or cur <= min_size:
                return lines, cur
            cur = round(cur - 0.2, 2)

    def tw(self, s, size, k=0.176):
        """Ширина строки s кегля size в единицах холста."""
        mm = k * size * FS * len(s)
        return mm * self.w / PRINT_MM

    def chars_fit(self, w_units, size=9.0, k=0.176):
        """Сколько символов кегля size влезает в w_units по ширине листа."""
        mm = w_units * PRINT_MM / self.w
        return max(4, int(mm / (k * size * FS)))

    def title(self, s, sub=None):
        t = self.h - self.lh(13) * 0.8
        self.text(self.w / 2, t, s, size=13, weight='bold')
        if sub:
            self.text(self.w / 2, t - self.lh(13) * 0.95, sub, size=9.5,
                      italic=True, color=GREY)

    # ---------------------------------------------------------- фигуры --
    def rect(self, cx, cy, w, h, label='', size=9, sub='', dashed=False,
             fill='white', lw=LINE, bold=False, align='center', name=None,
             wrap=None, pad=8):
        x0, y0 = cx - w / 2.0, cy - h / 2.0
        self.ax.add_patch(Rectangle((x0, y0), w, h, facecolor=fill,
                                    edgecolor='black', linewidth=lw,
                                    linestyle=(0, (4, 3)) if dashed else '-',
                                    zorder=2))
        if name:
            self.boxes[name] = (x0, y0, x0 + w, y0 + h)
        if label:
            weight = 'bold' if bold else 'normal'
            if wrap:
                lines, size = wrap_text(label, wrap), size
            else:
                lines, size = self.fit_label(label, w, h, size, weight,
                                             extra=(1.0 if sub else 0.0))
            step = self.lh(size)
            total = len(lines) * step
            ty = cy + (total / 2.0) - step * 0.55
            if sub:
                ty += step * 0.45
            own = name or 'rect@%d,%d' % (cx, cy)
            if name is None:
                self.tboxes[own] = (x0, y0, x0 + w, y0 + h)
            for i, ln in enumerate(lines):
                self.text(cx, ty - i * step, ln, size=size,
                          weight='bold' if bold else 'normal', owner=own)
            if sub:
                sy = ty - len(lines) * step + step * 0.05
                self.text(cx, sy, sub, size=size - 1.6, italic=True,
                          color=GREY, owner=own)
        return (x0, y0, x0 + w, y0 + h)

    def class_box(self, cx, cy, w, header, attrs=(), ops=(), stereo='',
                  size=8.6, name=None, fill='white'):
        """Класс UML: стереотип, имя, атрибуты, операции — три секции."""
        row = self.lh(size)
        h_head = row * (2.45 if stereo else 1.40)
        h_attr = row * (len(attrs) + 1.0) if attrs else row * 0.45
        h_ops = row * (len(ops) + 1.0) if ops else row * 0.45
        h = h_head + h_attr + h_ops
        x0, y0 = cx - w / 2.0, cy - h / 2.0
        self.ax.add_patch(Rectangle((x0, y0), w, h, facecolor=fill,
                                    edgecolor='black', linewidth=LINE, zorder=3))
        y_head = y0 + h
        own = name or 'class@%d,%d' % (cx, cy)
        if name is None:
            self.tboxes[own] = (x0, y0, x0 + w, y0 + h)
        if stereo:
            self.text(cx, y_head - row * 0.62, stereo, size=size - 0.6,
                      italic=True, owner=own)
            self.text(cx, y_head - row * 1.80, header, size=size + 0.6,
                      weight='bold', owner=own)
        else:
            self.text(cx, y_head - row * 0.72, header, size=size + 0.6,
                      weight='bold', owner=own)
        self.ax.plot([x0, x0 + w], [y_head - h_head, y_head - h_head],
                     color='black', lw=LINE * 0.85, zorder=4)
        limit = w - 18
        y = y_head - h_head - row * 0.75
        for a in attrs:
            over = self.text_width(a, size) - limit
            if over > 0:
                print('  ~ строка шире рамки на %.0f ед.: %s' % (over, a))
            self.text(x0 + 9, y, a, size=size, ha='left', owner=own)
            y -= row
        y_ops = y0 + h_ops
        self.ax.plot([x0, x0 + w], [y_ops, y_ops], color='black',
                     lw=LINE * 0.85, zorder=4)
        y = y_ops - row * 0.8
        for o in ops:
            over = self.text_width(o, size) - limit
            if over > 0:
                print('  ~ строка шире рамки на %.0f ед.: %s' % (over, o))
            self.text(x0 + 9, y, o, size=size, ha='left', owner=own)
            y -= row
        if name:
            self.boxes[name] = (x0, y0, x0 + w, y0 + h)
        return (x0, y0, x0 + w, y0 + h)

    def package(self, cx, cy, w, h, header, stereo='', size=9, name=None,
                fill='white'):
        """Пакет UML: «папка» с ярлычком."""
        x0, y0 = cx - w / 2.0, cy - h / 2.0
        tab_h = self.lh(size) + 8
        tab_w = min(max(self.text_width(header, size, 'bold') + 28, 90),
                    w * 0.72)
        self.ax.add_patch(Rectangle((x0, y0), w, h, facecolor=fill,
                                    edgecolor='black', linewidth=LINE, zorder=3))
        self.ax.add_patch(Rectangle((x0, y0 + h - tab_h), tab_w, tab_h,
                                    facecolor='white', edgecolor='black',
                                    linewidth=LINE, zorder=4))
        own = name or 'pkg@%d,%d' % (cx, cy)
        self.tboxes[own] = (x0, y0, x0 + w, y0 + h + 2)
        self.text(x0 + tab_w / 2, y0 + h - tab_h / 2, header, size=size,
                  weight='bold', owner=own)
        if stereo:
            self.text(x0 + w / 2, y0 + h - tab_h - 16, stereo, size=size - 1.4,
                      italic=True, color=GREY, owner=own)
        if name:
            self.boxes[name] = (x0, y0, x0 + w, y0 + h)
        return (x0, y0, x0 + w, y0 + h)

    def component(self, cx, cy, w, h, name, stereo='', sub='', size=9,
                  name_key=None, fill='white'):
        """Компонент UML: прямоугольник со значком компонента слева."""
        x0, y0 = cx - w / 2.0, cy - h / 2.0
        self.ax.add_patch(Rectangle((x0, y0), w, h, facecolor=fill,
                                    edgecolor='black', linewidth=LINE, zorder=3))
        ix, iy = x0 + 20, y0 + h / 2.0
        self.ax.add_patch(Rectangle((ix - 12, iy - 9), 24, 18, facecolor='white',
                                    edgecolor='black', linewidth=LINE * 0.9,
                                    zorder=4))
        self.ax.add_patch(Rectangle((ix - 17, iy - 3), 10, 6, facecolor='white',
                                    edgecolor='black', linewidth=LINE * 0.9,
                                    zorder=5))
        row = self.lh(size)
        tx = x0 + 46
        # имя не должно выходить за правую границу компонента
        avail = w - 46 - 18
        while self.text_width(name, size, 'bold') > avail and size > 5.0:
            size = round(size - 0.2, 2)
        own = name_key or 'comp@%d,%d' % (cx, cy)
        if name_key is None:
            self.tboxes[own] = (x0, y0, x0 + w, y0 + h)
        if stereo:
            self.text(tx, iy, name, size=size, ha='left', weight='bold',
                      owner=own)
            self.text(tx, iy + row * 0.95, stereo, size=size - 1.4,
                      italic=True, owner=own)
        else:
            self.text(tx, iy, name, size=size, ha='left', weight='bold',
                      owner=own)
        if sub:
            self.text(tx, iy - row * 0.85, sub, size=size - 1.4, color=GREY,
                      owner=own)
        if name_key:
            self.boxes[name_key] = (x0, y0, x0 + w, y0 + h)
        return (x0, y0, x0 + w, y0 + h)

    def node(self, cx, cy, w, h, name, stereo='', keys=(), size=9,
             name_key=None):
        """Узел развёртывания: объёмный блок + список артефактов.

        Объём рисуется тремя видимыми рёбрами (верхнее, правое и два
        коротких «отвода» внутрь): средняя линия верхней грани не рисуется,
        иначе она перечёркивает имя узла.
        """
        x0, y0 = cx - w / 2.0, cy - h / 2.0
        x1, y1 = x0 + w, y0 + h
        dx, dy = 12, 10
        # «отводы» от углов к задней грани
        self.ax.plot([x0, x0 + dx], [y1, y1 + dy], color='black', lw=LINE,
                     zorder=2)
        self.ax.plot([x1, x1 + dx], [y0, y0 + dy], color='black', lw=LINE,
                     zorder=2)
        self.ax.plot([x1, x1 + dx], [y1, y1 + dy], color='black', lw=LINE,
                     zorder=2)
        # задние рёбра объёма
        self.ax.plot([x0 + dx, x1 + dx], [y1 + dy, y1 + dy], color='black',
                     lw=LINE, zorder=2)
        self.ax.plot([x1 + dx, x1 + dx], [y0 + dy, y1 + dy], color='black',
                     lw=LINE, zorder=2)
        # передняя грань
        self.ax.add_patch(Rectangle((x0, y0), w, h, facecolor='white',
                                    edgecolor='black', linewidth=LINE,
                                    zorder=3))
        own = name_key or 'node@%d,%d' % (cx, cy)
        self.tboxes[own] = (x0, y0, x1, y1)
        row = self.lh(size)
        if stereo:
            self.text(cx, y1 - row * 0.75, stereo, size=size - 1.4,
                      italic=True, color=GREY, owner=own)
            self.text(cx, y1 - row * 1.85, name, size=size, weight='bold',
                      owner=own)
            y = y1 - row * 3.1
        else:
            self.text(cx, y1 - row * 0.9, name, size=size, weight='bold',
                      owner=own)
            y = y1 - row * 2.2
        for k in keys:
            self.ax.add_patch(Rectangle((x0 + 16, y - row * 0.62), w - 32,
                                        row * 1.24, facecolor='white',
                                        edgecolor='black',
                                        linewidth=LINE * 0.9, zorder=4))
            self.text(cx, y, k, size=size - 1.6, owner=own)
            y -= row * 1.75
        if name_key:
            self.boxes[name_key] = (x0, y0, x1 + dx, y1 + dy)
        return (x0, y0, x1, y1)

    def actor(self, cx, cy, label, size=9, name=None, scale=1.0):
        """Действующее лицо: фигурка и подпись под ней.

        Тело рисуется чёрными линиями, а голова — окружностью с белой
        заливкой поверх шеи: иначе вертикальная линия туловища проходит
        сквозь голову (как «палка в голове» на схеме).
        """
        s = scale
        # туловище, руки, ноги — до головы, чтобы заливка её перекрыла
        self.ax.plot([cx, cx], [cy + 26 * s, cy + 2 * s], color='black',
                     lw=LINE, zorder=4)
        self.ax.plot([cx - 17 * s, cx + 17 * s], [cy + 22 * s, cy + 22 * s],
                     color='black', lw=LINE, zorder=4)
        self.ax.plot([cx, cx - 13 * s], [cy + 2 * s, cy - 20 * s],
                     color='black', lw=LINE, zorder=4)
        self.ax.plot([cx, cx + 13 * s], [cy + 2 * s, cy - 20 * s],
                     color='black', lw=LINE, zorder=4)
        # голова выше всех остальных элементов фигурки
        self.ax.add_patch(Circle((cx, cy + 30 * s), 9.5 * s, facecolor='white',
                                 edgecolor='black', linewidth=LINE, zorder=6))
        lines = self.wrap_measured(label, 128 * s, size, 'bold')
        own = name or 'actor@%d,%d' % (cx, cy)
        step = self.lh(size) * 0.95
        top = cy - 34 * s
        bot = top - (len(lines) - 1) * step - step * 0.6
        self.tboxes[own + '#label'] = (cx - 68 * s, bot, cx + 68 * s,
                                       top + step * 0.6)
        for i, ln in enumerate(lines):
            self.text(cx, top - i * step, ln, size=size, weight='bold',
                      owner=own + '#label')
        if name:
            self.boxes[name] = (cx - 22 * s, cy - 46 * s, cx + 22 * s,
                                cy + 42 * s)
        return self.boxes.get(name)

    def ellipse(self, cx, cy, w, h, label, size=8.6, name=None, wrap=None):
        self.ax.add_patch(Ellipse((cx, cy), w, h, facecolor='white',
                                  edgecolor='black', linewidth=LINE, zorder=3))
        if wrap:
            lines = wrap_text(label, wrap)
        else:
            # в эллипс вписывается прямоугольник ~0.70 ширины и 0.62 высоты
            lines, size = self.fit_label(label, w * 0.80, h * 0.68, size,
                                         pad_w=26, pad_h=2)
        lines = [ln.replace('{абстрактный}', '{абстр.}') for ln in lines]
        step = self.lh(size)
        total = len(lines) * step
        own = name or 'ellipse@%d,%d' % (cx, cy)
        if name is None:
            self.tboxes[own] = (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2)
        for i, ln in enumerate(lines):
            self.text(cx, cy + total / 2 - step * 0.55 - i * step, ln,
                      size=size, owner=own)
        if name:
            # в проверках участвует вписанный прямоугольник, а не габарит:
            # подпись у вершины эллипса не должна считаться наложением
            self.boxes[name] = (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2)
            self.soft[name] = (cx - w * 0.40, cy - h * 0.34,
                               cx + w * 0.40, cy + h * 0.34)
        return self.boxes.get(name)

    def circle_state(self, cx, cy, r, kind='start'):
        if kind == 'start':
            self.ax.add_patch(Circle((cx, cy), r, facecolor='black',
                                     edgecolor='black', zorder=4))
        else:
            self.ax.add_patch(Circle((cx, cy), r, facecolor='white',
                                     edgecolor='black', zorder=4))
            self.ax.add_patch(Circle((cx, cy), r * 0.55, facecolor='black',
                                     edgecolor='black', zorder=5))

    def state(self, cx, cy, w, h, name, actions=(), size=9, name_key=None):
        x0, y0 = cx - w / 2.0, cy - h / 2.0
        self.ax.add_patch(FancyBboxPatch((x0, y0), w, h,
                                         boxstyle='round,pad=0,rounding_size=10',
                                         facecolor='white', edgecolor='black',
                                         linewidth=LINE, zorder=3))
        lines, size = self.fit_label(name, w, h, size, 'bold',
                                     extra=len(actions) * 0.85, pad_h=14)
        step = self.lh(size)
        step2 = self.lh(size - 1.6)
        total = len(lines) * step + len(actions) * step2
        y = cy + total / 2 - step * 0.55
        own = name_key or 'state@%d,%d' % (cx, cy)
        if name_key is None:
            self.tboxes[own] = (x0, y0, x0 + w, y0 + h)
        for ln in lines:
            self.text(cx, y, ln, size=size, weight='bold', owner=own)
            y -= step
        for a in actions:
            self.text(cx, y, a, size=size - 1.6, owner=own)
            y -= step2
        if name_key:
            self.boxes[name_key] = (x0, y0, x0 + w, y0 + h)
        return (x0, y0, x0 + w, y0 + h)

    def diamond(self, cx, cy, w, h, label='', size=8.6, name=None):
        self.ax.add_patch(Polygon([[cx, cy + h / 2], [cx + w / 2, cy],
                                   [cx, cy - h / 2], [cx - w / 2, cy]],
                                  closed=True, facecolor='white',
                                  edgecolor='black', linewidth=LINE, zorder=3))
        if label:
            lines, size = self.fit_label(label, w * 0.80, h * 0.62, size,
                                         pad_w=8, pad_h=0)
            step = self.lh(size)
            top = cy + (len(lines) - 1) * step / 2
            own = name or 'diamond@%d,%d' % (cx, cy)
            if name is None:
                self.tboxes[own] = (cx - w / 2, cy - h / 2,
                                    cx + w / 2, cy + h / 2)
            else:
                self.soft[name] = (cx - w * 0.40, cy - h * 0.34,
                                   cx + w * 0.40, cy + h * 0.34)
            for i, ln in enumerate(lines):
                self.text(cx, top - i * step, ln, size=size, owner=own)
        if name:
            self.boxes[name] = (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2)
        return self.boxes.get(name)

    def bar(self, cx, cy, w, h=7, horizontal=True):
        """Полоса синхронизации (fork/join)."""
        self.ax.add_patch(Rectangle((cx - w / 2, cy - h / 2), w, h,
                                    facecolor='black', edgecolor='black',
                                    zorder=4))

    # ------------------------------------------------------ соединители --
    def edge(self, pts, head='arrow', tail='none', dashed=False, label=None,
             label_at=0.5, label_off=(0, 7), lw=LINE, name='', size=8.4,
             color='black', ha='center'):
        """Ломаная с наконечником. Точки уже заданы — маршрут ортогональный."""
        xs = [p[0] for p in pts]
        ys = [p[1] for p in pts]
        style = (0, (5, 3)) if dashed else '-'
        self.ax.plot(xs, ys, color=color, lw=lw, linestyle=style,
                     solid_capstyle='butt', zorder=5)
        self.edges.append((name or f'e{len(self.edges)}', list(pts)))
        if head != 'none':
            self._head(pts[-2], pts[-1], head, color=color, lw=lw)
        if tail != 'none':
            self._head(pts[1], pts[0], tail, color=color, lw=lw)
        if label:
            idx = max(1, min(len(pts) - 1, int(round(label_at * (len(pts) - 1)))))
            p0, p1 = pts[idx - 1], pts[idx]
            mx, my = (p0[0] + p1[0]) / 2.0, (p0[1] + p1[1]) / 2.0
            self.text(mx + label_off[0], my + label_off[1], label, size=size,
                      ha=ha, owner='edge:' + (name or ''), zorder=7)
        return pts

    def _head(self, p0, p1, kind, color='black', lw=LINE):
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        ln = math.hypot(dx, dy) or 1.0
        ux, uy = dx / ln, dy / ln
        px, py = -uy, ux
        if kind in ('arrow', 'open'):
            L, W = 11, 4.5
            self.ax.add_patch(Polygon(
                [[p1[0], p1[1]],
                 [p1[0] - ux * L + px * W, p1[1] - uy * L + py * W],
                 [p1[0] - ux * L - px * W, p1[1] - uy * L - py * W]],
                closed=True, facecolor='black' if kind == 'arrow' else 'white',
                edgecolor=color, linewidth=lw, zorder=6))
        elif kind == 'triangle':
            L, W = 15, 7.5
            self.ax.add_patch(Polygon(
                [[p1[0], p1[1]],
                 [p1[0] - ux * L + px * W, p1[1] - uy * L + py * W],
                 [p1[0] - ux * L - px * W, p1[1] - uy * L - py * W]],
                closed=True, facecolor='white', edgecolor=color,
                linewidth=lw, zorder=6))
        elif kind == 'diamond':
            L, W = 8, 5
            bx, by = p1[0] - ux * L, p1[1] - uy * L
            self.ax.add_patch(Polygon(
                [[p1[0], p1[1]], [bx + px * W, by + py * W],
                 [p1[0] - ux * 2 * L, p1[1] - uy * 2 * L],
                 [bx - px * W, by - py * W]],
                closed=True, facecolor='black', edgecolor=color, zorder=6))

    # ------------------------------------------------- рамки надписей --
    def _text_bbox(self, art):
        """Рамка надписи в единицах холста."""
        bb = art.get_window_extent(renderer=self._renderer())
        px_per_unit = (self.fig.get_size_inches()[0] * self.fig.dpi) / self.w
        x0 = bb.x0 / px_per_unit
        x1 = bb.x1 / px_per_unit
        y0 = bb.y0 / px_per_unit
        y1 = bb.y1 / px_per_unit
        return (x0, y0, x1, y1)

    @staticmethod
    def _seg_hits_rect(a, b, r, pad=1.0):
        """Отрезок заходит внутрь прямоугольника r (не только касается)."""
        x0, y0, x1, y1 = r[0] + pad, r[1] + pad, r[2] - pad, r[3] - pad
        if x1 <= x0 or y1 <= y0:
            return False
        # отрезок целиком сбоку — не задевает
        if max(a[0], b[0]) <= x0 or min(a[0], b[0]) >= x1:
            return False
        if max(a[1], b[1]) <= y0 or min(a[1], b[1]) >= y1:
            return False
        # вертикальный/горизонтальный отрезок — проверяем попадание
        if abs(a[0] - b[0]) < 1e-9:
            return x0 < a[0] < x1 and min(a[1], b[1]) < y1 and max(a[1], b[1]) > y0
        if abs(a[1] - b[1]) < 1e-9:
            return y0 < a[1] < y1 and min(a[0], b[0]) < x1 and max(a[0], b[0]) > x0
        return True

    @staticmethod
    def _rects_overlap(r1, r2, pad=1.0):
        return (min(r1[2], r2[2]) - max(r1[0], r2[0]) > pad and
                min(r1[3], r2[3]) - max(r1[1], r2[1]) > pad)

    def text_collisions(self, verbose=True):
        """Надписи, которые попадают на линии или внутрь чужих блоков.

        Своя рамка (владелец надписи) и подпись на белой плашке не
        считаются: плашка сама закрывает линию.
        """
        segs = []
        for name, pts in self.edges:
            for a, b in zip(pts, pts[1:]):
                if abs(a[0] - b[0]) < 1e-9 and abs(a[1] - b[1]) < 1e-9:
                    continue
                segs.append((name, a, b))
        on_line, in_box, overlap = [], [], []
        boxes = list(self.boxes.items()) + list(self.tboxes.items())
        for art, owner in self.text_items:
            if not (art.get_text() or '').strip():
                continue
            tb = self._text_bbox(art)
            if art.get_bbox_patch() is not None:
                continue          # подпись на белой плашке — линия закрыта
            for name, a, b in segs:
                if self._seg_hits_rect(a, b, tb):
                    on_line.append((art.get_text(), name))
                    break
            for key, r in boxes:
                if key == owner or (key or '').split('#')[0] == \
                        (owner or '').split('#')[0]:
                    continue
                if self._rects_overlap(tb, self.soft.get(key, r)):
                    in_box.append((art.get_text(), key))
                    break
        items = [(a, owner) for a, owner in self.text_items
                 if (a.get_text() or '').strip() and
                 a.get_bbox_patch() is None and
                 not (owner or '').startswith('edge:')]
        for i in range(len(items)):
            for j in range(i + 1, len(items)):
                r1 = self._text_bbox(items[i][0])
                r2 = self._text_bbox(items[j][0])
                if self._rects_overlap(r1, r2):
                    overlap.append((items[i][0].get_text(),
                                    items[j][0].get_text()))
        if verbose and on_line:
            print('  ! надпись на линии:')
            for t in on_line:
                print('    %r  ×  линия %s' % t)
        if verbose and in_box:
            print('  ! надпись внутри чужого блока:')
            for t in in_box:
                print('    %r  ×  блок %s' % t)
        if verbose and overlap:
            print('  ! надписи накладываются друг на друга:')
            for t in overlap:
                print('    %r  ×  %r' % t)
        return on_line + in_box + overlap

    def audit(self, verbose=True):
        """Полная проверка схемы: линии, блоки, надписи."""
        res = self.crossings(verbose=verbose)
        res += self.text_collisions(verbose=verbose)
        return res

    # -------------------------------------------------------- проверки --
    def crossings(self, verbose=True):
        """Пересечения между разными соединителями (касания концами — норма)."""
        found = []
        segs = []
        for name, pts in self.edges:
            for a, b in zip(pts, pts[1:]):
                if abs(a[0] - b[0]) < 1e-9 and abs(a[1] - b[1]) < 1e-9:
                    continue
                segs.append((name, a, b))
        for (n1, a1, b1), (n2, a2, b2) in itertools.combinations(segs, 2):
            if n1 == n2:
                continue
            if seg_intersect(a1, b1, a2, b2):
                found.append((n1, n2, a1, b1))
        # отрезок, проходящий сквозь чужой прямоугольник
        through = []
        for name, a, b in segs:
            for key, (x0, y0, x1, y1) in self.boxes.items():
                if key == name:
                    continue
                if self._inside_mid(a, b, x0, y0, x1, y1):
                    through.append((name, key))
        if verbose and found:
            print('  ! пересечения соединителей:')
            for f in found:
                print('    ', f[0], '×', f[1], 'в', f[2])
        if verbose and through:
            print('  ! линия проходит сквозь блок:')
            for t in through:
                print('    ', t[0], '->', t[1])
        return found + through

    @staticmethod
    def _inside_mid(a, b, x0, y0, x1, y1, pad=2):
        mx, my = (a[0] + b[0]) / 2.0, (a[1] + b[1]) / 2.0
        return x0 + pad < mx < x1 - pad and y0 + pad < my < y1 - pad

    def save(self, path):
        """Сохранение: кегли и толщины линий уменьшаются до размеров листа."""
        scale = self.sx
        for art in self.ax.get_children():
            if isinstance(art, Text):
                art.set_fontsize(art.get_fontsize() * scale)
            get_lw = getattr(art, 'get_linewidth', None)
            set_lw = getattr(art, 'set_linewidth', None)
            if callable(get_lw) and callable(set_lw):
                lw = get_lw()
                if isinstance(lw, (int, float)):
                    set_lw(lw * scale)
                else:
                    set_lw([v * scale for v in lw])
        self.fig.savefig(path, dpi=self.fig.dpi, facecolor='white')
        # рендер кешируем до закрытия фигуры: иначе audit() после save()
        # не сможет измерить надписи
        if self._rend is None:
            try:
                self.fig.canvas.draw()
                self._rend = self.fig.canvas.get_renderer()
            except Exception:
                self._rend = None
        plt.close(self.fig)
        return path


# ------------------------------------------------------- помощники путей ----
def route_hv(p0, p1, mid=None):
    """Ортогональный маршрут: гориз-верт-гориз (Z-образный)."""
    mx = mid if mid is not None else (p0[0] + p1[0]) / 2.0
    return [p0, (mx, p0[1]), (mx, p1[1]), p1]


def route_vh(p0, p1, mid=None):
    """Ортогональный маршрут: верт-гориз-верт."""
    my = mid if mid is not None else (p0[1] + p1[1]) / 2.0
    return [p0, (p0[0], my), (p1[0], my), p1]


def route_l(p0, p1, corner='h'):
    """Один изгиб: сначала по горизонтали или по вертикали."""
    if corner == 'h':
        return [p0, (p1[0], p0[1]), p1]
    return [p0, (p0[0], p1[1]), p1]


def anchor(box, side, offset=0.0):
    """Точка на стороне прямоугольника: side in l,r,t,b."""
    x0, y0, x1, y1 = box
    cx, cy = (x0 + x1) / 2.0, (y0 + y1) / 2.0
    if side == 'l':
        return (x0, cy + offset)
    if side == 'r':
        return (x1, cy + offset)
    if side == 't':
        return (cx + offset, y1)
    return (cx + offset, y0)
