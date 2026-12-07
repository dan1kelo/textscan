# -*- coding: utf-8 -*-
"""Збирає пояснювальну записку курсового проєкту у форматі .docx.

Використання: python3 build.py out.docx [pages.json]
pages.json – номери сторінок заголовків, отримані з попереднього проходу (для змісту).
"""
import json
import re
import sys

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_LINE_SPACING, WD_TAB_ALIGNMENT, WD_TAB_LEADER
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Pt
from PIL import Image

import content as C

FONT = "Times New Roman"
TEXT_WIDTH_CM = 21.0 - 2.0 - 1.5
MAX_FIG_HEIGHT_CM = 12.5
CODE_ROOT = "/home/claude/TextScan/TextScan/"

out_path = sys.argv[1]
page_map = json.load(open(sys.argv[2], encoding="utf-8")) if len(sys.argv) > 2 else {}

doc = Document()

# ---------------------------------------------------------------- стилі

def set_run_fonts(rpr_parent, size=None):
    rpr = rpr_parent.get_or_add_rPr()
    fonts = rpr.find(qn("w:rFonts"))
    if fonts is None:
        fonts = OxmlElement("w:rFonts")
        rpr.insert(0, fonts)
    for attr in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
        fonts.set(qn(attr), FONT)
    # посилання на шрифти теми мають пріоритет над явним шрифтом, тому їх прибираємо
    for attr in ("w:asciiTheme", "w:hAnsiTheme", "w:eastAsiaTheme", "w:cstheme"):
        if fonts.get(qn(attr)) is not None:
            del fonts.attrib[qn(attr)]
    lang = rpr.find(qn("w:lang"))
    if lang is None:
        lang = OxmlElement("w:lang")
        rpr.append(lang)
    lang.set(qn("w:val"), "uk-UA")


_dd = doc.styles.element.find(qn("w:docDefaults"))
for _f in _dd.iter(qn("w:rFonts")):
    for _a in ("w:asciiTheme", "w:hAnsiTheme", "w:eastAsiaTheme", "w:cstheme"):
        if _f.get(qn(_a)) is not None:
            del _f.attrib[qn(_a)]
    for _a in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
        _f.set(qn(_a), FONT)
normal = doc.styles["Normal"]
normal.font.name = FONT
normal.font.size = Pt(14)
set_run_fonts(normal.element)
pf = normal.paragraph_format
pf.first_line_indent = Cm(1.25)
pf.space_before = Pt(0)
pf.space_after = Pt(0)
pf.line_spacing_rule = WD_LINE_SPACING.ONE_POINT_FIVE
pf.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
pf.widow_control = True

for name, level in (("Heading 1", 0), ("Heading 2", 1)):
    st = doc.styles[name]
    st.font.name = FONT
    st.font.size = Pt(14)
    st.font.bold = True
    st.font.italic = False
    st.font.color.rgb = None
    set_run_fonts(st.element)
    # прибираємо кольори і теми, успадковані від стандартного шаблону
    rpr = st.element.get_or_add_rPr()
    for tag in ("w:color", "w:sz", "w:szCs"):
        el = rpr.find(qn(tag))
        if el is not None and tag == "w:color":
            rpr.remove(el)
    st.font.size = Pt(14)
    hp = st.paragraph_format
    hp.first_line_indent = Cm(1.25)
    hp.left_indent = Cm(0)
    hp.space_before = Pt(0)
    hp.space_after = Pt(0)
    hp.line_spacing_rule = WD_LINE_SPACING.ONE_POINT_FIVE
    hp.alignment = WD_ALIGN_PARAGRAPH.LEFT
    hp.keep_with_next = True

# ---------------------------------------------------------------- сторінка

sec = doc.sections[0]
sec.page_width, sec.page_height = Cm(21.0), Cm(29.7)
sec.left_margin = Cm(2.0)
sec.right_margin = Cm(1.5)
sec.top_margin = Cm(1.5)
sec.bottom_margin = Cm(1.5)
sec.footer_distance = Cm(0.6)
sec.different_first_page_header_footer = True


