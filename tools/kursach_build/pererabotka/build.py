# -*- coding: utf-8 -*-
"""Переделка записки под новые требования (введение + содержание из «для курсача»).

Что делает сборка:
  • оставляет без изменений всё до оглавления (титул, задание, реферат);
  • строит заново оглавление, введение, три главы, заключение, источники
    и приложение — по новому содержанию;
  • берёт оформление из самой записки: Times New Roman 14 пт, первая строка
    1,25 см, по ширине, одинарный интервал, главы 16 пт по центру;
  • главы начинаются с новой страницы, сплошной текст без маркеров,
    каждый раздел заканчивается выводом одним абзацем.

Запуск: python build.py   (перезаписывает «Курсач 3 курс Скриган Изменённое.docx»)
"""
import copy
import os
import re
import sys

from docx import Document
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm
from docx.text.paragraph import Paragraph

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import content_new as C
from util2 import (BODY_SIZE, HEAD_SIZE, INDENT, TABLE_SIZE, is_empty, make_para,
                   make_table_caption, text_of)

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
BASE = os.path.join(HERE, 'base', 'zapiska_vhod.docx')
MEDIA = os.path.join(HERE, 'media')
SRC = os.path.join(ROOT, 'Курсач 3 курс Скриган Изменённое.docx')

W_P = qn('w:p')
W_RPR = qn('w:rPr')
W_PPR = qn('w:pPr')
W_T = qn('w:t')

TEXT_WIDTH = 9354          # ширина текста в twips: 16,5 см при полях 3,0 / 1,5


# ------------------------------------------------------------------ таблицы ---
def _borders(tblPr):
    borders = OxmlElement('w:tblBorders')
    for edge in ('top', 'left', 'bottom', 'right', 'insideH', 'insideV'):
        el = OxmlElement('w:' + edge)
        el.set(qn('w:val'), 'single')
        el.set(qn('w:sz'), '6')
        el.set(qn('w:space'), '0')
        el.set(qn('w:color'), '000000')
        borders.append(el)
    tblPr.append(borders)


def _run(text, size, bold=False, italic=False, font='Times New Roman'):
    r = OxmlElement('w:r')
    rPr = OxmlElement('w:rPr')
    rf = OxmlElement('w:rFonts')
    for attr in ('w:ascii', 'w:hAnsi', 'w:cs'):
        rf.set(qn(attr), font)
    rPr.append(rf)
    if bold:
        rPr.append(OxmlElement('w:b'))
    if italic:
        rPr.append(OxmlElement('w:i'))
    sz = OxmlElement('w:sz')
    sz.set(qn('w:val'), str(int(size * 2)))
    rPr.append(sz)
    r.append(rPr)
    for i, chunk in enumerate(str(text).split('\n')):
        if i:
            r.append(OxmlElement('w:br'))
        t = OxmlElement('w:t')
        t.set(qn('xml:space'), 'preserve')
        t.text = chunk
        r.append(t)
    return r


def _cell(text, width_tw, bold=False, align=WD_ALIGN_PARAGRAPH.CENTER, size=TABLE_SIZE):
    tc = OxmlElement('w:tc')
    tcPr = OxmlElement('w:tcPr')
    tcW = OxmlElement('w:tcW')
    tcW.set(qn('w:type'), 'dxa')
    tcW.set(qn('w:w'), str(width_tw))
    tcPr.append(tcW)
    va = OxmlElement('w:vAlign')
    va.set(qn('w:val'), 'center')
    tcPr.append(va)
    tc.append(tcPr)

    p = OxmlElement('w:p')
    pPr = OxmlElement('w:pPr')
    spacing = OxmlElement('w:spacing')
    spacing.set(qn('w:before'), '20')
    spacing.set(qn('w:after'), '20')
    spacing.set(qn('w:line'), '240')
    spacing.set(qn('w:lineRule'), 'auto')
    pPr.append(spacing)
    ind = OxmlElement('w:ind')
    ind.set(qn('w:firstLine'), '0')
    pPr.append(ind)
    jc = OxmlElement('w:jc')
    jc.set(qn('w:val'), {WD_ALIGN_PARAGRAPH.JUSTIFY: 'both',
                         WD_ALIGN_PARAGRAPH.CENTER: 'center',
                         WD_ALIGN_PARAGRAPH.LEFT: 'left'}[align])
    pPr.append(jc)
    p.append(pPr)
    p.append(_run(text, size, bold=bold))
    tc.append(p)
    return tc


