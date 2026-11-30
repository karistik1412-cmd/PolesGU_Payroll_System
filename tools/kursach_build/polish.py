# -*- coding: utf-8 -*-
"""Финальное оформление записки: выводы без заголовков, сплошной текст,
шрифт 18 пт с одинарным интервалом, главы с новой страницы, нумерация с 5-й."""
import copy
import re

from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Pt, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.text.paragraph import Paragraph

CH = {
    1: ('В ходе аналитического обзора предметной области и сравнительного анализа существующих '
        'программных аналогов было выявлено, что готовые коммерческие решения (такие как «1С», '
        '«Парус» и «БЭСТ») обладают избыточной функциональностью, высокой стоимостью владения '
        'и сложны в адаптации под узкоспециализированные задачи кафедрального вуза. На основе '
        'выявленных недостатков была обоснована актуальность разработки собственного '
        'специализированного сетевого программного средства. В рамках постановки задачи были '
        'чётко сформулированы функциональные требования к системе (учёт кадров, табелей, расчёт '
        'начислений и удержаний, отчётность) и требования к её архитектуре. Выбранный стек '
        'технологий (клиент-серверная архитектура, C# WPF, MS SQL Server) и обоснованное '
        'применение многопоточности на стороне сервера позволят создать производительное, '
        'отказоустойчивое и удобное в эксплуатации приложение, отвечающее современным требованиям '
        'автоматизации бухгалтерского учёта.'),
    2: ('Во второй главе выполнено проектирование программного средства: построена функциональная '
        'модель деятельности бухгалтерии в нотации IDEF0, разработаны диаграммы деятельности '
        'и диаграмма вариантов использования для трёх ролей, спроектирована база данных из семи '
        'связанных таблиц, приведённая к третьей нормальной форме, определена структура классов '
        'серверной и клиентской частей с применением шаблонов проектирования и проработан '
        'пользовательский интерфейс. Полученное проектное решение обладает полнотой, достаточной '
        'для перехода к реализации: для каждого требования определены данные, алгоритм обработки '
        'и экран, на котором требование выполняется, что позволило в третьей главе сосредоточиться '
        'на программной реализации, не возвращаясь к пересмотру структуры базы данных и состава '
        'экранов.'),
    3: ('В третьей главе реализованы четыре алгоритма, охватывающие основные процессы системы: '
        'авторизация с хранением хеша пароля и параметризованными запросами, добавление сотрудника '
        'с проверкой бизнес-правил до записи в базу данных, удаление в транзакции с очисткой '
        'дочерних записей и расчёт заработной платы по восьмишаговой схеме с автоматическим '
        'начислением надбавки за стаж, объединением совместительства и исчислением налогов '
        'и взносов. Применение шаблона «Стратегия» позволило вынести различие между почасовым '
        'и подневным расчётом в отдельные классы, а вынесение правил надбавки за стаж в общий '
        'файл PayrollRules исключило расхождение между расчётом и подсказками интерфейса. '
        'Реализованные алгоритмы обеспечивают корректность вычислений, защиту данных и '
        'устойчивость системы к ошибкам ввода, что подтверждается результатами тестирования.'),
    4: ('В четвёртой главе проведено функциональное тестирование разработанного программного '
        'средства методом «чёрного ящика» с дополнительными проверками граничных значений '
        'и ошибочных действий пользователя: проверены авторизация и разграничение прав по ролям, '
        'импорт табеля из Excel, расчёт заработной платы с льготами и совместительством, влияние '
        'удержания на сумму к выплате, построение аналитических графиков и подготовка к печати. '
        'Все пять тестов и серия граничных проверок пройдены, расхождений фактического результата '
        'с ожидаемым не выявлено, аварийных завершений и повреждений данных не зафиксировано. '
        'Обнаруженные в ходе разработки замечания по оформлению графиков и таблиц устранены '
        'и повторно проверены, что позволяет считать программное средство готовым к опытной '
        'эксплуатации.'),
    5: ('В пятой главе составлена инструкция по работе с программой: описаны вход в систему '
        'и роли пользователей, назначение и порядок работы с каждым экраном — «Главная», '
        '«Сотрудники», «Табель», «Расчёт зарплаты», «Пользователи», а также работа с графиками, '
        'печатью и выгрузкой документов. Инструкция рассчитана на пользователя, знакомого '
        'с основами работы в Windows, и не требует знания языков программирования, что позволяет '
        'эксплуатировать систему в бухгалтерии университета силами его сотрудников.'),
}

