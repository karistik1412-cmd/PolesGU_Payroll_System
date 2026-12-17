# -*- coding: utf-8 -*-
"""Сборка документа: строит .docx из размеченного текста, сохраняя оформление записки."""
import copy, os, re
import docx
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Pt, Cm, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, 'Курсач 3 курс Скриган Изменённое.docx')

def load():
    return docx.Document(SRC)

# ---------- шаблоны оформления (берём из самого документа) ----------
def grab_templates(doc):
    t = {}
    for p in doc.paragraphs:
        style = p.style.name
        if style == 'Normal' and p.paragraph_format.first_line_indent is not None and 'body' not in t and p.text.strip():
            t['body_ppr'] = copy.deepcopy(p._p.pPr)
            if p.runs and p.runs[0]._r.rPr is not None:
                t['body_rpr'] = copy.deepcopy(p.runs[0]._r.rPr)
        if style == 'Heading 1' and 'h1_ppr' not in t:
            t['h1_ppr'] = copy.deepcopy(p._p.pPr) if p._p.pPr is not None else None
            if p.runs and p.runs[0]._r.rPr is not None:
                t['h1_rpr'] = copy.deepcopy(p.runs[0]._r.rPr)
        if style == 'Heading 2' and 'h2_ppr' not in t:
            t['h2_ppr'] = copy.deepcopy(p._p.pPr) if p._p.pPr is not None else None
            if p.runs and p.runs[0]._r.rPr is not None:
                t['h2_rpr'] = copy.deepcopy(p.runs[0]._r.rPr)
        if style == 'Normal' and p.alignment == WD_ALIGN_PARAGRAPH.CENTER and p.text.startswith('Рисунок') and 'cap_ppr' not in t:
            t['cap_ppr'] = copy.deepcopy(p._p.pPr)
            if p.runs and p.runs[0]._r.rPr is not None:
                t['cap_rpr'] = copy.deepcopy(p.runs[0]._r.rPr)
    if 'body_rpr' not in t:
        t['body_rpr'] = OxmlElement('w:rPr')
    if 'cap_rpr' not in t:
        t['cap_rpr'] = copy.deepcopy(t['body_rpr'])
    return t

# ---------- низкоуровневые конструкторы ----------
def _p(style=None):
    p = OxmlElement('w:p')
    if style:
        ppr = OxmlElement('w:pPr')
        ps = OxmlElement('w:pStyle'); ps.set(qn('w:val'), _style_id(style))
        ppr.append(ps)
        p.append(ppr)
    return p

_STYLE_IDS = {}

def register_styles(doc):
    for s in doc.styles:
        try:
            _STYLE_IDS[s.name] = s.style_id
        except Exception:
            pass

def _style_id(name):
    return _STYLE_IDS.get(name, name)

def _set_ppr(p, ppr):
    old = p.find(qn('w:pPr'))
    if old is not None: p.remove(old)
    p.insert(0, copy.deepcopy(ppr))

def _fix_ppr(ppr, align=None, indent=None, space_after=None, space_before=None, keep_next=False):
    """Правит копию pPr: выравнивание/отступ/интервалы."""
    import copy as _c
    ppr = _c.deepcopy(ppr) if ppr is not None else OxmlElement('w:pPr')
    if align is not None:
        for tag in ('w:jc',):
            el = ppr.find(qn(tag))
            if el is not None: ppr.remove(el)
        jc = OxmlElement('w:jc'); jc.set(qn('w:val'), align)
        # jc должен идти после spacing/ind
        ppr.append(jc)
    if indent is not None:
        ind = ppr.find(qn('w:ind'))
        if ind is None:
            ind = OxmlElement('w:ind'); ppr.append(ind)
        for a in ('w:firstLine', 'w:left', 'w:right', 'w:firstLineChars'):
            if ind.get(qn(a)) is not None: del ind.attrib[qn(a)]
        if indent != 0:
            ind.set(qn('w:firstLine'), str(indent))
        else:
            ind.set(qn('w:firstLine'), '0')
    if space_after is not None:
        sp = ppr.find(qn('w:spacing'))
        if sp is None:
            sp = OxmlElement('w:spacing'); ppr.append(sp)
        sp.set(qn('w:after'), str(space_after))
    if space_before is not None:
        sp = ppr.find(qn('w:spacing'))
        if sp is None:
            sp = OxmlElement('w:spacing'); ppr.append(sp)
        sp.set(qn('w:before'), str(space_before))
    if keep_next:
        kn = OxmlElement('w:keepNext'); ppr.append(kn)
    return ppr