def make_table(cols_cm, header, rows, left_first=True, size=TABLE_SIZE):
    widths = [int(round(c / sum(cols_cm) * TEXT_WIDTH)) for c in cols_cm]
    widths[-1] += TEXT_WIDTH - sum(widths)

    tbl = OxmlElement('w:tbl')
    tblPr = OxmlElement('w:tblPr')
    tblW = OxmlElement('w:tblW')
    tblW.set(qn('w:type'), 'dxa')
    tblW.set(qn('w:w'), str(sum(widths)))
    tblPr.append(tblW)
    jc = OxmlElement('w:jc')
    jc.set(qn('w:val'), 'center')
    tblPr.append(jc)
    layout = OxmlElement('w:tblLayout')
    layout.set(qn('w:type'), 'fixed')
    tblPr.append(layout)
    _borders(tblPr)
    tbl.append(tblPr)

    grid = OxmlElement('w:tblGrid')
    for w in widths:
        gc = OxmlElement('w:gridCol')
        gc.set(qn('w:w'), str(w))
        grid.append(gc)
    tbl.append(grid)

    tr = OxmlElement('w:tr')
    trPr = OxmlElement('w:trPr')
    trPr.append(OxmlElement('w:cantSplit'))
    trPr.append(OxmlElement('w:tblHeader'))
    tr.append(trPr)
    for i, h in enumerate(header):
        tr.append(_cell(h, widths[i], bold=True, size=size,
                        align=WD_ALIGN_PARAGRAPH.LEFT if (i == 0 and left_first)
                        else WD_ALIGN_PARAGRAPH.CENTER))
    tbl.append(tr)

    for row in rows:
        tr = OxmlElement('w:tr')
        trPr = OxmlElement('w:trPr')
        trPr.append(OxmlElement('w:cantSplit'))
        tr.append(trPr)
        for i, value in enumerate(row):
            tr.append(_cell(value, widths[i], size=size,
                            align=WD_ALIGN_PARAGRAPH.LEFT if i == 0
                            else WD_ALIGN_PARAGRAPH.CENTER))
        tbl.append(tr)
    return tbl


def make_listing(lines):
    """Листинг кода: одноклеточная таблица с рамкой, Courier New 9 пт."""
    tbl = OxmlElement('w:tbl')
    tblPr = OxmlElement('w:tblPr')
    tblW = OxmlElement('w:tblW')
    tblW.set(qn('w:type'), 'dxa')
    tblW.set(qn('w:w'), str(TEXT_WIDTH))
    tblPr.append(tblW)
    jc = OxmlElement('w:jc')
    jc.set(qn('w:val'), 'center')
    tblPr.append(jc)
    _borders(tblPr)
    tbl.append(tblPr)
    grid = OxmlElement('w:tblGrid')
    gc = OxmlElement('w:gridCol')
    gc.set(qn('w:w'), str(TEXT_WIDTH))
    grid.append(gc)
    tbl.append(grid)

    tr = OxmlElement('w:tr')
    tc = OxmlElement('w:tc')
    tcPr = OxmlElement('w:tcPr')
    tcW = OxmlElement('w:tcW')
    tcW.set(qn('w:type'), 'dxa')
    tcW.set(qn('w:w'), str(TEXT_WIDTH))
    tcPr.append(tcW)
    tc.append(tcPr)
    for line in lines:
        p = OxmlElement('w:p')
        pPr = OxmlElement('w:pPr')
        spacing = OxmlElement('w:spacing')
        spacing.set(qn('w:before'), '0')
        spacing.set(qn('w:after'), '0')
        spacing.set(qn('w:line'), '220')
        spacing.set(qn('w:lineRule'), 'auto')
        pPr.append(spacing)
        ind = OxmlElement('w:ind')
        ind.set(qn('w:firstLine'), '0')
        pPr.append(ind)
        p.append(pPr)
        p.append(_run(line if line else ' ', 9, font='Courier New'))
        tc.append(p)
    tr.append(tc)
    tbl.append(tr)
    return tbl


