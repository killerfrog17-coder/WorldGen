"""Build the concise cave handoff from curated native game captures."""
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
DEST=ROOT/'docs/reports/caves-20261127'; EVIDENCE=DEST/'evidence'
for name,file in [('Body','calibri.ttf'),('Bold','calibrib.ttf')]:
    pdfmetrics.registerFont(TTFont(name,str(Path('C:/Windows/Fonts')/file)))
pdfmetrics.registerFontFamily('Body',normal='Body',bold='Bold',italic='Body',boldItalic='Bold')
W,H=A4; M=34; CW=W-M*2
INK=colors.HexColor('#263c38'); MUTED=colors.HexColor('#596a62')
STYLE=ParagraphStyle('body',fontName='Body',fontSize=10.5,leading=14,textColor=INK)
SMALL=ParagraphStyle('small',parent=STYLE,fontSize=9,leading=12,textColor=MUTED)
c=canvas.Canvas(str(DEST/'WorldGen - Caves.pdf'),pagesize=A4)
c.setTitle('WorldGen - Natural Caves')
def para(text,y,small=False):
    p=Paragraph(text,SMALL if small else STYLE);_,height=p.wrap(CW,H);p.drawOn(c,M,y-height);return y-height-11
def page(number,title,subtitle):
    c.setFillColor(colors.HexColor('#326653'));c.rect(0,H-8,W,8,fill=1,stroke=0)
    c.setFont('Bold',9);c.drawString(M,H-33,'WORLDGEN / CAVES')
    c.setFillColor(INK);c.setFont('Bold',25);c.drawString(M,H-68,title)
    para(subtitle,H-86,True);c.setFont('Body',8);c.setFillColor(MUTED)
    c.drawString(M,25,'Actual native game captures / controlled supplies identified below')
    c.drawRightString(W-M,25,f'{number} / 2')
def photo(name,caption,y,height):
    im=ImageReader(str(EVIDENCE/name));iw,ih=im.getSize();scale=min(CW/iw,height/ih)
    width,h=iw*scale,ih*scale;c.drawImage(im,M+(CW-width)/2,y-h,width,h)
    return para(escape(caption),y-h-7,True)
page(1,'Beyond the surface','Sparse natural limestone systems, generated locally where geology and terrain permit.')
y=photo('cave-mouth.png','Naturally admitted entrance in the existing landscape. This location was found by the bounded geological survey, not forced into the terrain.',H-120,290)
y=para('<b>Geology and drainage.</b> Caves require suitable limestone, an exposed hillside entrance, enough cover above the passage and a floor above the local drainage estimate. Flat ground, granite and submerged routes are rejected.',y-3)
y=para('<b>Continuous space.</b> Connected passages widen into a modest chamber. The rock shell, entrance opening, collision and floor support become available together. Ordinary walking enters and leaves the cave without a loading screen.',y)
y=para('<b>Local work.</b> Nearby deterministic descriptors generate a few bounded mesh sections. The world history does not simulate cave formation or generate underground geometry across the whole planet.',y)
para('<b>Current extent.</b> This first pass provides dry limestone passages. Lava tubes, sea caves, flooded routes, branching networks and enormous natural caverns remain future content. Section-based geometry and true underground positions provide a foundation for larger modified spaces.',y)
c.showPage()
page(2,'Bring a light','Underground equipment and camp objects occupy their own floor rather than the surface above.')
y=photo('cave-torch.png','Actual held torch illuminates the passage; deep rock loses sunlight and sky ambient.',H-120,215)
y=photo('cave-camp.png','Controlled finite grass and kindling were consumed by ordinary bedding/hearth placement. The hearth was lit from the carried torch.',y-1,190)
y=para('<b>Camp and belongings.</b> Place loose bedding and a hearth where the chamber has enough floor space and roof clearance. Dropped items remain on the cave floor and can be recovered. Surface NPCs cannot collect belongings through the roof.',y-2)
y=para('<b>Persistence.</b> Current saves retain cave identity, absolute player height, carried equipment and the distinct elevations of bedding, fires and loose goods. Fresh-scene restoration rebuilds the cave before releasing movement.',y)
para('<b>Finding one.</b> Explore suitable limestone terrain, or use <b>/landmark cave</b> for a bounded natural-site search. Functional native checks use a capped frame rate; isolated travel/turning FPS remains unmeasured while the PC is shared.',y,True)
c.showPage();c.save()
print(DEST/'WorldGen - Caves.pdf')
