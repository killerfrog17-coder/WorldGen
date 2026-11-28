"""Concise map handoff using original native captures and recorded query results."""
from pathlib import Path
import json
import sys
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools/reporting/python'))
from reportlab.pdfgen import canvas
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import Paragraph
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.utils import ImageReader

DEST = ROOT / 'docs/reports/settlement-map-20261128'
EVIDENCE = DEST / 'evidence'
data = json.loads((EVIDENCE / 'projection.json').read_text(encoding='utf-8'))
for name, file in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, str(Path('C:/Windows/Fonts') / file)))
pdfmetrics.registerFontFamily('Body', normal='Body', bold='Bold', italic='Body', boldItalic='Bold')
W, H = landscape(A4)
M = 32
c = canvas.Canvas(str(DEST / 'WorldGen - Settlements and Era Map.pdf'), pagesize=(W, H))
c.setTitle('WorldGen - Settlements and Era Map')
ink = colors.HexColor('#233c36')
style = ParagraphStyle('body', fontName='Body', fontSize=10, leading=13, textColor=ink)

def page(number, title, subtitle, photo, text):
    c.setFillColor(colors.HexColor('#326653'))
    c.rect(0, H - 7, W, 7, fill=1, stroke=0)
    c.setFillColor(ink)
    c.setFont('Bold', 23)
    c.drawString(M, H - 39, title)
    c.setFont('Body', 10)
    c.drawString(M, H - 58, subtitle)
    image = ImageReader(str(EVIDENCE / photo))
    iw, ih = image.getSize()
    scale = min((W - M * 2) / iw, 390 / ih)
    width, height = iw * scale, ih * scale
    c.drawImage(image, (W - width) / 2, H - 74 - height, width, height)
    p = Paragraph(text, style)
    _, ph = p.wrap(W - M * 2, 80)
    p.drawOn(c, M, 111 - ph)
    c.setFont('Body', 8)
    c.drawString(M, 20, 'Original native game captures. Functional map review capped at 60 FPS; no isolated FPS claim.')
    c.drawRightString(W - M, 20, f'{number} / 2')
    c.showPage()

page(1, 'Permanent settlements on the world map',
     f'Example: Year {data["year"]:,} / {data["settlements"]:,} villages / {data["overview"]:,} settled districts',
     '01-settlement-overview.png',
     '<b>Main settlements</b> shows a real largest village in each settled district. '
     'Press <b>C</b> to cycle marker filters; choose <b>All settlements</b> and zoom in for smaller villages. '
     'Civilizations uses darker grey for Neolithic and Copper Age communities. '
     'The era heading now follows regional development rather than remaining Paleolithic.')
page(2, 'Inspect the village you will encounter',
     'The map and local world use the same procedural village identity and home anchor.',
     '02-village-details.png',
     'Select a village dot to see its name, population, culture, language and local lifeway. '
     'Selection retains that home position for entering play. Markers remain visible while paused. '
     '<br/>This example comes from normal regional history, with no injected villages. '
     'The map projects settlements on demand without adding a global simulation of individual villages or NPCs.')
c.save()
print(DEST / 'WorldGen - Settlements and Era Map.pdf')