def _run(text, rpr, bold=False, italic=False, mono=False, size=None, color=None):
    r = OxmlElement('w:r')
    rpr2 = copy.deepcopy(rpr) if rpr is not None else OxmlElement('w:rPr')
    if mono:
        rf = rpr2.find(qn('w:rFonts'))
        if rf is None:
            rf = OxmlElement('w:rFonts'); rpr2.insert(0, rf)
        rf.set(qn('w:ascii'), 'Consolas'); rf.set(qn('w:hAnsi'), 'Consolas')
        rf.set(qn('w:cs'), 'Consolas')
    if bold:
        if rpr2.find(qn('w:b')) is None:
            rpr2.append(OxmlElement('w:b'))
    if italic:
        el = OxmlElement('w:i'); rpr2.append(el)
    if size:
        el = OxmlElement('w:sz'); el.set(qn('w:val'), str(int(size*2))); rpr2.append(el)
        el2 = OxmlElement('w:szCs'); el2.set(qn('w:val'), str(int(size*2))); rpr2.append(el2)
    if color:
        el = OxmlElement('w:color'); el.set(qn('w:val'), color); rpr2.append(el)
    if rpr2 is not None and len(rpr2):
        r.append(rpr2)
    t = OxmlElement('w:t')
    t.set(qn('xml:space'), 'preserve')
    t.text = text
    r.append(t)
    return r

INLINE = re.compile(r'(\*\*.+?\*\*|\*.+?\*)')

def rich_runs(text, rpr, **kw):
    runs = []
    for part in INLINE.split(text):
        if not part: continue
        if part.startswith('**') and part.endswith('**') and len(part) > 4:
            runs.append(_run(part[2:-2], rpr, bold=True, **kw))
        elif part.startswith('*') and part.endswith('*') and len(part) > 2:
            runs.append(_run(part[1:-1], rpr, italic=True, **kw))
        else:
            runs.append(_run(part, rpr, **kw))
    return runs

