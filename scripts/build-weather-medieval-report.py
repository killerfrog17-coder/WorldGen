"""One final screenshot handoff, using curated accepted native evidence only."""
from pathlib import Path
from html import escape
import io, json, sys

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
from PIL import Image

DEST = ROOT / 'docs/reports/medieval-20261129'
E = DEST / 'evidence'
WE = ROOT / 'docs/reports/weather-seasons-20261129/evidence'
proof = json.loads((E / 'verification.json').read_text(encoding='utf-8-sig'))
weather = json.loads((WE / 'verification.json').read_text(encoding='utf-8-sig'))
if not proof['deliveryReady']:
    raise RuntimeError('The combined playable update has not passed its native/visual delivery checkpoint.')
for name, filename in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, 'C:/Windows/Fonts/' + filename))
pdfmetrics.registerFontFamily('Body', normal='Body', bold='Bold', italic='Body', boldItalic='Bold')
W, H = A4
M = 34
CW = W - 2*M
INK = colors.HexColor('#263b38')
BODY = ParagraphStyle('body', fontName='Body', fontSize=10, leading=13, textColor=INK)
SMALL = ParagraphStyle('small', parent=BODY, fontSize=8.5, leading=11, textColor=colors.HexColor('#596965'))
pdf = DEST / 'WorldGen - Weather and Medieval Foundations.pdf'
c = canvas.Canvas(str(pdf), pagesize=A4)
c.setTitle('WorldGen - Weather and Medieval Foundations')

def para(text, y, small=False, x=M, width=CW):
    p = Paragraph(text, SMALL if small else BODY)
    _, height = p.wrap(width, H)
    if y-height < 39:
        raise ValueError('Report content overflows its page')
    p.drawOn(c, x, y-height)
    return y-height-8

def page(n, title, subtitle):
    c.setFillColor(colors.HexColor('#496f69'))
    c.rect(0, H-8, W, 8, fill=1, stroke=0)
    c.setFont('Bold', 9)
    c.drawString(M, H-32, 'WORLDGEN / WEATHER + MEDIEVAL FOUNDATIONS')
    c.setFillColor(INK)
    c.setFont('Bold', 23)
    c.drawString(M, H-65, title)
    para(subtitle, H-82, True)
    c.setFont('Body', 8)
    c.drawString(M, 24, 'Actual game captures; controlled review conditions identified')
    c.drawRightString(W-M, 24, f'{n} / 6')

def photo(path, caption, y, height, x=M, width=CW):
    # Original native PNGs remain untouched beside the report. Export only
    # the page-sized copy as JPEG rather than embedding huge lossless captures.
    with Image.open(path) as source:
        reduced = source.convert('RGB')
        reduced.thumbnail((round(width*2.5), round(height*2.5)), Image.Resampling.LANCZOS)
        encoded = io.BytesIO()
        reduced.save(encoded, format='JPEG', quality=90, subsampling=0)
    im = ImageReader(encoded)
    iw, ih = im.getSize()
    scale = min(width/iw, height/ih)
    c.drawImage(im, x+(width-iw*scale)/2, y-ih*scale, iw*scale, ih*scale)
    return para(escape(caption), y-ih*scale-5, True, x, width)

def pair(items, y, height):
    column = (CW-12)/2
    return min(photo(path, text, y, height, M+i*(column+12), column)
               for i, (path, text) in enumerate(items))-6

page(1, 'Seasons on the ground', 'Summer, autumn and winter follow local climate and hemisphere.')
y = pair([(WE/'summer.png', 'Summer: full deciduous crowns.'), (WE/'autumn.png', 'Autumn: colour, thinning crowns and wind-driven leaves.')], H-113, 177)
y = pair([(WE/'winter.png', 'Winter: bare deciduous branches and retained conifers.'), (WE/'evergreen-winter.png', 'A separate evergreen forest keeps its foliage.')], y, 177)
y = para('Seasonal foliage uses each tree’s leaf habit. Falling leaves have a small, wind-driven particle budget. Weather systems retain physical dimensions on smaller playable planets, avoiding miniature storms.', y)
y = para('These are controlled seasonal fixtures. They demonstrate appearance and contact; they do not establish natural snow depth or seasonal timing in every biome.', y, True)
para(escape(proof['scopeOverview']), y, True)
c.showPage()