# список маркеров, которыми начинаются абзацы-пункты
MARKER = re.compile(r'^\s*(?:[–—•·]\s*|\d{1,2}[.)]\s+)')


def _style_font(doc, name, size=18, bold=None):
    st = doc.styles[name]
    st.font.name = 'Times New Roman'
    st.font.size = Pt(size)
    rpr = st.element.get_or_add_rPr()
    rf = rpr.find(qn('w:rFonts'))
    if rf is None:
        rf = OxmlElement('w:rFonts'); rpr.append(rf)
    for a in ('w:ascii', 'w:hAnsi', 'w:cs'):
        rf.set(qn(a), 'Times New Roman')
    if bold is not None:
        st.font.bold = bold


def unnumbered(doc):
    """Убирает маркеры и нумерацию, склеивает пункты перечня в сплошной текст."""
    # 1) отметить пункты ДО снятия маркеров
    items = set()
    for p in doc.paragraphs:
        if p.style.name.startswith('Heading'):
            continue
        ppr = p._p.find(qn('w:pPr'))
        has_num = ppr is not None and ppr.find(qn('w:numPr')) is not None
        if has_num or MARKER.match(p.text):
            items.add(id(p._p))

    # 2) снять нумерацию, маркеры и стиль списка
    for p in doc.paragraphs:
        if id(p._p) not in items:
            continue
        ppr = p._p.find(qn('w:pPr'))
        if ppr is not None:
            numpr = ppr.find(qn('w:numPr'))
            if numpr is not None:
                ppr.remove(numpr)
        for r in p.runs:
            if r.text.strip():
                r.text = MARKER.sub('', r.text, count=1)
                break
        if p.style.name == 'List Paragraph':
            p.style = doc.styles['Normal']

    # 3) склеить подряд идущие пункты в один абзац
    merged = 0
    prev_item = None
    for p in list(doc.paragraphs):
        if id(p._p) not in items:
            prev_item = None
            continue
        txt = p.text.strip()
        if not txt:
            p._p.getparent().remove(p._p)
            continue
        if prev_item is not None and prev_item._p.getparent() is not None:
            sep = ' ' if prev_item.text.strip().endswith(('.', ':', ';')) else '. '
            run = prev_item.add_run(sep + txt)
            run.font.size = Pt(18)
            run.font.name = 'Times New Roman'
            p._p.getparent().remove(p._p)
            merged += 1
            continue
        prev_item = p
    return merged


CH_HEADS = {'ГЛАВА 1': 'ГЛАВА 2', 'ГЛАВА 2': 'ГЛАВА 3', 'ГЛАВА 3': 'ГЛАВА 4',
            'ГЛАВА 4': 'ГЛАВА 5', 'ГЛАВА 5': 'ЗАКЛЮЧЕНИЕ'}


def conclusions(doc):
    """Убирает прежние разделы выводов и вставляет в конец главы
    абзац вывода с подзаголовком «Выводы по главе N»."""
    for n, text in CH.items():
        # 1) удалить старый заголовок выводов и всё под ним до следующей главы
        start = None
        for p in doc.paragraphs:
            if p.text.strip().lower().startswith('выводы по главе %d' % n):
                start = p
                break
        if start is not None:
            node = start._p.getnext()
            while node is not None:
                if node.tag == qn('w:p'):
                    par = Paragraph(node, start._parent)
                    if par.style.name.startswith('Heading') or re.match(r'^ГЛАВА\s*\d', par.text.strip()):
                        break
                nxt = node.getnext()
                node.getparent().remove(node)
                node = nxt
            start._p.getparent().remove(start._p)

        next_head = CH_HEADS['ГЛАВА %d' % n]
        anchor = None
        for p in doc.paragraphs:
            if p.text.strip() == next_head:
                anchor = p
                break
        if anchor is None:
            raise KeyError('не найдена глава %s' % next_head)

        # последний непустой абзац главы
        prev = anchor._p.getprevious()
        while prev is not None and prev.tag == qn('w:p') and not Paragraph(prev, anchor._parent).text.strip():
            prev = prev.getprevious()

        # подзаголовок и абзац вывода
        sub = anchor._parent.add_paragraph()
        sub.paragraph_format.first_line_indent = Pt(0)
        sub.paragraph_format.space_before = Pt(12)
        sub.paragraph_format.keep_with_next = True
        sr = sub.add_run('Выводы по главе %d' % n)
        sr.bold = True
        sr.font.size = Pt(18)
        sr.font.name = 'Times New Roman'

        para = anchor._parent.add_paragraph()
        para.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
        para.paragraph_format.first_line_indent = Pt(35)
        para.paragraph_format.line_spacing = 1.0
        run = para.add_run(text)
        run.font.size = Pt(18)
        run.font.name = 'Times New Roman'

        if prev is not None:
            prev.addnext(sub._p)
            sub._p.addnext(para._p)
        else:
            anchor._p.addprevious(para._p)
            anchor._p.addprevious(sub._p)


