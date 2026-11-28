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
for name in ['continuing.png','city.png','fire.png','rebuilding.png','abandoned.png','ruins.png','inspector.png','browser-results.json']:
    shutil.copyfile(raw/name,evidence/name)
pdf=out/'WorldGen - A City Through Time.pdf'
c=canvas.Canvas(str(pdf),pagesize=landscape(A4));w,h=landscape(A4)
c.setTitle('WorldGen - A City Through Time')
c.setFillColor(HexColor('#153a30'));c.rect(0,h-80,w,80,fill=1,stroke=0)
c.setFillColor(HexColor('#f6f6e9'));c.setFont('Helvetica-Bold',23);c.drawString(26,h-35,'A city through time')
c.setFont('Helvetica',10);c.drawString(26,h-57,'Standalone map prototype | permanent parcels, direct date queries, sparse exceptional events')
gap=12;tile=(w-52-2*gap)/3;image_height=tile*970/1155;y=h-100-image_height
for i,(file,label) in enumerate([('continuing.png','Default: a continuing city / reference 2025 CE'),('abandoned.png','Optional disaster: frozen event-date layout'),('ruins.png','That abandoned site, 500 years later')]):
    x=26+i*(tile+gap);c.saveState();clip=c.beginPath();clip.rect(x,y,tile,image_height);c.clipPath(clip,stroke=0,fill=0)
    scale=tile/1155;c.drawImage(str(evidence/file),x,y,width=1500*scale,height=1050*scale);c.restoreState()
    c.setFont('Helvetica',8);c.setFillColor(HexColor('#48604d'));c.drawString(x,y-14,label)
style=ParagraphStyle('body',fontName='Helvetica',fontSize=10,leading=14,textColor=HexColor('#2e4938'))
texts=[
    '<b>Try it.</b> Choose starting and ending eras, then scrub the timeline. Dates are approximate real-world references for this demo only. Settlements remain inhabited by default; destruction and abandonment are optional. Click buildings to inspect their histories.',
    '<b>What is working.</b> Terrain and river crossings constrain the fixed street plan. Buildings pass through construction, occupation, demolition and vacancy; replacement keeps the same parcel. Civic plots contain a market, temple, court and amphitheatre. Material-sensitive decay preserves the abandoned footprint.',
    '<b>Cost and streaming.</b> This bounded demo prepares 3,748 parcels plus four landmarks once. The roughly 1ms measurement covers date queries only, not terrain, street planning, meshes or city loading. Natural lifecycle queries are O(1); local event lookup is O(log E). Very large cities need district/block streaming with stable identities and canonical terrain inputs; that generator is still future work.',
    '<b>Integration direction.</b> Retain dated population, culture, technology and district intentions in broad history. Distinguish a building shell from its changing uses. Roads, aqueducts and monuments become dated projects with survey, clearing, construction and completion. Detailed local output and distant massing must share the same parent plan.',
    '<b>Limits.</b> This is a 2D continuity experiment, not Mesolithic implementation or a complete urban generator. Growth rates and architecture are illustrative. Regional-history input, streamed city planning, street realignment/infill, 3D foundations, real labor/materials and terrain-changing disasters remain future work.'
]
top=y-34
for text in texts:
    p=Paragraph(text,style);_,height=p.wrap(w-52,1000);p.drawOn(c,26,top-height);top-=height+8
c.setFillColor(HexColor('#778670'));c.setFont('Helvetica',7.5)
c.drawString(26,19,'Source: experiments/city-history | http://127.0.0.1:8879/experiments/city-history/ | existing Unity build unchanged')
c.linkURL('http://127.0.0.1:8879/experiments/city-history/',(26,16,w-26,28),relative=0)
c.save();print(pdf)