def add_field(paragraph, instr):
    run = paragraph.add_run()
    b = OxmlElement("w:fldChar"); b.set(qn("w:fldCharType"), "begin")
    t = OxmlElement("w:instrText"); t.set(qn("xml:space"), "preserve"); t.text = instr
    s = OxmlElement("w:fldChar"); s.set(qn("w:fldCharType"), "separate")
    run._r.append(b); run._r.append(t); run._r.append(s)
    r2 = paragraph.add_run("1")
    e = OxmlElement("w:fldChar"); e.set(qn("w:fldCharType"), "end")
    paragraph.add_run()._r.append(e)
    return r2


fp = sec.footer.paragraphs[0]
fp.alignment = WD_ALIGN_PARAGRAPH.RIGHT
fp.paragraph_format.first_line_indent = Cm(0)
add_field(fp, "PAGE")

# ---------------------------------------------------------------- допоміжні

ref_order = []


def cite(text):
    def repl(m):
        keys = m.group(1)
        if keys not in ref_order:
            ref_order.append(keys)
        return str(ref_order.index(keys) + 1)
    return re.sub(r"\[\[(\w+)\]\]", lambda m: "[" + repl(m) + "]", text)


def para(text="", align=None, indent=True, size=None, bold=False, italic=False, spacing=None,
         keep_next=False, left=None, style=None):
    p = doc.add_paragraph(style=style)
    if text:
        r = p.add_run(text)
        r.bold = bold
        r.italic = italic
        if size:
            r.font.size = Pt(size)
    f = p.paragraph_format
    if align is not None:
        f.alignment = align
    if not indent:
        f.first_line_indent = Cm(0)
    if left is not None:
        f.left_indent = Cm(left)
    if spacing is not None:
        f.line_spacing = spacing
    if keep_next:
        f.keep_with_next = True
    return p


def blank(n=1, keep_next=True, size=None):
    for _ in range(n):
        p = para(keep_next=keep_next)
        if size:
            p.paragraph_format.line_spacing = 1.0
            r = p.add_run(""); r.font.size = Pt(size)


def page_break():
    p = doc.add_paragraph()
    p.paragraph_format.first_line_indent = Cm(0)
    p.add_run().add_break(__import__("docx").enum.text.WD_BREAK.PAGE)


headings = []   # (level, text) для змісту


def h1(text, center=False):
    p = doc.add_paragraph(style="Heading 1")
    p.add_run(text)
    p.paragraph_format.page_break_before = True
    if center:
        p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.first_line_indent = Cm(0)
    headings.append((1, text))
    blank(2)            # два рядки пропуску після заголовка розділу


def h2(text, after_text=True):
    if after_text:
        blank(1)        # відокремлення від попереднього тексту
    p = doc.add_paragraph(style="Heading 2")
    p.add_run(text)
    headings.append((2, text))
    blank(1)            # один рядок пропуску після підзаголовка


UA_LETTERS = "абвгдежиклмнпрстуфхцшщюя"


def bullet_list(items, numbered=False):
    for i, item in enumerate(items):
        end = "." if i == len(items) - 1 else ";"
        marker = (UA_LETTERS[i] + ")") if numbered else "–"
        para(f"{marker} {cite(item)}{end}")


def keep_together(paragraph):
    paragraph.paragraph_format.keep_together = True
    paragraph.paragraph_format.keep_with_next = True


fig_counter = {}


def figure(path, width_cm, caption):
    w, h = Image.open(path).size
    width = min(width_cm, TEXT_WIDTH_CM)
    if width * h / w > MAX_FIG_HEIGHT_CM:
        width = MAX_FIG_HEIGHT_CM * w / h
    p = para(align=WD_ALIGN_PARAGRAPH.CENTER, indent=False, spacing=1.0, keep_next=True)
    p.add_run().add_picture(path, width=Cm(width))
    c = para(caption, align=WD_ALIGN_PARAGRAPH.CENTER, indent=False, size=12)
    c.paragraph_format.keep_together = True