def font_everywhere(doc):
    """18 пт, Times New Roman, одинарный интервал — везде, включая таблицы."""
    for name in ('Normal', 'List Paragraph', 'Heading 1', 'Heading 2',
                 'Heading 3', 'Caption', 'Table Grid'):
        try:
            _style_font(doc, name)
        except KeyError:
            pass
    for p in doc.paragraphs:
        pf = p.paragraph_format
        pf.line_spacing = 1.0
        for r in p.runs:
            r.font.size = Pt(18)
            r.font.name = 'Times New Roman'
            rpr = r._r.get_or_add_rPr()
            rf = rpr.find(qn('w:rFonts'))
            if rf is None:
                rf = OxmlElement('w:rFonts'); rpr.insert(0, rf)
            for a in ('w:ascii', 'w:hAnsi', 'w:cs'):
                rf.set(qn(a), 'Times New Roman')
    for t in doc.tables:
        for row in t.rows:
            for cell in row.cells:
                for p in cell.paragraphs:
                    p.paragraph_format.line_spacing = 1.0
                    for r in p.runs:
                        r.font.size = Pt(18)
                        r.font.name = 'Times New Roman'


TEXT_W = 16.5   # ширина полосы набора, см


def fit_tables(doc):
    """Подгоняет ширину колонок под полосу набора при кегле 18 пт."""
    for t in doc.tables:
        rows = t.rows
        if not rows:
            continue
        cells = rows[0].cells
        cur = [c.width.cm if c.width else 0 for c in cells]
        total = sum(cur)
        if total <= 0 and len(cells) == 3:
            cur = [2.0, 4.5, 10.0]
            total = sum(cur)
        elif total <= 0:
            continue
        # пропорциональное сужение, но не уже 1,4 см
        if total > TEXT_W:
            k = TEXT_W / total
            new = [max(1.4, w * k) for w in cur]
            s2 = sum(new)
            new = [w * TEXT_W / s2 for w in new]
        else:
            continue
        for row in t.rows:
            for i, cell in enumerate(row.cells):
                if i < len(new):
                    cell.width = Cm(round(new[i], 2))
        tbl = t._tbl
        tw = tbl.find(qn('w:tblPr')).find(qn('w:tblW'))
        if tw is not None:
            tw.set(qn('w:type'), 'dxa')
            tw.set(qn('w:w'), str(int(TEXT_W / 2.54 * 1440)))
        lay = tbl.find(qn('w:tblPr')).find(qn('w:tblLayout'))
        if lay is None:
            lay = OxmlElement('w:tblLayout')
            tbl.find(qn('w:tblPr')).append(lay)
        lay.set(qn('w:type'), 'fixed')



def fix_narrow_tables(doc):
    """Таблицы без явных ширин (например, «Памятка») — задать сетку по полосе набора."""
    from docx.shared import Cm as _Cm
    for t in doc.tables:
        grid = t._tbl.find(qn('w:tblGrid'))
        if grid is None:
            continue
        widths = [int(g.get(qn('w:w')) or 0) for g in grid.findall(qn('w:gridCol'))]
        if not widths or sum(widths) <= 0:
            continue
        total = sum(widths) / 1440 * 2.54
        if abs(total - 9.0) > 1.0 and total > 5:
            continue        # таблица уже нормальной ширины
        cols = len(widths)
        if cols == 3:
            new = [1.8, 4.2, 10.5]
        else:
            new = [TEXT_W / cols] * cols
        for g, w in zip(grid.findall(qn('w:gridCol')), new):
            g.set(qn('w:w'), str(int(w / 2.54 * 1440)))
        for row in t.rows:
            for cell, w in zip(row.cells, new):
                cell.width = _Cm(w)
        tblPr = t._tbl.find(qn('w:tblPr'))
        tw = tblPr.find(qn('w:tblW'))
        if tw is not None:
            tw.set(qn('w:type'), 'dxa')
            tw.set(qn('w:w'), str(int(TEXT_W / 2.54 * 1440)))

