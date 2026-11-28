"""Create the final concise Mesolithic handoff from curated native captures."""
from pathlib import Path
import sys
from html import escape

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools/reporting/python'))
from reportlab.pdfgen import canvas
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import Paragraph
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.utils import ImageReader

DEST = ROOT / 'docs/reports/mesolithic-20261127'
EVIDENCE = DEST / 'evidence'
OUT = DEST / 'WorldGen - Mesolithic Update.pdf'
for name, file in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, str(Path('C:/Windows/Fonts') / file)))
pdfmetrics.registerFontFamily('Body', normal='Body', bold='Bold', italic='Body', boldItalic='Bold')
W, H = A4
M, GAP = 34, 14
CW = W - M * 2
COL = (CW - GAP) / 2
INK = colors.HexColor('#223a32')
MUTED = colors.HexColor('#52665f')
GREEN = colors.HexColor('#2d6550')
STYLE = ParagraphStyle('body', fontName='Body', fontSize=10.6, leading=14, textColor=INK)
SMALL = ParagraphStyle('small', parent=STYLE, fontSize=9, leading=11.8, textColor=MUTED)
c = canvas.Canvas(str(OUT), pagesize=A4)
c.setTitle('WorldGen — Mesolithic Update')

def para(text, x, top, width=CW, small=False):
    p = Paragraph(text, SMALL if small else STYLE)
    _, height = p.wrap(width, H)
    p.drawOn(c, x, top - height)
    return top - height - 10

def page(number, title, subtitle):
    c.setFillColor(GREEN)
    c.rect(0, H - 8, W, 8, stroke=0, fill=1)
    c.setFont('Bold', 9)
    c.drawString(M, H - 33, 'WORLDGEN  /  MESOLITHIC')
    c.setFillColor(INK)
    c.setFont('Bold', 25)
    c.drawString(M, H - 68, title)
    para(subtitle, M, H - 85, small=True)
    c.setFont('Body', 8)
    c.setFillColor(MUTED)
    c.drawString(M, 25, 'Native game captures · controlled fixtures identified in captions')
    c.drawRightString(W - M, 25, f'{number} / 4')

def photo(name, caption, x, top, width=CW, height=260):
    image = ImageReader(str(EVIDENCE / name))
    iw, ih = image.getSize()
    scale = min(width / iw, height / ih)
    rw, rh = iw * scale, ih * scale
    c.drawImage(image, x + (width - rw) / 2, top - rh, rw, rh)
    return para(escape(caption), x, top - rh - 7, width, small=True)

page(1, 'Different ways of living',
     'Regional history supplies the traditions; local households and camps are generated deterministically.')
y = photo('houses-overview.png',
          'A generated settlement alongside four controlled player-construction trials. The trial houses use creative materials.', M, H - 119, height=310)
y = para('<b>Five additional regional practices.</b> Microlith composite tools, fish weirs, dugout canoes, durable timber dwellings and wild-plant tending spread through the existing knowledge/adoption system. They depend on local materials and opportunities.', M, y - 5)
y = para('<b>Permanent villages are conditional.</b> Reliable aquatic or plant foods, storage, security, shelter and climate affect whether a band can maintain a longer-lived base. Mobile and seasonal camps continue to coexist.', M, y)
y = para('<b>A gradual transition.</b> Development labels describe combinations of routinely used practices. There is no single global date at which everyone changes technology or builds a village.', M, y)
para('<b>World-scale cost stays regional.</b> The history does not simulate every household. Local people, buildings and their relationships remain deterministic details, with saved changes where play has affected them.', M, y)
c.showPage()