def make_frame(how):
    """Рамка-плейсхолдер: место под скриншот и инструкция, как его получить."""
    p = OxmlElement('w:p')
    pPr = OxmlElement('w:pPr')
    pBdr = OxmlElement('w:pBdr')
    for edge in ('top', 'left', 'bottom', 'right'):
        el = OxmlElement('w:' + edge)
        el.set(qn('w:val'), 'dashed')
        el.set(qn('w:sz'), '8')
        el.set(qn('w:space'), '6')
        el.set(qn('w:color'), '808080')
        pBdr.append(el)
    pPr.append(pBdr)
    shd = OxmlElement('w:shd')
    shd.set(qn('w:val'), 'clear')
    shd.set(qn('w:fill'), 'F2F2F2')
    pPr.append(shd)
    spacing = OxmlElement('w:spacing')
    spacing.set(qn('w:before'), '150')
    spacing.set(qn('w:after'), '150')
    spacing.set(qn('w:line'), '280')
    spacing.set(qn('w:lineRule'), 'auto')
    pPr.append(spacing)
    ind = OxmlElement('w:ind')
    ind.set(qn('w:firstLine'), '0')
    pPr.append(ind)
    jc = OxmlElement('w:jc')
    jc.set(qn('w:val'), 'center')
    pPr.append(jc)
    p.append(pPr)
    p.append(_run('МЕСТО ДЛЯ СКРИНШОТА  ', 12, bold=True))
    p.append(_run('Как получить вид: ' + how, 11, italic=True))
    return p


def style_heading(p, level):
    pPr = p.find(W_PPR)
    if pPr is None:
        pPr = OxmlElement('w:pPr')
        p.insert(0, pPr)
    pStyle = OxmlElement('w:pStyle')
    # в этой записке стили заголовков называются «1», «2», «3» (так они
    # записаны в styles.xml); имена Heading1/2/3 дали бы абзацы без стиля,
    # и оглавление WORD осталось бы пустым
    pStyle.set(qn('w:val'), {1: '1', 2: '2', 3: '3'}[level])
    pPr.insert(0, pStyle)
    return p


class Orig:
    """Доступ к абзацам исходной записки по началу текста.

    Нумерация абзацев в документе сдвигается при каждой вставке таблицы,
    поэтому ссылки на номера ненадёжны: абзац ищется по первым словам.
    """

    def __init__(self, elements):
        self.elements = elements

    def find(self, prefix):
        prefix = prefix.strip()
        for el in self.elements:
            if el.tag != qn('w:p'):
                continue
            if text_of(el).strip().startswith(prefix):
                return el
        raise KeyError('в исходной записке нет абзаца: %r' % prefix)

    def get(self, prefix):
        return self.find(prefix)


