# -*- coding: utf-8 -*-
"""Диаграммы кооперации (упражнение 2 методички).

Требования методички (рис. 6):
  • объекты с именем класса («объект : Класс») и связями (Object Link);
  • сообщения подписаны номерами с операциями классов: «1: Create()»,
    «2: Open()», «3: Save()»;
  • рефлексивное сообщение объекту (Message to Self).

Две схемы: ведение табеля с импортом из Excel; аналитика и печать.
Подписи сообщений ставятся на белых плашках, чтобы линия связи их не
перечёркивала; все линии — ортогональные, коридоры проверены crossings().
"""

import os

from umllib import Fig

HERE = os.path.dirname(__file__)

WHITE = dict(boxstyle='square,pad=0.12', facecolor='white',
             edgecolor='none')


def obj(f, cx, cy, label, stereo, key, w=300, h=76):
    """Объект диаграммы кооперации: имя : Класс, стереотип под рамкой."""
    f.rect(cx, cy, w, h, label, size=8.2, bold=True, name=key)
    if stereo:
        f.text(cx, cy - h / 2 - 20, stereo, size=7.2, italic=True)


def msg(f, x, y, text, size=7.2, ha='center'):
    f.text(x, y, text, size=size, ha=ha, bbox=WHITE)


def build_timesheet():
    f = Fig(1800, 800)
    f.title('Диаграмма кооперации: ведение табеля',
            'Импорт из Excel и сохранение в базу данных')

    obj(f, 150, 480, 'Табельщик', '', 'actor', w=200)
    obj(f, 560, 480, ': MainWindow', '<<Граница>>', 'main', w=320)
    obj(f, 1010, 480, ': ServerConnection', '<<Управление>>', 'conn', w=330)
    obj(f, 1470, 480, ': TimesheetService', '<<Управление>>', 'tsvc', w=330)
    obj(f, 560, 210, ': ExcelTimesheetService', '<<Управление>>', 'excel',
        w=380)
    obj(f, 1470, 210, ': DbConnection', '<<Управление>>', 'db', w=300)

    # 1: загрузка табеля из главного окна
    f.edge([(250, 480), (400, 480)], head='open', name='l1')
    msg(f, 325, 542, '1: Load()')
    # 2: импорт листа Excel
    f.edge([(675, 442), (675, 248)], head='open', name='l2')
    msg(f, 693, 350, '2: ImportXlsx(path)', ha='left')
    # 3: сохранение через сетевое соединение
    f.edge([(720, 480), (845, 480)], head='open', name='l3')
    msg(f, 782, 542, '3: Save()')
    # 4: пакетное сохранение строк
    f.edge([(1175, 480), (1305, 480)], head='open', name='l4')
    msg(f, 1240, 542, '4: SaveBatch()')
    # 5: запись в базу
    f.edge([(1585, 442), (1585, 248)], head='open', name='l5')
    msg(f, 1600, 350, '5: Execute(sql)', ha='left')
    # 6: рефлексивное сообщение — петля справа от объекта: сервис фиксирует
    # транзакцию сам, стрелка возвращается в правую грань того же объекта
    f.edge([(1636, 462), (1720, 462), (1720, 500), (1638, 500)],
           head='open', name='self')
    msg(f, 1676, 540, '6: Commit()')

    f.text(90, 90, 'Сообщение 2 — импорт листа Excel, сообщение 6 — '
                   'рефлексивное: сервис сохраняет табель сам',
           size=7.8, italic=True, ha='left')
    f.save(os.path.join(HERE, 'fig', 'f07_collab_timesheet.png'))
    return f


def build_analytics():
    """Аналитика и печать: три ряда объектов, ортогональные коридоры."""
    f = Fig(1800, 900)
    f.title('Диаграмма кооперации: аналитика и печать',
            'Построение графиков и вывод отчёта на A4')

    obj(f, 175, 700, 'Главный бухгалтер', '', 'actor', w=280)
    obj(f, 580, 700, ': MainWindow', '<<Граница>>', 'main', w=300)
    obj(f, 1240, 700, ': Charts', '<<Граница>>', 'charts', w=280)
    obj(f, 880, 400, ': ServerConnection', '<<Управление>>', 'conn', w=330)
    obj(f, 1540, 400, ': PrintDocument', '<<Управление>>', 'print', w=340)
    obj(f, 880, 170, ': DashboardService', '<<Управление>>', 'dash', w=360)

    # 1: открытие окна аналитики
    f.edge([(315, 700), (430, 700)], head='open', name='l1')
    msg(f, 372, 762, '1: Open()')
    # 2: запрос аналитики — вниз от главного окна и вправо к серверу
    f.edge([(725, 662), (725, 530), (880, 530), (880, 438)],
           head='open', name='l2')
    msg(f, 742, 552, '2: GetAnalytics(month)', ha='left')
    # 3: агрегирование данных по сотрудникам
    f.edge([(1030, 362), (1030, 208)], head='open', name='l3')
    msg(f, 1048, 285, '3: Aggregate(month)', ha='left')
    # 4: передача данных графикам
    f.edge([(730, 700), (1100, 700)], head='open', name='l4')
    msg(f, 915, 762, '4: Draw(charts)')
    # 5: печать отчёта: графики передают документ на печать
    f.edge([(1380, 700), (1470, 700), (1470, 438)], head='open', name='l5')
    msg(f, 1484, 660, '5: Print()', ha='left')

    f.text(90, 60, 'Сообщение 4 передаёт данные графикам, сообщение 5 — '
                   'вывод отчёта на печать (A4, портретная)',
           size=7.8, italic=True, ha='left')
    f.save(os.path.join(HERE, 'fig', 'f08_collab_analytics.png'))
    return f


if __name__ == '__main__':
    for builder in (build_timesheet, build_analytics):
        fig = builder()
        bad = fig.audit()
        print(builder.__name__, '— пересечений:', len(bad))
        for b in bad:
            print('   ', b)
    print('готово')
