# -*- coding: utf-8 -*-
"""Финальное оформление записки:
   * сплошной текст — маркеры и нумерация убираются, пункты перечня сливаются
     в один абзац (слияние идёт только по реально соседним абзацам-пунктам,
     поэтому заголовки, подписи рисунков и таблицы не затрагиваются);
   * выводы по главам — один абзац в конце главы, без отдельного заголовка;
   * основной текст — Times New Roman 18 пт, одинарный интервал;
   * каждая глава и завершающие разделы — с новой страницы;
   * нумерация страниц начинается с ВВЕДЕНИЯ (страница 5).
"""
import copy
import re

from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Pt, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.text.paragraph import Paragraph

# ---------------------------------------------------------------- выводы ----
CH = {
    1: ('В ходе аналитического обзора предметной области и сравнительного анализа существующих '
        'программных аналогов было выявлено, что готовые коммерческие решения (такие как «1С», '
        '«Парус» и «БЭСТ») обладают избыточной функциональностью, высокой стоимостью владения '
        'и сложны в адаптации под узкоспециализированные задачи кафедрального вуза. Рассмотренные '
        'нормативные документы и методика расчёта показали, что начисление заработной платы '
        'в бюджетной организации строго регламентировано и включает расчёт оклада от базовой '
        'ставки и коэффициента должности, начисление надбавок, исчисление пособий и отпускных, '
        'применение налоговых вычетов и удержание обязательных взносов, поэтому ошибка на любом '
        'из этапов приводит к перерасчётам и санкциям контролирующих органов. На основе выявленных '
        'недостатков аналогов была обоснована актуальность разработки собственного '
        'специализированного сетевого программного средства, сформулированы функциональные '
        'требования к системе (учёт кадров, табелей, расчёт начислений и удержаний, отчётность, '
        'аналитика), требования к расчётной части и критерии качества, по которым результат будет '
        'приниматься. Выбранный стек технологий (клиент-серверная архитектура, C# WPF, MS SQL '
        'Server) и обоснованное применение многопоточности на стороне сервера позволяют создать '
        'производительное, отказоустойчивое и удобное в эксплуатации приложение, отвечающее '
        'современным требованиям автоматизации бухгалтерского учёта.'),
    2: ('Во второй главе выполнено проектирование программного средства: построена функциональная '
        'модель деятельности бухгалтерии в нотации IDEF0, разработаны диаграммы деятельности '
        'и диаграмма вариантов использования для трёх ролей с идентификаторами ВИ-1…ВИ-12, '
        'спроектирована база данных из семи связанных таблиц, приведённая к третьей нормальной '
        'форме, определены структура классов серверной и клиентской частей с применением шаблонов '
        'проектирования, требования к информационной безопасности и проработан пользовательский '
        'интерфейс с описанием назначения каждого элемента управления. Полученное проектное '
        'решение обладает полнотой, достаточной для перехода к реализации: для каждого требования '
        'определены данные, алгоритм обработки и экран, на котором требование выполняется, что '
        'позволило в третьей главе сосредоточиться на программной реализации, не возвращаясь '
        'к пересмотру структуры базы данных и состава экранов.'),
    3: ('В третьей главе реализованы алгоритмы, охватывающие основные процессы системы: '
        'авторизация с хранением хеша пароля и параметризованными запросами, добавление сотрудника '
        'с проверкой бизнес-правил до записи в базу данных, удаление в транзакции с очисткой '
        'дочерних записей, расчёт заработной платы по восьмишаговой схеме с автоматическим '
        'начислением надбавки за стаж, объединением совместительства и исчислением налогов '
        'и взносов, а также импорт табеля из файлов Excel и формирование выходных документов. '
        'Применение шаблона «Стратегия» позволило вынести различие между почасовым и подневным '
        'расчётом в отдельные классы, а вынесение правил надбавки за стаж в общий файл PayrollRules '
        'исключило расхождение между расчётом и подсказками интерфейса. Реализованные алгоритмы '
        'обеспечивают корректность вычислений, защиту данных и устойчивость системы к ошибкам '
        'ввода, что подтверждается результатами тестирования, приведёнными в следующей главе.'),
    4: ('В четвёртой главе проведено функциональное тестирование разработанного программного '
        'средства методом «чёрного ящика» с дополнительными проверками граничных значений '
        'и ошибочных действий пользователя: проверены авторизация и разграничение прав по ролям, '
        'импорт табеля из Excel, расчёт заработной платы с льготами и совместительством, влияние '
        'удержания на сумму к выплате, ведение справочника сотрудников и учётных записей, '
        'построение аналитических графиков, подготовка к печати и смена языка интерфейса. '
        'Все сценарные тесты и серия граничных проверок пройдены, расхождений фактического '
        'результата с ожидаемым не выявлено, аварийных завершений и повреждений данных '
        'не зафиксировано. Обнаруженные в ходе разработки замечания по оформлению графиков '
        'и таблиц устранены и повторно проверены, что позволяет считать программное средство '
        'готовым к опытной эксплуатации.'),
    5: ('В пятой главе составлена инструкция по использованию программы: описаны вход в систему '
        'и разграничение ролей, назначение и порядок работы с каждым экраном — «Главная», '
        '«Сотрудники», «Табель», «Расчёт зарплаты», «Пользователи», — а также работа с карточкой '
        'сотрудника, аналитическими графиками, печатью листков и ведомостей, выгрузкой в Excel '
        'и сменой языка интерфейса. Инструкция рассчитана на пользователя, знакомого с основами '
        'работы в Windows, и не требует знания языков программирования или администрирования '
        'СУБД, что позволяет эксплуатировать систему в бухгалтерии университета силами его '
        'сотрудников.'),
}