def page_breaks(doc):
    """Каждая глава и каждый завершающий раздел — с новой страницы."""
    pat = re.compile(r'^(ГЛАВА\s*\d|ЗАКЛЮЧЕНИЕ|СПИСОК ИСПОЛЬЗОВАННЫХ|ПРИЛОЖЕНИЯ|ПАМЯТКА)')
    for p in doc.paragraphs:
        if pat.match(p.text.strip()) and p.style.name.startswith('Heading'):
            p.paragraph_format.page_break_before = True
        elif p.text.strip() in ('РЕФЕРАТ', 'ВВЕДЕНИЕ'):
            p.paragraph_format.page_break_before = True


def page_numbers(doc):
    """Нумерация страниц с 5-й (введение); номер — внизу по центру."""
    body = doc.element.body
    final = body.find(qn('w:sectPr'))
    # во всех промежуточных секциях нумерация продолжается, титул и реферат — без номера
    for sp in body.findall('.//' + qn('w:sectPr')):
        pn = sp.find(qn('w:pgNumType'))
        if pn is not None and sp is not final:
            pn.set(qn('w:start'), '1')
    pn = final.find(qn('w:pgNumType'))
    if pn is None:
        pn = OxmlElement('w:pgNumType')
        final.insert(0, pn)
    pn.set(qn('w:start'), '5')

    # нижний колонтитул с полем PAGE только для последней (основной) секции
    last = doc.sections[-1]
    last.footer.is_linked_to_previous = False
    f = last.footer
    p = f.paragraphs[0] if f.paragraphs else f.add_paragraph()
    for r in list(p.runs):
        r._r.getparent().remove(r._r)
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    fld = OxmlElement('w:fldSimple')
    fld.set(qn('w:instr'), 'PAGE')
    run = OxmlElement('w:r')
    rpr = OxmlElement('w:rPr')
    rf = OxmlElement('w:rFonts')
    for a in ('w:ascii', 'w:hAnsi'):
        rf.set(qn(a), 'Times New Roman')
    sz = OxmlElement('w:sz'); sz.set(qn('w:val'), '28')
    rpr.append(rf); rpr.append(sz)
    t = OxmlElement('w:t'); t.text = '5'
    run.append(rpr); run.append(t)
    fld.append(run)
    p._p.append(fld)


def apply(doc):
    toc(doc)
    conclusions(doc)
    # сплошной текст отключён: перечни и маркеры остаются как в исходной записке
    merged = 0
    font_everywhere(doc)
    fit_tables(doc)
    fix_narrow_tables(doc)
    page_breaks(doc)
    page_numbers(doc)
    return merged


def toc(doc):
    """Вставляет СОДЕРЖАНИЕ после реферата (поле TOC обновится в Word по F9)."""
    ref = None
    for p in doc.paragraphs:
        if p.text.strip() == 'ВВЕДЕНИЕ':
            ref = p
            break
    if ref is None:
        return
    # уже есть?
    prev = ref._p.getprevious()
    while prev is not None and prev.tag == qn('w:p'):
        if Paragraph(prev, ref._parent).text.strip().upper() == 'СОДЕРЖАНИЕ':
            return
        prev = prev.getprevious()

    head = ref._parent.add_paragraph()
    head.alignment = WD_ALIGN_PARAGRAPH.CENTER
    head.paragraph_format.space_after = Pt(12)
    r = head.add_run('СОДЕРЖАНИЕ')
    r.bold = True
    r.font.size = Pt(18)
    r.font.name = 'Times New Roman'

    body = ref._parent.add_paragraph()
    body.paragraph_format.first_line_indent = Pt(0)
    body.paragraph_format.line_spacing = 1.0
    fld = OxmlElement('w:fldSimple')
    fld.set(qn('w:instr'), r'TOC \o "1-2" \h \z \u')
    run = OxmlElement('w:r')
    rpr = OxmlElement('w:rPr')
    rf = OxmlElement('w:rFonts')
    for a in ('w:ascii', 'w:hAnsi'):
        rf.set(qn(a), 'Times New Roman')
    sz = OxmlElement('w:sz'); sz.set(qn('w:val'), '36')
    rpr.append(rf); rpr.append(sz)
    t = OxmlElement('w:t')
    t.text = 'Обновите поле: выделите содержание и нажмите F9'
    run.append(rpr); run.append(t)
    fld.append(run)
    body._p.append(fld)

    ref._p.addprevious(head._p)
    ref._p.addprevious(body._p)
    head.paragraph_format.page_break_before = True
