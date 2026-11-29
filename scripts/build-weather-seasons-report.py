"""Build the final concise weather handoff from curated, inspected native images."""
from pathlib import Path
from html import escape
import json, sys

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

DEST = ROOT / 'docs/reports/weather-seasons-20261129'
E = DEST / 'evidence'
receipt = json.loads((E / 'verification.json').read_text(encoding='utf-8-sig'))
for name, filename in [('Body', 'calibri.ttf'), ('Bold', 'calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name, 'C:/Windows/Fonts/' + filename))
pdfmetrics.registerFontFamily('Body', normal='Body', bold='Bold', italic='Body', boldItalic='Bold')
W, H = A4
M = 34
CW = W - 2 * M
INK = colors.HexColor('#263b38')
BODY = ParagraphStyle('body', fontName='Body', fontSize=10, leading=13, textColor=INK)
SMALL = ParagraphStyle('small', parent=BODY, fontSize=8.5, leading=11, textColor=colors.HexColor('#596965'))
c = canvas.Canvas(str(DEST / 'WorldGen - Seasons and Weather.pdf'), pagesize=A4)
c.setTitle('WorldGen - Seasons and Weather')

def para(text, y, small=False, x=M, width=CW):
    p = Paragraph(text, SMALL if small else BODY)
    _, height = p.wrap(width, H)
    if y - height < 39:
        raise ValueError('Report content overflows page')
    p.drawOn(c, x, y - height)
    return y - height - 8

def page(n, title, subtitle):
    c.setFillColor(colors.HexColor('#496f69'))
    c.rect(0, H - 8, W, 8, fill=1, stroke=0)
    c.setFont('Bold', 9)
    c.drawString(M, H - 32, 'WORLDGEN / SEASONS + WEATHER')
    c.setFillColor(INK)
    c.setFont('Bold', 24)
    c.drawString(M, H - 65, title)
    para(subtitle, H - 82, True)
    c.setFont('Body', 8)
    c.drawString(M, 24, 'Actual game captures; controlled review conditions identified')
    c.drawRightString(W - M, 24, f'{n} / 4')

def photo(name, caption, y, height, x=M, width=CW):
    im = ImageReader(str(E / name))
    iw, ih = im.getSize()
    scale = min(width / iw, height / ih)
    c.drawImage(im, x + (width - iw * scale) / 2, y - ih * scale, iw * scale, ih * scale)
    return para(escape(caption), y - ih * scale - 5, True, x, width)

page(1, 'A changing landscape', 'A deciduous forest through three seasons, plus a separate evergreen comparison.')
y = H - 113
column = (CW - 12) / 2
for pair in [
    [('summer.png', 'Summer: full deciduous crowns.'), ('autumn.png', 'Autumn: colour, leaf loss and wind-driven falling leaves.')],
    [('winter.png', 'Winter: bare branches, retained conifers and deep snow.'), ('evergreen-winter.png', 'Evergreen forest: foliage stays green under the same forced winter.')]
]:
    left = photo(pair[0][0], pair[0][1], y, 180, M, column)
    right = photo(pair[1][0], pair[1][1], y, 180, M + column + 12, column)
    y = min(left, right) - 8
y = para('Seasons follow local climate and hemisphere. Falling leaves use a small, wind-driven particle budget. Storm patterns use physical distances, keeping larger weather systems plausible on smaller planets.', y)
para('These are process-only visual fixtures, not evidence that every biome naturally receives this snow depth or seasonal timing.', y, True)
c.showPage()

page(2, 'Snow you can walk on', 'Actual player contact and a normally constructed shelter, with terrain left visible.')
y = photo('footprints.png', 'A real walked trail; footsteps use the existing saved evidence system and weather erosion.', H - 113, 220)
column = (CW - 12) / 2
y1 = photo('shelter-dry.png', 'The completed shelter before the snow fixture.', y, 170, M, column)
y2 = photo('shelter-snow.png', 'Bare interior floor; deep snow banks at the entrance.', y, 170, M + column + 12, column)
y = para(escape(receipt['snowEvidence']), min(y1, y2) - 4)
para('Roof-adjacent triangles gain local detail by interpolating existing terrain. This does not rerun height, river, soil or forest generation. Snow sheds from steep faces; submerged ground is excluded.', y)
c.showPage()

page(3, 'Weather at ground level', 'Opaque cloud bodies, rain curtains, retained wetness and wind-blown desert dust.')
y = photo('clouds.png', 'Broken-cloud review above the canopy; cloud quality controls sampling and render resolution.', H - 113, 215)
y = photo('dust.png', 'Blowing dust at a real desert location under a controlled strong-wind fixture.', y, 190)
y = para('Past rain leaves darker wet surfaces and shallow puddle shading on suitable, nearly level ground. Past snowfall can produce metre-scale seasonal packs that melt and settle without maintaining a world-sized daily ledger.', y)
para('<b>Video → Atmosphere:</b> cloud quality; rain/snow/leaf particle budget; retained surface weather; separate aurora/rainbow detail; visibility, glare and adaptation. Review settings are process-only and do not overwrite preferences.', y, True)
c.showPage()

page(4, 'A sky for this world', 'Seeded stars, geographically constrained aurora and observer-relative rainbows.')
y = photo('aurora.png', 'Actual source-seed aurora, viewed toward its active magnetic oval.', H - 113, 170)
y = photo('rainbow.png', 'Controlled rain/sun fixture. The antisolar bow appears in rain ahead of the observer, in front of its cloud.', y, 170)
y = para('<b>Performance:</b> ' + escape(receipt['performanceSummary']), y)
y = para('<b>Current limits:</b> seasonal snow uses a bounded one-year estimate, without glaciers, avalanches or full snow mechanics. Puddles use inexpensive sky/specular shading. Winter impostors infer foliage from existing colour images; hidden branches cannot be recovered from a summer image.', y, True)
y = para('<b>Delivery:</b> ' + escape(receipt['deliverySummary']), y, True)
para('Research: <link href="https://www.nohrsc.noaa.gov/technology/pdf/Snow_Measurements.pdf">NOAA snow measurements</link> · <link href="https://www.spaceweather.gov/phenomena/aurora">NOAA aurora</link> · <link href="https://cloudatlas.wmo.int/en/primary-rainbow.html">WMO rainbows</link> · <link href="https://d3d3g8mu99pzk9.cloudfront.net/AndrewSchneider/Nubis-Authoring-Realtime-Volumetric-Cloudscapes-with-the-Decima-Engine-Final.pdf">Guerrilla cloud rendering</link>. Detailed sources and review conditions accompany this PDF.', y, True)
c.showPage()
c.save()
print(DEST / 'WorldGen - Seasons and Weather.pdf')