class Builder:
    def __init__(self, doc, sect):
        self.doc = doc
        self.body = doc.element.body
        self.sect = sect
        self.toc = []
        self.tables = 0
        self.frames = 0
        self.n_fig = 0

    # -------------------------------------------------------------- служебное
    def add(self, *elements):
        for el in elements:
            if el is None:
                continue
            self.sect.addprevious(el)
        return elements[-1] if elements else None

    def add_el(self, el):
        self.sect.addprevious(el)
        return el

    # -------------------------------------------------------------- заголовки
    def h1(self, text, page_break=True):
        p = make_para(text.upper(), bold=True, align=WD_ALIGN_PARAGRAPH.CENTER,
                      indent=None, size=HEAD_SIZE, space_before=0,
                      space_after=12, keep_next=True, page_break=page_break)
        self.add_el(style_heading(p, 1))
        self.toc.append((1, text.upper()))
        return p

    def h2(self, text):
        text = text[:1].upper() + text[1:]
        p = make_para(text, bold=True, align=WD_ALIGN_PARAGRAPH.JUSTIFY,
                      indent=INDENT, size=BODY_SIZE, space_before=10,
                      space_after=6, keep_next=True)
        self.add_el(style_heading(p, 2))
        self.toc.append((2, text))
        return p

    def h3(self, text):
        text = text[:1].upper() + text[1:]
        p = make_para(text, bold=True, align=WD_ALIGN_PARAGRAPH.JUSTIFY,
                      indent=INDENT, size=BODY_SIZE, space_before=8,
                      space_after=4, keep_next=True)
        self.add_el(style_heading(p, 3))
        self.toc.append((3, text))
        return p

    # ------------------------------------------------------------------ текст
    def p(self, text, align=WD_ALIGN_PARAGRAPH.JUSTIFY, indent=INDENT):
        return self.add_el(make_para(text, align=align, indent=indent,
                                     size=BODY_SIZE, space_after=0))

    def paras(self, *texts):
        for t in texts:
            self.p(t)

    def orig(self, orig, prefix, indent=INDENT):
        """Копирует абзац исходной записки, найденный по началу текста."""
        el = orig.find(prefix)
        return self.from_orig_el(el, indent)

    def orig_range(self, orig, first, last, indent=INDENT):
        """Копирует все абзацы от первого до последнего включительно."""
        started = False
        for el in orig.elements:
            if el.tag != qn('w:p'):
                continue
            txt = text_of(el).strip()
            if not started:
                if txt.startswith(first.strip()):
                    started = True
                else:
                    continue
            self.from_orig_el(el, indent)
            if txt.startswith(last.strip()):
                break

    def from_orig_el(self, el, indent=INDENT):
        if el is None or is_empty(el):
            return None
        cp = copy.deepcopy(el)
        pPr = cp.find(W_PPR)
        if pPr is None:
            pPr = OxmlElement('w:pPr')
            cp.insert(0, pPr)
        ind = pPr.find(qn('w:ind'))
        if ind is None:
            ind = OxmlElement('w:ind')
            pPr.append(ind)
        ind.set(qn('w:left'), '0')
        ind.set(qn('w:right'), '0')
        ind.set(qn('w:firstLine'),
                str(int(round(INDENT.twips))) if indent else '0')
        old = pPr.find(qn('w:jc'))
        if old is not None:
            pPr.remove(old)
        spacing = pPr.find(qn('w:spacing'))
        if spacing is None:
            spacing = OxmlElement('w:spacing')
            pPr.insert(0, spacing)
        spacing.set(qn('w:before'), '0')
        spacing.set(qn('w:after'), '0')
        spacing.set(qn('w:line'), '240')
        spacing.set(qn('w:lineRule'), 'auto')
        jc = OxmlElement('w:jc')
        jc.set(qn('w:val'), 'both')
        pPr.append(jc)
        numPr = pPr.find(qn('w:numPr'))
        if numPr is not None:
            pPr.remove(numPr)
        for r in cp.findall(qn('w:r')):
            rPr = r.find(W_RPR)
            if rPr is None:
                continue
            for tag in ('w:sz', 'w:szCs'):
                sz = rPr.find(qn(tag))
                if sz is not None:
                    sz.set(qn('w:val'), str(BODY_SIZE * 2))
        self.add_el(cp)
        return cp

    # ---------------------------------------------------------------- таблица
    def tbl(self, caption, cols, header, rows, left_first=True):
        self.tables += 1
        self.add_el(make_table_caption('Таблица %d – %s' % (self.tables, caption)))
        self.add_el(make_table(cols, header, rows, left_first=left_first))
        self.add_el(make_para('', indent=None, space_after=0))
        return self.tables

    def listing(self, lines, file_name):
        self.n_fig += 1
        self.add_el(make_table_caption('Листинг %d – %s' % (self.n_fig, file_name)))
        self.add_el(make_listing(lines))
        self.add_el(make_para('', indent=None, space_after=0))

    # ---------------------------------------------------------------- рисунок
    def img(self, number, file_name, title, width_cm=15.5):
        p = make_para('', align=WD_ALIGN_PARAGRAPH.CENTER, indent=None,
                      space_before=6, space_after=2, keep_next=True)
        self.add_el(p)
        par = Paragraph(p, self.doc._body)
        par.add_run().add_picture(os.path.join(MEDIA, file_name), width=Cm(width_cm))
        self.add_el(make_para('Рисунок %s – %s' % (number, title),
                              align=WD_ALIGN_PARAGRAPH.CENTER, indent=None,
                              space_before=2, space_after=8))
        return number

    def frame(self, number, how, title):
        self.frames += 1
        self.add_el(make_frame(how))
        self.add_el(make_para('Рисунок %s – %s' % (number, title),
                              align=WD_ALIGN_PARAGRAPH.CENTER, indent=None,
                              space_before=2, space_after=8))
        return number


