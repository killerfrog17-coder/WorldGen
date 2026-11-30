"""Final overnight handoff, using unaltered native captures and recorded results."""
from pathlib import Path
import json
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools/reporting/python"))
from reportlab.pdfgen import canvas
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import Paragraph
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.utils import ImageReader

DEST = ROOT / "docs/reports/world-repair-20261130"
review = json.loads((DEST / "report.json").read_text(encoding="utf-8"))
for name, filename in (("Body", "calibri.ttf"), ("Bold", "calibrib.ttf")):
    pdfmetrics.registerFont(TTFont(name, str(Path("C:/Windows/Fonts") / filename)))
pdfmetrics.registerFontFamily("Body", normal="Body", bold="Bold", italic="Body", boldItalic="Bold")
W, H = landscape(A4)
M = 30
ink = colors.HexColor("#243c37")
muted = colors.HexColor("#52665e")
body = ParagraphStyle("body", fontName="Body", fontSize=11, leading=14, textColor=ink)
caption = ParagraphStyle("caption", parent=body, fontSize=9, leading=11, textColor=muted)
pdf = DEST / "WorldGen - World and Simulation Repair.pdf"
c = canvas.Canvas(str(pdf), pagesize=(W, H))
c.setTitle("WorldGen - World and Simulation Repair")

def paragraph(text, x, top, width, style=body):
    p = Paragraph(text, style)
    _, height = p.wrap(width, H)
    p.drawOn(c, x, top - height)
    return height

for number, page in enumerate(review["pages"], 1):
    c.setFillColor(colors.HexColor("#326653"))
    c.rect(0, H - 7, W, 7, fill=1, stroke=0)
    c.setFillColor(ink)
    c.setFont("Bold", 24)
    c.drawString(M, H - 40, page["title"])
    paragraph(page["subtitle"], M, H - 51, W - M * 2, caption)
    photos = page["photos"]
    gap = 14
    cell_width = (W - 2 * M - gap * (len(photos) - 1)) / len(photos)
    image_top, image_height = H - 77, 340
    for i, photo in enumerate(photos):
        source = DEST / "evidence" / photo["file"]
        if not source.is_file():
            raise FileNotFoundError(f"Required native evidence is missing: {source}")
        image = ImageReader(str(source))
        iw, ih = image.getSize()
        scale = min(cell_width / iw, image_height / ih)
        width, height = iw * scale, ih * scale
        left = M + i * (cell_width + gap)
        c.drawImage(image, left + (cell_width - width) / 2, image_top - height,
                    width=width, height=height)
        paragraph(photo["caption"], left, image_top - image_height - 7, cell_width, caption)
    top = 143
    for note in page["notes"]:
        top -= paragraph(note, M, top, W - 2 * M) + 7
    if top < 43:
        raise ValueError(f"Page {number} is too long; shorten its notes")
    paragraph(review["build"] + " · " + review["scope"], M, 29, W - 2 * M - 55, caption)
    c.setFillColor(muted)
    c.setFont("Body", 9)
    c.drawRightString(W - M, 18, f"{number} / {len(review['pages'])}")
    c.showPage()
c.save()
print(pdf)
