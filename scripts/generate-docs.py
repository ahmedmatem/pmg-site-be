"""Render the project's Markdown subset (headings, paragraphs, bullets, code)."""
from pathlib import Path

from docx import Document
from docx.shared import Mm, Pt, RGBColor

docs = Path(__file__).resolve().parents[1] / "docs"
sources = [
    "architecture/overview", "architecture/dependencies", "architecture/decisions",
    "database/data-model", "api/conventions",
    "security/roles-and-permissions", "deployment/deployment",
]
def number(path):
    parts = tuple(map(int, path.stem.split("-")[1:]))
    return parts if len(parts) > 1 else (*parts, 0)


def revision(path):
    return ".".join(map(str, number(path)))


sprints = sorted((docs / "sprints").glob("sprint-*.md"), key=number)
version = revision(sprints[-1])
sources.extend(str(path.relative_to(docs).with_suffix("")) for path in sprints)
doc = Document()
doc.core_properties.version = version
section = doc.sections[0]
section.page_width, section.page_height = Mm(210), Mm(297)
section.left_margin = section.right_margin = Mm(22)
section.top_margin = section.bottom_margin = Mm(23)
doc.core_properties.title = "ППМГ Разград • Сървърна архитектура"
for style, size, color in [
    ("Normal", 11, "22384A"), ("Heading 1", 25, "143655"),
    ("Heading 2", 15, "006E70"), ("Header", 9, "006E70"), ("Footer", 9, "476079"),
]:
    font = doc.styles[style].font
    font.name = "Calibri"
    font.size = Pt(size)
    font.color.rgb = RGBColor.from_string(color)
normal = doc.styles["Normal"]
normal.font.size = Pt(10.5)
normal.paragraph_format.line_spacing = 1.05
normal.paragraph_format.space_after = Pt(5)
for level in ("Heading 1", "Heading 2"):
    layout = doc.styles[level].paragraph_format
    layout.space_before = Pt(8)
    layout.space_after = Pt(5)
section.header.paragraphs[0].add_run("ППМГ   /   РАЗГРАД                                      ТЕХНИЧЕСКА ДОКУМЕНТАЦИЯ").bold = True
section.footer.paragraphs[0].text = f"Pmg     /     Сървърна част                                         Версия {version}"
chapter = 0
for source in sources:
    code = False
    for line in (docs / (source + ".md")).read_text(encoding="utf-8").splitlines():
        if line.startswith("```"):
            code = not code
        elif code:
            p = doc.add_paragraph()
            p.paragraph_format.space_after = Pt(1)
            run = p.add_run(line)
            run.font.name = "Consolas"
            run.font.size = Pt(9)
        elif line.startswith("# "):
            chapter += 1
            heading = doc.add_heading(f"{chapter:02}   {line[2:]}", 1)
            heading.paragraph_format.page_break_before = chapter > 1
            heading.paragraph_format.space_before = Pt(0)
        elif line.startswith("## "):
            doc.add_heading(line[3:], 2)
        elif line.startswith("- "):
            doc.add_paragraph(line[2:], "List Bullet")
        elif line:
            doc.add_paragraph(line)
doc.add_heading("История на редакциите", 2)
for path in sprints:
    label = path.stem[7:].replace("-", ".")
    summary = next(line for line in path.read_text(encoding="utf-8").splitlines()
                   if line.strip() and not line.startswith("#"))
    doc.add_paragraph(f"Версия {revision(path)}   /   Спринт {label}   •   {summary.split('. ')[0]}.")
doc.save(docs / "PmgSite-Documentation.docx")