# ------------------------------------------------------------------ оглавление
def build_toc(b, doc):
    """Оглавление остаётся на своём месте (блок sdt после задания), но его
    содержимое переписывается под новую структуру. Поле TOC сохраняется:
    в Word оно обновляется по Ctrl+A, F9, и номера страниц становятся точными.
    """
    body = doc.element.body
    sdt = None
    for el in body.iterchildren():
        if el.tag == qn('w:sdt') and 'ОГЛАВЛЕНИЕ' in text_of(el):
            sdt = el
            break
    if sdt is None:
        raise SystemExit('не найден блок оглавления')

    content = sdt.find(qn('w:sdtContent'))
    for el in list(content):
        content.remove(el)

    heading = make_para('ОГЛАВЛЕНИЕ', bold=True, align=WD_ALIGN_PARAGRAPH.CENTER,
                        indent=None, size=HEAD_SIZE, space_after=12,
                        keep_next=True)
    pPr = heading.find(W_PPR)
    pStyle = OxmlElement('w:pStyle')
    pStyle.set(qn('w:val'), 'ad')
    pPr.insert(0, pStyle)
    content.append(heading)

    opened = make_para('', indent=None, align=WD_ALIGN_PARAGRAPH.LEFT)
    r = OxmlElement('w:r')
    fld = OxmlElement('w:fldChar')
    fld.set(qn('w:fldCharType'), 'begin')
    r.append(fld)
    opened.append(r)
    r = OxmlElement('w:r')
    it = OxmlElement('w:instrText')
    it.set(qn('xml:space'), 'preserve')
    it.text = ' TOC \\o "1-3" \\h \\z \\u '
    r.append(it)
    opened.append(r)
    r = OxmlElement('w:r')
    sep = OxmlElement('w:fldChar')
    sep.set(qn('w:fldCharType'), 'separate')
    r.append(sep)
    opened.append(r)
    content.append(opened)

    for level, text in b.toc:
        entry = make_para('', align=WD_ALIGN_PARAGRAPH.LEFT, indent=None,
                          size=BODY_SIZE, space_after=0)
        ePr = entry.find(W_PPR)
        pStyle = OxmlElement('w:pStyle')
        pStyle.set(qn('w:val'), {1: '11', 2: '23', 3: '31'}[level])
        ePr.insert(0, pStyle)
        tabs = OxmlElement('w:tabs')
        tab = OxmlElement('w:tab')
        tab.set(qn('w:val'), 'right')
        tab.set(qn('w:leader'), 'dot')
        tab.set(qn('w:pos'), str(TEXT_WIDTH))
        tabs.append(tab)
        ePr.append(tabs)
        if level > 1:
            ind = ePr.find(qn('w:ind'))
            if ind is None:
                ind = OxmlElement('w:ind')
                ePr.append(ind)
            ind.set(qn('w:left'), str(340 * (level - 1)))
            ind.set(qn('w:firstLine'), '0')

        tr = OxmlElement('w:r')
        t = OxmlElement('w:t')
        t.set(qn('xml:space'), 'preserve')
        t.text = text
        tr.append(t)
        entry.append(tr)
        tab_run = OxmlElement('w:r')
        tab_run.append(OxmlElement('w:tab'))
        entry.append(tab_run)
        content.append(entry)

    close = make_para('', indent=None)
    r = OxmlElement('w:r')
    fld = OxmlElement('w:fldChar')
    fld.set(qn('w:fldCharType'), 'end')
    r.append(fld)
    close.append(r)
    content.append(close)


