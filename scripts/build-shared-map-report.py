"""Concise handoff from original native map captures and recorded timings."""
from pathlib import Path
import re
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

DEST = ROOT / 'docs/reports/shared-map-20261128'
EVIDENCE = DEST / 'evidence'
receipt = (EVIDENCE / 'receipt.txt').read_text(encoding='utf-8')
opening = re.search(r'Open-to-rendered-base: ([\d.]+) ms', receipt).group(1)
for name, file in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, str(Path('C:/Windows/Fonts') / file)))
pdfmetrics.registerFontFamily('Body', normal='Body', bold='Bold', italic='Body', boldItalic='Bold')
W, H = landscape(A4)
M = 30
pdf = DEST / 'WorldGen - Shared World Map.pdf'
c = canvas.Canvas(str(pdf), pagesize=(W, H))
c.setTitle('WorldGen - Shared World Map')
ink = colors.HexColor('#233c36')
style = ParagraphStyle('body', fontName='Body', fontSize=10.5, leading=14, textColor=ink)

def page(number, title, subtitle, photo, text):
    c.setFillColor(colors.HexColor('#326653'))
    c.rect(0, H - 7, W, 7, fill=1, stroke=0)
    c.setFillColor(ink)
    c.setFont('Bold', 23)
    c.drawString(M, H - 39, title)
    c.setFont('Body', 10)
    c.drawString(M, H - 57, subtitle)
    image = ImageReader(str(EVIDENCE / photo))
    iw, ih = image.getSize()
    scale = min((W - M * 2) / iw, 365 / ih)
    width, height = iw * scale, ih * scale
    c.drawImage(image, (W - width) / 2, H - 70 - height, width, height)
    p = Paragraph(text, style)
    _, ph = p.wrap(W - M * 2, 100)
    p.drawOn(c, M, 131 - ph)
    c.setFont('Body', 8)
    c.drawString(M, 20, 'Original native game captures. Functional review capped at 60 FPS on a shared PC; no isolated FPS claim.')
    c.drawRightString(W - M, 20, f'{number} / 3')
    c.showPage()

page(1, 'One map in simulation and play',
     f'Resident gameplay map rendered in {opening} ms in the recorded opening check.',
     '03-gameplay-satellite.png',
     'Press <b>M</b> in play for the retained world map. Drag to pan, scroll to zoom, and use '
     '<b>Player</b> to return to your location. Both views share the same rendering scene, base layers '
     'and regional history. Gameplay omits simulation controls and entity popups. '
     'The existing map stays visible while missing geographic detail is prepared.')
page(2, 'Detail belongs to a place',
     'Canonical terrain height, water outlines and river curves; fixed geographic addresses.',
     '04b-terrain-detail.png',
     'Small camera moves reuse completed tiles instead of rebuilding a screen-sized image. '
     'Neighbouring tiles agree at their shared edge. Zooming requests only missing levels; '
     'closing and reopening retains GPU detail. A compressed <b>32 MiB disk cache</b> reuses '
     'terrain samples across sessions. Uncached close-up areas still refine in the background, with the existing map visible. '
     'Scalar maps retain ocean values and draw fine water boundaries over their cell palettes.')
page(3, 'History is available in the world',
     'Technology, cultures, languages and other historical overlays use the simulation data.',
     '06-gameplay-technology.png',
     'The <b>Societies</b> menu selects the historical layer and its opacity. '
     '<b>C</b> cycles settlement markers; <b>R</b> toggles rivers. '
     'Generated villages retain the same identities and home positions used in local play. '
     'No global simulation of individual villages or people was added. '
     'Close with <b>M</b> or <b>Esc</b>; creative and spectator modes also retain map teleport.')
c.save()
print(pdf)