# маркеры, которыми начинаются абзацы-пункты перечня
MARKER = re.compile(r'^\s*(?:[–—•·▪]\s*|\d{1,2}[.)]\s+)')

TEXT_W = 16.5          # ширина полосы набора, см
BODY_SIZE = 18         # кегль основного текста, пт
TABLE_SIZE = 12        # кегль таблиц, пт
CODE_SIZE = 9          # кегль листингов, пт


# ------------------------------------------------------------- служебное ----
def _set_sz(rpr, size):
    for tag in ('w:sz', 'w:szCs'):
        el = rpr.find(qn(tag))
        if el is not None:
            rpr.remove(el)
    for tag in ('w:sz', 'w:szCs'):
        el = OxmlElement(tag)
        el.set(qn('w:val'), str(int(size * 2)))
        rpr.append(el)


def _set_font(rpr, name='Times New Roman'):
    rf = rpr.find(qn('w:rFonts'))
    if rf is None:
        rf = OxmlElement('w:rFonts')
        rpr.insert(0, rf)
    for a in ('w:ascii', 'w:hAnsi', 'w:cs', 'w:eastAsia'):
        rf.set(qn(a), name)
    for a in ('w:asciiTheme', 'w:hAnsiTheme', 'w:cstheme', 'w:eastAsiaTheme'):
        if rf.get(qn(a)) is not None:
            del rf.attrib[qn(a)]


def _run_font(run, size, name='Times New Roman'):
    rpr = run._r.get_or_add_rPr()
    _set_font(rpr, name)
    _set_sz(rpr, size)


def _style_font(doc, name, size, bold=None):
    try:
        st = doc.styles[name]
    except KeyError:
        return
    st.font.name = 'Times New Roman'
    st.font.size = Pt(size)
    if bold is not None:
        st.font.bold = bold
    rpr = st.element.get_or_add_rPr()
    _set_font(rpr)
    _set_sz(rpr, size)
    pf = st.paragraph_format
    pf.line_spacing = 1.0
    pf.space_before = Pt(0)
    pf.space_after = Pt(0)


def _set_spacing(p, line=240, before=0, after=0):
    ppr = p._p.get_or_add_pPr()
    sp = ppr.find(qn('w:spacing'))
    if sp is None:
        sp = OxmlElement('w:spacing')
        ppr.append(sp)
    sp.set(qn('w:line'), str(line))
    sp.set(qn('w:lineRule'), 'auto')
    sp.set(qn('w:before'), str(before))
    sp.set(qn('w:after'), str(after))


# --------------------------------------------------- сплошной текст ---------
def _is_item(p):
    """Абзац-пункт перечня: маркер, нумерация или стиль списка."""
    if p.style.name.startswith('Heading'):
        return False
    text = p.text.strip()
    if not text:
        return False
    if p.style.name == 'List Paragraph':
        return True
    ppr = p._p.pPr
    if ppr is not None and ppr.find(qn('w:numPr')) is not None:
        return True
    return bool(MARKER.match(text))


