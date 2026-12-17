# -*- coding: utf-8 -*-
"""Диаграммы последовательности (упражнение 2 методички).

Требования методички (рис. 2-5, 10):
  • объекты в нотации «объект : Класс» (этап «Соотнесение объектов
    с классами»);
  • сообщения пронумерованы по порядку и соответствуют операциям классов;
  • линии жизни с полосами активности;
  • рефлексивное сообщение (Message to Self);
  • возвраты значений — пунктиром.

Две схемы: вход в систему и расчёт заработной платы.
"""

import os

import matplotlib.patches as mpatches

from umllib import Fig

HERE = os.path.dirname(__file__)

HEAD_W, HEAD_H = 240, 74


def lifeline(f, x, top, label, cls, bottom):
    """Заголовок объекта и пунктирная линия жизни."""
    f.rect(x, top, HEAD_W, HEAD_H, '', name=None)
    size = 8.4
    while f.text_width(label, size, 'bold') > HEAD_W - 18 and size > 6.0:
        size = round(size - 0.2, 2)
    f.text(x, top, label, size=size, weight='bold')
    f.text(x, top + HEAD_H / 2 + 14, cls, size=7.4, italic=True)
    f.ax.plot([x, x], [bottom, top - HEAD_H / 2 - 6], color='black', lw=0.9,
              linestyle=(0, (5, 4)), zorder=2)


def activation(f, x, y0, y1, w=14):
    f.ax.add_patch(mpatches.Rectangle((x - w / 2, min(y0, y1)), w,
                                      abs(y1 - y0), facecolor='white',
                                      edgecolor='black', linewidth=1.0,
                                      zorder=4))


def msg(f, x0, x1, y, text, dashed=False, above=True, size=7.6):
    """Сообщение и подпись над (или под) линией."""
    f.edge([(x0, y), (x1, y)], head='arrow', dashed=dashed, name=f'm{y}')
    # подпись обязана уместиться в промежуток между линиями жизни
    gap = abs(x1 - x0) - 16
    s = size
    while f.text_width(text, s) > gap and s > 5.6:
        s = round(s - 0.2, 2)
    f.text((x0 + x1) / 2, y + (18 if above else -18), text, size=s)


def build_login():
    f = Fig(1560, 1130)
    f.title('Диаграмма последовательности: вход в систему',
            'Вариант использования «Аутентификация»')

    xs = [160, 500, 830, 1150, 1415]
    top, bottom = 950, 250
    lifeline(f, xs[0], top, 'Пользователь', '', bottom)
    f.ax.plot([xs[0], xs[0]], [bottom, top - HEAD_H / 2 - 6], color='black',
              lw=0.9, linestyle=(0, (5, 4)), zorder=2)
    lifeline(f, xs[1], top, ': LoginWindow', '<<Граница>>', bottom)
    lifeline(f, xs[2], top, ': MainWindow', '<<Граница>>', bottom)
    lifeline(f, xs[3], top, ': ServerConnection', '<<Управление>>', bottom)
    lifeline(f, xs[4], top, ': UserService', '<<Управление>>', bottom)

    activation(f, xs[1], 850, 370)
    activation(f, xs[3], 780, 440)
    activation(f, xs[4], 700, 520)

    msg(f, xs[0], xs[1], 850, '1: ввести логин и пароль')
    msg(f, xs[1], xs[3], 780, '2: Login(login, password)')
    msg(f, xs[3], xs[4], 700, '3: LOGIN (TCP/JSON)')
    f.edge([(xs[4], 645), (xs[4] + 62, 645), (xs[4] + 62, 612),
            (xs[4] + 8, 612)], head='arrow', name='self4')
    f.text(xs[4] - 26, 620, '4: CheckPassword(hash)', size=7.0, ha='right')
    f.edge([(xs[4], 520), (xs[3], 520)], head='arrow', dashed=True,
           name='m520')
    f.text(xs[3] + 12, 546, '5: Response (role)', size=7.0, ha='left')
    msg(f, xs[3], xs[1], 470, '6: роль пользователя', dashed=True)
    msg(f, xs[1], xs[2], 410, '7: Open(role)', dashed=True)
    msg(f, xs[2], xs[3], 350, '8: GET_DASHBOARD', dashed=True)
    msg(f, xs[3], xs[4], 290, '9: сводка по фонду оплаты', dashed=True)

    f.text(120, 180, 'Если проверка не прошла, выполняется ShowError(msg), '
                     'окно входа остаётся открытым',
           size=7.8, italic=True, ha='left')
    f.text(120, 140, 'Пунктир — возврат значений и ответы сервера; номера '
                     'сообщений соответствуют вызовам операций классов',
           size=7.8, italic=True, ha='left')
    f.save(os.path.join(HERE, 'fig', 'f05_sequence_login.png'))
    return f


