# -*- coding: utf-8 -*-
import copy
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

def _find(doc, prefix, exact=False, occurrence=0):
    hits = []
    for p in doc.paragraphs:
        t = p.text.strip()
        if (t == prefix) if exact else t.startswith(prefix):
            hits.append(p)
    if len(hits) <= occurrence:
        raise KeyError('не найден абзац: %r (найдено %d, нужен №%d)' % (prefix[:60], len(hits), occurrence))
    return hits[occurrence]

def _flat(elements):
    out = []
    for e in elements:
        if isinstance(e, (list, tuple)):
            out.extend(_flat(e))
        elif e is not None:
            out.append(e)
    return out

def _insert_after(el, elements):
    elements = _flat(elements)
    cur = el
    for e in elements:
        cur.addnext(e)
        cur = e

def replace(doc, prefix, elements, exact=False, occurrence=0, keep_anchor=False):
    p = _find(doc, prefix, exact, occurrence)
    el = p._p
    if elements:
        _insert_after(el, elements)
    if not keep_anchor:
        el.getparent().remove(el)

def insert_before(doc, prefix, elements):
    p = _find(doc, prefix)
    el = p._p
    for e in _flat(elements):
        el.addprevious(e)

def insert_after(doc, prefix, elements):
    p = _find(doc, prefix)
    _insert_after(p._p, elements)

def fix(doc, prefix, new_text, exact=False, occurrence=0):
    """Заменяет текст абзаца целиком, сохраняя оформление первого прогона."""
    p = _find(doc, prefix, exact, occurrence)
    runs = p.runs
    if not runs:
        raise ValueError('в абзаце нет прогонов: %r' % prefix[:50])
    runs[0].text = new_text
    for r in runs[1:]:
        r._r.getparent().remove(r._r)

def delete(doc, prefix, exact=False, occurrence=0):
    p = _find(doc, prefix, exact, occurrence)
    p._p.getparent().remove(p._p)

def _tc_text(tc, text, rpr, bold=False):
    # оставляем один абзац, меняем его текст
    ps = tc.findall(qn('w:p'))
    for extra in ps[1:]:
        tc.remove(extra)
    p = ps[0]
    for r in p.findall(qn('w:r')):
        p.remove(r)
    r = OxmlElement('w:r')
    if rpr is not None:
        r.append(copy.deepcopy(rpr))
    if bold:
        rpr2 = r.find(qn('w:rPr'))
        if rpr2 is None:
            rpr2 = OxmlElement('w:rPr'); r.insert(0, rpr2)
        rpr2.append(OxmlElement('w:b'))
    t = OxmlElement('w:t')
    t.set(qn('xml:space'), 'preserve')
    t.text = text
    r.append(t)
    p.append(r)

def table_by_first_cell(doc, first_cell_text):
    for t in doc.tables:
        try:
            if t.rows[0].cells[0].text.strip().startswith(first_cell_text):
                return t
        except Exception:
            continue
    raise KeyError('таблица не найдена: %r' % first_cell_text)

def add_table_column(doc, header, values):
    t = table_by_first_cell(doc, 'Критерии')
    rows = t.rows
    for i, row in enumerate(rows):
        last = row.cells[-1]._tc
        new = copy.deepcopy(last)
        if i == 0:
            _tc_text(new, header, None, bold=True)
        else:
            val = values[i-1] if i-1 < len(values) else ''
            _tc_text(new, val, None)
        last.addnext(new)

def append_table_rows(doc, rows):
    t = table_by_first_cell(doc, '№')
    last_tr = t.rows[-1]._tr
    for row in rows:
        tr = copy.deepcopy(last_tr)
        tcs = tr.findall(qn('w:tc'))
        for i, cell in enumerate(tcs):
            _tc_text(cell, row[i] if i < len(row) else '', None)
        last_tr.addnext(tr)
        last_tr = tr

def _builder_rpr(doc):
    """rPr обычного абзаца — для серых врезок."""
    from docx.oxml import OxmlElement
    for p in doc.paragraphs:
        if p.style.name == 'Normal' and p.text.strip() and p.runs and p.runs[0]._r.rPr is not None:
            return p.runs[0]._r.rPr
    return OxmlElement('w:rPr')

def shot(doc, anchor, howto):
    """Серая врезка «как получить вид для скриншота» перед подписью рисунка anchor.
    Если подписи ещё нет — врезка ставится перед заголовком главы."""
    import sys, os
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import docgen
    b = docgen.Builder(doc)
    p = b.shot(howto)
    target = None
    for par in doc.paragraphs:
        if par.text.strip().startswith(anchor):
            target = par
            break
    if target is None:
        raise KeyError('не найден якорь врезки: ' + anchor)
    target._p.addprevious(p)

def delete_table(doc, first_cell_prefix):
    for t in doc.tables:
        try:
            first = t.rows[0].cells[0].text.strip()
        except Exception:
            continue
        if first.startswith(first_cell_prefix):
            t._tbl.getparent().remove(t._tbl)
            return True
    return False

def append_end(doc, elements):
    """Дописывает блоки в самый конец документа (перед sectPr)."""
    from docx.oxml.ns import qn
    body = doc.element.body
    sectPr = body.find(qn('w:sectPr'))
    for e in _flat(elements):
        if sectPr is not None:
            sectPr.addprevious(e)
        else:
            body.append(e)

def find(doc, prefix, exact=False, occurrence=0):
    return _find(doc, prefix, exact, occurrence)

def flat(elements):
    return _flat(elements)