NUM = re.compile(r'^\s*(\d{1,2})[.)]\s+')


def _strip_marker(p):
    """Снимает маркер пункта. Номер («1.») сохраняется как часть текста:
    он несёт смысл (порядок шага инструкции), а списком пункт уже не является."""
    text = p.text.strip()
    if not text:
        return text
    m = NUM.match(text)
    if m:
        rest = text[m.end():].strip()
        if rest and rest[0].islower():
            rest = rest[0].upper() + rest[1:]
        return '%s. %s' % (m.group(1), rest)
    stripped = MARKER.sub('', text, count=1).strip()
    return stripped or text


def _join_items(texts):
    """Склеивает пункты в один абзац.
    Нумерованные шаги — через пробел, каждый с точкой; остальные — через «;»."""
    texts = [t.strip() for t in texts if t.strip()]
    numbered = any(NUM.match(t + ' ') for t in texts)
    parts = []
    for i, t in enumerate(texts):
        last = (i == len(texts) - 1)
        if numbered:
            if not t.endswith(('.', '!', '?')):
                t += '.'
        elif last:
            if t.endswith(';'):
                t = t[:-1] + '.'
            elif not t.endswith('.'):
                t += '.'
        else:
            if t.endswith('.'):
                t = t[:-1]
            if not t.endswith((';', ':', ',')):
                t += ';'
        parts.append(t)
    return ' '.join(parts)


def _new_paragraph_like(ref_p, text):
    """Новый абзац с оформлением ref_p (без нумерации и маркеров)."""
    p = OxmlElement('w:p')
    old = ref_p._p.find(qn('w:pPr'))
    if old is not None:
        ppr = copy.deepcopy(old)
        for tag in ('w:numPr', 'w:pStyle'):
            el = ppr.find(qn(tag))
            if el is not None:
                ppr.remove(el)
        p.append(ppr)
    r = OxmlElement('w:r')
    t = OxmlElement('w:t')
    t.set(qn('xml:space'), 'preserve')
    t.text = text
    r.append(t)
    p.append(r)
    return p


def solid(doc):
    """Убирает маркеры и нумерацию: каждый перечень становится сплошным текстом."""
    body = doc.element.body
    groups, cur = [], []
    for child in list(body.iterchildren()):
        if child.tag != qn('w:p'):
            if cur:
                groups.append(cur)
                cur = []
            continue
        p = Paragraph(child, doc)
        if _is_item(p):
            cur.append(p)
        elif cur:
            groups.append(cur)
            cur = []
    if cur:
        groups.append(cur)

    merged = 0
    for group in groups:
        texts = [_strip_marker(p) for p in group]
        text = _join_items(texts)
        if not text:
            for p in group:
                p._p.getparent().remove(p._p)
            continue
        anchor = group[0]
        new_p = _new_paragraph_like(anchor, text)
        anchor._p.addprevious(new_p)
        for p in group:
            p._p.getparent().remove(p._p)
        if len(group) > 1:
            merged += 1
    return merged


# ------------------------------------------------------------- выводы -------
HEAD_NEXT = {'ГЛАВА 1': 'ГЛАВА 2', 'ГЛАВА 2': 'ГЛАВА 3', 'ГЛАВА 3': 'ГЛАВА 4',
             'ГЛАВА 4': 'ГЛАВА 5', 'ГЛАВА 5': 'ЗАКЛЮЧЕНИЕ'}


def drop_conclusions(doc):
    """Удаляет разделы «Выводы по главе N» вместе с содержимым."""
    for n in CH:
        start = None
        for p in doc.paragraphs:
            if p.text.strip().lower().startswith('выводы по главе %d' % n):
                start = p
                break
        if start is None:
            continue
        node = start._p.getnext()
        while node is not None:
            if node.tag == qn('w:p'):
                par = Paragraph(node, start._parent)
                t = par.text.strip()
                if par.style.name.startswith('Heading') or re.match(r'^ГЛАВА\s*\d', t) or t == 'ЗАКЛЮЧЕНИЕ':
                    break
            elif node.tag == qn('w:tbl'):
                break
            nxt = node.getnext()
            node.getparent().remove(node)
            node = nxt
        start._p.getparent().remove(start._p)


