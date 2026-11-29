from pathlib import Path
import sys
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools/reporting/python'))
from reportlab.pdfgen import canvas
from reportlab.lib.pagesizes import A4
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.utils import ImageReader

DEST = ROOT / 'docs/reports/surface-coherence-20261129'
DATA = DEST / 'evidence'
for name, file in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, str(Path('C:/Windows/Fonts') / file)))
W, H = A4
M = 34
c = canvas.Canvas(str(DEST / 'WorldGen - Ground surface continuity.pdf'), pagesize=A4)
c.setTitle('WorldGen - Ground surface continuity')
def line(value, y, bold=False, size=10):
    c.setFillColorRGB(.13, .23, .21)
    c.setFont('Bold' if bold else 'Body', size)
    c.drawString(M, y, value)

line('Ground surface: continuity pass', H-42, True, 20)
line('29 November 2026 | Same world, camera, terrain quality and controlled daylight', H-62, size=9)
c.drawImage(ImageReader(str(DATA / 'before-above.png')), M, H-380, W-2*M, 300,
            preserveAspectRatio=True, anchor='c')
line('Before: LOD-dependent lighting and vegetation/soil patches', H-396, True)
c.drawImage(ImageReader(str(DATA / 'after-above.png')), M, H-704, W-2*M, 280,
            preserveAspectRatio=True, anchor='c')
line('After: shared source slopes and one material-sampling rule', H-720, True)
line('The same 225 hillside points now retain matching normals, colour and plant weights', 91, size=9)
line('at three mesh resolutions; their ground heights are unchanged.', 77, size=9)
line('The grass-mat layer adds no blades or texture fetches; plant-density noise is subtler.', 58, size=9)
line('Shared-PC functional captures; isolated gameplay FPS remains unverified.', 43, size=9)
c.save()
print(DEST / 'WorldGen - Ground surface continuity.pdf')