page(2, 'Snow, shelter and wet ground', 'Recent weather leaves persistent local effects, including places the player has not visited.')
y = photo(WE/'footprints.png', 'A real walked trail, using saved footprint records and ordinary weather erosion.', H-113, 220)
y = pair([(WE/'shelter-dry.png', 'Normally completed hide shelter before snowfall.'), (WE/'shelter-snow.png', 'Dry interior floor with deep snow banking outside.')], y, 168)
y = para(escape(weather['snowEvidence']), y)
y = para('Past rain darkens suitable surfaces and leaves inexpensive puddle shading. Retained snowfall accumulates, settles and melts; snow also appears on suitable rocks and vegetation. The model queries bounded weather history rather than updating every patch each day.', y)
para('Limits: no glaciers, avalanches, drifting, wading or snow-clearing mechanics. Footprints are saved surface marks, rather than fully deformed snow geometry.', y, True)
c.showPage()

page(3, 'Clouds, weather and night sky', 'Opaque cloud bodies, seeded stars, aurora, rainbows and desert dust.')
y = pair([(WE/'clouds.png', 'Cloud bodies under a controlled broken-cloud fixture.'), (WE/'dust.png', 'Wind-blown dust at a real desert site.')], H-113, 168)
y = pair([(WE/'aurora.png', 'Seeded aurora viewed toward its active magnetic oval.'), (WE/'rainbow.png', 'Observer-relative rainbow under controlled rain and sun.')], y, 168)
y = para('Cloud sampling and render resolution follow atmosphere quality. Stars have world-specific placement and colour, with galactic dust; aurora depends on location and activity. Rainbows require the correct rain, sunlight and viewing geometry.', y)
y = para('<b>Measured sample:</b> '+escape(weather['performanceSummary']), y, True)
para('Atmosphere settings expose cloud quality, particle budgets, retained surface weather and sky effects. Summer tree images cannot perfectly reconstruct hidden winter branches. Detailed conditions and primary research links accompany the report.', y, True)
c.showPage()

page(4, 'Towns you can enter', 'Deterministic streets, real households and terrain-supported buildings.')
y = photo(E/'town-skyline.png', 'The actual history-generated town after normal terrain and neighbourhood admission.', H-113, 218)
y = pair([(E/'town-window.png', 'Timber framing, plaster and an actual window opening.'), (E/'town-interior.png', 'Accessible interior, room partition and working door.')], y, 176)
y = para(escape(proof['townSummary']), y)
y = para('Major centres coexist with a rural majority. Global history retains regional population; streets, households and local people are generated on demand. Nearby houses and distant instances share their plans and world positions. Historical clearance removes the exact saved tree identities.', y)
para(escape(proof['townPerformance']), y, True)
c.showPage()

page(5, 'Clothes fitted to people', 'Separate garments and carrying equipment, rather than painted skin.')
column = (CW-16)/3
ys = []
for i, (name, caption) in enumerate([('clothes-linen.png', 'Woven tunic and trousers.'), ('clothes-cloak.png', 'Cloak layered over the tunic.'), ('clothes-armour.png', 'Mail, open helmet and shield.')]):
    ys.append(photo(E/name, caption, H-113, 280, M+i*(column+8), column))
y = pair([(E/'clothes-hood.png', 'Fitted hood and neck opening.'), (E/'clothes-pack.png', 'Pack and shoulder straps fitted above the clothing.')], min(ys)-5, 170)
y = para(escape(proof['clothingSummary']), y)
para('Actual player/NPC contact checks verify mail and helmet protection, wear and wounds. Open faces and uncovered limbs remain exposed; packed or broken armour gives no protection. Resistance values are gameplay approximations, not injury predictions.', y, True)
c.showPage()

page(6, 'From fibres to forged iron', 'Finite materials, owned tools and workshops; no free metal outputs.')
y = pair([(E/'bronze-workshop.png', 'Actual copper–tin charge in the player workshop.'), (E/'iron-workshop.png', 'Solid iron reduction and hot working below iron’s melting point.')], H-113, 210)
y = para(escape(proof['metallurgySummary']), y)
y = para(escape(proof['simulationSummary']), y)
y = para('<b>Extent and remaining work:</b> '+escape(proof['scopeLimits']), y, True)
y = para('<b>Delivery:</b> '+escape(proof['deliverySummary']), y, True)
para('Research and exact capture/build conditions are retained beside this report. Historical armour forms: <link href="https://www.metmuseum.org/essays/arms-and-armor-common-misconceptions-and-frequently-asked-questions">The Metropolitan Museum of Art</link>. Weather references include NOAA, WMO and Guerrilla’s published cloud-rendering work.', y, True)
c.showPage()
c.save()
print(pdf)
