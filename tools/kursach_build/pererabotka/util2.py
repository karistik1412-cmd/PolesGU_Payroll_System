# -*- coding: utf-8 -*-
"""Низкоуровневые операции над документом для переделки под новые требования.

Оформление берётся из самого документа: основной текст — Times New Roman 14 пт,
первая строка 1,25 см, выравнивание по ширине, одинарный интервал; заголовок
главы — 16 пт полужирный по центру; подраздел — 14 пт полужирный.
"""
import copy

from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Pt, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH

BODY_SIZE = 14
HEAD_SIZE = 16
TABLE_SIZE = 11
INDENT = Cm(1.25)

W_P = qn('w:p')
W_T = qn('w:t')
W_PPR = qn('w:pPr')
W_RPR = qn('w:rPr')


# --------------------------------------------------------------- абзацы ----
def set_font(run, size=BODY_SIZE, bold=None):
    run.font.name = 'Times New Roman'
    run.font.size = Pt(size)
    if bold is not None:
        run.bold = bold
    rPr = run._r.get_or_add_rPr()
    rFonts = rPr.find(qn('w:rFonts'))
    if rFonts is None:
        rFonts = OxmlElement('w:rFonts')
        rPr.insert(0, rFonts)
    for attr in ('w:ascii', 'w:hAnsi', 'w:cs', 'w:eastAsia'):
        rFonts.set(qn(attr), 'Times New Roman')
    for tag in ('w:rFontsTheme',):
        pass


def make_para(text='', bold=None, align=WD_ALIGN_PARAGRAPH.JUSTIFY,
              indent=INDENT, size=BODY_SIZE, space_before=0, space_after=0,
              keep_next=False, page_break=False, line=1.0):
    p = OxmlElement('w:p')
    pPr = OxmlElement('w:pPr')
    p.append(pPr)

    if page_break:
        pPr.append(OxmlElement('w:pageBreakBefore'))
    if keep_next:
        pPr.append(OxmlElement('w:keepNext'))
    if line is not None:
        sp = OxmlElement('w:spacing')
        sp.set(qn('w:before'), str(int(space_before * 20)))
        sp.set(qn('w:after'), str(int(space_after * 20)))
        sp.set(qn('w:line'), str(int(line * 240)))
        sp.set(qn('w:lineRule'), 'auto')
        pPr.append(sp)
    ind = OxmlElement('w:ind')
    ind.set(qn('w:firstLine'), str(int(round(indent.twips))) if indent else '0')
    ind.set(qn('w:left'), '0')
    pPr.append(ind)
    jc = OxmlElement('w:jc')
    jc.set(qn('w:val'), {WD_ALIGN_PARAGRAPH.JUSTIFY: 'both',
                         WD_ALIGN_PARAGRAPH.CENTER: 'center',
                         WD_ALIGN_PARAGRAPH.LEFT: 'left',
                         WD_ALIGN_PARAGRAPH.RIGHT: 'right'}[align])
    pPr.append(jc)

    if text:
        r = OxmlElement('w:r')
        rPr = OxmlElement('w:rPr')
        rf = OxmlElement('w:rFonts')
        for attr in ('w:ascii', 'w:hAnsi', 'w:cs', 'w:eastAsia'):
            rf.set(qn(attr), 'Times New Roman')
        rPr.append(rf)
        if bold:
            rPr.append(OxmlElement('w:b'))
            rPr.append(OxmlElement('w:bCs'))
        sz = OxmlElement('w:sz')
        sz.set(qn('w:val'), str(int(size * 2)))
        rPr.append(sz)
        szcs = OxmlElement('w:szCs')
        szcs.set(qn('w:val'), str(int(size * 2)))
        rPr.append(szcs)
        r.append(rPr)
        t = OxmlElement('w:t')
        t.set(qn('xml:space'), 'preserve')
        t.text = text
        r.append(t)
        p.append(r)
    return p


def heading_paragraph(text, level=1, page_break=True):
    """Заголовок главы (16 пт, по центру) или подраздела (14 пт, полужирный)."""
    if level == 1:
        return make_para(text.upper(), bold=True, align=WD_ALIGN_PARAGRAPH.CENTER,
                         indent=None, size=HEAD_SIZE, space_after=12,
                         keep_next=True, page_break=page_break)
    if level == 2:
        return make_para(text, bold=True, align=WD_ALIGN_PARAGRAPH.JUSTIFY,
                         indent=INDENT, size=BODY_SIZE, space_before=8,
                         space_after=6, keep_next=True)
    return make_para(text, bold=True, align=WD_ALIGN_PARAGRAPH.JUSTIFY,
                     indent=INDENT, size=BODY_SIZE, space_before=6,
                     space_after=4, keep_next=True)