def set_cell_borders(table):
    tbl = table._tbl
    tblPr = tbl.tblPr
    borders = OxmlElement("w:tblBorders")
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        el = OxmlElement(f"w:{edge}")
        el.set(qn("w:val"), "single"); el.set(qn("w:sz"), "4"); el.set(qn("w:color"), "000000")
        borders.append(el)
    tblPr.append(borders)


def table(spec):
    if spec["caption"]:
        para(spec["caption"], align=WD_ALIGN_PARAGRAPH.RIGHT, indent=False, size=12, keep_next=True)
    widths = spec["widths"]
    rows = [spec["header"]] + spec["rows"]
    t = doc.add_table(rows=len(rows), cols=len(widths))
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    t.autofit = False
    set_cell_borders(t)
    for ri, row in enumerate(rows):
        tr = t.rows[ri]._tr
        trPr = tr.get_or_add_trPr()
        cs = OxmlElement("w:cantSplit"); trPr.append(cs)
        if ri == 0:
            th = OxmlElement("w:tblHeader"); trPr.append(th)
        for ci, val in enumerate(row):
            cell = t.cell(ri, ci)
            cell.width = Cm(widths[ci])
            cp = cell.paragraphs[0]
            r = cp.add_run(str(val))
            r.font.size = Pt(12)
            r.bold = ri == 0
            f = cp.paragraph_format
            f.first_line_indent = Cm(0)
            f.line_spacing = 1.0
            f.alignment = WD_ALIGN_PARAGRAPH.CENTER if ri == 0 else WD_ALIGN_PARAGRAPH.LEFT
            # усі рядки, крім останнього, «тримаються» з наступним – таблиця не розривається
            f.keep_with_next = ri < len(rows) - 1
    # ширини колонок у сітці таблиці
    grid = t._tbl.tblGrid
    for gi, gc in enumerate(grid.findall(qn("w:gridCol"))):
        gc.set(qn("w:w"), str(int(widths[gi] * 567)))


def code(lines):
    for i, line in enumerate(lines):
        p = para(indent=False, left=1.25, spacing=1.0, keep_next=i < len(lines) - 1)
        p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT
        p.paragraph_format.keep_together = True
        r = p.add_run(line if line else " ")
        r.italic = True
        r.font.size = Pt(14)


def render(items):
    first_h2 = True
    for kind, data in items:
        if kind == "h1":
            h1(data)
            first_h2 = True
        elif kind == "h2":
            h2(data, after_text=not first_h2)
            first_h2 = False
        elif kind == "p":
            para(cite(data))
        elif kind == "list":
            bullet_list(data)
        elif kind == "nlist":
            bullet_list(data, numbered=True)
        elif kind == "fig":
            figure(*data)
        elif kind == "table":
            table(data)
        elif kind == "code":
            code(data)
        else:
            raise ValueError(kind)

# ================================================================ титульний аркуш

C_ = WD_ALIGN_PARAGRAPH.CENTER
for line in ["МІНІСТЕРСТВО ОСВІТИ І НАУКИ УКРАЇНИ",
             "Фаховий коледж інженерії, управління та землевпорядкування",
             "Державного некомерційного підприємства",
             "«Державний університет «Київський авіаційний інститут»"]:
    para(line, align=C_, indent=False, bold=True, spacing=1.15)
blank(1, keep_next=False)
para("Циклова комісія кібербезпеки, інженерії програмного забезпечення та комп'ютерного дизайну",
     align=C_, indent=False, spacing=1.15)
blank(3, keep_next=False)
para("КУРСОВИЙ ПРОЄКТ", align=C_, indent=False, bold=True, size=16)
blank(1, keep_next=False)
para("з навчальної дисципліни: Архітектура та проектування програмного забезпечення", align=C_, indent=False)
para("на тему: «Проєкт програмної системи розпізнавання та обробки тексту з документів»",
     align=C_, indent=False, bold=True)
