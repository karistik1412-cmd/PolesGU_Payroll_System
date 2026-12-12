# -*- coding: utf-8 -*-
"""Диаграммы компонентов (упражнение 7 методички).

Требования методички (рис. 13–17):
  • пакеты компонентов Entities, Boundaries, Control и зависимости между ними;
  • для каждого класса — спецификация пакета (specification) и тело пакета
    (body), зависимость «тело → спецификация»;
  • зависимости «спецификация → спецификация» внутри пакета;
  • сводная диаграмма компонентов системы со спецификациями задач
    …ClientExe и …ServerExe.

Пять схем: главная (пакеты), три пакета, сводная.
"""

import os

from umllib import Fig

HERE = os.path.dirname(__file__)

W, H = 300, 76
BODY_X, SPEC_X = 400, 960
ROWS = [780, 590, 400, 210]        # центры рядов
CORRIDOR = 1140                    # коридор вертикальных зависимостей


def obj(f, cx, cy, name, stereo, key, w=W):
    """Компонент: имя внутри рамки, стереотип — строкой ниже рамки."""
    f.component(cx, cy, w, H, name, name_key=key)
    if stereo:
        f.text(cx, cy - H / 2 - 20, stereo, size=7.2, italic=True)


def pkg_diagram(title, sub, names, legend, out):
    """Однотипная схема пакета: тела, спецификации и зависимости."""
    f = Fig(1320, 960)
    f.title(title, sub)

    for name, y in zip(names, ROWS):
        obj(f, BODY_X, y, name, '<<тело пакета>>', f'b{name}')
        obj(f, SPEC_X, y, name, '<<спецификация>>', f's{name}')
        # тело → его спецификация
        f.edge([(BODY_X + W / 2, y), (SPEC_X - W / 2, y)], head='open',
               dashed=True, name=f'e{name}')

    # зависимости между спецификациями — по свободному правому коридору
    for y0, y1, key in zip(ROWS, ROWS[1:], names):
        f.edge([(SPEC_X + W / 2, y0 - H / 2 + 14), (CORRIDOR, y0 - H / 2 + 14),
                (CORRIDOR, y1 + H / 2 - 14), (SPEC_X + W / 2, y1 + H / 2 - 14)],
               head='open', dashed=True, name=f'c{key}')

    f.text(660, 60, legend, size=8.2, italic=True)
    f.save(os.path.join(HERE, 'fig', out))
    return f


def build_main():
    """Главная диаграмма компонентов: три пакета и зависимости."""
    f = Fig(1560, 640)
    f.title('Главная диаграмма компонентов',
            'Пакеты компонентов системы и зависимости между ними')

    packs = [
        (300, 'Boundaries',
         ('LoginWindow', 'MainWindow', 'TimesheetView', 'AnalyticsView')),
        (760, 'Control',
         ('ServerConnection', 'PayrollService', 'TimesheetService',
          'DashboardService')),
        (1220, 'Entities',
         ('Employee', 'TimesheetEntry', 'PayrollRecord', 'Role')),
    ]
    for cx, header, lines in packs:
        f.package(cx, 340, 340, 240, header, name=header.lower())
        y = 340 + 60
        for ln in lines:
            f.text(cx, y, ln, size=8.2, owner=header.lower())
            y -= 34

    f.edge([(470, 340), (590, 340)], head='open', dashed=True, name='d1')
    f.edge([(930, 340), (1050, 340)], head='open', dashed=True, name='d2')

    f.text(780, 100,
           'Пунктирная стрелка — зависимость пакетов: Boundaries зависит от '
           'Control,\nControl — от Entities; граница вызывает управление, '
           'управление обращается к сущностям',
           size=8.4, italic=True)

    f.save(os.path.join(HERE, 'fig', 'f11_components_main.png'))
    return f


def build_entities():
    return pkg_diagram(
        'Диаграмма компонентов пакета Entities',
        'Спецификации и тела пакетов сущностей предметной области',
        ('Employee', 'TimesheetEntry', 'PayrollRecord', 'Role'),
        'Зависимость ведёт от тела пакета к его спецификации;\n'
        'между спецификациями — порядок объявления сущностей',
        'f12_components_entities.png')


def build_control():
    return pkg_diagram(
        'Диаграмма компонентов пакета Control',
        'Спецификации и тела пакетов управляющих классов',
        ('ServerConnection', 'PayrollService', 'TimesheetService',
         'DashboardService'),
        'Тело пакета содержит реализацию операций сервиса,\n'
        'спецификация — объявления классов и методов',
        'f13_components_control.png')


