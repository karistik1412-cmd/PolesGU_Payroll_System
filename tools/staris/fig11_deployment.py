# -*- coding: utf-8 -*-
"""Диаграмма размещения (упражнение 8 методички).

Требования методички (рис. 18):
  • узлы-процессоры «Сервер приложений», «Сервер базы данных»,
    «Рабочая станция 1», «Рабочая станция 2»;
  • устройство «Принтер»;
  • процессы внутри узлов (PayrollServerExe, PayrollClientExe);
  • линии связи между узлами.

Одна схема: физическое размещение клиента, сервера и базы данных.
"""

import os

from umllib import Fig

HERE = os.path.dirname(__file__)

WHITE = dict(boxstyle='square,pad=0.10', facecolor='white',
             edgecolor='none')


def build_deployment():
    f = Fig(1500, 1000)
    f.title('Диаграмма размещения',
            'Физическое размещение клиентского приложения, сервера и базы '
            'данных')

    # ------------------------------------------------------------- узлы --
    f.node(300, 780, 330, 170, 'Рабочая станция 1', stereo='<<процессор>>',
           keys=('PayrollClientExe',), name_key='ws1')
    f.node(300, 470, 330, 170, 'Рабочая станция 2', stereo='<<процессор>>',
           keys=('PayrollClientExe',), name_key='ws2')
    f.node(800, 680, 360, 300, 'Сервер приложений', stereo='<<процессор>>',
           keys=('PayrollServerExe',), name_key='app')
    f.node(1290, 680, 320, 180, 'Сервер базы данных',
           stereo='<<процессор>>', keys=('PayrollDB',), name_key='db')

    # --------------------------------------------------------- устройство --
    f.rect(1290, 270, 280, 100, 'Принтер', size=9, bold=True,
           sub='<<устройство>>', name='printer')

    # ------------------------------------------------------------- связи --
    f.edge([(465, 780), (620, 780)], head='none', name='c1')
    f.text(542, 800, 'TCP/IP', size=8.0, bbox=WHITE)

    f.edge([(465, 470), (540, 470), (540, 610), (620, 610)],
           head='none', name='c2')
    f.text(500, 440, 'TCP/IP', size=8.0, bbox=WHITE)

    f.edge([(995, 680), (1130, 680)], head='none', name='c3')
    f.text(1062, 700, 'SQL', size=8.0, bbox=WHITE)

    f.edge([(800, 530), (800, 270), (1150, 270)], head='none', name='c4')
    f.text(814, 400, 'печать отчёта A4', size=8.0, ha='left', bbox=WHITE)

    f.text(750, 60, 'Клиентские приложения PayrollClientExe работают на '
                    'рабочих станциях,\nслужба PayrollServerExe — на сервере '
                    'приложений, данные хранятся в MS SQL Server',
           size=8.6, italic=True)

    f.save(os.path.join(HERE, 'fig', 'f16_deployment.png'))
    return f


if __name__ == '__main__':
    fig = build_deployment()
    bad = fig.crossings()
    print('build_deployment — пересечений:', len(bad))
    for b in bad:
        print('   ', b)
    print('готово')
