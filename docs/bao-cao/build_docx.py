#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Trình chuyển đổi toàn bộ báo cáo Markdown trong docs/bao-cao/ (00..05)
sang tệp Microsoft Word hoàn chỉnh docs/bao-cao/BAO_CAO_GAMEVAULT.docx
theo chuẩn trình bày Trường Đại học Quy Nhơn (QNU).

Chạy lại bằng lệnh:
    python docs/bao-cao/build_docx.py
"""

from __future__ import annotations

import os
import re
import sys
import zipfile
from pathlib import Path
from typing import Iterable

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_ALIGN_VERTICAL, WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_COLOR_INDEX
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import nsdecls, qn
from docx.shared import Cm, Pt, RGBColor

BASE_DIR = Path(__file__).resolve().parent
OUTPUT_DOCX = BASE_DIR / "BAO_CAO_GAMEVAULT.docx"
LOGO_PATH = BASE_DIR / "logo_qnu.png"

CHAPTER_FILES = [
    BASE_DIR / "01_Chuong1_TongQuan.md",
    BASE_DIR / "02_Chuong2_PhanTichThietKe.md",
    BASE_DIR / "03_Chuong3_XayDungHeThong.md",
    BASE_DIR / "04_Chuong4_KiemThu.md",
    BASE_DIR / "05_Chuong5_SanPhamVaKetLuan.md",
]
FRONT_MATTER_FILE = BASE_DIR / "00_Bia_LoiCamOn_TomTat.md"

FONT_MAIN = "Times New Roman"
FONT_CODE = "Consolas"
CONTENT_WIDTH_CM = 15.5  # A4 21.0 - Left 3.5 - Right 2.0


# =============================================================================
# XML / Styling Helpers
# =============================================================================

def set_run_font(
    run,
    font_name: str = FONT_MAIN,
    size_pt: float | None = None,
    bold: bool | None = None,
    italic: bool | None = None,
    color_rgb: tuple[int, int, int] | None = None,
    subscript: bool = False,
    superscript: bool = False,
    highlight: WD_COLOR_INDEX | None = None,
) -> None:
    run.font.name = font_name
    rPr = run._r.get_or_add_rPr()
    rFonts = rPr.find(qn("w:rFonts"))
    if rFonts is None:
        rFonts = OxmlElement("w:rFonts")
        rPr.insert(0, rFonts)
    rFonts.set(qn("w:ascii"), font_name)
    rFonts.set(qn("w:hAnsi"), font_name)
    rFonts.set(qn("w:cs"), font_name)
    rFonts.set(qn("w:eastAsia"), font_name)

    if size_pt is not None:
        run.font.size = Pt(size_pt)
    if bold is not None:
        run.bold = bold
    if italic is not None:
        run.italic = italic
    if color_rgb is not None:
        run.font.color.rgb = RGBColor(*color_rgb)
    if subscript:
        run.font.subscript = True
    if superscript:
        run.font.superscript = True
    if highlight is not None:
        run.font.highlight_color = highlight


def configure_section_page(section, double_border: bool = False) -> None:
    section.page_width = Cm(21.0)
    section.page_height = Cm(29.7)
    section.left_margin = Cm(3.5)
    section.right_margin = Cm(2.0)
    section.top_margin = Cm(2.5)
    section.bottom_margin = Cm(2.5)
    section.header_distance = Cm(1.25)
    section.footer_distance = Cm(1.25)

    sectPr = section._sectPr
    old_borders = sectPr.find(qn("w:pgBorders"))
    if old_borders is not None:
        sectPr.remove(old_borders)

    if double_border:
        pgBorders = parse_xml(
            f'<w:pgBorders {nsdecls("w")} w:offsetFrom="page">'
            f'  <w:top w:val="double" w:sz="12" w:space="24" w:color="1F3864"/>'
            f'  <w:left w:val="double" w:sz="12" w:space="24" w:color="1F3864"/>'
            f'  <w:bottom w:val="double" w:sz="12" w:space="24" w:color="1F3864"/>'
            f'  <w:right w:val="double" w:sz="12" w:space="24" w:color="1F3864"/>'
            f"</w:pgBorders>"
        )
        sectPr.append(pgBorders)


def set_section_page_numbering(section, fmt: str | None = None, start: int | None = None) -> None:
    """Configure footer page number: None = no footer; 'lowerRoman' or 'decimal'."""
    footer = section.footer
    footer.is_linked_to_previous = False
    for p in list(footer.paragraphs):
        p.clear()

    sectPr = section._sectPr
    old_pgnum = sectPr.find(qn("w:pgNumType"))
    if old_pgnum is not None:
        sectPr.remove(old_pgnum)

    if fmt is None:
        return

    pgNumType = OxmlElement("w:pgNumType")
    pgNumType.set(qn("w:fmt"), fmt)
    if start is not None:
        pgNumType.set(qn("w:start"), str(start))
    sectPr.append(pgNumType)

    p = footer.paragraphs[0]
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(0)
    add_field_run(p, "PAGE", size_pt=12)


def add_field_run(paragraph, instr_text: str, display_text: str = "", size_pt: float = 13, italic: bool = False) -> None:
    r_begin = paragraph.add_run()
    set_run_font(r_begin, FONT_MAIN, size_pt=size_pt)
    fld_begin = OxmlElement("w:fldChar")
    fld_begin.set(qn("w:fldCharType"), "begin")
    fld_begin.set(qn("w:dirty"), "true")
    r_begin._r.append(fld_begin)

    r_instr = paragraph.add_run()
    set_run_font(r_instr, FONT_MAIN, size_pt=size_pt)
    instr = OxmlElement("w:instrText")
    instr.set(qn("xml:space"), "preserve")
    instr.text = f" {instr_text} "
    r_instr._r.append(instr)

    r_sep = paragraph.add_run()
    set_run_font(r_sep, FONT_MAIN, size_pt=size_pt)
    fld_sep = OxmlElement("w:fldChar")
    fld_sep.set(qn("w:fldCharType"), "separate")
    r_sep._r.append(fld_sep)

    if display_text:
        r_disp = paragraph.add_run(display_text)
        set_run_font(r_disp, FONT_MAIN, size_pt=size_pt, italic=italic, color_rgb=(75, 85, 99))

    r_end = paragraph.add_run()
    set_run_font(r_end, FONT_MAIN, size_pt=size_pt)
    fld_end = OxmlElement("w:fldChar")
    fld_end.set(qn("w:fldCharType"), "end")
    r_end._r.append(fld_end)


def add_toc_field_block(doc: Document, instr: str, preview_lines: list[str] | None = None) -> None:
    """
    Insert a genuine Word TOC field block whose cached display result sits strictly
    between fldChar(separate) and fldChar(end) with NO extra hint text, so pressing
    Ctrl+A -> F9 in Microsoft Word cleanly replaces every preview entry without duplication.
    """
    def style_toc_para(p, raw_line: str) -> None:
        p.alignment = WD_ALIGN_PARAGRAPH.LEFT
        p.paragraph_format.first_line_indent = Cm(0)
        p.paragraph_format.line_spacing = 1.25
        p.paragraph_format.space_before = Pt(1)
        p.paragraph_format.space_after = Pt(2)
        stripped = raw_line.lstrip(" ")
        indent_level = (len(raw_line) - len(stripped)) // 2
        if indent_level > 0:
            p.paragraph_format.left_indent = Cm(0.65 * indent_level)
        is_bold = indent_level == 0 and (stripped.startswith("CHƯƠNG") or stripped.isupper())
        render_inline_markdown(p, stripped, size_pt=12, base_bold=is_bold)

    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.LEFT
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.line_spacing = 1.25
    p.paragraph_format.space_before = Pt(1)
    p.paragraph_format.space_after = Pt(2)

    r_begin = p.add_run()
    set_run_font(r_begin, FONT_MAIN, size_pt=12)
    fld_begin = OxmlElement("w:fldChar")
    fld_begin.set(qn("w:fldCharType"), "begin")
    fld_begin.set(qn("w:dirty"), "true")
    r_begin._r.append(fld_begin)

    r_instr = p.add_run()
    set_run_font(r_instr, FONT_MAIN, size_pt=12)
    instr_el = OxmlElement("w:instrText")
    instr_el.set(qn("xml:space"), "preserve")
    instr_el.text = f" {instr} "
    r_instr._r.append(instr_el)

    r_sep = p.add_run()
    set_run_font(r_sep, FONT_MAIN, size_pt=12)
    fld_sep = OxmlElement("w:fldChar")
    fld_sep.set(qn("w:fldCharType"), "separate")
    r_sep._r.append(fld_sep)

    end_p = p
    if preview_lines:
        style_toc_para(p, preview_lines[0])
        for line in preview_lines[1:]:
            p_item = doc.add_paragraph()
            style_toc_para(p_item, line)
            end_p = p_item

    r_end = end_p.add_run()
    set_run_font(r_end, FONT_MAIN, size_pt=12)
    fld_end = OxmlElement("w:fldChar")
    fld_end.set(qn("w:fldCharType"), "end")
    r_end._r.append(fld_end)


def enable_auto_update_fields(doc: Document) -> None:
    settings_el = doc.settings.element
    existing = settings_el.find(qn("w:updateFields"))
    if existing is not None:
        existing.set(qn("w:val"), "true")
    else:
        el = OxmlElement("w:updateFields")
        el.set(qn("w:val"), "true")
        settings_el.append(el)


def set_cell_shading(cell, hex_color: str) -> None:
    tcPr = cell._tc.get_or_add_tcPr()
    old = tcPr.find(qn("w:shd"))
    if old is not None:
        tcPr.remove(old)
    shd = parse_xml(f'<w:shd {nsdecls("w")} w:val="clear" w:color="auto" w:fill="{hex_color}"/>')
    tcPr.append(shd)


def set_cell_margins(cell, top: int = 70, bottom: int = 70, left: int = 110, right: int = 110) -> None:
    tcPr = cell._tc.get_or_add_tcPr()
    old = tcPr.find(qn("w:tcMar"))
    if old is not None:
        tcPr.remove(old)
    tcMar = parse_xml(
        f'<w:tcMar {nsdecls("w")}>'
        f'  <w:top w:w="{top}" w:type="dxa"/>'
        f'  <w:bottom w:w="{bottom}" w:type="dxa"/>'
        f'  <w:left w:w="{left}" w:type="dxa"/>'
        f'  <w:right w:w="{right}" w:type="dxa"/>'
        f"</w:tcMar>"
    )
    tcPr.append(tcMar)


def set_table_borders(table, val: str = "single", sz: str = "4", color: str = "BFBFBF", inside: bool = True) -> None:
    tblPr = table._tbl.tblPr
    old = tblPr.find(qn("w:tblBorders"))
    if old is not None:
        tblPr.remove(old)
    inside_xml = (
        f'  <w:insideH w:val="{val}" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'  <w:insideV w:val="{val}" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        if inside
        else (
            '  <w:insideH w:val="none" w:sz="0" w:space="0" w:color="auto"/>'
            '  <w:insideV w:val="none" w:sz="0" w:space="0" w:color="auto"/>'
        )
    )
    borders = parse_xml(
        f'<w:tblBorders {nsdecls("w")}>'
        f'  <w:top w:val="{val}" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'  <w:left w:val="{val}" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'  <w:bottom w:val="{val}" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f'  <w:right w:val="{val}" w:sz="{sz}" w:space="0" w:color="{color}"/>'
        f"{inside_xml}"
        f"</w:tblBorders>"
    )
    tblPr.append(borders)


def set_row_cant_split(row) -> None:
    trPr = row._tr.get_or_add_trPr()
    if trPr.find(qn("w:cantSplit")) is None:
        trPr.append(OxmlElement("w:cantSplit"))


def set_row_header(row) -> None:
    trPr = row._tr.get_or_add_trPr()
    if trPr.find(qn("w:tblHeader")) is None:
        trPr.append(OxmlElement("w:tblHeader"))


def set_row_min_height(row, cm_height: float) -> None:
    trPr = row._tr.get_or_add_trPr()
    trHeight = OxmlElement("w:trHeight")
    trHeight.set(qn("w:val"), str(int(cm_height * 567)))  # 1 cm ≈ 567 twips
    trHeight.set(qn("w:hRule"), "atLeast")
    trPr.append(trHeight)


def configure_styles(doc: Document) -> None:
    normal = doc.styles["Normal"]
    normal.font.name = FONT_MAIN
    normal.font.size = Pt(13)
    normal.font.color.rgb = RGBColor(0, 0, 0)
    rPr = normal.element.get_or_add_rPr()
    rFonts = rPr.find(qn("w:rFonts"))
    if rFonts is None:
        rFonts = OxmlElement("w:rFonts")
        rPr.insert(0, rFonts)
    for attr in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
        rFonts.set(qn(attr), FONT_MAIN)
    normal.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
    normal.paragraph_format.line_spacing = 1.35
    normal.paragraph_format.space_before = Pt(0)
    normal.paragraph_format.space_after = Pt(6)
    normal.paragraph_format.first_line_indent = Cm(1.0)

    def setup_heading(name: str, size_pt: float, bold: bool, italic: bool, align, before: float, after: float):
        st = doc.styles[name]
        st.font.name = FONT_MAIN
        st.font.size = Pt(size_pt)
        st.font.bold = bold
        st.font.italic = italic
        st.font.color.rgb = RGBColor(0, 0, 0)
        hrPr = st.element.get_or_add_rPr()
        hrFonts = hrPr.find(qn("w:rFonts"))
        if hrFonts is None:
            hrFonts = OxmlElement("w:rFonts")
            hrPr.insert(0, hrFonts)
        for attr in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
            hrFonts.set(qn(attr), FONT_MAIN)
        st.paragraph_format.alignment = align
        st.paragraph_format.line_spacing = 1.25
        st.paragraph_format.space_before = Pt(before)
        st.paragraph_format.space_after = Pt(after)
        st.paragraph_format.first_line_indent = Cm(0)
        st.paragraph_format.keep_with_next = True
        return st

    h1 = setup_heading("Heading 1", 15, True, False, WD_ALIGN_PARAGRAPH.CENTER, 6, 12)
    h1.paragraph_format.page_break_before = False  # Controlled explicitly per heading to avoid blank pages
    setup_heading("Heading 2", 14, True, False, WD_ALIGN_PARAGRAPH.LEFT, 10, 6)
    setup_heading("Heading 3", 13, True, True, WD_ALIGN_PARAGRAPH.LEFT, 8, 4)
    setup_heading("Heading 4", 13, True, False, WD_ALIGN_PARAGRAPH.LEFT, 6, 4)

    # Custom caption styles picked up cleanly by Word TOC \t "CaptionHinh,1" & "CaptionBang,1"
    for cname in ("CaptionHinh", "CaptionBang"):
        st = doc.styles.add_style(cname, 1)  # WD_STYLE_TYPE.PARAGRAPH = 1
        st.base_style = doc.styles["Normal"]
        st.font.name = FONT_MAIN
        st.font.size = Pt(12)
        st.font.bold = True
        st.font.italic = True
        st.font.color.rgb = RGBColor(0, 0, 0)
        crPr = st.element.get_or_add_rPr()
        crFonts = crPr.find(qn("w:rFonts"))
        if crFonts is None:
            crFonts = OxmlElement("w:rFonts")
            crPr.insert(0, crFonts)
        for attr in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
            crFonts.set(qn(attr), FONT_MAIN)
        st.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.CENTER
        st.paragraph_format.first_line_indent = Cm(0)
        st.paragraph_format.line_spacing = 1.2
        if cname == "CaptionBang":
            st.paragraph_format.space_before = Pt(8)
            st.paragraph_format.space_after = Pt(4)
            st.paragraph_format.keep_with_next = True
        else:
            st.paragraph_format.space_before = Pt(4)
            st.paragraph_format.space_after = Pt(10)
            st.paragraph_format.keep_with_next = False


# =============================================================================
# Math & Inline Markdown Renderer (Zero raw Markdown/LaTeX)
# =============================================================================

def render_math_inline(paragraph, expr: str, size_pt: float = 13, base_bold: bool = False) -> None:
    """
    Convert LaTeX inline math expression into clean Times New Roman runs using
    real Word subscript/superscript and crisp Unicode math operators.
    """
    e = expr.strip()

    # Handle well-known complex inline formulas cleanly
    if r"\frac{1}{k + r_{\text{BM25}}(d)}" in e:
        r = paragraph.add_run("RRF(d) = 1 / (k + r")
        set_run_font(r, FONT_MAIN, size_pt=size_pt, bold=base_bold, italic=True)
        rs = paragraph.add_run("BM25")
        set_run_font(rs, FONT_MAIN, size_pt=size_pt, bold=base_bold, subscript=True)
        r2 = paragraph.add_run("(d)) + 1 / (k + r")
        set_run_font(r2, FONT_MAIN, size_pt=size_pt, bold=base_bold, italic=True)
        rs2 = paragraph.add_run("Vector")
        set_run_font(rs2, FONT_MAIN, size_pt=size_pt, bold=base_bold, subscript=True)
        r3 = paragraph.add_run("(d))")
        set_run_font(r3, FONT_MAIN, size_pt=size_pt, bold=base_bold, italic=True)
        return

    if r"\text{IDF}(t)" in e and r"\ln" in e:
        r = paragraph.add_run("IDF(t) = ln(1 + (N − df(t) + 0,5) / (df(t) + 0,5))")
        set_run_font(r, FONT_MAIN, size_pt=size_pt, bold=base_bold, italic=True)
        return

    # Normalize standard LaTeX commands to clean Unicode first
    replacements = [
        (r"\vec{u}", "u⃗"),
        (r"\vec{v}", "v⃗"),
        (r"\times", "×"),
        (r"\cdot", "·"),
        (r"\ge", "≥"),
        (r"\le", "≤"),
        (r"\in", "∈"),
        (r"\dots", "…"),
        (r"\{", "{"),
        (r"\}", "}"),
        (r"\left", ""),
        (r"\right", ""),
        (r"\!", ""),
    ]
    for src, dst in replacements:
        e = e.replace(src, dst)
    e = re.sub(r"\\text\{([^}]*)\}", r"\1", e)

    # Tokenize subscripts (_x or _{xyz}) and superscripts (^x or ^{xyz})
    token_re = re.compile(r"(_\{[^}]+\}|_[A-Za-z0-9]+|\^\{[^}]+\}|\^[A-Za-z0-9]+)")
    pos = 0
    for m in token_re.finditer(e):
        if m.start() > pos:
            chunk = e[pos:m.start()]
            r = paragraph.add_run(chunk)
            is_var = bool(re.search(r"[A-Za-z]", chunk)) and chunk.strip() not in ("avgdl", "IDF", "RRF", "BM25")
            set_run_font(r, FONT_MAIN, size_pt=size_pt, bold=base_bold, italic=is_var)
        tok = m.group(0)
        is_sub = tok.startswith("_")
        inner = tok[2:-1] if tok[1] == "{" else tok[1:]
        r_script = paragraph.add_run(inner)
        set_run_font(
            r_script,
            FONT_MAIN,
            size_pt=size_pt,
            bold=base_bold,
            italic=(len(inner) == 1 and inner.isalpha()),
            subscript=is_sub,
            superscript=not is_sub,
        )
        pos = m.end()

    if pos < len(e):
        chunk = e[pos:]
        r = paragraph.add_run(chunk)
        is_var = bool(re.search(r"[A-Za-z]", chunk)) and chunk.strip() not in ("avgdl", "IDF", "RRF", "BM25")
        set_run_font(r, FONT_MAIN, size_pt=size_pt, bold=base_bold, italic=is_var)


def add_display_formula(doc: Document, raw_latex: str) -> None:
    """Render display math blocks (BM25, Cosine Similarity, RRF) cleanly in centered boxes."""
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.space_before = Pt(6)
    p.paragraph_format.space_after = Pt(8)
    p.paragraph_format.line_spacing = 1.25
    p.paragraph_format.keep_with_next = True

    def put(text: str, italic: bool = False, bold: bool = False, sub: bool = False, sup: bool = False, size: float = 12.5):
        r = p.add_run(text)
        set_run_font(r, FONT_MAIN, size_pt=size, bold=bold, italic=italic, subscript=sub, superscript=sup)

    expr = raw_latex.strip("$").strip()
    if expr.startswith(r"\text{RRF}"):
        put("RRF(")
        put("d", italic=True)
        put(") =  1 / (")
        put("k", italic=True)
        put(" + ")
        put("r", italic=True)
        put("BM25", sub=True)
        put("(")
        put("d", italic=True)
        put("))  +  1 / (")
        put("k", italic=True)
        put(" + ")
        put("r", italic=True)
        put("Vector", sub=True)
        put("(")
        put("d", italic=True)
        put("))")
        put("     (2.3)", size=12)
    elif expr.startswith(r"\text{Cosine}"):
        put("Cosine(")
        put("u⃗", italic=True)
        put(", ")
        put("v⃗", italic=True)
        put(") =  [ ∑")
        put("i=1..m", italic=True, sub=True)
        put(" ")
        put("u", italic=True)
        put("i", italic=True, sub=True)
        put(" · ")
        put("v", italic=True)
        put("i", italic=True, sub=True)
        put(" ]  /  [ √(∑")
        put("i=1..m", italic=True, sub=True)
        put(" ")
        put("u", italic=True)
        put("i", italic=True, sub=True)
        put("2", sup=True)
        put(") · √(∑")
        put("i=1..m", italic=True, sub=True)
        put(" ")
        put("v", italic=True)
        put("i", italic=True, sub=True)
        put("2", sup=True)
        put(") ]")
        put("     (2.2)", size=12)
    elif expr.startswith(r"\text{BM25}"):
        put("BM25(", bold=False)
        put("q", italic=True)
        put(", ")
        put("d", italic=True)
        put(") =  ∑")
        put("t ∈ q", italic=True, sub=True)
        put("  ")
        put("w", italic=True)
        put("t", italic=True, sub=True)
        put(" · IDF(")
        put("t", italic=True)
        put(") · [ ")
        put("f", italic=True)
        put("(")
        put("t", italic=True)
        put(", ")
        put("d", italic=True)
        put(") · (")
        put("k", italic=True)
        put("1", sub=True)
        put(" + 1) ]  /  [ ")
        put("f", italic=True)
        put("(")
        put("t", italic=True)
        put(", ")
        put("d", italic=True)
        put(") + ")
        put("k", italic=True)
        put("1", sub=True)
        put(" · (1 − ")
        put("b", italic=True)
        put(" + ")
        put("b", italic=True)
        put(" · |")
        put("d", italic=True)
        put("| / avgdl) ]")
        put("     (2.1)", size=12)
    else:
        render_math_inline(p, expr, size_pt=12.5)


INLINE_TOKEN_RE = re.compile(
    r"(<br\s*/?>)"                                                      # 1: HTML line break
    r"|(\[[^\]]+\]\([^)]+\))"                                           # 2: Markdown link [text](url)
    r"|(\*\*\*(?:`[^`]+`|[^*]|\*(?!\*\*))+?\*\*\*)"                     # 3: bold italic
    r"|(\*\*(?:`[^`]+`|[^*]|\*(?!\*))+?\*\*)"                           # 4: bold (supports * inside `code`)
    r"|(`[^`]+`)"                                                       # 5: inline code
    r"|(\$[^$]+?\$)"                                                    # 6: inline LaTeX math
    r"|(\*(?:`[^`]+`|[^*\s])(?:`[^`]+`|[^*])*?(?:`[^`]+`|[^*\s])\*|\*[^*\s]\*)"  # 7: italic
)


def render_inline_markdown(
    paragraph,
    text: str,
    size_pt: float = 13,
    base_bold: bool = False,
    base_italic: bool = False,
    highlight_brackets: bool = False,
) -> None:
    """Parse inline Markdown (**bold**, *italic*, `code`, $math$, <br>, links) cleanly."""
    # Unescape markdown escaped stars like \* if present
    text = text.replace(r"\*", "∗")

    def emit_plain(segment: str, bold: bool, italic: bool) -> None:
        if not segment:
            return
        if highlight_brackets:
            parts = re.split(r"(\[[^\]]+\])", segment)
            for part in parts:
                if not part:
                    continue
                is_ph = part.startswith("[") and part.endswith("]")
                r = paragraph.add_run(part)
                set_run_font(
                    r,
                    FONT_MAIN,
                    size_pt=size_pt,
                    bold=bold,
                    italic=italic,
                    highlight=WD_COLOR_INDEX.YELLOW if is_ph else None,
                )
        else:
            r = paragraph.add_run(segment)
            set_run_font(r, FONT_MAIN, size_pt=size_pt, bold=bold, italic=italic)

    pos = 0
    for m in INLINE_TOKEN_RE.finditer(text):
        if m.start() > pos:
            emit_plain(text[pos:m.start()], base_bold, base_italic)

        if m.group(1):  # <br>
            r_br = paragraph.add_run()
            set_run_font(r_br, FONT_MAIN, size_pt=size_pt)
            r_br.add_break()
        elif m.group(2):  # [label](url)
            lm = re.match(r"^\[([^\]]+)\]\(([^)]+)\)$", m.group(2))
            if lm:
                emit_plain(lm.group(1), base_bold, base_italic)
        elif m.group(3):  # ***bold italic***
            inner = m.group(3)[3:-3]
            render_inline_markdown(paragraph, inner, size_pt, True, True, highlight_brackets)
        elif m.group(4):  # **bold**
            inner = m.group(4)[2:-2]
            render_inline_markdown(paragraph, inner, size_pt, True, base_italic, highlight_brackets)
        elif m.group(5):  # `inline code`
            code_txt = m.group(5)[1:-1]
            r = paragraph.add_run(code_txt)
            # Keep clean Times New Roman or subtle Consolas for identifiers; use Consolas 10.5pt for code feel without backticks
            code_size = max(9.5, size_pt - 1.5)
            set_run_font(r, FONT_CODE, size_pt=code_size, bold=base_bold, italic=False, color_rgb=(30, 41, 59))
        elif m.group(6):  # $math$
            render_math_inline(paragraph, m.group(6)[1:-1], size_pt=size_pt, base_bold=base_bold)
        elif m.group(7):  # *italic*
            inner = m.group(7)[1:-1]
            render_inline_markdown(paragraph, inner, size_pt, base_bold, True, highlight_brackets)

        pos = m.end()

    if pos < len(text):
        emit_plain(text[pos:], base_bold, base_italic)


# =============================================================================
# Structured Blocks: Tables, Code Blocks, Image Placeholders
# =============================================================================

def add_code_block(doc: Document, code_lines: list[str]) -> None:
    """Create a 1-cell shaded code box with ONE separate paragraph per line (no <w:br/>)."""
    tbl = doc.add_table(rows=1, cols=1)
    tbl.alignment = WD_TABLE_ALIGNMENT.CENTER
    tbl.autofit = False
    cell = tbl.cell(0, 0)
    cell.width = Cm(CONTENT_WIDTH_CM)
    set_table_borders(tbl, val="single", sz="4", color="D0D7DE", inside=False)
    set_cell_shading(cell, "F5F7FA")
    set_cell_margins(cell, top=110, bottom=110, left=140, right=140)
    keep_whole = len(code_lines) <= 32
    if keep_whole:
        set_row_cant_split(tbl.rows[0])

    safe_lines = code_lines if code_lines else [""]
    for idx, line in enumerate(safe_lines):
        p = cell.paragraphs[0] if idx == 0 else cell.add_paragraph()
        p.alignment = WD_ALIGN_PARAGRAPH.LEFT
        p.paragraph_format.first_line_indent = Cm(0)
        p.paragraph_format.line_spacing = 1.15
        p.paragraph_format.space_before = Pt(0)
        p.paragraph_format.space_after = Pt(0)
        if keep_whole and idx < len(safe_lines) - 1:
            p.paragraph_format.keep_with_next = True
        r = p.add_run(line.rstrip("\r\n"))
        set_run_font(r, FONT_CODE, size_pt=9.5, color_rgb=(15, 23, 42))

    # Small spacer after code box
    sp = doc.add_paragraph()
    sp.paragraph_format.first_line_indent = Cm(0)
    sp.paragraph_format.space_before = Pt(0)
    sp.paragraph_format.space_after = Pt(4)
    sp.paragraph_format.line_spacing = 1.0


def add_image_placeholder(doc: Document, prompt_text: str, caption_text: str) -> None:
    """
    Create a centered dashed-border placeholder box (~14.5 cm x >= 3.2 cm)
    plus immediately below it a centered bold-italic CaptionHinh paragraph.
    """
    tbl = doc.add_table(rows=1, cols=1)
    tbl.alignment = WD_TABLE_ALIGNMENT.CENTER
    tbl.autofit = False
    row = tbl.rows[0]
    set_row_cant_split(row)
    set_row_min_height(row, 3.2)

    cell = tbl.cell(0, 0)
    cell.width = Cm(14.5)
    cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
    set_table_borders(tbl, val="dashed", sz="8", color="7F9DB9", inside=False)
    set_cell_shading(cell, "F8FAFC")
    set_cell_margins(cell, top=140, bottom=140, left=180, right=180)

    p_box = cell.paragraphs[0]
    p_box.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p_box.paragraph_format.first_line_indent = Cm(0)
    p_box.paragraph_format.space_before = Pt(0)
    p_box.paragraph_format.space_after = Pt(0)
    p_box.paragraph_format.line_spacing = 1.25
    p_box.paragraph_format.keep_with_next = True

    r = p_box.add_run(prompt_text)
    set_run_font(r, FONT_MAIN, size_pt=11.5, italic=True, color_rgb=(100, 116, 139))

    p_cap = doc.add_paragraph(style="CaptionHinh")
    render_inline_markdown(p_cap, caption_text, size_pt=12, base_bold=True, base_italic=True)


def compute_column_widths(headers: list[str], rows: list[list[str]]) -> list[float]:
    n = len(headers)
    if n == 2:
        if "Hạng mục" in headers[0]:
            return [3.6, 11.9]
        return [4.5, 11.0]
    if n == 3:
        if "Từ viết tắt" in headers[0]:
            return [3.0, 6.2, 6.3]
        if "Container" in headers[0]:
            return [2.5, 4.7, 8.3]
        return [3.6, 6.4, 5.5]
    if n == 4:
        if headers[0].strip() in ("STT",):
            return [1.2, 3.3, 2.3, 8.7]
        if "Nhóm công nghệ" in headers[0]:
            return [2.7, 4.4, 2.4, 6.0]
        if "Chỉ số đánh giá" in headers[0]:
            return [4.7, 2.7, 4.1, 4.0]
        return [3.3, 3.3, 3.3, 5.6]
    if n == 5:
        return [2.2, 3.1, 2.6, 2.8, 4.8]
    if n == 6:
        if "Mã TC" in headers[0]:
            return [1.45, 2.25, 2.65, 3.25, 4.55, 1.35]
        if "Phân hệ kiểm thử" in headers[0]:
            return [5.7, 3.2, 1.7, 1.5, 1.7, 1.7]
        if "Cấu hình truy xuất" in headers[0]:
            return [4.2, 1.65, 1.9, 1.45, 1.6, 4.7]
        return [CONTENT_WIDTH_CM / n] * n
    return [CONTENT_WIDTH_CM / n] * n


def add_markdown_table(doc: Document, table_lines: list[str]) -> None:
    def split_row(line: str) -> list[str]:
        s = line.strip()
        if s.startswith("|"):
            s = s[1:]
        if s.endswith("|"):
            s = s[:-1]
        return [c.strip() for c in s.split("|")]

    headers = split_row(table_lines[0])
    # Detect alignments from separator row (table_lines[1])
    sep_cells = split_row(table_lines[1])
    alignments: list[WD_ALIGN_PARAGRAPH] = []
    for sc in sep_cells:
        sc = sc.strip()
        if sc.startswith(":") and sc.endswith(":"):
            alignments.append(WD_ALIGN_PARAGRAPH.CENTER)
        elif sc.endswith(":"):
            alignments.append(WD_ALIGN_PARAGRAPH.RIGHT)
        else:
            alignments.append(WD_ALIGN_PARAGRAPH.LEFT)

    data_rows = [split_row(ln) for ln in table_lines[2:] if ln.strip()]
    col_count = len(headers)
    widths = compute_column_widths(headers, data_rows)

    tbl = doc.add_table(rows=1 + len(data_rows), cols=col_count)
    tbl.style = "Table Grid"
    tbl.alignment = WD_TABLE_ALIGNMENT.CENTER
    tbl.autofit = False
    set_table_borders(tbl, val="single", sz="4", color="BFBFBF", inside=True)

    # Header row
    hdr_row = tbl.rows[0]
    set_row_header(hdr_row)
    set_row_cant_split(hdr_row)
    for c_idx, h_text in enumerate(headers):
        cell = hdr_row.cells[c_idx]
        cell.width = Cm(widths[c_idx])
        cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
        set_cell_shading(cell, "D9E2F3")
        set_cell_margins(cell, top=75, bottom=75, left=95, right=95)
        p = cell.paragraphs[0]
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.first_line_indent = Cm(0)
        p.paragraph_format.space_before = Pt(0)
        p.paragraph_format.space_after = Pt(0)
        p.paragraph_format.line_spacing = 1.15
        render_inline_markdown(p, h_text, size_pt=11.5, base_bold=True)

    # Body rows (split <br> into separate paragraphs inside each cell — zero soft breaks)
    for r_idx, row_vals in enumerate(data_rows):
        row = tbl.rows[r_idx + 1]
        set_row_cant_split(row)
        is_total = bool(row_vals) and ("TỔNG CỘNG" in row_vals[0].upper())
        for c_idx in range(col_count):
            val = row_vals[c_idx] if c_idx < len(row_vals) else ""
            cell = row.cells[c_idx]
            cell.width = Cm(widths[c_idx])
            cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
            if is_total:
                set_cell_shading(cell, "EDF2FA")
            set_cell_margins(cell, top=65, bottom=65, left=95, right=95)
            col_align = alignments[c_idx] if c_idx < len(alignments) else WD_ALIGN_PARAGRAPH.LEFT
            if headers[c_idx].strip() in ("STT", "Kết quả", "Mã TC"):
                col_align = WD_ALIGN_PARAGRAPH.CENTER

            segments = [seg.strip() for seg in re.split(r"<br\s*/?>", val)]
            if not segments:
                segments = [""]
            for s_idx, seg in enumerate(segments):
                p = cell.paragraphs[0] if s_idx == 0 else cell.add_paragraph()
                p.alignment = col_align
                p.paragraph_format.first_line_indent = Cm(0)
                p.paragraph_format.space_before = Pt(0)
                p.paragraph_format.space_after = Pt(2) if s_idx < len(segments) - 1 else Pt(0)
                p.paragraph_format.line_spacing = 1.18
                render_inline_markdown(p, seg, size_pt=11.5, base_bold=is_total)

    # Small spacer after table
    sp = doc.add_paragraph()
    sp.paragraph_format.first_line_indent = Cm(0)
    sp.paragraph_format.space_before = Pt(0)
    sp.paragraph_format.space_after = Pt(6)
    sp.paragraph_format.line_spacing = 1.0


# =============================================================================
# Cover Pages (Section 1 — 2 pages with Double Page Border & QNU Logo)
# =============================================================================

def add_cover_page(doc: Document, is_secondary: bool = False) -> None:
    def add_centered(
        text: str,
        size_pt: float,
        bold: bool = True,
        italic: bool = False,
        before: float = 0,
        after: float = 4,
        line_spacing: float = 1.25,
        highlight: WD_COLOR_INDEX | None = None,
    ):
        p = doc.add_paragraph()
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.first_line_indent = Cm(0)
        p.paragraph_format.space_before = Pt(before)
        p.paragraph_format.space_after = Pt(after)
        p.paragraph_format.line_spacing = line_spacing
        r = p.add_run(text)
        set_run_font(r, FONT_MAIN, size_pt=size_pt, bold=bold, italic=italic, highlight=highlight)
        return p

    add_centered("BỘ GIÁO DỤC VÀ ĐÀO TẠO", 14, bold=True, before=6, after=2)
    if is_secondary:
        add_centered("TRƯỜNG ĐẠI HỌC QUY NHƠN", 15, bold=True, before=0, after=2)
        add_centered("KHOA CÔNG NGHỆ THÔNG TIN", 14, bold=True, before=0, after=14)
    else:
        add_centered("TRƯỜNG ĐẠI HỌC QUY NHƠN", 15, bold=True, before=0, after=18)

    # Official QNU Logo (or clean placeholder frame if missing)
    if LOGO_PATH.exists():
        p_logo = doc.add_paragraph()
        p_logo.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p_logo.paragraph_format.first_line_indent = Cm(0)
        p_logo.paragraph_format.space_before = Pt(6)
        p_logo.paragraph_format.space_after = Pt(18)
        p_logo.add_run().add_picture(str(LOGO_PATH), width=Cm(3.8))
    else:
        tbl_logo = doc.add_table(rows=1, cols=1)
        tbl_logo.alignment = WD_TABLE_ALIGNMENT.CENTER
        cell = tbl_logo.cell(0, 0)
        cell.width = Cm(5.0)
        set_row_min_height(tbl_logo.rows[0], 3.5)
        cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
        set_table_borders(tbl_logo, val="dashed", sz="6", color="7F9DB9", inside=False)
        pl = cell.paragraphs[0]
        pl.alignment = WD_ALIGN_PARAGRAPH.CENTER
        pl.paragraph_format.first_line_indent = Cm(0)
        r = pl.add_run("[CHÈN LOGO TRƯỜNG ĐẠI HỌC QUY NHƠN]")
        set_run_font(r, FONT_MAIN, size_pt=11, italic=True, color_rgb=(100, 116, 139))

    add_centered("BÁO CÁO ĐỒ ÁN MÔN HỌC", 15, bold=True, before=8, after=4, highlight=WD_COLOR_INDEX.YELLOW)
    add_centered("NGÀNH CÔNG NGHỆ THÔNG TIN", 14, bold=True, before=2, after=26)

    add_centered("TÊN ĐỀ TÀI:", 13.5, bold=True, before=4, after=8)
    add_centered(
        "XÂY DỰNG NỀN TẢNG PHÂN PHỐI GAME TRỰC TUYẾN GAMEVAULT",
        16,
        bold=True,
        before=0,
        after=4,
        line_spacing=1.3,
    )
    add_centered(
        "TÍCH HỢP TRỢ LÝ AI HYBRID RAG",
        16,
        bold=True,
        before=0,
        after=36,
        line_spacing=1.3,
    )

    # 3-column borderless info table
    info_rows = [
        ("Người hướng dẫn", ":", "[Học vị. Họ và tên Giảng viên hướng dẫn]"),
        ("Sinh viên thực hiện", ":", "[Họ và tên Sinh viên]"),
        ("Mã số sinh viên", ":", "[MSSV]"),
        ("Lớp", ":", "[Tên lớp — Khóa]"),
    ]
    tbl = doc.add_table(rows=len(info_rows), cols=3)
    tbl.alignment = WD_TABLE_ALIGNMENT.CENTER
    tbl.autofit = False
    set_table_borders(tbl, val="none", sz="0", color="auto", inside=False)

    col_w = [4.7, 0.7, 8.6]
    for idx, (label, colon, placeholder) in enumerate(info_rows):
        row = tbl.rows[idx]
        set_row_cant_split(row)
        vals = [label, colon, placeholder]
        for c_i, val in enumerate(vals):
            cell = row.cells[c_i]
            cell.width = Cm(col_w[c_i])
            set_cell_margins(cell, top=60, bottom=60, left=40, right=40)
            p = cell.paragraphs[0]
            p.alignment = WD_ALIGN_PARAGRAPH.CENTER if c_i == 1 else WD_ALIGN_PARAGRAPH.LEFT
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.space_before = Pt(0)
            p.paragraph_format.space_after = Pt(2)
            r = p.add_run(val)
            set_run_font(
                r,
                FONT_MAIN,
                size_pt=13.5,
                bold=(c_i == 0),
                highlight=(WD_COLOR_INDEX.YELLOW if c_i == 2 else None),
            )

    # Push footer date to bottom cleanly (calibrated so both cover pages stay on 1 single page)
    add_centered("Gia Lai, năm 2026", 13.5, bold=True, before=(72 if is_secondary else 88), after=0)


# =============================================================================
# Front Matter Section Parser (Section 2 — Roman i, ii, iii...)
# =============================================================================

def parse_front_matter_sections(md_text: str) -> dict[str, list[str]]:
    sections: dict[str, list[str]] = {}
    current_key: str | None = None
    for line in md_text.splitlines():
        m = re.match(r"^#\s+(.+)$", line.strip())
        if m:
            current_key = m.group(1).strip()
            sections[current_key] = []
        elif current_key is not None:
            sections[current_key].append(line)
    return sections


def build_front_matter(doc: Document) -> None:
    md_text = FRONT_MATTER_FILE.read_text(encoding="utf-8")
    sec_map = parse_front_matter_sections(md_text)

    # 1. LỜI CẢM ƠN (starts Section 2 cleanly, NO extra page break before)
    h_thanks = doc.add_paragraph("LỜI CẢM ƠN", style="Heading 1")
    h_thanks.paragraph_format.page_break_before = False
    thanks_lines = [ln for ln in sec_map.get("LỜI CẢM ƠN", []) if ln.strip() != "---"]
    in_right_div = False
    for ln in thanks_lines:
        s = ln.strip()
        if not s:
            continue
        if s.startswith("<div") and "right" in s:
            in_right_div = True
            continue
        if s == "</div>":
            in_right_div = False
            continue
        p = doc.add_paragraph()
        if in_right_div:
            p.alignment = WD_ALIGN_PARAGRAPH.RIGHT
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.space_before = Pt(4)
            p.paragraph_format.space_after = Pt(2)
        render_inline_markdown(p, s, size_pt=13, highlight_brackets=True)

    # 2. MỤC LỤC (not Heading 1 so TOC does not list itself!)
    p_toc_title = doc.add_paragraph()
    p_toc_title.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p_toc_title.paragraph_format.first_line_indent = Cm(0)
    p_toc_title.paragraph_format.page_break_before = True
    p_toc_title.paragraph_format.space_before = Pt(6)
    p_toc_title.paragraph_format.space_after = Pt(12)
    r_toc = p_toc_title.add_run("MỤC LỤC")
    set_run_font(r_toc, FONT_MAIN, size_pt=15, bold=True)

    toc_preview = []
    for ln in sec_map.get("MỤC LỤC", []):
        m = re.match(r"^(\s*)-\s+(.*)$", ln)
        if m:
            toc_preview.append(m.group(1) + m.group(2).strip())
    add_toc_field_block(doc, r'TOC \o "1-3" \h \z \u', toc_preview)

    # 3. DANH MỤC HÌNH ẢNH
    h_fig = doc.add_paragraph("DANH MỤC HÌNH ẢNH", style="Heading 1")
    h_fig.paragraph_format.page_break_before = True
    fig_preview = [
        re.sub(r"^-\s+", "", ln.strip())
        for ln in sec_map.get("DANH MỤC HÌNH ẢNH", [])
        if ln.strip().startswith("- ")
    ]
    add_toc_field_block(doc, r'TOC \h \z \t "CaptionHinh,1"', fig_preview)

    # 4. DANH MỤC BẢNG BIỂU
    h_tbl = doc.add_paragraph("DANH MỤC BẢNG BIỂU", style="Heading 1")
    h_tbl.paragraph_format.page_break_before = True
    tbl_preview = [
        re.sub(r"^-\s+", "", ln.strip())
        for ln in sec_map.get("DANH MỤC BẢNG BIỂU", [])
        if ln.strip().startswith("- ")
    ]
    add_toc_field_block(doc, r'TOC \h \z \t "CaptionBang,1"', tbl_preview)

    # 5. BẢNG QUY ĐỔI CÁC TỪ VIẾT TẮT
    h_abbr = doc.add_paragraph("BẢNG QUY ĐỔI CÁC TỪ VIẾT TẮT", style="Heading 1")
    h_abbr.paragraph_format.page_break_before = True
    abbr_lines = [ln for ln in sec_map.get("BẢNG QUY ĐỔI CÁC TỪ VIẾT TẮT", []) if ln.strip().startswith("|")]
    if abbr_lines:
        add_markdown_table(doc, abbr_lines)

    # 6. TÓM TẮT
    h_abs = doc.add_paragraph("TÓM TẮT", style="Heading 1")
    h_abs.paragraph_format.page_break_before = True
    for ln in sec_map.get("TÓM TẮT", []):
        s = ln.strip()
        if not s or s == "---":
            continue
        p = doc.add_paragraph()
        if s.startswith("**Từ khóa:**"):
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.space_before = Pt(8)
        render_inline_markdown(p, s, size_pt=13)


# =============================================================================
# Chapter Markdown Parser (Section 3 — Arabic 1, 2, 3...)
# =============================================================================

RE_DIAGRAM_PH = re.compile(r"^-?\s*`?\[CHÈN HÌNH ẢNH RENDER TỪ:\s*([^\]]+)\]`?\s*$")
RE_SCREENSHOT_PH = re.compile(r"^-?\s*`?\[CHÈN ẢNH (?:MINH HỌA|CHỤP MÀN HÌNH):\s*(Hình\s+\d+\.\d+)\s*[–—-]\s*(.+)\]`?\s*$")
RE_TABLE_CAPTION = re.compile(r"^\*\*(Bảng\s+\d+\.\d+:.+?)\*\*\s*$")


def render_chapter_markdown(doc: Document, md_path: Path, is_first_chapter: bool = False) -> None:
    lines = md_path.read_text(encoding="utf-8").splitlines()
    i = 0
    n = len(lines)
    first_h1_seen = False

    while i < n:
        raw = lines[i]
        s = raw.strip()

        if not s or s == "---":
            i += 1
            continue

        # 1. Code fence block ```
        if s.startswith("```"):
            code_lines: list[str] = []
            i += 1
            while i < n and not lines[i].strip().startswith("```"):
                code_lines.append(lines[i])
                i += 1
            i += 1  # consume closing ```
            add_code_block(doc, code_lines)
            continue

        # 2. Display math block $$...$$
        if s.startswith("$$") and s.endswith("$$") and len(s) > 4:
            add_display_formula(doc, s)
            i += 1
            continue

        # 3. Diagram placeholder + caption on next line
        m_diag = RE_DIAGRAM_PH.match(s)
        if m_diag:
            src_file = m_diag.group(1).strip().strip("`")
            caption = f"Hình minh họa ({src_file})"
            if i + 1 < n:
                nxt = lines[i + 1].strip()
                m_cap = re.match(r"^\*(Hình\s+\d+\.\d+:.+?)\*$", nxt)
                if m_cap:
                    caption = m_cap.group(1).strip()
                    i += 1
            box_prompt = f"[Dán ảnh sơ đồ xuất từ: docs/bao-cao/{src_file}]"
            add_image_placeholder(doc, box_prompt, caption)
            i += 1
            continue

        # 4. Single-line screenshot / external figure placeholder
        m_shot = RE_SCREENSHOT_PH.match(s)
        if m_shot:
            fig_num = m_shot.group(1).strip()
            # Clean any stray backticks inside the captured description
            desc = m_shot.group(2).strip().rstrip("`").replace("`", "")
            caption = f"{fig_num}: {desc}"
            box_prompt = f"[Dán ảnh chụp màn hình / minh họa — {fig_num}: {desc}]"
            add_image_placeholder(doc, box_prompt, caption)
            i += 1
            continue

        # 5. Headings (#, ##, ###, ####)
        m_h = re.match(r"^(#{1,4})\s+(.+)$", s)
        if m_h:
            level = len(m_h.group(1))
            title_text = m_h.group(2).strip()
            style_name = f"Heading {level}"
            p = doc.add_paragraph(style=style_name)
            if level == 1:
                # Chapter 1 starts right after Section 3 break (no extra break); all subsequent H1s break page!
                if is_first_chapter and not first_h1_seen:
                    p.paragraph_format.page_break_before = False
                else:
                    p.paragraph_format.page_break_before = True
                first_h1_seen = True
                r = p.add_run(title_text.upper())
                set_run_font(r, FONT_MAIN, size_pt=15, bold=True)
            elif level == 2:
                render_inline_markdown(p, title_text, size_pt=14, base_bold=True)
            elif level == 3:
                render_inline_markdown(p, title_text, size_pt=13, base_bold=True, base_italic=True)
            else:
                render_inline_markdown(p, title_text, size_pt=13, base_bold=True)
            i += 1
            continue

        # 6. Table caption (**Bảng X.Y: ...**)
        m_tcap = RE_TABLE_CAPTION.match(s)
        if m_tcap:
            p_tcap = doc.add_paragraph(style="CaptionBang")
            render_inline_markdown(p_tcap, m_tcap.group(1).strip(), size_pt=12, base_bold=True, base_italic=True)
            i += 1
            continue

        # 7. Markdown Table
        if s.startswith("|") and i + 1 < n and re.match(r"^\|[\s:\-|]+\|$", lines[i + 1].strip()):
            t_lines: list[str] = []
            while i < n and lines[i].strip().startswith("|"):
                t_lines.append(lines[i])
                i += 1
            add_markdown_table(doc, t_lines)
            continue

        # 8. Bullet list item (supports 3 nesting levels: 0-1 spaces -> •, 2-3 spaces -> ◦, >=4 spaces -> ▪)
        m_bul = re.match(r"^(\s*)[-*]\s+(.+)$", raw)
        if m_bul:
            indent_spaces = len(m_bul.group(1))
            content = m_bul.group(2).strip()
            p = doc.add_paragraph()
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
            p.paragraph_format.line_spacing = 1.35
            p.paragraph_format.space_before = Pt(0)
            p.paragraph_format.space_after = Pt(4)
            if indent_spaces >= 4:
                p.paragraph_format.left_indent = Cm(2.65)
                p.paragraph_format.first_line_indent = Cm(-0.45)
                bullet_char = "▪  "
            elif indent_spaces >= 2:
                p.paragraph_format.left_indent = Cm(1.9)
                p.paragraph_format.first_line_indent = Cm(-0.45)
                bullet_char = "◦  "
            else:
                p.paragraph_format.left_indent = Cm(1.2)
                p.paragraph_format.first_line_indent = Cm(-0.45)
                bullet_char = "•  "
            r_b = p.add_run(bullet_char)
            set_run_font(r_b, FONT_MAIN, size_pt=13)
            render_inline_markdown(p, content, size_pt=13)
            i += 1
            continue

        # 9. Numbered list item (e.g. "1. ...")
        m_num = re.match(r"^(\s*)(\d+\.)\s+(.+)$", raw)
        if m_num:
            indent_spaces = len(m_num.group(1))
            marker = m_num.group(2)
            content = m_num.group(3).strip()
            p = doc.add_paragraph()
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
            p.paragraph_format.line_spacing = 1.35
            p.paragraph_format.space_before = Pt(0)
            p.paragraph_format.space_after = Pt(4)
            left_cm = 1.9 if indent_spaces >= 2 else 1.25
            p.paragraph_format.left_indent = Cm(left_cm)
            p.paragraph_format.first_line_indent = Cm(-0.6)
            r_m = p.add_run(f"{marker} ")
            set_run_font(r_m, FONT_MAIN, size_pt=13, bold=True)
            render_inline_markdown(p, content, size_pt=13)
            i += 1
            continue

        # 10. Reference item ([1] ...)
        m_ref = re.match(r"^(\[\d+\])\s+(.+)$", s)
        if m_ref:
            p = doc.add_paragraph()
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
            p.paragraph_format.line_spacing = 1.3
            p.paragraph_format.space_before = Pt(0)
            p.paragraph_format.space_after = Pt(6)
            p.paragraph_format.left_indent = Cm(1.0)
            p.paragraph_format.first_line_indent = Cm(-1.0)
            r_idx = p.add_run(f"{m_ref.group(1)}  ")
            set_run_font(r_idx, FONT_MAIN, size_pt=12.5, bold=True)
            render_inline_markdown(p, m_ref.group(2).strip(), size_pt=12.5)
            i += 1
            continue

        # 11. Italic note / footnote paragraph (e.g. *\*Ghi chú:...* or *(...)*)
        if (s.startswith("*(") and s.endswith(")*")) or s.startswith(r"*\*") or s.startswith(r"\*"):
            p = doc.add_paragraph()
            p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.space_before = Pt(2)
            p.paragraph_format.space_after = Pt(6)
            note_body = s[1:-1] if (s.startswith("*") and s.endswith("*") and not s.startswith("**")) else s
            render_inline_markdown(p, note_body, size_pt=11.5, base_italic=True)
            i += 1
            continue

        # 12. Standard prose paragraph (continuation lines merged if consecutive)
        para_parts = [s]
        i += 1
        while i < n:
            nxt = lines[i].strip()
            if (
                not nxt
                or nxt == "---"
                or nxt.startswith("#")
                or nxt.startswith("```")
                or nxt.startswith("$$")
                or nxt.startswith("|")
                or re.match(r"^[-*]\s+", nxt)
                or re.match(r"^\d+\.\s+", nxt)
                or re.match(r"^\[\d+\]\s+", nxt)
                or RE_DIAGRAM_PH.match(nxt)
                or RE_SCREENSHOT_PH.match(nxt)
                or RE_TABLE_CAPTION.match(nxt)
            ):
                break
            para_parts.append(nxt)
            i += 1

        joined = " ".join(para_parts)
        p = doc.add_paragraph()
        # No indent on standalone bold lead-in labels or formula continuation ("trong đó...")
        if joined.startswith("trong đó ") or (joined.startswith("**") and joined.endswith(":**")):
            p.paragraph_format.first_line_indent = Cm(0)
        render_inline_markdown(p, joined, size_pt=13)


# =============================================================================
# Build & Self-Verify Pipeline
# =============================================================================

def build_docx(output_path: Path = OUTPUT_DOCX) -> Path:
    doc = Document()
    configure_styles(doc)
    enable_auto_update_fields(doc)

    # Section 1: Cover Page 1 + Cover Page 2 (double border, NO page number)
    sec1 = doc.sections[0]
    configure_section_page(sec1, double_border=True)
    set_section_page_numbering(sec1, fmt=None)
    add_cover_page(doc, is_secondary=False)
    doc.add_page_break()
    add_cover_page(doc, is_secondary=True)

    # Section 2: Front Matter (NO page border, Lower Roman i, ii, iii...)
    sec2 = doc.add_section(WD_SECTION.NEW_PAGE)
    configure_section_page(sec2, double_border=False)
    set_section_page_numbering(sec2, fmt="lowerRoman", start=1)
    build_front_matter(doc)

    # Section 3: Chapters 1..5 + References (NO page border, Arabic 1, 2, 3...)
    sec3 = doc.add_section(WD_SECTION.NEW_PAGE)
    configure_section_page(sec3, double_border=False)
    set_section_page_numbering(sec3, fmt="decimal", start=1)
    for idx, ch_path in enumerate(CHAPTER_FILES):
        render_chapter_markdown(doc, ch_path, is_first_chapter=(idx == 0))

    doc.save(str(output_path))
    return output_path


def verify_docx(docx_path: Path) -> None:
    doc = Document(str(docx_path))

    h1 = sum(1 for p in doc.paragraphs if p.style and p.style.name == "Heading 1")
    h2 = sum(1 for p in doc.paragraphs if p.style and p.style.name == "Heading 2")
    h3 = sum(1 for p in doc.paragraphs if p.style and p.style.name == "Heading 3")
    fig_caps = [p.text for p in doc.paragraphs if p.style and p.style.name == "CaptionHinh"]
    tbl_caps = [p.text for p in doc.paragraphs if p.style and p.style.name == "CaptionBang"]

    placeholder_boxes = 0
    code_box_line_counts: list[int] = []
    data_tables = 0
    table_soft_breaks = 0
    code_soft_breaks = 0
    all_prose_texts: list[str] = [p.text for p in doc.paragraphs]

    for tbl in doc.tables:
        if len(tbl.rows) == 1 and len(tbl.columns) == 1:
            cell = tbl.cell(0, 0)
            txt = cell.text.strip()
            if txt.startswith("[Dán ảnh"):
                placeholder_boxes += 1
            else:
                code_box_line_counts.append(len(cell.paragraphs))
                code_soft_breaks += len(cell._tc.findall(".//" + qn("w:br")))
        else:
            data_tables += 1
            for row in tbl.rows:
                for cell in row.cells:
                    table_soft_breaks += len(cell._tc.findall(".//" + qn("w:br")))
                    all_prose_texts.append(cell.text)

    combined_prose = "\n".join(all_prose_texts)
    full_all_text = combined_prose + "\n" + "\n".join(
        cell.text for tbl in doc.tables for row in tbl.rows for cell in row.cells
    )

    # Check raw Markdown / LaTeX artifacts in prose & data tables
    bad_patterns = {
        "raw **": r"\*\*",
        "raw markdown italic *": r"(?<!/)(?<!Privacy)(?<!/store)\*(?!/)",
        "raw ###": r"(?m)^#{1,4}\s",
        "raw backtick `": r"`",
        "raw |---|": r"\|---",
        "raw \\frac": r"\\frac",
        "raw \\text{": r"\\text\{",
        "raw $...$": r"\$[^$\n]+\$",
        "raw <br>": r"<br\s*/?>",
        "glued title GAMEVAULTTÍCH": r"GAMEVAULTTÍCH",
        "TOC helper hint": r"Mở bằng Microsoft Word",
        "old model gemini-2.5-flash-lite": r"gemini-2\.5-flash-lite",
    }
    artifact_hits: dict[str, list[str]] = {}
    for label, pat in bad_patterns.items():
        matches = re.findall(pat, combined_prose)
        if matches:
            artifact_hits[label] = matches[:5]

    forbidden_tech = re.findall(
        r"(?i)\b(Bun\.js|Express|Pinecone|MongoDB|Tavily|LangChain|Dropbox)\b",
        full_all_text,
    )

    # Verify display formulas (2.1), (2.2), (2.3)
    f21 = [p.text for p in doc.paragraphs if "(2.1)" in p.text]
    f22 = [p.text for p in doc.paragraphs if "(2.2)" in p.text]
    f23 = [p.text for p in doc.paragraphs if "(2.3)" in p.text]
    formula_ok = (
        len(f21) == 1 and f21[0].startswith("BM25(")
        and len(f22) == 1 and f22[0].startswith("Cosine(")
        and len(f23) == 1 and f23[0].startswith("RRF(") and "BM25(q, d)" not in f23[0]
    )

    # Verify 100% match between Front Matter figure/table lists and body captions
    front_md = FRONT_MATTER_FILE.read_text(encoding="utf-8")
    front_figs = [f"{fn} {ft}".replace("`", "") for fn, ft in re.findall(r"^-\s+\*\*(Hình\s+\d+\.\d+:)\*\*\s*(.+)$", front_md, re.M)]
    front_tbls = [f"{tn} {tt}".replace("`", "") for tn, tt in re.findall(r"^-\s+\*\*(Bảng\s+\d+\.\d+:)\*\*\s*(.+)$", front_md, re.M)]
    fig_mismatches = [(a, b) for a, b in zip(front_figs, fig_caps) if a != b]
    tbl_mismatches = [(a, b) for a, b in zip(front_tbls, tbl_caps) if a != b]

    # Verify Level-3 nested bullets under Nhánh 3 (▪) are indented deeper than Level-2 (◦)
    l2_indents = [p.paragraph_format.left_indent.cm for p in doc.paragraphs if p.text.startswith("◦  ") and p.paragraph_format.left_indent]
    l3_indents = [p.paragraph_format.left_indent.cm for p in doc.paragraphs if p.text.startswith("▪  ") and p.paragraph_format.left_indent]
    nesting_ok = bool(l2_indents) and bool(l3_indents) and min(l3_indents) > max(l2_indents)

    # Check XML settings (updateFields) & embedded logo count
    with zipfile.ZipFile(str(docx_path), "r") as zf:
        settings_xml = zf.read("word/settings.xml").decode("utf-8")
        has_update_fields = 'updateFields' in settings_xml and 'val="true"' in settings_xml
        media_files = [m for m in zf.namelist() if m.startswith("word/media/")]
        doc_xml = zf.read("word/document.xml").decode("utf-8")
        blip_count = doc_xml.count("<a:blip ")
        double_border_count = doc_xml.count('w:val="double"')

    word_count = len(combined_prose.split())
    est_pages = max(1, round(word_count / 320) + 12)  # +2 covers + TOC/lists + 33 figure boxes

    print("=" * 72)
    print(f"DOCX VERIFICATION REPORT: {docx_path}")
    print("=" * 72)
    print(f"File size (bytes)       : {docx_path.stat().st_size:,}")
    print(f"Sections                : {len(doc.sections)} (1=Covers, 2=Roman Front Matter, 3=Arabic Body)")
    print(f"Paragraphs (body)       : {len(doc.paragraphs)}")
    print(f"Approx. word count      : {word_count:,} words (est. ~{est_pages} pages incl. boxes & covers)")
    print(f"Headings                : H1={h1}, H2={h2}, H3={h3}")
    print(f"Data Tables             : {data_tables} (Captions CaptionBang={len(tbl_caps)}, soft <w:br/>={table_soft_breaks})")
    print(f"Figure Placeholder Boxes: {placeholder_boxes} (Captions CaptionHinh={len(fig_caps)})")
    print(f"Code/Tree Boxes         : {len(code_box_line_counts)} boxes, paragraphs/box={code_box_line_counts} (soft <w:br/>={code_soft_breaks})")
    print(f"Formula (2.1)           : {f21[0] if f21 else 'MISSING'}")
    print(f"Formula (2.2)           : {f22[0] if f22 else 'MISSING'}")
    print(f"Formula (2.3)           : {f23[0] if f23 else 'MISSING'}")
    print(f"Nested Bullets          : L2={len(l2_indents)} ({max(l2_indents):.2f} cm), L3={len(l3_indents)} ({min(l3_indents):.2f} cm) -> OK={nesting_ok}")
    print(f"Front/Body Fig Match    : {len(front_figs)} vs {len(fig_caps)}, mismatches={len(fig_mismatches)}")
    print(f"Front/Body Tbl Match    : {len(front_tbls)} vs {len(tbl_caps)}, mismatches={len(tbl_mismatches)}")
    print(f"Cover Logos embedded    : {blip_count} image(s) ({media_files})")
    print(f"Cover Double Borders    : {double_border_count} edge tags (expect 4 on Section 1)")
    print(f"Auto updateFields       : {has_update_fields}")
    print(f"Raw Markdown/LaTeX hits : {artifact_hits if artifact_hits else '0 (CLEAN)'}")
    print(f"Forbidden tech mentions : {len(forbidden_tech)} ({forbidden_tech if forbidden_tech else 'CLEAN'})")
    print("=" * 72)

    if artifact_hits:
        raise RuntimeError(f"Found raw Markdown/LaTeX/format artifacts: {artifact_hits}")
    if forbidden_tech:
        raise RuntimeError(f"Found forbidden tech terms: {forbidden_tech}")
    if not formula_ok:
        raise RuntimeError("Display formulas (2.1)-(2.3) failed verification!")
    if table_soft_breaks > 0 or code_soft_breaks > 0:
        raise RuntimeError(f"Found soft breaks in tables ({table_soft_breaks}) or code boxes ({code_soft_breaks})!")
    if any(c <= 1 for c in code_box_line_counts):
        raise RuntimeError(f"Code box has <= 1 paragraph: {code_box_line_counts}")
    if fig_mismatches or tbl_mismatches:
        raise RuntimeError(f"Caption mismatches: figs={fig_mismatches}, tbls={tbl_mismatches}")
    if not nesting_ok:
        raise RuntimeError("Nested bullet indentation check failed!")
    if not has_update_fields:
        raise RuntimeError("Missing w:updateFields in word/settings.xml")
    if placeholder_boxes != len(fig_caps):
        raise RuntimeError(f"Placeholder boxes ({placeholder_boxes}) != Figure captions ({len(fig_caps)})")


if __name__ == "__main__":
    target = Path(sys.argv[1]) if len(sys.argv) > 1 else OUTPUT_DOCX
    out = build_docx(target)
    verify_docx(out)