def add_conclusions(doc):
    """Вставляет по одному абзацу выводов последним абзацем каждой главы."""
    for n, text in CH.items():
        nxt = HEAD_NEXT['ГЛАВА %d' % n]
        anchor = None
        for p in doc.paragraphs:
            if p.text.strip() == nxt:
                anchor = p
                break
        if anchor is None:
            raise KeyError('не найдена глава %s' % nxt)
        prev = anchor._p.getprevious()
        while prev is not None and prev.tag == qn('w:p') and not Paragraph(prev, anchor._parent).text.strip():
            prev = prev.getprevious()
        new = OxmlElement('w:p')
        r = OxmlElement('w:r')
        t = OxmlElement('w:t')
        t.set(qn('xml:space'), 'preserve')
        t.text = text
        r.append(t)
        new.append(r)
        if prev is not None:
            prev.addnext(new)
        else:
            anchor._p.addprevious(new)


# ------------------------------------------------------------- шрифт -------
def font_everywhere(doc):
    """18 пт, Times New Roman, одинарный интервал — для основного текста."""
    for name, size, bold in (('Normal', BODY_SIZE, None),
                             ('List Paragraph', BODY_SIZE, None),
                             ('Heading 1', BODY_SIZE, True),
                             ('Heading 2', BODY_SIZE, True),
                             ('Heading 3', BODY_SIZE, True),
                             ('Caption', BODY_SIZE, None)):
        _style_font(doc, name, size, bold)

    for p in doc.paragraphs:
        pf = p.paragraph_format
        pf.line_spacing = 1.0
        pf.space_before = Pt(0)
        pf.space_after = Pt(0)
        _set_spacing(p)
        t = p.text.strip()
        if t.startswith('Здесь размещается'):
            # рамка под будущий скриншот: остаётся по центру и мелким шрифтом
            p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            pf.first_line_indent = Cm(0)
            for r in p.runs:
                _run_font(r, 11)
                r.italic = True
            continue
        if not p.style.name.startswith('Heading'):
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
            if t and not t.startswith(('Рисунок', 'Таблица', 'Листинг', '[')):
                pf.first_line_indent = Cm(1.25)
        for r in p.runs:
            _run_font(r, BODY_SIZE)


def headings(doc):
    """Заголовки: главы по центру, параграфы — с абзацного отступа, без интервалов."""
    for p in doc.paragraphs:
        name = p.style.name
        if name == 'Heading 1':
            p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.space_before = Pt(12)
            p.paragraph_format.space_after = Pt(12)
            _set_spacing(p, before=240, after=240)
            for r in p.runs:
                r.bold = True
                _run_font(r, BODY_SIZE)
        elif name in ('Heading 2', 'Heading 3'):
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
            p.paragraph_format.first_line_indent = Cm(1.25)
            p.paragraph_format.space_before = Pt(10)
            p.paragraph_format.space_after = Pt(6)
            _set_spacing(p, before=200, after=120)
            for r in p.runs:
                r.bold = True
                _run_font(r, BODY_SIZE)


def captions(doc):
    """Подписи рисунков и таблиц — по центру, без отступа, 18 пт."""
    for p in doc.paragraphs:
        t = p.text.strip()
        if t.startswith(('Рисунок', 'Таблица', 'Листинг')):
            p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.space_before = Pt(6)
            p.paragraph_format.space_after = Pt(6)
            _set_spacing(p, before=120, after=120)
            for r in p.runs:
                _run_font(r, BODY_SIZE)


