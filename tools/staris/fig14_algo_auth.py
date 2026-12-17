# -*- coding: utf-8 -*-
"""Блок-схема алгоритма аутентификации (слайд 16 презентации).

Ввод логина и пароля → команда LOGIN по TCP → сравнение хеша на
сервере → ветвление по результату: ошибка с повтором ввода или
открытие главного окна с правами роли.
"""

import os

from umllib import Fig

OUT = os.path.join(os.path.dirname(__file__), 'fig', 'f19_auth.png')
W, H = 940, 1560


def build():
    f = Fig(W, H)
    f.title('Блок-схема алгоритма аутентификации',
            'Вход пользователя в систему')

    f.circle_state(510, 1400, 15, kind='start')
    f.rect(510, 1280, 460, 90, 'Ввод логина и пароля', size=10, name='r1')
    f.rect(510, 1120, 540, 90, 'Отправка команды LOGIN\n(TCP, формат JSON)',
           size=10, name='r2')
    f.rect(510, 960, 560, 90,
           'Сравнение хеша пароля\nна сервере (HASHBYTES)', size=10,
           name='r3')
    f.diamond(510, 780, 380, 150, 'Хеши\nсовпадают?', size=9.6, name='d1')
    f.rect(150, 560, 240, 100, 'Сообщение\nоб ошибке', size=10, name='rerr')
    f.rect(510, 560, 440, 90, 'Определение роли\nи прав доступа', size=10,
           name='r4')
    f.rect(510, 400, 560, 90, 'Открытие главного окна\nи загрузка сводки',
           size=10, name='r5')
    f.circle_state(510, 250, 15, kind='end')

    # основной поток
    f.edge([(510, 1385), (510, 1325)], head='arrow', name='e0')
    f.edge([(510, 1235), (510, 1165)], head='arrow', name='e1')
    f.edge([(510, 1075), (510, 1005)], head='arrow', name='e2')
    f.edge([(510, 915), (510, 855)], head='arrow', name='e3')
    f.edge([(510, 705), (510, 605)], head='arrow', name='e4',
           label='да', label_at=0.5, label_off=(26, 0), size=9, ha='left')
    f.edge([(510, 515), (510, 445)], head='arrow', name='e5')
    f.edge([(510, 355), (510, 266)], head='arrow', name='e6')

    # ветка «нет» и повтор ввода
    f.edge([(320, 780), (150, 780), (150, 610)], head='arrow', name='e_no',
           label='нет', label_at=0.25, label_off=(0, 24), size=9)
    f.edge([(70, 610), (70, 1280), (280, 1280)], head='arrow', name='e_retry')

    f.text(50, 60, 'При ошибке пользователь возвращается к вводу логина',
           size=8.6, italic=True, ha='left')
    f.save(OUT)
    print('сохранено:', OUT)
    return f


if __name__ == '__main__':
    build().audit()