blank(2, keep_next=False)
L = 7.0
for line, small in [("Здобувача 4 курсу ______ групи", False),
                    ("спеціальності: 121 «Інженерія програмного забезпечення»", False),
                    ("освітньо-професійної програми:", False),
                    ("«Інженерія програмного забезпечення»", False),
                    ("Даніель МАДУЛУ", False),
                    ("(Прізвище та ініціали)", True),
                    ("", False),
                    ("Керівник: Едуард СМІЛИЙ", False),
                    ("(Прізвище та ініціали)", True),
                    ("", False),
                    ("Національна шкала ______________", False),
                    ("Кількість балів: ______ Оцінка: ECTS _____", False)]:
    p = para(line, align=WD_ALIGN_PARAGRAPH.LEFT, indent=False, left=L, spacing=1.15, size=10 if small else None)
blank(2, keep_next=False)
para("Київ", align=C_, indent=False, spacing=1.15)
para("2026 р.", align=C_, indent=False, spacing=1.15)

# ================================================================ завдання

page_break()
for line in ["МІНІСТЕРСТВО ОСВІТИ І НАУКИ УКРАЇНИ",
             "Фаховий коледж інженерії, управління та землевпорядкування",
             "Державного некомерційного підприємства",
             "«Державний університет «Київський авіаційний інститут»"]:
    para(line, align=C_, indent=False, bold=True, spacing=1.0)
blank(1, keep_next=False)
info = doc.add_table(rows=4, cols=2)
set_cell_borders(info)
info.autofit = False
for gi, gc in enumerate(info._tbl.tblGrid.findall(qn("w:gridCol"))):
    gc.set(qn("w:w"), str(int((5.5, 11.5)[gi] * 567)))
for i, (k, v) in enumerate([("Циклова комісія", "Кібербезпеки, інженерії програмного забезпечення та комп'ютерного дизайну"),
                            ("Дисципліна", "Архітектура та проектування програмного забезпечення"),
                            ("Освітньо-професійна програма", "Інженерія програмного забезпечення"),
                            ("Курс / група", "4 / ______")]):
    for j, (val, w) in enumerate(((k, 5.5), (v, 11.5))):
        cell = info.cell(i, j); cell.width = Cm(w)
        cp = cell.paragraphs[0]; r = cp.add_run(val); r.font.size = Pt(12); r.bold = j == 0
        cp.paragraph_format.first_line_indent = Cm(0); cp.paragraph_format.line_spacing = 1.0
        cp.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT
blank(1, keep_next=False)
para("ЗАВДАННЯ", align=C_, indent=False, bold=True, spacing=1.15)
para("на курсовий проєкт здобувача", align=C_, indent=False, spacing=1.15)
para("Мадулу Даніеля Дмитровича", align=C_, indent=False, bold=True, spacing=1.15)
para("(прізвище, ім'я, по батькові)", align=C_, indent=False, size=10, spacing=1.0)
task_items = [
    ("1. Тема роботи: ", "Проєкт програмної системи розпізнавання та обробки тексту з документів."),
    ("2. Термін здачі здобувачем закінченої роботи: ", "«___» ____________ 2026 р."),
    ("3. Вихідні дані до роботи: ", "зображення документів у форматах PNG, JPG, BMP, TIFF; мови документів – українська, "
     "англійська, російська; процес розроблення – ітеративний; архітектура – багаторівнева (інтерфейс – управління – "
     "дані); база даних – вбудована реляційна (SQLite); мова програмування – C#, середовище – Microsoft Visual Studio; "
     "OCR-рушій – Tesseract."),
    ("4. Зміст розрахунково-пояснювальної записки: ", "аналіз предметної області та існуючих програмних засобів; "
     "визначення вимог; вибір процесу розроблення, архітектури та засобів реалізації; глосарій проєкту; модель варіантів "
     "використання; аналіз варіантів використання; проєктування класів, бази даних, компонентів і розміщення; "
     "програмна реалізація; тестування; керівництво користувача."),
    ("5. Перелік графічного матеріалу: ", "діаграма варіантів використання; діаграми послідовності; діаграма пакетів; "
     "діаграми класів; діаграма станів; діаграма «сутність – зв'язок»; діаграми компонентів і розміщення; блок-схеми "
     "алгоритмів; знімки екранних форм програми."),
    ("6. Дата видачі завдання: ", "«___» ____________ 2026 р."),
]
for k, v in task_items:
    p = para(indent=False, spacing=1.15)
    p.add_run(k).bold = True
    p.add_run(v)
