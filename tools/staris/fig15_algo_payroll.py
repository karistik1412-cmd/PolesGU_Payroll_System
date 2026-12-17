# -*- coding: utf-8 -*-
"""Блок-схема алгоритма расчёта заработной платы (слайд 16 презентации).

Чтение табеля → оклад, надбавка, больничный/отпуск → налоги и взносы →
ветвление по этапу выплаты (аванс / остаток) → ведомость и печать.
"""

import os

from umllib import Fig

OUT = os.path.join(os.path.dirname(__file__), 'fig', 'f20_algo_payroll.png')
W, H = 1150, 1900
CX = 575


def build():
    f = Fig(W, H)
    f.title('Блок-схема алгоритма расчёта заработной платы',
            'Начисление, удержания и формирование ведомости')

    # ---- основная колонка ----
    f.circle_state(CX, 1780, 15, kind='start')
    f.rect(CX, 1670, 560, 90, 'Чтение табеля:\nдни, часы, больничные',
           size=10, name='r1')
    f.rect(CX, 1540, 600, 100,
           'Оклад = 300 × коэффициент\n× ставка × отработано / норма',
           size=10, name='r2')
    f.rect(CX, 1410, 520, 90, 'Надбавка = оклад\n× процент за стаж',
           size=10, name='r3')
    f.rect(CX, 1280, 560, 90, 'Больничный и отпуск:\nдни × дневная ставка',
           size=10, name='r4')
    f.rect(CX, 1150, 560, 90, 'НДФЛ = (начислено − вычет)\n× 13 %',
           size=10, name='r5')
    f.rect(CX, 1020, 500, 90, 'ФСЗН и профсоюз:\nпо 1 % с начислений',
           size=10, name='r6')
    f.diamond(CX, 860, 400, 160, 'Этап выплаты:\nаванс?', size=9.6,
              name='d1')
    f.rect(935, 685, 380, 90, 'Аванс = 50 %\nплановой выплаты', size=10,
           name='ryes')
    f.rect(215, 685, 360, 90, 'Сумма к выплате =\nначислено − удержания',
           size=10, name='rno')
    f.rect(CX, 500, 520, 90, 'Формирование\nплатёжной ведомости', size=10,
           name='r7')
    f.rect(CX, 370, 520, 90, 'Печать ведомости\nи графиков (A4)', size=10,
           name='r8')
    f.circle_state(CX, 260, 15, kind='end')

    # ---- основной поток ----
    f.edge([(CX, 1765), (CX, 1715)], head='arrow', name='e0')
    f.edge([(CX, 1625), (CX, 1590)], head='arrow', name='e1')
    f.edge([(CX, 1490), (CX, 1455)], head='arrow', name='e2')
    f.edge([(CX, 1365), (CX, 1325)], head='arrow', name='e3')
    f.edge([(CX, 1235), (CX, 1195)], head='arrow', name='e4')
    f.edge([(CX, 1105), (CX, 1065)], head='arrow', name='e5')
    f.edge([(CX, 975), (CX, 940)], head='arrow', name='e6')

    # ---- ветвление по этапу выплаты ----
    f.edge([(775, 860), (935, 860), (935, 730)], head='arrow', name='e_yes',
           label='да', label_at=0.25, label_off=(0, 26), size=9)
    f.edge([(375, 860), (215, 860), (215, 730)], head='arrow', name='e_no',
           label='нет', label_at=0.25, label_off=(0, 26), size=9)
    f.edge([(935, 640), (935, 580), (CX, 580)], head='none', name='j_yes')
    f.edge([(215, 640), (215, 580), (CX, 580)], head='none', name='j_no')
    f.edge([(CX, 580), (CX, 545)], head='arrow', name='e7')

    # ---- завершение ----
    f.edge([(CX, 455), (CX, 415)], head='arrow', name='e8')
    f.edge([(CX, 325), (CX, 275)], head='arrow', name='e9')

    f.text(50, 60, 'Базовая ставка, проценты и вычеты приведены '
                   'на слайде расчётных формул',
           size=8.6, italic=True, ha='left')
    f.save(OUT)
    print('сохранено:', OUT)
    return f


if __name__ == '__main__':
    build().audit()
