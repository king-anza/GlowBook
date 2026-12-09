"""Build the bundled manuals with Python, ReportLab, and DejaVu fonts.

Run python3 docs/manuals/build_pdfs.py from the checkout.
Set GLOW_MANUAL_FONT_DIR if DejaVu is installed in another directory.
"""

import os
import re
from pathlib import Path
from xml.sax.saxutils import escape

from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import PageBreak, Paragraph, SimpleDocTemplate, Spacer

SOURCE = Path(__file__).resolve().parent
OUTPUT = SOURCE.parent.parent / "apps/mobile/src/assets/guides"
FONTS = Path(os.environ.get("GLOW_MANUAL_FONT_DIR", "/usr/share/fonts/truetype/dejavu"))
PLUM = colors.HexColor("#5d3592")
INK = colors.HexColor("#241b3a")
MUTED = colors.HexColor("#584f66")
LINE = colors.HexColor("#ded4eb")

for name, font in (("Body", "Sans"), ("Bold", "Sans-Bold"), ("Title", "Serif")):
    pdfmetrics.registerFont(TTFont(name, str(FONTS / f"DejaVu{font}.ttf")))
pdfmetrics.registerFontFamily("Body", normal="Body", bold="Bold")

STYLES = {
    "title": ParagraphStyle("Title", fontName="Title", fontSize=29, leading=34, spaceAfter=10, textColor=INK),
    "intro": ParagraphStyle("Intro", fontName="Body", fontSize=11, leading=17, spaceAfter=15, textColor=MUTED),
    "section": ParagraphStyle("Section", fontName="Bold", fontSize=13, leading=18, spaceBefore=12,
                              spaceAfter=6, keepWithNext=True, textColor=INK),
    "bullet": ParagraphStyle("Bullet", fontName="Body", fontSize=10.5, leading=15.5, spaceAfter=6,
                             leftIndent=12, bulletIndent=0, textColor=INK),
}


def markup(text):
    text = escape(text)
    text = re.sub(r"\[([^\]]+)\]\((https://[^ )]+|mailto:[^ )]+)\)",
                  r'<link href="\2" color="#5d3592"><u>\1</u></link>', text)
    return re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", text)


def build_manual(role):
    lines = (SOURCE / f"{role}.md").read_text(encoding="utf-8").splitlines()
    title = lines[0].removeprefix("# ")
    page_count = 1 + lines.count("<!-- page -->")

    def decorate(canvas, doc):
        width, height = A4
        canvas.setFillColor(PLUM)
        canvas.rect(0, height - 8, width, 8, fill=1, stroke=0)
        canvas.setFont("Bold", 10)
        canvas.setFillColor(INK)
        canvas.drawString(52, height - 40, "Glow by LunaMay")
        canvas.setStrokeColor(LINE)
        canvas.line(52, 46, width - 52, 46)
        canvas.setFont("Body", 9)
        canvas.setFillColor(MUTED)
        canvas.drawString(52, 29, title)
        canvas.drawRightString(width - 52, 29, f"{doc.page} / {page_count}")

    story = [Paragraph(markup(title), STYLES["title"])]
    for line in lines[1:]:
        if line.startswith("> "):
            story.append(Paragraph(markup(line[2:]), STYLES["intro"]))
        elif line.startswith("## "):
            story.append(Paragraph(markup(line[3:]), STYLES["section"]))
        elif line.startswith("- "):
            story.append(Paragraph(markup(line[2:]), STYLES["bullet"], bulletText="•"))
        elif line == "<!-- page -->":
            story.extend((PageBreak(), Spacer(1, 4)))
        elif line:
            raise ValueError(f"Unexpected manual line: {line}")

    doc = SimpleDocTemplate(str(OUTPUT / f"glow-{role}-user-manual.pdf"), pagesize=A4,
                            leftMargin=52, rightMargin=52, topMargin=61, bottomMargin=58,
                            title=f"Glow by LunaMay | {title}", author="Glow by LunaMay", invariant=True)
    doc.build(story, onFirstPage=decorate, onLaterPages=decorate)
    if doc.page != page_count:
        raise ValueError(f"{role} was expected to fit in {page_count} pages; generated {doc.page}")


if __name__ == "__main__":
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for role in ("customer", "studio", "administrator"):
        build_manual(role)
