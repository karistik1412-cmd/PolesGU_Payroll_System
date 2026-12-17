# -*- coding: utf-8 -*-
"""Диаграммы деятельности (методичка, упр. 2 — «диаграммы деятельности,
не менее двух»).

Две схемы:
  • расчёт заработной платы (ветвление по этапу выплаты, дорожки ролей);
  • ведение табеля и импорт из Excel (обработка исключительной ситуации).
"""

import os

from umllib import Fig

HERE = os.path.dirname(__file__)


def activity_payroll():
    f = Fig(1120, 1400)
    f.title('Диаграмма деятельности: расчёт заработной платы',
            'Вариант использования «Расчёт заработной платы»')

    cx, lx, rx = 560, 260, 880
    f.circle_state(cx, 1300, 12, 'start')
    f.edge([(cx, 1288), (cx, 1246)], name='s1')

    steps = [
        (1210, 'Выбор месяца, года и этапа выплаты\n(1-я или 2-я половина)'),
        (1110, 'Загрузка сотрудников, табелей\nи налоговых льгот из БД'),
        (1010, 'Объединение основной ставки\nи внутреннего совместительства'),
        (910, 'Выбор стратегии расчёта оклада:\nпо дням или по часам'),
    ]
    for y, label in steps:
        f.rect(cx, y, 640, 66, label, size=9)
    for i in range(len(steps) - 1):
        f.edge([(cx, steps[i][0] - 33), (cx, steps[i + 1][0] + 33)],
               name='st%d' % i)

    f.edge([(cx, 877), (cx, 846)], name='st_end')
    f.diamond(cx, 800, 380, 96, 'Этап выплаты?', size=9, name='dec')
    f.edge([(cx - 190, 800), (lx, 800), (lx, 736)], head='arrow', name='br1',
           label='[1-я половина]', label_off=(-48, 14))
    f.edge([(cx + 190, 800), (rx, 800), (rx, 736)], head='arrow', name='br2',
           label='[2-я половина]', label_off=(52, 14))

    f.rect(lx, 700, 400, 70, 'Аванс 50 % плановой\nчистой выплаты', size=9)
    f.rect(rx, 700, 420, 70, 'Оклад, надбавка и пособия\nза отработанное время',
           size=9)

    f.rect(lx, 570, 400, 70, 'Налоги не начисляются:\nвыплата в середине месяца',
           size=8.8)
    f.rect(rx, 570, 420, 70, 'Удержания: подоходный 13 %,\nФСЗН 1 %, профсоюз 1 %',
           size=8.8)
    f.edge([(lx, 665), (lx, 605)], name='e1')
    f.edge([(rx, 665), (rx, 605)], name='e2')

    f.rect(rx, 440, 420, 56, 'Сумма к выплате', size=9)
    f.edge([(rx, 535), (rx, 468)], name='e3')

    # слияние веток: обе ветви опускаются до общей горизонтали, дальше —
    # одна стрелка в блок сохранения (на горизонтали наконечника нет)
    f.edge([(lx, 535), (lx, 380)], head='none', name='e4')
    f.edge([(rx, 412), (rx, 380)], head='none', name='e5')
    f.edge([(lx, 380), (rx, 380)], head='none', name='merge_h')
    f.edge([(cx, 380), (cx, 344)], head='arrow', name='merge_v')

    f.rect(cx, 315, 640, 58, 'Сохранение ведомости\nв MS SQL Server', size=9)
    f.circle_state(cx, 190, 14, 'end')
    f.edge([(cx, 286), (cx, 206)], name='e6')
    f.text(cx, 105, 'Ветка «1-я половина» налогов не начисляет: в середине '
                    'месяца выплачивается аванс', size=8.6, italic=True)
    f.save(os.path.join(HERE, 'fig', 'f02_activity_payroll.png'))
    return f


def activity_timesheet():
    f = Fig(1240, 1560)
    f.title('Диаграмма деятельности: ведение табеля',
            'Вариант использования «Ведение табеля рабочего времени»')

    cx, lx, rx = 560, 260, 900
    f.circle_state(cx, 1370, 12, 'start')
    f.edge([(cx, 1358), (cx, 1339)], name='s1')

    f.rect(cx, 1310, 620, 56, 'Табельщик выбирает месяц и год', size=9)
    f.rect(cx, 1205, 620, 56, 'Клиент запрашивает табель:\nкоманда GET_TIMESHEETS',
           size=9)
    f.rect(cx, 1110, 620, 56, 'Сервер загружает сотрудников\nкафедры и часы из БД',
           size=9)
    f.edge([(cx, 1282), (cx, 1233)], name='s2')
    f.edge([(cx, 1177), (cx, 1138)], name='s3')
    f.edge([(cx, 1082), (cx, 1060)], name='s4')

    f.diamond(cx, 1010, 400, 100, 'Способ ввода?', size=9, name='inp')
    f.edge([(360, 1010), (lx, 1010), (lx, 940)], head='arrow', name='b1',
           label='[вручную]', label_off=(-60, 20))
    f.edge([(760, 1010), (rx, 1010), (rx, 940)], head='arrow', name='b2',
           label='[из файла .xlsx]', label_off=(64, 20))

    f.rect(lx, 900, 400, 70, 'Ввод дней и часов\nв таблицу на экране', size=9,
           name='manual')
    f.rect(rx, 900, 420, 76, 'Импорт листа Excel\n(библиотека ClosedXML)',
           size=9, name='import')

    f.diamond(rx, 760, 380, 130, 'Структура\nстолбцов\nсовпадает?', size=8.4,
              name='struct')
    f.edge([(rx, 862), (rx, 825)], name='c1')

    # ошибка импорта: отдельная терминальная ветка, табель не сохраняется
    f.rect(940, 600, 300, 60, 'Сообщение об ошибке:\nимпорт отменён', size=8.4,
           name='err')
    f.edge([(rx, 695), (rx, 630)], head='arrow', name='c2',
           label='[нет]', label_off=(46, 0))
    f.circle_state(940, 440, 14, 'end')
    f.edge([(940, 570), (940, 454)], name='c7')

    # успешное сохранение табеля
    f.rect(480, 580, 520, 58, 'Сохранение табеля:\nкоманда SAVE_TIMESHEETS',
           size=9, name='save')
    f.edge([(710, 760), (600, 760), (600, 609)], head='arrow', name='c4',
           label='[да]', label_off=(0, 18))
    # ручной ввод входит в тот же блок сохранения; на горизонтали слияния
    # наконечник не рисуется — стрелка одна, в блок сохранения
    f.edge([(lx, 865), (lx, 660), (600, 660)], head='none', name='c3')
    f.edge([(600, 660), (600, 609)], head='arrow', name='c3v')

    f.rect(480, 480, 520, 56, 'Сервер обновляет строки\nв MS SQL Server', size=9,
           name='db')
    f.edge([(480, 551), (480, 508)], name='c5')

    f.circle_state(480, 380, 14, 'end')
    f.edge([(480, 452), (480, 394)], name='c6')
    f.text(cx, 190, 'Ошибочный файл не сохраняется: импорт отменяется целиком, '
                    'данные в базе не меняются', size=8.6, italic=True)
    f.save(os.path.join(HERE, 'fig', 'f03_activity_timesheet.png'))
    return f


if __name__ == '__main__':
    activity_payroll().audit()
    activity_timesheet().audit()
    print('готово')
