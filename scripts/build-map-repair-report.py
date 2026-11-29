from pathlib import Path
import json
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools/reporting/python'))
from reportlab.pdfgen import canvas
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.utils import ImageReader
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont

DEST = ROOT / 'docs/reports/map-repair-20261129'
DATA = DEST / 'evidence'
DEST.mkdir(parents=True, exist_ok=True)
for name, file in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, str(Path('C:/Windows/Fonts') / file)))
W, H = A4
M = 34
CW = W - 2*M
c = canvas.Canvas(str(DEST / 'WorldGen - Map and terrain comparison.pdf'), pagesize=A4)
c.setTitle('WorldGen - Map and terrain comparison')

def text(value, x, y, size=10, bold=False):
    c.setFillColor(colors.HexColor('#223c37'))
    c.setFont('Bold' if bold else 'Body', size)
    c.drawString(x, y, value)

def photo(name, x, y, width, height):
    c.drawImage(ImageReader(str(DATA / name)), x, y, width, height,
                preserveAspectRatio=True, anchor='c', mask='auto')

text('World map: playable comparison', M, H-42, 20, True)
text('29 November 2026  |  First practical pass; terrain generator retained', M, H-62, 10)
photo('coast.png', M, H-280, CW/2-5, 190)
photo('zoom-out.png', M+CW/2+5, H-280, CW/2-5, 190)
text('Same coast', M, H-294, 10, True)
text('One step out: brief edge mismatch remains', M+CW/2+5, H-294, 10, True)
receipt = (DATA / 'navigation-receipt.txt').read_text(encoding='utf-8-sig')
lines = [line.strip() for line in receipt.splitlines() if line.strip()]
text('Direct tile lookup replaces the per-pixel search through up to 64 tiles.', M, H-322)
text('Terrain/soil precision is separated; rivers use the shared planned curves.', M, H-338)
for i, line in enumerate(lines):
    # Keep measurements verbatim in the adjacent evidence file; this panel is brief.
    if line.startswith('Hidden actual-map render'):
        stats = line.split(': ', 1)[1].split('. Excludes', 1)[0]
        text('Map draw + readback during pan: '+stats, M, H-362, 9)
text('Hidden functional capture; excludes IMGUI labels and is not whole-game FPS.', M, H-378, 9)
photo('mountain-above.png', M, 145, CW, 250)
text('Current playable river valley: terrain work still needed', M, 130, 11, True)
text('Clear weather and noon are controlled for this visual review.', M, 113, 9)
notes = json.loads((DEST / 'progress.json').read_text(encoding='utf-8-sig'))
for i, line in enumerate(notes.get('terrain_observations', [])[:3]):
    text(line, M, 90-i*15, 9)
c.showPage()

text('Villages: actual placement, not moved icons', M, H-42, 19, True)
text('Diagnostic projection of the most populated settled district', M, H-62)
layout = json.loads((DATA / 'village-layout.json').read_text(encoding='utf-8-sig'))
points = layout['points']
edge_points = [p for edge in layout['edges'] for p in edge]
xs = [p[0] for p in edge_points]
ys = [p[1] for p in edge_points]
left, right, bottom, top = min(xs), max(xs), min(ys), max(ys)
scale = min(CW/(right-left), 420/(top-bottom))
ox = M + (CW-(right-left)*scale)/2
oy = 310 + (420-(top-bottom)*scale)/2
def point(p):
    return ox+(p[0]-left)*scale, oy+(p[1]-bottom)*scale
c.setStrokeColor(colors.HexColor('#cbd4cf'))
c.setLineWidth(.35)
for a, b in layout['edges']:
    c.line(*point(a), *point(b))
c.setFillColor(colors.HexColor('#244d40'))
for p in points:
    x, y = point(p)
    c.circle(x, y, 1.15, fill=1, stroke=0)
text(f'{len(points):,} actual home positions; thin lines are coarse cell borders.', M, 288, 10)
text('This is a data diagram, not a screenshot of the map UI.', M, 271, 9)
text('Homes sample full cell polygons rather than cell centres or small spirals.', M, 237)
text('Stable identities and regional population totals are preserved.', M, 220)
text('Temporary spacing buckets do not create a global per-village simulation.', M, 203)
text('Map labels use short place names, with bounded overlap checks.', M, 186)
photo('mountain-near.png', M, 34, CW, 135)
c.save()
print(DEST / 'WorldGen - Map and terrain comparison.pdf')