blank(1, keep_next=False)
para("Завдання прийнято до виконання ____________ Даніель МАДУЛУ", indent=False, spacing=1.15)
para("Керівник ____________ Едуард СМІЛИЙ", indent=False, spacing=1.15)

# ================================================================ календарний план

page_break()
para("КАЛЕНДАРНИЙ ПЛАН", align=C_, indent=False, bold=True)
blank(1, keep_next=False)
plan = [
    ("1.", "Уточнення теми проєкту, підбір довідкового матеріалу. Підготовка вступної частини", "08.09.2026 – 19.09.2026"),
    ("2.", "Аналіз предметної області та проєктування програмного продукту", "22.09.2026 – 10.10.2026"),
    ("3.", "Проєктування інтерфейсу", "13.10.2026 – 17.10.2026"),
    ("4.", "Програмна реалізація", "20.10.2026 – 07.11.2026"),
    ("5.", "Верифікація програмної системи", "10.11.2026 – 14.11.2026"),
    ("6.", "Оформлення пояснювальної записки", "17.11.2026 – 28.11.2026"),
    ("7.", "Підготовка презентації", "01.12.2026 – 05.12.2026"),
    ("8.", "Закінчення оформлення супутньої документації", "08.12.2026 – 10.12.2026"),
    ("9.", "Надання курсового проєкту керівникові для заключної перевірки. Виправлення помилок", "11.12.2026 – 15.12.2026"),
    ("10.", "Захист курсового проєкту", "за розкладом"),
]
table({"caption": "", "widths": [1.2, 8.8, 4.0, 2.0],
       "header": ["№", "Назва етапу курсового проєкту", "Термін виконання етапу", "Примітка"],
       "rows": [list(r) + [""] for r in plan]})
blank(2, keep_next=False)
para("Здобувач освіти ____________ Даніель МАДУЛУ", indent=False)
blank(1, keep_next=False)
para("Керівник ____________ Едуард СМІЛИЙ", indent=False)

# ================================================================ зміст


def toc():
    h = doc.add_paragraph()
    h.paragraph_format.page_break_before = True
    h.paragraph_format.first_line_indent = Cm(0)
    h.paragraph_format.alignment = C_
    h.add_run("ЗМІСТ").bold = True
    blank(1, keep_next=False)

    def toc_line(level, text, page, first=False, last=False):
        p = doc.add_paragraph()
        f = p.paragraph_format
        f.first_line_indent = Cm(0)
        f.left_indent = Cm(0 if level == 1 else 0.5)
        f.alignment = WD_ALIGN_PARAGRAPH.LEFT
        f.tab_stops.add_tab_stop(Cm(TEXT_WIDTH_CM), WD_TAB_ALIGNMENT.RIGHT, WD_TAB_LEADER.DOTS)
        if first:
            r = p.add_run()
            b = OxmlElement("w:fldChar"); b.set(qn("w:fldCharType"), "begin")
            t = OxmlElement("w:instrText"); t.set(qn("xml:space"), "preserve"); t.text = 'TOC \\o "1-2" \\h \\z \\u'
            s = OxmlElement("w:fldChar"); s.set(qn("w:fldCharType"), "separate")
            r._r.append(b); r._r.append(t); r._r.append(s)
        p.add_run(text + "\t" + str(page))
        if last:
            e = OxmlElement("w:fldChar"); e.set(qn("w:fldCharType"), "end")
            p.add_run()._r.append(e)
    return toc_line


