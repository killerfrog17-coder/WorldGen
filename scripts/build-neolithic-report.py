"""Render the Neolithic/Copper handoff from curated native captures and receipts."""
from pathlib import Path
from html import escape
import sys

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

DEST = ROOT / 'docs/reports/neolithic-20261128'
EVIDENCE = DEST / 'evidence'
DEST.mkdir(parents=True, exist_ok=True)
for name, file in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, str(Path('C:/Windows/Fonts') / file)))
pdfmetrics.registerFontFamily('Body', normal='Body', bold='Bold', italic='Body', boldItalic='Bold')
W, H = A4
M = 34
CW = W - 2 * M
INK = colors.HexColor('#273c36')
MUTED = colors.HexColor('#596a62')
BODY = ParagraphStyle('body', fontName='Body', fontSize=10.5, leading=14, textColor=INK)
SMALL = ParagraphStyle('small', parent=BODY, fontSize=9, leading=12, textColor=MUTED)
c = canvas.Canvas(str(DEST / 'WorldGen - Neolithic and Copper.pdf'), pagesize=A4)
c.setTitle('WorldGen - Neolithic and Copper')

def para(text, y, small=False):
    p = Paragraph(text, SMALL if small else BODY)
    _, h = p.wrap(CW, H)
    p.drawOn(c, M, y-h)
    return y-h-10

def page(n, title, subtitle):
    c.setFillColor(colors.HexColor('#426a51'))
    c.rect(0, H-8, W, 8, fill=1, stroke=0)
    c.setFont('Bold', 9)
    c.drawString(M, H-33, 'WORLDGEN / NEOLITHIC + COPPER')
    c.setFillColor(INK)
    c.setFont('Bold', 25)
    c.drawString(M, H-68, title)
    para(subtitle, H-86, True)
    c.setFont('Body', 8)
    c.setFillColor(MUTED)
    c.drawString(M, 25, 'Actual native game captures / controlled conditions identified')
    c.drawRightString(W-M, 25, f'{n} / 4')

def photo(name, caption, y, height):
    im = ImageReader(str(EVIDENCE / name))
    iw, ih = im.getSize()
    scale = min(CW/iw, height/ih)
    width, h = iw*scale, ih*scale
    c.drawImage(im, M+(CW-width)/2, y-h, width, h)
    return para(escape(caption), y-h-6, True)

page(1, 'Communities take root', 'Regional history supplies the way of life; local homes and people are generated when encountered.')
y = photo('village.png', 'An actual history-generated settled community, not a hand-placed showcase village.', H-119, 208)
y = photo('house.png', 'Player-built mudbrick house with a supported earth roof, real hatch and usable ladders.', y, 190)
y = para('<b>Different paths develop together.</b> Cultivation, stock keeping, construction and copper methods spread at different rates. A 200,000-year history check retained Middle Paleolithic, Epipaleolithic, Mesolithic, Neolithic and Copper communities in the same world.', y)
y = para('<b>Build on the existing polygon system.</b> Free-drawn homes share construction parts with generated dwellings. Wall material is separate from roof covering: wattle, daub, air-dried mudbrick or stone. Flat earth roofs use beams and joists; roof-entry houses keep a ground door for current NPC navigation.', y)
para('<b>Scale stays regional.</b> History does not simulate every village or household. Settlement locations, households and supplies are generated deterministically on demand, then retain actual local changes when visited. This is a village-era update, not a Bronze Age city/state system.', y, True)
c.showPage()

page(2, 'From seed to supper', 'Sowing, seasonal growth, harvesting and preparation use real, finite materials.')
y = photo('field.png', 'A naturally admitted larger field uses shared prepared crop patches rather than individual stem objects.', H-119, 213)
y = photo('grain-food.png', 'The tested harvest was threshed, ground, mixed with water and cooked on an actual fueled fire.', y, 180)
y = para('<b>The playable chain.</b> Collect viable cereal seed; choose suitable soil and a sowing season; lay out a field; sow with a digging tool. Tend and harvest heads and straw, thresh/winnow clean grain, grind with a quern and hammerstone, then prepare food. Meal cannot be replanted.', y)
y = para('<b>Households have supplies.</b> Settled cultivators receive finite initial seed, grain heads and querns. Initial fields consume that seed. Farmers move small seed parcels, retain field preparation across interruptions, and use actual possessions for sowing, harvesting and processing. Reserved seed is excluded from ordinary eating.', y)
para('<b>Test conditions.</b> The crop demonstration fixes dry weather at 22°C and explicitly advances sowing, maturity and drying clocks. It verifies the action chain and material accounting, not survival through an uncontrolled natural growing season. Crop meshes have bounded scene budgets. NPC replanting reuses established fields; opening entirely new woodland farms with a work crew remains later work.', y, True)
c.showPage()

page(3, 'Stock has to be cared for', 'Physical animals nearby; finite saved herd stock when offscreen.')
y = photo('managed-goats.png', 'Two actual acquired goats in the constructed pen, fed and watered through ordinary interaction.', H-119, 210)
y = photo('house-interior.png', 'A usable permanent dwelling interior, with construction and household ownership retained.', y, 180)
y = para('<b>Capture, contain, feed and breed.</b> Close a real pen around eligible stock. Empty-hand <b>E</b> acquires an enclosed animal; held fodder or a filled vessel supplies care. <b>Shift+E</b> starts an eligible pregnancy. Birth is delayed; hunger, thirst, age and carrying capacity still matter.', y)
y = para('<b>Slaughter is an actual action.</b> A held cutting tool starts timed work on the selected animal. It dies through the normal health and corpse path, leaves its own meat/hide/bone contents and is removed from the herd once. Streaming restores the same surviving identities.', y)
para('<b>Local limits.</b> Initial NPC herds require the relevant practice, suitable native taxa and a valid pen site. Not every village has livestock. Nearby NPC care uses actual gathering and water vessels; offscreen care is limited by labor, pasture and water. Advanced herding travel, milk, wool and livestock genetics are later work.', y, True)
c.showPage()

page(4, 'Stone tools meet copper', 'Native copper is a different workflow from extracting metal from ore.')
y = photo('workshop.png', 'Actual charcoal charge and refractory equipment in the tested workshop; no ready furnace was supplied.', H-119, 205)
y = photo('copper-axe.png', 'A recovered casting finished and hafted into a functional copper axe using a real handle and binding.', y, 180)
y = para('<b>Start small or smelt.</b> Cold-hammer native copper into an awl and anneal it at a fire. Ore must be crushed, reduced with charcoal and sustained air, then poured into a prepared matching mold. Ordinary campfire heat cannot simply melt copper.', y)
y = para('<b>Build the process.</b> Prepare and fire tempered-clay crucibles and air nozzles; peck an axe or awl cavity in suitable stone; line the hearth. Covered wood produces finite charcoal after heating and cooling. Install actual equipment, charge it, ignite, blow and pour, then wait before recovering hot metal.', y)
y = para('<b>Use E at the fire.</b> Scroll to the workshop action or use its detailed interaction menu. Installed gear belongs to the hearth, casting recovery empties the mold, and the copper ledger accounts for remaining ore, products and oxidation losses. Current-version disk saves retain structures, stock and process state.', y)
para('<b>Verification limits.</b> Native reviews are capped functional runs with controlled fixtures and time skips, not isolated FPS measurements. Bronze and later urban industries are outside this update. Source references and exact native receipts accompany this report.', y, True)
c.showPage()
c.save()
print(DEST / 'WorldGen - Neolithic and Copper.pdf')