def build_boundaries():
    return pkg_diagram(
        'Диаграмма компонентов пакета Boundaries',
        'Спецификации и тела пакетов граничных классов',
        ('LoginWindow', 'MainWindow', 'TimesheetView', 'AnalyticsView'),
        'Граничные компоненты содержат только работу с интерфейсом,\n'
        'вся обработка данных выполняется в пакете Control',
        'f14_components_boundaries.png')


def build_system():
    """Сводная диаграмма компонентов системы."""
    f = Fig(1600, 1060)
    f.title('Диаграмма компонентов системы',
            'Все спецификации пакетов и спецификации задач клиента и сервера')

    f.component(210, 900, 240, 70, 'PayrollClientExe', size=8.2,
                name_key='cliexe')
    f.component(210, 400, 240, 70, 'PayrollServerExe', size=8.2,
                name_key='srvexe')
    for key in ('cliexe', 'srvexe'):
        f.tboxes[key + '#stereo'] = (60, f.boxes[key][1] - 46,
                                     f.boxes[key][2], f.boxes[key][1])
    f.text(210, 852, '<<спецификация задачи>>', size=7.0, italic=True,
           owner='cliexe#stereo')
    f.text(210, 352, '<<спецификация задачи>>', size=7.0, italic=True,
           owner='srvexe#stereo')

    # границы (ряд 1)
    f.component(700, 900, 230, 70, ': MainWindow', name_key='main',
                size=8.2)
    f.component(1150, 900, 230, 70, ': LoginWindow', name_key='login',
                size=8.2)
    # управление (ряды 2–3)
    f.component(700, 640, 250, 70, ': ServerConnection', name_key='conn',
                size=8.2)
    f.component(1150, 640, 250, 70, ': PayrollService', name_key='pay',
                size=8.2)
    f.component(700, 400, 250, 70, ': TimesheetService', name_key='ts',
                size=8.2)
    f.component(1150, 400, 250, 70, ': DashboardService', name_key='dash',
                size=8.2)
    # сущности (ряд 4)
    f.component(200, 150, 230, 70, ': Employee', name_key='emp')
    f.component(700, 150, 230, 70, ': TimesheetEntry', name_key='entry2')
    f.component(1150, 150, 230, 70, ': PayrollRecord', name_key='rec')

    # ------------------------------------------------------- зависимости ---
    # клиентское приложение включает граничные спецификации
    f.edge([(330, 900), (585, 900)], head='open', dashed=True, name='d1')
    # после входа LoginWindow открывает главное окно
    f.edge([(1035, 900), (985, 900), (985, 830), (790, 830), (790, 865)],
           head='open', dashed=True, name='d2')
    # границы зависят от управления
    f.edge([(660, 865), (660, 675)], head='open', dashed=True, name='d3')
    f.edge([(1230, 865), (1230, 675)], head='open', dashed=True, name='d4')
    # зависимость управления: обход снизу, чтобы не задевать подписи имён
    f.edge([(700, 605), (700, 560), (1150, 560), (1150, 605)],
           head='open', dashed=True, name='d5')
    f.edge([(1230, 605), (1230, 435)], head='open', dashed=True, name='d6')
    # серверное приложение включает управляющие спецификации
    f.edge([(330, 400), (575, 400)], head='open', dashed=True, name='d7')
    # управление зависит от сущностей
    f.edge([(700, 365), (700, 185)], head='open', dashed=True, name='d8')
    f.edge([(1230, 365), (1230, 185)], head='open', dashed=True, name='d9')
    f.edge([(585, 150), (315, 150)], head='open', dashed=True, name='d10')

    f.text(800, 40, 'PayrollClientExe — исполняемый файл клиента, '
                    'PayrollServerExe — сервер приложений;\n'
                    'пунктир — зависимость компонентов',
           size=8.2, italic=True)

    f.save(os.path.join(HERE, 'fig', 'f15_components_system.png'))
    return f


if __name__ == '__main__':
    for builder in (build_main, build_entities, build_control,
                    build_boundaries, build_system):
        fig = builder()
        bad = fig.audit()
        print(builder.__name__, '— пересечений:', len(bad))
        for b in bad:
            print('   ', b)
    print('готово')