toc_line = toc()
toc_placeholder_index = len(doc.paragraphs)
all_items = ([("h1", "ПЕРЕЛІК УМОВНИХ ПОЗНАЧЕНЬ, СКОРОЧЕНЬ І ТЕРМІНІВ")] + C.INTRO + C.CH1 + C.CH2 + C.CH3 + C.CH4
             + C.CONCL + [("h1", "ПЕРЕЛІК ДЖЕРЕЛ ПОСИЛАННЯ"), ("h1", "Додаток А. Лістинг програмного коду")])
toc_entries = [(1 if k == "h1" else 2, d) for k, d in all_items if k in ("h1", "h2")]
for i, (lvl, text) in enumerate(toc_entries):
    toc_line(lvl, text, page_map.get(text, "?"), first=i == 0, last=i == len(toc_entries) - 1)

# ================================================================ перелік скорочень

h1("ПЕРЕЛІК УМОВНИХ ПОЗНАЧЕНЬ, СКОРОЧЕНЬ І ТЕРМІНІВ")
for term, meaning in [
    ("БД", "база даних"),
    ("ЄДРПОУ", "Єдиний державний реєстр підприємств та організацій України; код ЄДРПОУ – восьмизначний ідентифікатор юридичної особи"),
    ("ПЗ", "програмне забезпечення"),
    ("СУБД", "система управління базами даних"),
    ("CSV", "Comma-Separated Values, текстовий формат табличних даних"),
    ("dpi", "dots per inch, кількість точок на дюйм, роздільна здатність скану"),
    ("IBAN", "International Bank Account Number, міжнародний номер банківського рахунку"),
    ("LSTM", "Long Short-Term Memory, різновид рекурентної нейронної мережі"),
    ("OCR", "Optical Character Recognition, оптичне розпізнавання символів"),
    ("RTF", "Rich Text Format, формат текстових документів з форматуванням"),
    ("TSV", "Tab-Separated Values, текстовий формат таблиць з розділювачем-табуляцією"),
    ("UML", "Unified Modeling Language, уніфікована мова моделювання"),
]:
    p = para(indent=False)
    p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT
    p.add_run(term + " – " + meaning + ".")

# ================================================================ основна частина

render(C.INTRO)
render(C.CH1)
render(C.CH2)
render(C.CH3)
render(C.CH4)
render(C.CONCL)

h1("ПЕРЕЛІК ДЖЕРЕЛ ПОСИЛАННЯ")
missing = [k for k in C.REFS if k not in ref_order]
if missing:
    print("УВАГА: джерела без посилань у тексті:", missing)
for i, key in enumerate(ref_order + missing, 1):
    para(f"{i}. {C.REFS[key]}")

# ================================================================ додаток А

hp = doc.add_paragraph(style="Heading 1")
hp.paragraph_format.page_break_before = True
hp.paragraph_format.alignment = C_
hp.paragraph_format.first_line_indent = Cm(0)
hp.add_run("Додаток А. Лістинг програмного коду")
headings.append((1, "Додаток А. Лістинг програмного коду"))
blank(1, keep_next=False)
for rel in ["Program.cs", "Models/Models.cs", "Services/DocumentService.cs", "Services/ImagePreprocessor.cs",
            "Services/TesseractOcrEngine.cs", "Services/TextPostProcessor.cs", "Services/EntityExtractor.cs",
            "Services/ExportService.cs", "Data/DatabaseInitializer.cs", "Data/SqliteConnectionFactory.cs",
            "Data/DocumentRepository.cs", "Data/SettingsRepository.cs"]:
    p = para("Файл " + rel.split("/")[-1], indent=False, bold=True, keep_next=True)
    p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT
    for line in open(CODE_ROOT + rel, encoding="utf-8-sig").read().replace("\t", "    ").split("\n"):
        q = para(indent=False, spacing=1.0, size=None)
        q.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT
        r = q.add_run(line if line else " ")
        r.font.size = Pt(10)
    blank(1, keep_next=False)

doc.save(out_path)
print("saved", out_path, "refs:", len(ref_order))
