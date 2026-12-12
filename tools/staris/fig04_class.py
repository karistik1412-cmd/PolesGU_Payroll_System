# -*- coding: utf-8 -*-
"""Диаграмма классов (упражнения 3-5 методички).

Методичка требует (упр. 3, 4, 5, рис. 7-11):
  • разбиение классов по пакетам Boundaries (границы), Control
    (управление) и Entities (сущности);
  • стереотипы <<Граница>>, <<Управление>>, <<Сущность>> у классов;
  • атрибуты (имя: Тип) и операции (имя(параметр: Тип): Тип) — упр. 4;
  • ассоциации с кратностями (0..1, 1, 1..*) и агрегацию — упр. 5.

Три горизонтальные полосы-пакета: сверху границы (экраны), посередине
управление (сервисы), снизу сущности (таблицы БД). Связи идут сверху вниз
по свободным вертикальным коридорам.
"""

import os

import matplotlib.patches as mpatches

from umllib import Fig

OUT = os.path.join(os.path.dirname(__file__), 'fig', 'f04_class.png')


def frame(f, x0, y0, x1, y1, header, row=46):
    """Рамка пакета; имя пакета — над верхней границей, чтобы его не
    перечёркивали вертикальные связи между классами."""
    f.ax.add_patch(mpatches.Rectangle((x0, y0), x1 - x0, y1 - y0,
                                      facecolor='none', edgecolor='black',
                                      linewidth=1.1, linestyle='-', zorder=1))
    pad = 14
    ty = y1 + row * 0.02 + (row * 0.62) / 2
    hw = f.text_width(header, 9.0, 'bold') + pad * 2
    f.ax.add_patch(mpatches.Rectangle((x0, ty - row * 0.36),
                                      hw, row * 0.72,
                                      facecolor='white', edgecolor='black',
                                      linewidth=1.0, zorder=6))
    f.text(x0 + pad, ty, header, size=9.0, ha='left', weight='bold',
           zorder=7)