# --------------------------------------------------------------------- сборка
def main():
    if not os.path.exists(BASE):
        raise SystemExit('нет базовой копии записки: %s' % BASE)
    if not os.path.isdir(MEDIA) or len(os.listdir(MEDIA)) < 20:
        raise SystemExit('не распакованы рисунки исходника в %s' % MEDIA)

    doc = Document(BASE)
    body = doc.element.body

    # снимок элементов исходной записки: текст берётся из них дословно
    O = Orig(list(body.iterchildren()))

    vved = O.find('ВВЕДЕНИЕ')
    if vved is None:
        raise SystemExit('не найден абзац «ВВЕДЕНИЕ»')

    # сам абзац «ВВЕДЕНИЕ» остаётся: в нём разрыв секции, с которого
    # начинается нумерация страниц (5-я страница), поэтому удаляем только
    # всё, что идёт после него
    el = vved.getnext()
    while el is not None:
        nxt = el.getnext()
        if el.tag == qn('w:sectPr'):
            break
        body.remove(el)
        el = nxt

    sect = body.find(qn('w:sectPr'))
    b = Builder(doc, sect)

    # реферат остаётся, но числа в нём правим после сборки
    C.build(b, O)
    # введение — заголовок 1-го уровня исходного абзаца: в статичные строки
    # оглавления он не попадает, поэтому добавляем его первым
    b.toc.insert(0, (1, 'ВВЕДЕНИЕ'))

    build_toc(b, doc)
    set_update_fields(doc)

    fill_referat(doc, O)
    fix_referat(doc, b)
    fix_vvedenie_breaks(doc, vved)
    fix_intro_section(doc)
    fix_page_numbering(doc)

    print('таблиц: %d' % b.tables)
    print('рисунков в подписях: %d (+ %d рамок под скриншоты)'
          % (b.n_fig, b.frames))
    print('изображений в файле: %d' % len(list(body.iter(qn('w:drawing')))))
    print('пунктов оглавления: %d' % len(b.toc))
    print('абзацев: %d' % len(doc.paragraphs))
    doc.save(SRC)
    drop_unused_media(SRC)
    print('сохранено:', SRC)


def fix_vvedenie_breaks(doc, vved):
    """«ВВЕДЕНИЕ» — заголовок 1-го уровня: 16 пт, полужирный, по центру.
    Разрыв страницы и разрыв секции (с него начинается нумерация) в абзаце
    уже стоят, их не трогаем."""
    pPr = vved.find(W_PPR)
    if pPr is None:
        pPr = OxmlElement('w:pPr')
        vved.insert(0, pPr)
    for el in list(vved):
        if el.tag != W_PPR:
            vved.remove(el)
    # в исходном абзаце два pStyle («Heading1» и «1») — оставляем один
    for st in pPr.findall(qn('w:pStyle')):
        pPr.remove(st)
    style_heading(vved, 1)
    vved.append(_run('ВВЕДЕНИЕ', HEAD_SIZE, bold=True))


