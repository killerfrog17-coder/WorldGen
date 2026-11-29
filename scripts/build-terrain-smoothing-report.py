from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools/reporting/python'))
from reportlab.pdfgen import canvas
from reportlab.lib.pagesizes import A4
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.utils import ImageReader

DEST = ROOT / 'docs/reports/terrain-smoothing-20261129'
DATA = DEST / 'evidence'
for name, file in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, str(Path('C:/Windows/Fonts') / file)))
W, H = A4
M = 34
c = canvas.Canvas(str(DEST / 'WorldGen - Terrain slope reconstruction.pdf'), pagesize=A4)
c.setTitle('WorldGen - Terrain slope reconstruction')

def line(value, y, bold=False, size=10):
    c.setFillColorRGB(.13, .23, .21)
    c.setFont('Bold' if bold else 'Body', size)
    c.drawString(M, y, value)

line('Terrain: rounding the source surface', H-42, True, 20)
line('29 November 2026 | Same terrain mesh resolution and rendering policy', H-62)
c.drawImage(ImageReader(str(DATA / 'hill-near.png')), M, 451, W-2*M, 310,
            preserveAspectRatio=True, anchor='c')
line('Actual game capture: ordinary hill, near ground level', 436, True)
line('Existing 200k-cell planet; different location from the reported screenshot.', 420, size=9)
c.drawImage(ImageReader(str(DATA / 'hill-above.png')), M, 190, W-2*M, 217,
            preserveAspectRatio=True, anchor='c')
line('The broad triangular base is reconstructed before rivers and other landforms.', 174)
line('Fine relief stays. This changes the actual height field, not just its lighting.', 158)
line('Six sampled meshes retain exactly their original vertex counts.', 142)
line('Shared-PC mesh timings were comparable; isolated gameplay FPS is unverified.', 126, size=9)
line('Validation limits', 99, True)
line('Existing river-flow and mixed-LOD seam checks still fail in both old and new builds.', 83, size=9)
line('Exact failures and build identity are retained in progress.json; no assertions were waived.', 68, size=9)
line('These captures demonstrate one hillside, not a claim that every terrain issue is resolved.', 44, size=9)
c.save()
print(DEST / 'WorldGen - Terrain slope reconstruction.pdf')