# ------------------------------------------------------------- таблицы ------
def tables(doc):
    """Таблицы: кегль 12 пт, ширины под полосу набора, шапка повторяется."""
    for t in doc.tables:
        rows = t.rows
        if not rows:
            continue
        cols = 0
        grid = t._tbl.find(qn('w:tblGrid'))
        if grid is not None:
            cols = len(grid.findall(qn('w:gridCol')))
        try:
            cols = max(cols, len(rows[0].cells))
        except Exception:
            pass
        code = cols == 1 and len(rows) == 1
        size = CODE_SIZE if code else TABLE_SIZE
        for row in rows:
            for cell in row.cells:
                for p in cell.paragraphs:
                    p.paragraph_format.first_line_indent = Cm(0)
                    p.paragraph_format.line_spacing = 1.0
                    p.paragraph_format.space_before = Pt(0)
                    p.paragraph_format.space_after = Pt(0)
                    _set_spacing(p, before=20, after=20)
                    if not code:
                        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
                    for r in p.runs:
                        mono = r._r.find(qn('w:rPr')) is not None and \
                            r._r.find(qn('w:rPr')).find(qn('w:rFonts')) is not None and \
                            (r._r.find(qn('w:rPr')).find(qn('w:rFonts')).get(qn('w:ascii')) or '') == 'Consolas'
                        _run_font(r, size, 'Consolas' if mono else 'Times New Roman')
        if code:
            continue
        # ширины: равномерно по полосе набора, с учётом числа колонок
        widths = _column_widths(doc, t, cols)
        if widths:
            _apply_widths(t, widths)


def _column_widths(doc, t, cols):
    if not cols:
        return None
    total = TEXT_W
    head = [c.text.strip().lower() for c in t.rows[0].cells] if t.rows else []
    # памятка: № рис. | что снимать | как получить
    if cols == 3 and head and head[0].startswith('№'):
        weights = [0.08, 0.30, 0.62]
    elif cols == 2:
        weights = [0.45, 0.55]
    elif cols == 3:
        weights = [0.34, 0.33, 0.33]
    elif cols == 5:
        weights = [0.26, 0.20, 0.13, 0.27, 0.14]
    elif cols == 6:
        weights = [0.24, 0.10, 0.14, 0.14, 0.14, 0.24]
    else:
        weights = [1.0 / cols] * cols
    s = sum(weights)
    return [total * w / s for w in weights]


def _apply_widths(t, widths):
    tbl = t._tbl
    tblPr = tbl.find(qn('w:tblPr'))
    if tblPr is None:
        return
    tw = tblPr.find(qn('w:tblW'))
    if tw is None:
        tw = OxmlElement('w:tblW')
        tblPr.append(tw)
    tw.set(qn('w:type'), 'dxa')
    tw.set(qn('w:w'), str(int(TEXT_W / 2.54 * 1440)))
    lay = tblPr.find(qn('w:tblLayout'))
    if lay is None:
        lay = OxmlElement('w:tblLayout')
        tblPr.append(lay)
    lay.set(qn('w:type'), 'fixed')
    grid = tbl.find(qn('w:tblGrid'))
    if grid is not None:
        cols = grid.findall(qn('w:gridCol'))
        for gc, w in zip(cols, widths):
            gc.set(qn('w:w'), str(int(w / 2.54 * 1440)))
    for row in t.rows:
        for cell, w in zip(row.cells, widths):
            tcPr = cell._tc.get_or_add_tcPr()
            tcW = tcPr.find(qn('w:tcW'))
            if tcW is None:
                tcW = OxmlElement('w:tcW')
                tcPr.insert(0, tcW)
            tcW.set(qn('w:type'), 'dxa')
            tcW.set(qn('w:w'), str(int(w / 2.54 * 1440)))


# ------------------------------------------------------------- страницы -----
def page_breaks(doc):
    """Каждая глава и каждый завершающий раздел — с новой страницы."""
    pat = re.compile(r'^(ГЛАВА\s*\d|ЗАКЛЮЧЕНИЕ|СПИСОК ИСПОЛЬЗОВАННЫХ|ПРИЛОЖЕНИЕ)')
    for p in doc.paragraphs:
        t = p.text.strip()
        if t in ('РЕФЕРАТ', 'ВВЕДЕНИЕ') or (pat.match(t) and p.style.name.startswith('Heading')):
            pPr = p._p.get_or_add_pPr()
            if pPr.find(qn('w:pageBreakBefore')) is None:
                el = OxmlElement('w:pageBreakBefore')
                # pageBreakBefore в pPr идёт после pStyle/keepNext и до spacing
                anchor = pPr.find(qn('w:spacing'))
                if anchor is not None:
                    anchor.addprevious(el)
                else:
                    pPr.append(el)