page(2, 'Build beyond rectangles', 'NPC plans and player construction use the same material-backed components and fitted ground rules.')
top = H - 119
photo('stone-footing-house.png', 'Low stone footings added to the same house plan.', M, top, COL, 172)
photo('SunkenHouse-inside.png', 'Sunken dwelling: prepared floor, roof and structural frame.', M + COL + GAP, top, COL, 172)
top -= 213
photo('FreeformHouse-outside.png', 'A drawn concave outline; the empty notch remains usable.', M, top, COL, 172)
y = photo('donor-hide-house.png', 'Hide walls and roof retain the supplied animal coat.', M + COL + GAP, top, COL, 172)
y = para('<b>Player controls.</b> Open construction with <b>B</b>. For a drawn house, click the outside corners; the first edge is the doorway. Press <b>Enter</b> or close the outline to finish, <b>RMB</b> to undo, and <b>Esc</b> to cancel.', M, y - 7)
y = para('<b>Real work and inputs.</b> Posts, bindings, walls, roofing, floor mats and earth preparation are separate stages. Optional low stone footings reuse the same house rather than a separate stone-hut blueprint. Supply actual materials; an outline does not grant free timber or hides.', M, y)
para('<b>Covering follows the material.</b> Reed/vegetation, bark and supplied hides share the structure. The new thatch albedo was image-generated; original animal coats remain the source for hides. Matching hide panels are combined into one draw per appearance.', M, y)
c.showPage()

page(3, 'Plants and companions', 'Small-scale tending and practical dogs, without a domesticated farming or advanced hunting system.')
y = photo('wild-plant-natural-stand.png', 'A newly established stand from an actual naturally occurring edible plant. No pre-grown crop was inserted.', M, H - 119, height=175)
y = para('<b>Establish a wild stand.</b> Gather viable whole roots or seed-bearing berries, hold a usable digging stick, aim at suitable soil and use the food’s context action. Planting consumes a real portion. Growth, seasonal harvest, tending, water and neglect operate on the saved stand.', M, y)
y = photo('dog-companion.png', 'Controlled socialized settlement-dog fixture, using the normal animal admission and companion systems.', M, y - 2, height=175)
y = para('<b>Earn a companion.</b> Offer actual suitable food. Trust develops over repeated feeding; the dog can then follow or stay and warn of nearby threats. Ownership, appearance and orders survive saving and re-admission.', M, y)
para('<b>Tools.</b> Retouch backed microliths and secure them into composite points or cutting tools. Recipes consume bladelets and bindings or prepared adhesive, retaining material provenance and condition.', M, y)
c.showPage()

page(4, 'Working along the water', 'Canoes and fishing installations use existing physics, materials and local animals.')
y = photo('dugout-canoe.png', 'Canoe carved from an actual mature local timber source, then launched from the bank.', M, H - 119, height=195)
y = para('<b>Dugout workflow.</b> Fell a suitable tree, work the substantial log into a hollow hull, and move the completed canoe from a clear gentle bank into suitable water. Boarding and paddling use the existing watercraft system; carving removes wood mass.', M, y)
y = photo('fish-weir.png', 'Shallow freshwater weir. It intercepts existing fish that enter its pocket.', M, y, height=195)
y = para('<b>A physical catch.</b> Driven stakes, guides and bindings create the weir. It holds a real local fish; retrieving a catch does not manufacture food on a timer.', M, y)
y = para('<b>Validation.</b> Native construction, planting, companion, canoe and weir workflows passed their relevant checks, including current saves. These captures were paced at 60 FPS for functional review; isolated frame-time measurement is deferred until the PC is idle.', M, y, small=True)
y = para('<b>Scope.</b> Established domesticated agriculture, herding, true cities and advanced companion hunting remain later updates. Current-version saving is supported; old worlds with the earlier technology schema may require regeneration.', M, y, small=True)
para('Research: <link href="https://www.york.ac.uk/news-and-events/news/2010/research/earliest-house/">Star Carr</link> · <link href="https://eprints.whiterose.ac.uk/id/eprint/1195/1/waddington_bailey_et_al_AA0032_0.pdf">Howick</link> · <link href="https://en.natmus.dk/historical-knowledge/denmark/prehistoric-period-until-1050-ad/the-mesolithic-period/">National Museum of Denmark</link>. Full sources, generation prompt and validation limitations accompany this PDF.', M, y, small=True)
c.save()
print(OUT)