def fix_intro_section(doc):
    """Заголовок «ВВЕДЕНИЕ» и текст введения — на одной странице, и номер
    страницы появляется именно с неё.

    В исходной записке разрыв секции стоял внутри абзаца «ВВЕДЕНИЕ»: абзац
    оказывался в отдельной секции, следующая секция начиналась с новой
    страницы, поэтому заголовок висел на пустом листе без номера, а текст
    введения шёл со следующей страницы. Разрыв секции из абзаца убирается,
    введение входит в последнюю секцию, у которой уже заданы начало
    нумерации (pgNumType 5) и колонтитул с полем PAGE."""
    for el in list(doc.element.body.iterchildren()):
        if el.tag != qn('w:p'):
            continue
        if text_of(el).strip() != 'ВВЕДЕНИЕ':
            continue
        pPr = el.find(W_PPR)
        if pPr is None:
            continue
        for sect in pPr.findall(qn('w:sectPr')):
            pPr.remove(sect)
        # заголовок по-прежнему должен начинаться с новой страницы
        if pPr.find(qn('w:pageBreakBefore')) is None:
            pbb = OxmlElement('w:pageBreakBefore')
            style = pPr.find(qn('w:pStyle'))
            if style is not None:
                style.addnext(pbb)
            else:
                pPr.insert(0, pbb)
        return True
    return False


def fix_page_numbering(doc):
    """Сквозная нумерация: физическая страница совпадает с напечатанным номером.

    Жёсткие начала нумерации (1, 3, 4, 5) в исходной записке были проставлены
    под прежнюю вёрстку. После переделки оглавления и реферата число страниц
    до введения изменилось, и фиксированное «5» могло совпасть с номером
    предыдущей страницы. Поэтому начала нумерации убираются: Word считает
    страницы подряд, а номер печатается только с введения — в предыдущих
    секциях колонтитул пустой."""
    for sect in doc.element.body.iter(qn('w:sectPr')):
        for pg in sect.findall(qn('w:pgNumType')):
            sect.remove(pg)


def set_update_fields(doc):
    """Word обновляет оглавление и номера страниц при открытии файла:
    без этого в оглавлении останутся пустые номера до нажатия F9."""
    settings = doc.settings.element
    if settings.find(qn('w:updateFields')) is None:
        el = OxmlElement('w:updateFields')
        el.set(qn('w:val'), 'true')
        settings.insert(0, el)


def drop_unused_media(path):
    """Удаляет из пакета картинки, на которые нет ссылок в тексте, и их
    записи в relationships: исходник содержал 30 изображений, в новой
    редакции используются 15."""
    import posixpath
    import re
    import shutil
    import tempfile
    import zipfile

    with zipfile.ZipFile(path) as z:
        names = z.namelist()
        doc_xml = z.read('word/document.xml')
        used_ids = set(re.findall(rb'r:(?:embed|link)="([^"]+)"', doc_xml))
        rels = z.read('word/_rels/document.xml.rels').decode('utf-8')

        used_targets = set()
        for rel in re.findall(r'<Relationship\b[^>]*/>', rels):
            rid = re.search(r'Id="([^"]+)"', rel).group(1)
            target = re.search(r'Target="([^"]+)"', rel).group(1)
            if target.startswith('media/') and rid.encode() in used_ids:
                used_targets.add('word/' + target)

        keep, dropped = [], []
        for name in names:
            if name.startswith('word/media/') and name not in used_targets:
                dropped.append(name)
            else:
                keep.append(name)
        if not dropped:
            return

        rels_new = rels
        for rel in re.findall(r'<Relationship\b[^>]*/>', rels):
            target = re.search(r'Target="([^"]+)"', rel)
            if target and target.group(1).startswith('media/') and \
                    'word/' + target.group(1) in dropped:
                rels_new = rels_new.replace(rel, '')

        tmp = tempfile.mktemp(suffix='.docx')
        with zipfile.ZipFile(tmp, 'w', zipfile.ZIP_DEFLATED) as out:
            for name in keep:
                data = rels_new.encode('utf-8') if name == 'word/_rels/document.xml.rels' \
                    else z.read(name)
                out.writestr(name, data)
    shutil.move(tmp, path)
    print('удалено неиспользуемых изображений: %d' % len(dropped))