# ---------- блоки ----------
class Builder:
    def __init__(self, doc):
        self.doc = doc
        self.t = grab_templates(doc)

    def body(self, text, align=None, indent=None):
        p = OxmlElement('w:p')
        _set_ppr(p, self.t['body_ppr'])
        if align or indent is not None:
            _set_ppr(p, _fix_ppr(self.t['body_ppr'], align=align, indent=indent))
        for r in rich_runs(text, self.t['body_rpr']):
            p.append(r)
        return p

    def subtitle(self, text):
        """Полужирный абзац без нумерации — для подзаголовков внутри раздела."""
        p = OxmlElement('w:p')
        _set_ppr(p, _fix_ppr(self.t['body_ppr'], indent=0, space_before=120, space_after=120, keep_next=True))
        p.append(_run(text, self.t['body_rpr'], bold=True))
        return p

    def heading(self, text, level):
        p = OxmlElement('w:p')
        ppr = self.t.get('h%d_ppr' % level)
        rpr = self.t.get('h%d_rpr' % level)
        if ppr is None and level > 2:
            ppr = copy.deepcopy(self.t.get('h2_ppr'))
        if rpr is None and level > 2:
            rpr = copy.deepcopy(self.t.get('h2_rpr'))
        if ppr is None:
            ppr = OxmlElement('w:pPr')
            ps = OxmlElement('w:pStyle'); ps.set(qn('w:val'), 'Heading%d' % level); ppr.append(ps)
        _set_ppr(p, ppr)
        p.append(_run(text, rpr))
        return p

    def plain(self, text, align=None, indent=None):
        p = self.body(text, align=align, indent=indent)
        return p

    def picture(self, path, width_cm=15.5):
        """Абзац с рисунком по центру (схемы и диаграммы)."""
        from docx.shared import Cm
        from docx.enum.text import WD_ALIGN_PARAGRAPH
        tmp = self.doc.add_paragraph()
        tmp.alignment = WD_ALIGN_PARAGRAPH.CENTER
        tmp.paragraph_format.first_line_indent = Cm(0)
        tmp.paragraph_format.space_before = Pt(10)
        tmp.paragraph_format.space_after = Pt(4)
        tmp.add_run().add_picture(path, width=Cm(width_cm))
        p = tmp._p
        p.getparent().remove(p)
        return p

    def caption(self, text):
        p = OxmlElement('w:p')
        ppr = self.t.get('cap_ppr')
        if ppr is None:
            ppr = _fix_ppr(self.t['body_ppr'], align='center', indent=0)
        _set_ppr(p, _fix_ppr(ppr, align='center', indent=0, space_before=60, space_after=160))
        for r in rich_runs(text, self.t['cap_rpr']):
            p.append(r)
        return p

    def shot(self, howto):
        """Серая инструкция: как получить вид для скриншота (удалить перед сдачей)."""
        p = OxmlElement('w:p')
        ppr = _fix_ppr(self.t['body_ppr'], align='left', indent=0, space_before=80, space_after=80)
        shd = OxmlElement('w:shd')
        shd.set(qn('w:val'), 'clear'); shd.set(qn('w:color'), 'auto'); shd.set(qn('w:fill'), 'F2F2F2')
        ppr.append(shd)
        _set_ppr(p, ppr)
        p.append(_run('СКРИНШОТ ▸ ', self.t['body_rpr'], bold=True, color='7F7F7F'))
        p.append(_run(howto, self.t['body_rpr'], italic=True, color='7F7F7F'))
        return p

    def placeholder(self, label, height_cm=7.0, note=None):
        """Пустая рамка под будущий рисунок: видимая рамка нужной высоты,
        внутри — что именно должно попасть в кадр."""
        from docx.shared import Cm, Pt as _Pt
        tmp = self.doc.add_paragraph()
        tmp.alignment = WD_ALIGN_PARAGRAPH.CENTER
        pf = tmp.paragraph_format
        pf.first_line_indent = Cm(0)
        pf.left_indent = Cm(0)
        pf.space_before = _Pt(10)
        pf.space_after = _Pt(6)
        pf.line_spacing = 1.0
        run = tmp.add_run(label)
        if note:
            run.add_break()
            run.add_text(note)
        run.font.size = _Pt(11)
        run.font.color.rgb = RGBColor(0x80, 0x80, 0x80)
        run.italic = True
        p = tmp._p
        p.getparent().remove(p)
        ppr = p.find(qn('w:pPr'))
        if ppr is None:
            ppr = OxmlElement('w:pPr')
            p.insert(0, ppr)
        pbdr = OxmlElement('w:pBdr')
        for side in ('top', 'left', 'bottom', 'right'):
            b = OxmlElement('w:' + side)
            b.set(qn('w:val'), 'dashed'); b.set(qn('w:sz'), '6')
            b.set(qn('w:space'), '8'); b.set(qn('w:color'), 'BFBFBF')
            pbdr.append(b)
        ppr.append(pbdr)
        # высота «окна» под снимок: минимальная высота строки абзаца
        sp = ppr.find(qn('w:spacing'))
        if sp is None:
            sp = OxmlElement('w:spacing'); ppr.append(sp)
        sp.set(qn('w:before'), '120')
        sp.set(qn('w:after'), '120')
        sp.set(qn('w:line'), str(int(height_cm * 567)))
        sp.set(qn('w:lineRule'), 'exact')
        return p

    def table(self, head, rows, widths=None, caption=None, font=11):
        blocks = []
        if caption:
            blocks.append(self.caption(caption))
        tbl = OxmlElement('w:tbl')
        tblPr = OxmlElement('w:tblPr')
        st = OxmlElement('w:tblStyle'); st.set(qn('w:val'), 'TableGrid'); tblPr.append(st)
        tw = OxmlElement('w:tblW'); tw.set(qn('w:w'), '5000'); tw.set(qn('w:type'), 'pct'); tblPr.append(tw)
        jc = OxmlElement('w:jc'); jc.set(qn('w:val'), 'center'); tblPr.append(jc)
        borders = OxmlElement('w:tblBorders')
        for side in ('top', 'left', 'bottom', 'right', 'insideH', 'insideV'):
            b = OxmlElement('w:' + side)
            b.set(qn('w:val'), 'single'); b.set(qn('w:sz'), '4'); b.set(qn('w:space'), '0'); b.set(qn('w:color'), '000000')
            borders.append(b)
        tblPr.append(borders)
        tbl.append(tblPr)
        _add_grid(tbl, len(head))
        for i, row in enumerate([head] + rows):
            tr = OxmlElement('w:tr')
            if i == 0:
                trPr = OxmlElement('w:trPr')
                th = OxmlElement('w:tblHeader'); trPr.append(th)
                tr.append(trPr)
            for j, cell in enumerate(row):
                tc = OxmlElement('w:tc')
                tcPr = OxmlElement('w:tcPr')
                if widths and j < len(widths):
                    w = OxmlElement('w:tcW'); w.set(qn('w:w'), str(widths[j])); w.set(qn('w:type'), 'pct')
                    tcPr.append(w)
                va = OxmlElement('w:vAlign'); va.set(qn('w:val'), 'center'); tcPr.append(va)
                tc.append(tcPr)
                p = OxmlElement('w:p')
                ppr = _fix_ppr(self.t['body_ppr'], align='center', indent=0, space_before=20, space_after=20)
                sp = ppr.find(qn('w:spacing'))
                sp.set(qn('w:line'), '240'); sp.set(qn('w:lineRule'), 'auto')
                _set_ppr(p, ppr)
                for r in rich_runs(str(cell), self.t['body_rpr'], bold=(i == 0), size=font):
                    p.append(r)
                tc.append(p)
                tr.append(tc)
            tbl.append(tr)
        blocks.append(tbl)
        # пустой абзац после таблицы
        p = OxmlElement('w:p')
        _set_ppr(p, _fix_ppr(self.t['body_ppr'], indent=0, space_after=0))
        blocks.append(p)
        return blocks

    def code(self, code, caption=None):
        blocks = []
        if caption:
            blocks.append(self.caption(caption))
        tbl = OxmlElement('w:tbl')
        tblPr = OxmlElement('w:tblPr')
        st = OxmlElement('w:tblStyle'); st.set(qn('w:val'), 'TableGrid'); tblPr.append(st)
        tw = OxmlElement('w:tblW'); tw.set(qn('w:w'), '5000'); tw.set(qn('w:type'), 'pct'); tblPr.append(tw)
        tbl.append(tblPr)
        _add_grid(tbl, 1)
        tr = OxmlElement('w:tr')
        tc = OxmlElement('w:tc')
        tcPr = OxmlElement('w:tcPr')
        shd = OxmlElement('w:shd'); shd.set(qn('w:val'), 'clear'); shd.set(qn('w:color'), 'auto'); shd.set(qn('w:fill'), 'FAFAFA')
        tcPr.append(shd)
        tc.append(tcPr)
        first = True
        for line in code.replace('\t', '    ').split('\n'):
            p = OxmlElement('w:p')
            ppr = _fix_ppr(self.t['body_ppr'], indent=0,
                           space_before=0, space_after=0)
            sp = ppr.find(qn('w:spacing'))
            sp.set(qn('w:line'), '240'); sp.set(qn('w:lineRule'), 'auto')
            _set_ppr(p, ppr)
            r = _run(line if line else ' ', self.t['body_rpr'], mono=True, size=9)
            p.append(r)
            tc.append(p)
            first = False
        tr.append(tc)
        tbl.append(tr)
        blocks.append(tbl)
        p = OxmlElement('w:p')
        _set_ppr(p, _fix_ppr(self.t['body_ppr'], indent=0, space_after=0))
        blocks.append(p)
        return blocks

