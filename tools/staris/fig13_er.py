# -*- coding: utf-8 -*-
"""ER-диаграмма базы данных (слайд 12 презентации).

Сущности — прямоугольники, связи — линии с кратностями 1 и *.
Полный перечень атрибутов — на слайдах логической и физической модели.
"""

import os

from umllib import Fig

OUT = os.path.join(os.path.dirname(__file__), 'fig', 'f18_er.png')
W, H = 1980, 1500


def build():
    f = Fig(W, H)
    f.title('ER-диаграмма базы данных',
            'Сущности, связи и кратности (СУБД MS SQL Server)')

    # ---- сущности ----
    f.rect(330, 1180, 380, 100, 'Positions\n(должности)', size=11,
           bold=True, name='pos')
    f.rect(330, 760, 380, 100, 'Departments\n(кафедры)', size=11,
           bold=True, name='dep')
    f.rect(990, 970, 420, 110, 'Employees\n(сотрудники)', size=12,
           bold=True, name='emp')
    f.rect(1640, 1180, 400, 100, 'Timesheets\n(табель)', size=11,
           bold=True, name='ts')
    f.rect(1640, 740, 440, 100, 'PayrollCalculations\n(начисления)',
           size=11, bold=True, name='pay')
    f.rect(760, 260, 360, 100, 'Users\n(пользователи)', size=11,
           bold=True, name='usr')
    f.rect(1310, 260, 340, 100, 'Roles\n(роли)', size=11, bold=True,
           name='rol')

    # ---- связи с кратностями ----
    # должность — один ко многим сотрудникам
    f.edge([(520, 1160), (650, 1160), (650, 1000), (780, 1000)],
           head='none', name='e_pos',
           label='занимает\nдолжность', label_at=0.5, label_off=(-102, 0),
           size=8.6)
    f.text(560, 1188, '1', size=9, weight='bold')
    f.text(762, 1030, '*', size=10, weight='bold')

    # кафедра — один ко многим сотрудникам
    f.edge([(520, 760), (650, 760), (650, 940), (780, 940)],
           head='none', name='e_dep',
           label='относится\nк кафедре', label_at=0.5, label_off=(-100, 30),
           size=8.6)
    f.text(560, 790, '1', size=9, weight='bold')
    f.text(762, 970, '*', size=10, weight='bold')

    # сотрудник — много строк табеля
    f.edge([(1200, 1000), (1320, 1000), (1320, 1180), (1440, 1180)],
           head='none', name='e_ts',
           label='отражается\nв табеле', label_at=0.5, label_off=(98, 0),
           size=8.6)
    f.text(1230, 1030, '1', size=9, weight='bold')
    f.text(1424, 1210, '*', size=10, weight='bold')

    # сотрудник — много начислений
    f.edge([(1200, 940), (1320, 940), (1320, 740), (1420, 740)],
           head='none', name='e_pay',
           label='получает\nначисления', label_at=0.5, label_off=(98, 0),
           size=8.6)
    f.text(1230, 970, '1', size=9, weight='bold')
    f.text(1404, 710, '*', size=10, weight='bold')

    # пользователь — много пользователей на одну роль
    f.edge([(940, 260), (1140, 260)], head='none', name='e_rol',
           label='имеет роль', label_at=0.5, label_off=(0, 45), size=8.6)
    f.text(958, 228, '*', size=10, weight='bold')
    f.text(1122, 228, '1', size=9, weight='bold')

    f.text(60, 60, 'Кратность: 1 — «один», * — «много» '
                   '(у одного сотрудника много строк табеля и начислений)',
           size=8.6, italic=True, ha='left')
    f.save(OUT)
    print('сохранено:', OUT)
    return f


if __name__ == '__main__':
    build().audit()