def fill_referat(doc, O):
    """Реферат приводится в соответствие с введением: объект, предмет, цель
    и перечень выполненных работ. Оформление абзацев не меняется — новые
    абзацы копируют формат соседнего абзаца реферата."""
    anchor = None
    drop = None
    for p in doc.paragraphs:
        if p.text.startswith('Объектом разработки является программа'):
            anchor = p._p
        if p.text.startswith('Цель работы — проектирование и реализация клиент-серверного'):
            drop = p._p
    if drop is not None:
        drop.getparent().remove(drop)
    if anchor is None:
        return

    lines = [
        'Объект исследования — процесс начисления заработной платы сотрудникам бюджетной '
        'организации на примере Полесского государственного университета.',
        'Предмет исследования — автоматизация процессов начисления заработной платы, удержаний '
        'и формирования отчётности сетевым программным средством.',
        'Цель работы — повышение точности и минимизация временных затрат на расчёт заработной '
        'платы за счёт разработки клиент-серверного приложения.',
        'Задачи работы: изучить нормативную базу и специфику расчёта заработной платы в '
        'бюджетных организациях Республики Беларусь, выполнить аналитический обзор и '
        'сравнительный анализ программных аналогов, спроектировать архитектуру, базу данных и '
        'интерфейсы, разработать алгоритмы и реализовать программное средство, провести '
        'тестирование и составить руководство пользователя.',
    ]
    prev = anchor
    for text in lines:
        cp = copy.deepcopy(anchor)
        for r in cp.findall(qn('w:r')):
            cp.remove(r)
        r = OxmlElement('w:r')
        rPr = OxmlElement('w:rPr')
        rf = OxmlElement('w:rFonts')
        for attr in ('w:ascii', 'w:hAnsi', 'w:cs'):
            rf.set(qn(attr), 'Times New Roman')
        rPr.append(rf)
        sz = OxmlElement('w:sz')
        sz.set(qn('w:val'), str(BODY_SIZE * 2))
        rPr.append(sz)
        r.append(rPr)
        t = OxmlElement('w:t')
        t.set(qn('xml:space'), 'preserve')
        t.text = text
        r.append(t)
        cp.append(r)
        prev.addnext(cp)
        prev = cp


def fix_referat(doc, b):
    """Реферат: число страниц/рисунков и упоминание скриншотов вместо макетов."""
    figures = len(list(doc.element.body.iter(qn('w:drawing')))) + b.frames
    # страницы считаются по объёму: 12353 слова при 350 словах на страницу
    # уточняются вручную, если вёрстка в Word заметно отличается
    words = 0
    for p in doc.paragraphs:
        words += len(p.text.split())
    pages = C.PAGES
    for p in doc.paragraphs:
        text = p.text
        if text.startswith('Пояснительная записка курсового проекта:'):
            m = re.search(r'\d+ с, \d+ рис\.', text)
            if m:
                new = text[:m.start()] + '%d с, %d рис.' % (pages, figures) + text[m.end():]
            else:
                new = text
            new = new.replace('макетами экранов', 'снимками экранов программы')
            if new != text and p.runs:
                p.runs[0].text = new
                for r in list(p.runs)[1:]:
                    r._r.getparent().remove(r._r)
            break


if __name__ == '__main__':
    main()
