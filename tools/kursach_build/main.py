# -*- coding: utf-8 -*-
"""Сборка пояснительной записки из файла «Курсач 3 курс Скриган Изменённое.docx».

Порядок: содержательные добавления (deep.py) → восстановление недостающих
рисунков → оформление (polish.py) → структурные постобработки.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import docgen
import figs
import usecases
import deep
import interfaces
import polish
import util as U
from docgen import Builder, load

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, 'Курсач 3 курс Скриган Изменённое.docx')
# неизменённая копия входа: сборка всегда идёт от неё, а результат — в SRC
BASE = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'base', 'source.docx')
OUT = SRC      # результат пишется в тот же файл: правки идут в исходный документ
FIG = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fig') + os.sep
# рисунки исходника распакованы рядом с базовой копией: временные папки
# между запусками не сохраняются, а сборка должна быть воспроизводимой
MEDIA = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'base', 'media')


def main():
    import shutil
    if os.path.exists(BASE):
        shutil.copy(BASE, SRC)
    doc = load()
    b = Builder(doc)

    figs.build_all(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fig'))
    usecases.build_all(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fig'))

    deep.build(b, doc, None, U, MEDIA)          # текст, таблицы, врезки под скриншоты
    deep.swap_picture(doc, b, 'Рисунок 2.5 – Диаграмма вариантов использования',
                      FIG + 'usecase.png', 15.5)
    deep.delete_para(doc, 'В системе выделены три основные роли:')

    interfaces.build(doc, b, U, FIG)                 # 2.8, глава 4, глава 5

    n = interfaces.renumber_tables(doc)
    polish.apply(doc)
    bad = interfaces.renumber_figures(doc)
    interfaces.strip_zwsp(doc)
    deep.drop_duplicate(doc, 'В ходе аналитического обзора')   # вывод гл. 1 — только новый
    print('опечаток исправлено:', deep.fix_typos(doc))
    print('таблиц в подписях: %d, расхождений в номерах рисунков: %d' % (n, len(bad)))
    for item in bad:
        print('   !', item)
    print('сохранено:', OUT)
    doc.save(OUT)


if __name__ == '__main__':
    main()