def _pgnum_start(sec, value):
    """Задаёт начальный номер страницы для секции: <w:pgNumType w:start="..."/>."""
    sectPr = sec._sectPr
    old = sectPr.find(qn('w:pgNumType'))
    if old is not None:
        sectPr.remove(old)
    el = OxmlElement('w:pgNumType')
    el.set(qn('w:start'), str(value))
    # pgNumType идёт после w:cols / w:pgMar — вставляем перед w:cols, если он есть
    anchor = sectPr.find(qn('w:cols'))
    if anchor is not None:
        anchor.addprevious(el)
    else:
        sectPr.append(el)


def _footer_with_page(sec):
    """Футер секции с полем PAGE по центру."""
    sec.footer.is_linked_to_previous = False
    f = sec.footer
    p = f.paragraphs[0] if f.paragraphs else f.add_paragraph()
    for r in list(p.runs):
        r._r.getparent().remove(r._r)
    for fld in p._p.findall(qn('w:fldSimple')):
        p._p.remove(fld)
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.first_line_indent = Cm(0)
    fld = OxmlElement('w:fldSimple')
    fld.set(qn('w:instr'), 'PAGE')
    run = OxmlElement('w:r')
    rpr = OxmlElement('w:rPr')
    rf = OxmlElement('w:rFonts')
    for a in ('w:ascii', 'w:hAnsi', 'w:cs'):
        rf.set(qn(a), 'Times New Roman')
    sz = OxmlElement('w:sz')
    sz.set(qn('w:val'), str(int(BODY_SIZE * 2)))
    rpr.append(rf)
    rpr.append(sz)
    t = OxmlElement('w:t')
    run.append(rpr)
    run.append(t)
    fld.append(run)
    p._p.append(fld)
    return p


def page_numbers(doc, first_page=5):
    """Нумерация начинается с ВВЕДЕНИЯ (5-я страница).

    Перед абзацем «ВВЕДЕНИЕ» создаётся разрыв секции: титул, задание
    и реферат остаются без номера, а новая секция стартует со значения 5.
    """
    target = None
    for p in doc.paragraphs:
        if p.text.strip().upper() == 'ВВЕДЕНИЕ':
            target = p
            break

    if target is not None:
        pPr = target._p.get_or_add_pPr()
        for old in pPr.findall(qn('w:sectPr')):
            pPr.remove(old)
        # копия параметров текущей секции + собственный начало нумерации
        src = doc.sections[-1]._sectPr
        sectPr = copy.deepcopy(src)
        for tag in ('w:headerReference', 'w:footerReference', 'w:type'):
            for el in sectPr.findall(qn(tag)):
                sectPr.remove(el)
        pPr.append(sectPr)          # sectPr в pPr должен идти последним
        # нумерация в новой (последней) секции — с 5
        _pgnum_start(doc.sections[-1], first_page)
        # у предыдущих секций номера не выводятся: чистые футеры
        for sec in doc.sections[:-1]:
            sec.footer.is_linked_to_previous = False
            for p in sec.footer.paragraphs:
                for r in list(p.runs):
                    r._r.getparent().remove(r._r)

    _footer_with_page(doc.sections[-1])




def tidy(doc):
    """Убирает пустые абзацы-«прокладки» вокруг таблиц и заголовков.
    Абзацы с разрывом секции, рисунком или полем не трогаются."""
    body = doc.element.body
    for el in list(body.iterchildren()):
        if el.tag != qn('w:p'):
            continue
        if el.findall('.//' + qn('w:drawing')) or el.findall('.//' + qn('w:fldSimple')):
            continue
        pPr = el.find(qn('w:pPr'))
        if pPr is not None and pPr.find(qn('w:sectPr')) is not None:
            continue
        if ''.join(n.text or '' for n in el.findall('.//' + qn('w:t'))).strip():
            continue
        prev, nxt = el.getprevious(), el.getnext()
        if prev is None or nxt is None:
            continue
        if prev.tag == qn('w:tbl') or nxt.tag == qn('w:tbl') or \
                prev.tag == qn('w:p') and nxt.tag == qn('w:p'):
            el.getparent().remove(el)


# ------------------------------------------------------------- итог ---------
def apply(doc):
    drop_conclusions(doc)
    merged = solid(doc)
    add_conclusions(doc)
    font_everywhere(doc)
    headings(doc)
    captions(doc)
    tables(doc)
    page_breaks(doc)
    page_numbers(doc)
    tidy(doc)
    return merged