def _add_grid(tbl, cols):
    grid = OxmlElement('w:tblGrid')
    for _ in range(cols):
        gc = OxmlElement('w:gridCol')
        gc.set(qn('w:w'), str(int(9000 / max(cols, 1))))
        grid.append(gc)
    tbl.append(grid)

# ---------- вставка и удаление ----------
def find_para(doc, prefix, exact=False, occurrence=0):
    hits = []
    for p in doc.paragraphs:
        t = p.text.strip()
        if (t == prefix) if exact else t.startswith(prefix):
            hits.append(p)
    if len(hits) <= occurrence:
        raise KeyError('не найден абзац: %r (найдено %d)' % (prefix, len(hits)))
    return hits[occurrence]

def insert_after(anchor_el, elements):
    cur = anchor_el
    for el in elements:
        cur.addnext(el)
        cur = el
    return cur

def replace_para(doc, prefix, elements, exact=False, occurrence=0, keep_anchor=False):
    p = find_para(doc, prefix, exact=exact, occurrence=occurrence)
    el = p._p
    if elements:
        insert_after(el, elements)
    if not keep_anchor:
        el.getparent().remove(el)

def insert_before_para(doc, prefix, elements, exact=False, occurrence=0):
    p = find_para(doc, prefix, exact=exact, occurrence=occurrence)
    el = p._p
    for e in elements:
        el.addprevious(e)

def delete_para(doc, prefix, exact=False, occurrence=0):
    p = find_para(doc, prefix, exact=exact, occurrence=occurrence)
    p._p.getparent().remove(p._p)