def build_payroll():
    f = Fig(1560, 1180)
    f.title('Диаграмма последовательности: расчёт заработной платы',
            'Вариант использования «Расчёт заработной платы»')

    xs = [160, 500, 830, 1150, 1415]
    top, bottom = 1000, 230
    lifeline(f, xs[0], top, 'Бухгалтер', '', bottom)
    f.ax.plot([xs[0], xs[0]], [bottom, top - HEAD_H / 2 - 6], color='black',
              lw=0.9, linestyle=(0, (5, 4)), zorder=2)
    lifeline(f, xs[1], top, ': MainWindow', '<<Граница>>', bottom)
    lifeline(f, xs[2], top, ': ServerConnection', '<<Управление>>', bottom)
    lifeline(f, xs[3], top, ': TcpServer', '<<Управление>>', bottom)
    lifeline(f, xs[4], top, ': PayrollService', '<<Управление>>', bottom)

    activation(f, xs[1], 900, 330)
    activation(f, xs[2], 840, 370)
    activation(f, xs[3], 780, 620)
    activation(f, xs[4], 700, 520)

    msg(f, xs[0], xs[1], 900, '1: выбрать месяц, год, этап')
    msg(f, xs[1], xs[2], 840, '2: CalculatePayroll(month, year, half)')
    msg(f, xs[2], xs[3], 780, '3: CALCULATE_PAYROLL')
    msg(f, xs[3], xs[4], 720, '4: Calculate(month, year, half)')

    # рефлексивное сообщение и повтор по каждому сотруднику
    f.edge([(xs[4], 560), (xs[4] + 62, 560), (xs[4] + 62, 528),
            (xs[4] + 8, 528)], head='arrow', name='self5')
    f.text(xs[4] - 130, 566, '5: загрузить табели', size=7.0)

    f.text(182, 660, 'loop: по каждому', size=6.8, italic=True, ha='left')
    f.text(182, 636, 'сотруднику', size=6.8, italic=True, ha='left')
    f.text(182, 610, '6: ставка +', size=6.8, ha='left')
    f.text(182, 586, 'совместительство', size=6.8, ha='left')
    f.text(182, 560, '7: CalculateBaseSalary()', size=6.8, ha='left')
    f.text(182, 534, '8: налоги, сумма', size=6.8, ha='left')

    msg(f, xs[4], xs[3], 460, '9: DataTable с ведомостью', dashed=True)
    msg(f, xs[3], xs[2], 400, '10: JSON-ответ', dashed=True)
    msg(f, xs[2], xs[1], 340, '11: отобразить таблицу', dashed=True)

    msg(f, xs[1], xs[2], 300, '12: SavePayroll(rows)')
    msg(f, xs[2], xs[3], 240, '13: SAVE_PAYROLL')

    f.text(120, 150, 'Пунктиром показаны возвраты значений и ответы сервера',
           size=7.8, italic=True, ha='left')
    f.save(os.path.join(HERE, 'fig', 'f06_sequence_payroll.png'))
    return f


if __name__ == '__main__':
    for builder in (build_login, build_payroll):
        fig = builder()
        bad = fig.audit()
        print(builder.__name__, '— замечаний:', len(bad))
        for b in bad:
            print('   ', b)
    print('готово')