def clear_paragraph(p):
    """Оставляет оформление абзаца, убирает содержимое."""
    for child in list(p):
        if child.tag != W_PPR:
            p.remove(child)


def set_text(p, text, bold=None, size=BODY_SIZE, align=None, indent=None):
    """Заменяет содержимое абзаца одним прогоном, сохраняя pPr."""
    pPr = p.find(W_PPR)
    for child in list(p):
        if child.tag != W_PPR:
            p.remove(child)
    r = OxmlElement('w:r')
    rPr = OxmlElement('w:rPr')
    rf = OxmlElement('w:rFonts')
    for attr in ('w:ascii', 'w:hAnsi', 'w:cs', 'w:eastAsia'):
        rf.set(qn(attr), 'Times New Roman')
    rPr.append(rf)
    if bold:
        rPr.append(OxmlElement('w:b'))
        rPr.append(OxmlElement('w:bCs'))
    sz = OxmlElement('w:sz')
    sz.set(qn('w:val'), str(int(size * 2)))
    rPr.append(sz)
    r.append(rPr)
    t = OxmlElement('w:t')
    t.set(qn('xml:space'), 'preserve')
    t.text = text
    r.append(t)
    p.append(r)

    if pPr is None:
        pPr = OxmlElement('w:pPr')
        p.insert(0, pPr)
    if align is not None:
        jc = pPr.find(qn('w:jc'))
        if jc is None:
            jc = OxmlElement('w:jc')
            pPr.append(jc)
        jc.set(qn('w:val'), {WD_ALIGN_PARAGRAPH.JUSTIFY: 'both',
                             WD_ALIGN_PARAGRAPH.CENTER: 'center',
                             WD_ALIGN_PARAGRAPH.LEFT: 'left'}[align])
    if indent is not None:
        ind = pPr.find(qn('w:ind'))
        if ind is None:
            ind = OxmlElement('w:ind')
            pPr.append(ind)
        ind.set(qn('w:firstLine'), str(int(round(indent.twips))) if indent else '0')
    return p


def text_of(el):
    return ''.join(t.text or '' for t in el.iter(W_T))


def is_empty(el):
    return not text_of(el).strip() and not el.findall('.//' + qn('w:drawing'))


def index_after(anchor, n=0):
    """Элемент, перед которым вставлять (после якоря и n следующих)."""
    el = anchor
    for _ in range(n):
        el = el.getnext()
    return el


def insert_after(anchor, *elements):
    """Вставляет элементы после anchor, возвращает последний."""
    prev = anchor
    for el in elements:
        prev.addnext(el)
        prev = el
    return prev


# ------------------------------------------------------------ снимки рисунков --
def take_picture(p):
    """Отрезает от абзаца рисунок вместе с его relationship, чтобы вставить
    в другое место, не копируя файл изображения."""
    drawings = p.findall('.//' + qn('w:drawing'))
    if not drawings:
        return None
    pic = OxmlElement('w:p')
    picPr = OxmlElement('w:pPr')
    jc = OxmlElement('w:jc')
    jc.set(qn('w:val'), 'center')
    picPr.append(jc)
    pic.append(picPr)
    r = OxmlElement('w:r')
    for d in drawings:
        r.append(d)
    pic.append(r)
    return pic


def make_table_caption(text):
    return make_para(text, align=WD_ALIGN_PARAGRAPH.LEFT, indent=Cm(0),
                     space_before=6, space_after=2, keep_next=True)


def make_figure_caption(text):
    return make_para(text, align=WD_ALIGN_PARAGRAPH.CENTER, indent=None,
                     space_before=2, space_after=8)


def section_break_before(paragraph):
    """Разрыв секции перед абзацем (новая страница)."""
    pPr = paragraph.find(W_PPR)
    if pPr is None:
        pPr = OxmlElement('w:pPr')
        paragraph.insert(0, pPr)
    sect = OxmlElement('w:sectPr')
    cols = OxmlElement('w:cols')
    cols.set(qn('w:space'), '708')
    sect.append(cols)
    pPr.append(sect)
    return sect
