"""One-page visual handoff from the actual browser checks; no generated artwork."""
from pathlib import Path
import json, shutil, sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/reporting/python'))
from reportlab.pdfgen import canvas
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib.colors import HexColor
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import Paragraph

raw=ROOT/'artifacts/city-history-demo'
out=ROOT/'docs/reports/city-history-prototype-20261127'
evidence=out/'evidence';evidence.mkdir(parents=True,exist_ok=True)
results=json.loads((raw/'browser-results.json').read_text())
assert results['passed'] and not results['errors']
for name in ['city.png','fire.png','rebuilding.png','abandoned.png','ruins.png','inspector.png','browser-results.json']:
    shutil.copyfile(raw/name,evidence/name)
pdf=out/'WorldGen - A City Through Time.pdf'
c=canvas.Canvas(str(pdf),pagesize=landscape(A4));w,h=landscape(A4)
c.setTitle('WorldGen - A City Through Time')
c.setFillColor(HexColor('#153a30'));c.rect(0,h-80,w,80,fill=1,stroke=0)
c.setFillColor(HexColor('#f6f6e9'));c.setFont('Helvetica-Bold',23);c.drawString(26,h-35,'A city through time')
c.setFont('Helvetica',10);c.drawString(26,h-57,'Standalone map prototype | permanent parcels, direct date queries, sparse exceptional events')
gap=12;tile=(w-52-2*gap)/3;image_height=tile*970/1155;y=h-100-image_height
for i,(file,label) in enumerate([('city.png','Year 480 / living river city'),('abandoned.png','Year 920 / abandonment freezes the layout'),('ruins.png','Year 1,420 / the same site, 500 years of decay')]):
    x=26+i*(tile+gap);c.saveState();clip=c.beginPath();clip.rect(x,y,tile,image_height);c.clipPath(clip,stroke=0,fill=0)
    scale=tile/1155;c.drawImage(str(evidence/file),x,y,width=1500*scale,height=1050*scale);c.restoreState()
    c.setFont('Helvetica',8);c.setFillColor(HexColor('#48604d'));c.drawString(x,y-14,label)
style=ParagraphStyle('body',fontName='Helvetica',fontSize=10,leading=14,textColor=HexColor('#2e4938'))
texts=[
    '<b>Try it.</b> Scrub days or centuries; click a building for its individual timeline. Place a fire or earthquake, then return to an earlier date. Events and the seed survive a browser reload.',
    '<b>What is working.</b> Terrain and river crossings constrain the fixed street plan. Buildings pass through construction, occupation, demolition and vacancy; replacement keeps the same parcel. Civic plots contain a market, temple, court and amphitheatre. Material-sensitive decay preserves the abandoned footprint.',
    '<b>Cost.</b> The example prepares 3,748 ordinary parcels plus four landmarks once. Captured date queries took 0.4-1.0ms for the visible parcels. A normal parcel query is O(1), its exceptional-event lookup O(log E), and drawing N visible objects O(N). No time cost proportional to the number of elapsed years.',
    '<b>Integration direction.</b> Keep city population/culture/technology history and major projects/events in the broad simulation. Generate local parcels and buildings on demand. Persist player changes separately. A destruction event references the city at its event date, then applies age and environmental decay.',
    '<b>Limits.</b> This is a 2D continuity experiment, not Mesolithic implementation or a complete urban generator. Growth rates and architecture are illustrative. Regional-history input, streamed city planning, street realignment/infill, 3D foundations, real labor/materials and terrain-changing disasters remain future work.'
]
top=y-34
for text in texts:
    p=Paragraph(text,style);_,height=p.wrap(w-52,1000);p.drawOn(c,26,top-height);top-=height+8
c.setFillColor(HexColor('#778670'));c.setFont('Helvetica',7.5)
c.drawString(26,19,'Source: experiments/city-history | http://127.0.0.1:8879/experiments/city-history/ | existing Unity build unchanged')
c.linkURL('http://127.0.0.1:8879/experiments/city-history/',(26,16,w-26,28),relative=0)
c.save();print(pdf)
