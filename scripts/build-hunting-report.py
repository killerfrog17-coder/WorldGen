"""Build the concise hunting handoff from curated native game captures."""
from pathlib import Path
import sys
from html import escape
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'tools/reporting/python'))
from reportlab.pdfgen import canvas
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import Paragraph
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.utils import ImageReader
DEST=ROOT/'docs/reports/hunting-20261127'; EVIDENCE=DEST/'evidence'
for name,file in [('Body','calibri.ttf'),('Bold','calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name,str(Path('C:/Windows/Fonts')/file)))
pdfmetrics.registerFontFamily('Body',normal='Body',bold='Bold',italic='Body',boldItalic='Bold')
W,H=A4; M=34; CW=W-M*2
INK=colors.HexColor('#263c38'); MUTED=colors.HexColor('#596a62')
STYLE=ParagraphStyle('body',fontName='Body',fontSize=10.5,leading=14,textColor=INK)
SMALL=ParagraphStyle('small',parent=STYLE,fontSize=9,leading=12,textColor=MUTED)
c=canvas.Canvas(str(DEST/'WorldGen - Hunting.pdf'),pagesize=A4)
c.setTitle('WorldGen - Hunting')
def para(text,y,small=False):
    p=Paragraph(text,SMALL if small else STYLE);_,height=p.wrap(CW,H);p.drawOn(c,M,y-height);return y-height-11
def page(number,title,subtitle):
    c.setFillColor(colors.HexColor('#326653'));c.rect(0,H-8,W,8,fill=1,stroke=0)
    c.setFont('Bold',9);c.drawString(M,H-33,'WORLDGEN / HUNTING')
    c.setFillColor(INK);c.setFont('Bold',25);c.drawString(M,H-68,title)
    para(subtitle,H-86,True);c.setFont('Body',8);c.setFillColor(MUTED)
    c.drawString(M,25,'Actual native game captures / controlled supplies identified below')
    c.drawRightString(W-M,25,f'{number} / 2')
def photo(name,caption,y,height):
    im=ImageReader(str(EVIDENCE/name));iw,ih=im.getSize();scale=min(CW/iw,height/ih)
    width,h=iw*scale,ih*scale;c.drawImage(im,M+(CW-width)/2,y-h,width,h)
    return para(escape(caption),y-h-7,True)
page(1,'Follow a real trail','A first hunting-vision prototype: actual local evidence, unlocked without a skill tree.')
y=photo('tracks-ordinary.png','Ordinary view of the controlled deer\'s actual accepted walking route.',H-120,190)
y=photo('tracks-vision.png','The same route with hunting vision enabled: footprints and exposed animal pixels become legible.',y-2,215)
y=para('<b>Press H.</b> Highlight nearby implemented hunting clues and visible animals. Aiming at a nearby print identifies its source and approximate freshness. Typing in chat or using menus does not toggle the ability.',y-2)
y=para('<b>Evidence has a source.</b> Ground animals leave directional footprint families along accepted movement. Offscreen local groups retain short, bounded routes; nearby clues derive from those actual routes, not from a guessed destination. Saving preserves identities.',y)
para('<b>The ground matters.</b> Mud, soil, sand, snow, litter, gravel and fragile salt crust differ in legibility. Bare rock leaves no footprint. Age and natural rain, snow and wind weaken clues; direction and freshness remain approximate gameplay information.',y)
c.showPage()
page(2,'Blood leads somewhere','Clues connect to the same actual wounded animal and its persistent corpse.')
y=photo('blood-ordinary.png','Controlled finite wound fixture. Normal runtime movement and bleeding emitted this source-matching trail.',H-120,190)
y=photo('corpse-ordinary.png','The same animal, settled after a finishing blow. Its saved identity, pose and trail survive streaming.',y-2,190)
y=para('<b>Follow and recover.</b> Wounds leave blood along actual movement. Separate individuals cannot merge into one pooled source. Vision also enhances actual spent or attached spears/arrows; picking one up clears its clue treatment. Existing reach and loot rules remain in force.',y-2)
y=para('<b>Cover still works.</b> Animal enhancement uses ordinary forward rendering, depth and opacity. The native opaque-wall comparison showed zero animal enhancement through the wall. No hidden-animal position markers are added.',y)
y=para('<b>Bounded local work.</b> Footprints and blood use reusable batched meshes and small per-frame build budgets. Global history does not track individual footsteps. Native checks are functional, capped-frame-rate runs; isolated travel/turning FPS has not been measured while the PC is shared.',y)
para('<b>Current extent.</b> Simple footprint families, not per-species foot anatomy. Skill progression, advanced coordinated NPC hunting, detailed wound locations and a general investigation system remain later work. Controlled test fixtures are identified above; this is not a claim of an unaided completed player hunt.',y,True)
c.showPage();c.save()
print(DEST/'WorldGen - Hunting.pdf')