def build():
    f = Fig(1640, 1800)
    f.title('Диаграмма классов: пакеты Boundaries, Control, Entities',
            'Стереотипы, атрибуты с типами и кратности ассоциаций')

    Y1, Y2, Y3 = 1430, 1030, 660

    # ---------------- границы (экраны клиента) ----------------
    b1 = f.class_box(305, Y1, 440, 'LoginWindow',
                     attrs=['- _connection: ServerConnection'],
                     ops=['+ Login(): bool',
                          '+ ShowError(msg: string): void'],
                     stereo='<<Граница>>', name='login')
    b2 = f.class_box(780, Y1, 430, 'MainWindow',
                     attrs=['- _role: string', '- _charts: Chart[4]'],
                     ops=['+ LoadDashboard(): void',
                          '+ CalculatePayroll(): void',
                          '+ PrintCharts(): void'],
                     stereo='<<Граница>>', name='main')
    b3 = f.class_box(1260, Y1, 430, 'TimesheetView',
                     attrs=['- _month: int', '- _year: int'],
                     ops=['+ LoadTimesheets(): void',
                          '+ ImportXlsx(path: string): bool'],
                     stereo='<<Граница>>', name='tsview')

    # ---------------- управление (серверные сервисы) ----------------
    c1 = f.class_box(305, Y2, 440, 'ServerConnection',
                     attrs=['- _host: string', '- _port: int'],
                     ops=['+ SendAsync(cmd): Response'],
                     stereo='<<Управление>>', name='client')
    c2 = f.class_box(780, Y2, 430, 'PayrollService',
                     attrs=['- _strategy: IPayrollStrategy'],
                     ops=['+ Calculate(month, year): void',
                          '+ SavePayroll(rows): bool'],
                     stereo='<<Управление>>', name='payroll')
    c3 = f.class_box(1260, Y2, 430, 'TimesheetService',
                     attrs=['- _db: DbConnection'],
                     ops=['+ GetTimesheets(month, year)',
                          '+ SaveBatch(items: List): bool'],
                     stereo='<<Управление>>', name='tsvc')

    # ---------------- сущности (таблицы базы данных) ----------------
    e1 = f.class_box(245, Y3, 320, 'Employee',
                     attrs=['+ Id: int', '+ FullName: string',
                            '+ BaseSalary: decimal',
                            '+ IsPartTime: bool'],
                     ops=['+ GetRate(): decimal'],
                     stereo='<<Сущность>>', name='emp')
    e2 = f.class_box(650, Y3, 330, 'TimesheetEntry',
                     attrs=['+ Id: int', '+ EmployeeId: int',
                            '+ Month: int', '+ WorkedDays: int',
                            '+ SickDays: int'],
                     ops=['+ Validate(): bool'],
                     stereo='<<Сущность>>', name='tse')
    e3 = f.class_box(1060, Y3, 350, 'PayrollRecord',
                     attrs=['+ Id: int', '+ EmployeeId: int',
                            '+ HalfMode: int', '+ GrossAmount: decimal',
                            '+ NetPay: decimal'],
                     ops=['+ ApplyTaxBenefit(sum)'],
                     stereo='<<Сущность>>', name='prec')
    e4 = f.class_box(1450, Y3, 240, 'Role',
                     attrs=['+ Id: int', '+ Name: string'],
                     stereo='<<Сущность>>', name='role')

    # ---------------- рамки пакетов (по фактическим bbox) ----------------
    def band(boxes, header, pad_top=34):
        y0 = min(b[1] for b in boxes) - 34
        y1 = max(b[3] for b in boxes) + pad_top
        frame(f, 96, y0, 1520, y1, header)
        return y0, y1

    band([b1, b2, b3], 'Boundaries — границы системы (экраны клиента)')
    band([c1, c2, c3], 'Control — управление (серверные сервисы)')
    band([e1, e2, e3, e4], 'Entities — сущности (таблицы базы данных)')

    # ---------------- связи между полосами ----------------
    # границы → управление (однонаправленная ассоциация, кратность 1)
    f.edge([(390, b1[1]), (390, c1[3])], head='arrow', name='a1',
           label='1', label_off=(-22, 0))
    f.edge([(870, b2[1]), (870, c2[3])], head='arrow', name='a2',
           label='1', label_off=(-22, 0))
    f.edge([(1350, b3[1]), (1350, c3[3])], head='arrow', name='a3',
           label='1', label_off=(-22, 0))

    # управление → сущности
    f.edge([(700, c2[1]), (700, e2[3])], head='arrow', name='b1')
    f.edge([(1240, c3[1]), (1240, e3[3])], head='arrow', name='b2')
    f.edge([(900, c2[1]), (900, 905), (1100, 905), (1100, e3[3])],
           head='arrow', name='b3')
    # кратности — у входа стрелок в классы, внутри полосы Entities
    f.text(724, e2[3] + 14, '1..*', size=8.4, ha='left')
    f.text(1264, e3[3] + 14, '1..*', size=8.4, ha='left')
    f.text(1124, e3[3] + 14, '1..*', size=8.4, ha='left')

    # сущности между собой (агрегация и ассоциация)
    f.edge([(405, Y3), (485, Y3)], head='diamond', name='c1',
           label='1', label_off=(0, 30))
    f.edge([(815, Y3), (885, Y3)], head='diamond', name='c2',
           label='0..1', label_off=(0, 30))
    f.edge([(1235, Y3), (1330, Y3)], head='none', name='c3',
           label='0..*', label_off=(0, 30))

    f.text(100, 350, 'Сплошная стрелка — однонаправленная ассоциация, '
                     'ромб — агрегация; у концов линий указана кратность',
           size=8.2, italic=True, ha='left')
    f.text(100, 315, 'Boundaries — формы WPF-клиента; Control — серверные '
                     'сервисы бизнес-логики;',
           size=8.2, italic=True, ha='left')
    f.text(100, 280, 'Entities — таблицы базы данных MS SQL Server',
           size=8.2, italic=True, ha='left')
    f.save(OUT)
    print('сохранено:', OUT)
    return f


if __name__ == '__main__':
    build().crossings()
