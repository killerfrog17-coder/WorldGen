import {City,W,H,clamp,lerp,hash,noise,corners} from './model.mjs';
import {ERAS,referenceDate,eraAt,trajectory} from './trajectory.mjs';
const $=id=>document.getElementById(id),canvas=$('map'),ctx=canvas.getContext('2d');
let startEra='classical',endEra='modern';
let city,terrain,contourLayer,year=480,playing=false,eventsOn=true,showContours=true,showChanges=false,selected=null,armed=null,dirty=true,zoom=.4,cx=W/2,cy=H/2,width=1000,height=850,queryMs=0,renderMs=0,lastStats={},drag=null,lastFrame=0;
const css=getComputedStyle(document.documentElement),palette={timber:['#a76e4e','#ba8056','#93664c','#b58661'],stone:['#bfaa84','#c6b797','#ab9d80','#c5aa88'],late:['#8e9186','#ae9f88','#938f87','#b1a38b']};
function polygon(points,fill,stroke=null,line=1){ctx.beginPath();ctx.moveTo(points[0].x,points[0].y);for(let i=1;i<points.length;i++)ctx.lineTo(points[i].x,points[i].y);ctx.closePath();if(fill){ctx.fillStyle=fill;ctx.fill();}if(stroke){ctx.strokeStyle=stroke;ctx.lineWidth=line;ctx.stroke();}}
function buildTerrain(){
 const step=5,w=Math.ceil(W/step),h=Math.ceil(H/step),c=document.createElement('canvas');c.width=w;c.height=h;const cctx=c.getContext('2d'),im=cctx.createImageData(w,h),heights=new Float32Array(w*h);
 for(let y=0;y<h;y++)for(let x=0;x<w;x++)heights[y*w+x]=city.height(x*step,y*step);
 for(let y=0;y<h;y++)for(let x=0;x<w;x++){
  const xx=x*step,yy=y*step,i=y*w+x,z=heights[i],river=Math.abs(xx-city.riverX(yy))-city.riverHalf(yy),n=noise(city.seed+71,xx/80,yy/80),hill=clamp((z-37)/180),shade=clamp((heights[Math.min(h-1,y+1)*w+x]-heights[y*w+Math.max(0,x-1)])*.055,-.2,.2);
  let color=river<0?[117,157,162]:river<9?[179,185,148]:[lerp(187,143,hill),lerp(198,160,hill),lerp(149,119,hill)];
  const factor=1+shade+(n-.5)*.075;for(let k=0;k<3;k++)im.data[i*4+k]=color[k]*factor;im.data[i*4+3]=255;
 }
 cctx.putImageData(im,0,0);terrain=c;
 contourLayer=document.createElement('canvas');contourLayer.width=W;contourLayer.height=H;const cc=contourLayer.getContext('2d');cc.strokeStyle='#3d5d3235';cc.lineWidth=.8;
 const spacing=20;for(let y=0;y<H-spacing;y+=spacing)for(let x=0;x<W-spacing;x+=spacing){
  const zs=[city.height(x,y),city.height(x+spacing,y),city.height(x+spacing,y+spacing),city.height(x,y+spacing)],ps=[{x,y},{x:x+spacing,y},{x:x+spacing,y:y+spacing},{x,y:y+spacing}],lo=Math.ceil(Math.min(...zs)/15)*15,hi=Math.max(...zs);
  for(let level=lo;level<=hi;level+=15){const intersections=[];for(let e=0;e<4;e++){const j=(e+1)%4;if((zs[e]<level)!==(zs[j]<level)){const t=(level-zs[e])/(zs[j]-zs[e]);intersections.push({x:lerp(ps[e].x,ps[j].x,t),y:lerp(ps[e].y,ps[j].y,t)});}}if(intersections.length===2&&intersections.every(p=>city.dry(p.x,p.y,15))){cc.beginPath();cc.moveTo(intersections[0].x,intersections[0].y);cc.lineTo(intersections[1].x,intersections[1].y);cc.stroke();}}
 }
}
function generate(seed){playing=false;$('play').textContent='▶';selected=null;const t=performance.now();city=new City(seed);city.configureTrajectory(startEra,endEra);buildTerrain();updateTimeline();$('city-name').textContent=city.name;window.demo.city=city;window.demo.terrainPrepareMs=performance.now()-t-city.prepareMs;fit();updateEvents();inspect();dirty=true;}
function fit(){
 const at=city?Math.min(year,eventsOn?city.abandonment?.year??Infinity:Infinity):0,active=city?.lots.filter(p=>p.birth<=at)||[];
 if(active.length){const x0=Math.min(...active.map(p=>p.x)),x1=Math.max(...active.map(p=>p.x)),y0=Math.min(...active.map(p=>p.y)),y1=Math.max(...active.map(p=>p.y));cx=(x0+x1)/2;cy=(y0+y1)/2;zoom=Math.min(width/Math.max(900,x1-x0+300),height/Math.max(900,y1-y0+250));}
 else{cx=city?.origin.x??W/2;cy=city?.origin.y??H/2;zoom=Math.min(width/1100,height/1100);}dirty=true;
}
function world(sx,sy){return{x:(sx-width/2)/zoom+cx,y:(sy-height/2)/zoom+cy};}
function viewBounds(){return{x0:cx-width/(2*zoom)-50,x1:cx+width/(2*zoom)+50,y0:cy-height/(2*zoom)-50,y1:cy+height/(2*zoom)+50};}
function updateTimeline(){const span=city.trajectory.span;$('time').max=span;$('year-number').max=span;$('end-label').textContent='+'+span.toLocaleString()+' years';const dates=[Math.min(35,span*.08),span*.2,span*.4,span*.6,span*.8,span],names=['Founding','Early growth','Developing settlement','Mature settlement','Later growth','End of trajectory'];$('moments').innerHTML=dates.map((d,i)=>`<button data-year="${d}"><b>${referenceDate(city.trajectory.startYear+d)}</b>${names[i]}</button>`).join('');}
function setDate(t){year=clamp(+t||0,0,city?.trajectory.span??1800);$('time').value=year;$('year-number').value=Math.floor(year);const reference=city.trajectory.startYear+year;$('season').textContent='c. '+referenceDate(reference)+' · '+eraAt(reference)+' · day '+(Math.floor((year-Math.floor(year))*365+.0001)+1)+' · '+(eventsOn&&city.abandonment&&year>=city.abandonment.year?'Abandoned site':'Living settlement');dirty=true;inspect();updateEvents();}
function localRoad(p,time){return p.road?city.roadState(p.road,time,eventsOn).visible:true;}
function drawFarmAndTrees(bounds){
 // Stable landscape decoration; expanding streets displace the nearby fields.
 const activeYears=Math.min(year,eventsOn?city.abandonment?.year??Infinity:Infinity),o=city.origin;
 for(let gy=Math.max(0,Math.floor(bounds.y0/85));gy<Math.min(26,Math.ceil(bounds.y1/85));gy++)for(let gx=Math.max(0,Math.floor(bounds.x0/100));gx<Math.min(28,Math.ceil(bounds.x1/100));gx++){
  const r=n=>hash(city.seed,gx,gy,n),x=gx*100+20+r(1)*40,y=gy*85+20+r(2)*35,d=Math.hypot(x-o.x,y-o.y),slope=city.slope(x,y),nearest=city.lotIndex.get({x0:x-50,x1:x+50,y0:y-45,y1:y+45});
  const built=nearest.some(p=>p.birth<activeYears);
  if(!city.dry(x,y,25)||built)continue;
  const farming=activeYears>8&&d<350+Math.min(activeYears,800)*1.9&&slope<.1&&r(3)>.35;
  if(farming&&!(eventsOn&&city.abandonment&&year>city.abandonment.year+80)){
   ctx.save();ctx.translate(x,y);ctx.rotate(r(4)*.8-.4);ctx.fillStyle=r(5)>.5?'#c5be8990':'#a8b27a80';ctx.fillRect(-24,-17,48,34);ctx.strokeStyle='#8d9d6b55';ctx.lineWidth=1;ctx.beginPath();for(let k=-15;k<=15;k+=6){ctx.moveTo(-23,k);ctx.lineTo(23,k);}ctx.stroke();ctx.restore();
  }else if(slope>.07||r(6)>.6){for(let k=0;k<4;k++){const tx=x+(r(7+k)-.5)*55,ty=y+(r(12+k)-.5)*45;if(!city.dry(tx,ty,20))continue;ctx.fillStyle='#5c795833';ctx.beginPath();ctx.ellipse(tx+2,ty+2,4.6,3.5,0,0,Math.PI*2);ctx.fill();ctx.fillStyle=r(18+k)>.5?'#71875c':'#83936c';ctx.beginPath();ctx.arc(tx,ty,2.8+r(25+k)*2.2,0,Math.PI*2);ctx.fill();}}
 }
}
function drawRoad(e,s){
 const age=s.decay,alpha=1-age*.72;ctx.globalAlpha=alpha;ctx.lineCap='round';ctx.lineJoin='round';
 ctx.strokeStyle=e.water?'#827966':'#aa9d7a';ctx.lineWidth=e.width+2;ctx.beginPath();ctx.moveTo(e.a.x,e.a.y);ctx.lineTo(e.b.x,e.b.y);ctx.stroke();
 ctx.strokeStyle=e.water?'#d7c7a1':'#e7dabc';ctx.lineWidth=e.width;ctx.stroke();ctx.globalAlpha=1;
 if(e.water&&zoom>.4){const dx=e.b.x-e.a.x,dy=e.b.y-e.a.y,len=Math.hypot(dx,dy);ctx.strokeStyle='#91846d';ctx.lineWidth=.8;for(let k=0;k<len;k+=7){const x=e.a.x+dx*k/len,y=e.a.y+dy*k/len;ctx.beginPath();ctx.moveTo(x-dy/len*3,y+dx/len*3);ctx.lineTo(x+dy/len*3,y-dx/len*3);ctx.stroke();}}
}
function drawRuin(p,s){
 const age=s.ruinAge,stone=s.material==='stone',life=stone?950:95,remaining=clamp(1-age/life),deposited=s.event?.name?.includes('Burial');ctx.save();ctx.translate(p.x,p.y);ctx.rotate(p.angle);
 ctx.fillStyle=stone?'#b3ad9580':'#938e711e';ctx.fillRect(-p.w/2,-p.h/2,p.w,p.h);
 const poly=[[-p.w/2,-p.h/2],[p.w/2,-p.h/2],[p.w/2,p.h/2],[-p.w/2,p.h/2]];
 ctx.lineCap='butt';ctx.lineWidth=p.landmark?2.3:1.3;ctx.strokeStyle=stone?'#777b6e':'#746a55';
 for(let edge=0;edge<4;edge++)for(let part=0;part<4;part++){const r=hash(city.seed,p.number,edge,part,62),survival=clamp(1-age/(life*(.45+r*.95)));if(survival<.02)continue;const a=poly[edge],b=poly[(edge+1)%4],t=part/4+.018,length=.21*survival;ctx.globalAlpha=.35+.6*survival;ctx.beginPath();ctx.moveTo(lerp(a[0],b[0],t),lerp(a[1],b[1],t));ctx.lineTo(lerp(a[0],b[0],t+length),lerp(a[1],b[1],t+length));ctx.stroke();}
 ctx.globalAlpha=1;for(let k=0;k<5;k++){const r=hash(city.seed,p.number,k,73),x=(hash(city.seed,p.number,k,74)-.5)*p.w,y=(hash(city.seed,p.number,k,75)-.5)*p.h;if(age>20+r*170){ctx.fillStyle=deposited?'#8b98706b':'#71865b88';ctx.beginPath();ctx.arc(x,y,1+clamp(age/180)*1.6,0,Math.PI*2);ctx.fill();}else{ctx.fillStyle='#938d7955';ctx.fillRect(x,y,1.8,1.3);}}
 if(s.phase==='disaster'){ctx.fillStyle='#dd8548';ctx.globalAlpha=.6;ctx.fillRect(-p.w/2,-p.h/2,p.w,p.h);}ctx.restore();
}
function drawBuilding(p,s){
 if(s.phase==='unbuilt'||s.phase==='vacant')return;
 if(s.phase==='ruin'||s.phase==='disaster'){drawRuin(p,s);return;}
 const r=hash(city.seed,p.number,s.cycle,113),colors=s.material==='timber'?palette.timber:s.style>=3?palette.late:palette.stone,color=colors[Math.floor(r*colors.length)];
 ctx.save();ctx.translate(p.x,p.y);ctx.rotate(p.angle);
 if(s.phase==='construction'){
  ctx.fillStyle='#d7bf88';ctx.fillRect(-p.w/2,-p.h/2,p.w,p.h);ctx.strokeStyle='#9a7d4f';ctx.lineWidth=1;ctx.setLineDash([2,2]);ctx.strokeRect(-p.w/2,-p.h/2,p.w,p.h);ctx.setLineDash([]);ctx.lineWidth=1.2;
  for(let k=0;k<4;k++)if(s.progress>k*.18){const x=-p.w/2+(k+.5)*p.w/4;ctx.beginPath();ctx.moveTo(x,-p.h/2);ctx.lineTo(x,p.h/2);ctx.stroke();}
  if(s.progress>.7){ctx.globalAlpha=(s.progress-.7)/.3;ctx.fillStyle=color;ctx.fillRect(-p.w/2,-p.h/2,p.w,p.h);}ctx.restore();return;
 }
 const alpha=s.phase==='demolition'?Math.max(.1,s.progress):1;ctx.globalAlpha=alpha;ctx.fillStyle='#3d423026';ctx.fillRect(-p.w/2+2,-p.h/2+2,p.w,p.h);ctx.fillStyle=p.landmark?'#8e829c':color;
 if(p.style===3&&p.landmark){ctx.beginPath();ctx.ellipse(0,0,p.w/2,p.h/2,0,0,Math.PI*2);ctx.fill();ctx.fillStyle='#c5b992';ctx.beginPath();ctx.ellipse(0,0,p.w*.28,p.h*.27,0,0,Math.PI*2);ctx.fill();ctx.strokeStyle='#655b70';ctx.lineWidth=1.6;ctx.beginPath();ctx.ellipse(0,0,p.w*.42,p.h*.42,0,0,Math.PI*2);ctx.stroke();}
 else{ctx.fillRect(-p.w/2,-p.h/2,p.w,p.h);ctx.strokeStyle=p.landmark?'#655d73':'#745b433d';ctx.lineWidth=.8;ctx.strokeRect(-p.w/2,-p.h/2,p.w,p.h);ctx.strokeStyle='#fff4ce50';ctx.lineWidth=.65;ctx.beginPath();ctx.moveTo(0,-p.h/2+.5);ctx.lineTo(0,p.h/2-.5);ctx.stroke();if(p.landmark){ctx.fillStyle='#d5c8aa';ctx.fillRect(-p.w*.29,-p.h*.26,p.w*.58,p.h*.52);}}
 ctx.restore();
}
function draw(){
 const start=performance.now(),dpr=Math.min(devicePixelRatio||1,1.5);ctx.setTransform(dpr,0,0,dpr,0,0);ctx.fillStyle='#c5cdae';ctx.fillRect(0,0,width,height);ctx.translate(width/2-cx*zoom,height/2-cy*zoom);ctx.scale(zoom,zoom);ctx.imageSmoothingEnabled=true;ctx.drawImage(terrain,0,0,W,H);if(showContours)ctx.drawImage(contourLayer,0,0);
 const bounds=viewBounds();drawFarmAndTrees(bounds);for(const road of city.roads){if(Math.max(road.a.x,road.b.x)<bounds.x0||Math.min(road.a.x,road.b.x)>bounds.x1||Math.max(road.a.y,road.b.y)<bounds.y0||Math.min(road.a.y,road.b.y)>bounds.y1)continue;const state=city.roadState(road,year,eventsOn);if(state.visible)drawRoad(road,state);}
 const begin=performance.now(),parcels=city.visible(bounds),states=parcels.map(p=>city.state(p,year,eventsOn));queryMs=performance.now()-begin;
 const counts={occupied:0,construction:0,ruin:0,demolition:0,unbuilt:0,vacant:0,disaster:0};
 for(let i=0;i<parcels.length;i++){const p=parcels[i],s=states[i];counts[s.phase]++;drawBuilding(p,s);}
 if(eventsOn)for(const e of city.events){if(e.type==='abandon'||Math.abs(year-e.year)>1.2)continue;const a=clamp(1-Math.abs(year-e.year)/1.2);ctx.strokeStyle=e.type==='fire'?`rgba(189,90,45,${a*.6})`:`rgba(125,90,116,${a*.55})`;ctx.lineWidth=1.4/zoom;ctx.setLineDash([6/zoom,4/zoom]);ctx.beginPath();ctx.arc(e.x,e.y,e.radius,0,Math.PI*2);ctx.stroke();ctx.setLineDash([]);}
 if(showChanges){const delta=+$('compare-span').value;for(let i=0;i<parcels.length;i++){const p=parcels[i],now=states[i],before=city.state(p,Math.max(0,year-delta),eventsOn);if(now.phase===before.phase&&now.identity===before.identity)continue;const visible=s=>s.phase!=='unbuilt'&&s.phase!=='vacant';if(!visible(now)&&!visible(before))continue;polygon(p.corners,null,visible(now)&&now.phase!=='ruin'?'#336f8b':'#bb6f33',2/zoom);}}
 if(selected){polygon(selected.corners,'#f8edb41f','#2e687a',2.2/zoom);ctx.fillStyle='#274e55';ctx.font=`${11/zoom}px Segoe UI`;ctx.textAlign='center';ctx.fillText(selected.landmark?selected.name:selected.id,selected.x,selected.y-selected.h/2-8/zoom);}
 for(const p of city.landmarks){const s=city.state(p,year,eventsOn);if(s.phase==='unbuilt'||s.phase==='vacant'||zoom<.31)continue;ctx.font=`${10/zoom}px Segoe UI`;ctx.textAlign='center';ctx.fillStyle='#58526d';ctx.fillText(p.name,p.x,p.y-p.h/2-6/zoom);}
 renderMs=performance.now()-start;lastStats={...counts,queried:parcels.length,queryMs,renderMs};window.demo.stats=lastStats;
 $('metrics').innerHTML=[['Visible occupied buildings',counts.occupied.toLocaleString()],['Under construction',counts.construction.toLocaleString()],['Ruins / disaster',counts.ruin+counts.disaster],['Parcel queries',parcels.length.toLocaleString()],['Date-query time',queryMs.toFixed(2)+' ms'],['Map draw',renderMs.toFixed(1)+' ms'],['Initial street / parcel plan',city.prepareMs.toFixed(0)+' ms'],['Years replayed','0']].map(([a,b])=>`<div class="metric-row"><span>${a}</span><strong>${b}</strong></div>`).join('');
 const meters=zoom>.8?100:zoom>.4?250:500;$('scale').textContent='↔ '+meters+' m · '+(zoom/.4).toFixed(1)+'×';dirty=false;
}
function fmt(t){return Number.isFinite(t)?'Year '+t.toFixed(t%1>.01?1:0):'No scheduled replacement';}
function inspect(){
 if(!selected){$('inspect-heading').textContent='A place, not a reroll';$('building-status').textContent='SELECT A BUILDING';$('inspect-content').innerHTML='<p>Choose a building to inspect its permanent parcel identity and individual history.</p><p class="muted">Day, year or century: returning to the same date restores the same place.</p>';return;}
 const{s,milestones}=city.describe(selected,year,eventsOn);$('inspect-heading').textContent=selected.landmark?selected.name:selected.id;$('building-status').textContent=s.phase.toUpperCase();
 $('inspect-content').innerHTML=`<div class="facts"><span>Permanent parcel</span><b>${selected.id}</b><span>First development</span><b>${fmt(selected.birth)}</b><span>Current building</span><b>${s.start===undefined?'Not yet built':fmt(s.start)}</b><span>Material</span><b>${s.material||'—'}</b><span>Construction</span><b>${s.phase==='construction'?Math.round(s.progress*100)+'%':s.phase==='unbuilt'?'Not started':'Complete / past'}</b><span>Ruin age</span><b>${s.phase==='ruin'?s.ruinAge.toFixed(1)+' years':'—'}</b></div><div class="history-line"><strong>${s.reason||'Street-frontage parcel awaiting development'}</strong>${milestones.map(m=>`<div style="opacity:${m.year<=year?1:.5}">${fmt(m.year)} · ${m.text}</div>`).join('')}</div>`;
}
function updateEvents(){const events=eventsOn?city.events:[];$('event-list').innerHTML=events.length?events.map(e=>`<div class="event-row" style="opacity:${e.year<=year?1:.5}"><i class="event-dot"></i><b>${e.year.toFixed(e.year%1>.01?1:0)}</b><span>${e.name}</span></div>`).join(''):'<p class="muted" style="margin-top:12px">No exceptional events. The settlement continues through its trajectory.</p>';}
function persist(){try{localStorage.setItem('worldgen-city-history-v2',JSON.stringify({seed:city.seed,year,events:city.events,eventsOn,startEra,endEra}));}catch{}}
function resize(){const r=canvas.getBoundingClientRect(),old=width;width=r.width;height=r.height;const dpr=Math.min(devicePixelRatio||1,1.5);canvas.width=Math.round(width*dpr);canvas.height=Math.round(height*dpr);if(old===1000||!city)fit();dirty=true;}
$('time').addEventListener('input',e=>setDate(e.target.value));$('year-number').addEventListener('change',e=>setDate(e.target.value));$('play').onclick=()=>{playing=!playing;$('play').textContent=playing?'Ⅱ':'▶';};document.querySelectorAll('[data-step]').forEach(b=>b.onclick=()=>setDate(year+ +b.dataset.step));$('moments').onclick=e=>{const b=e.target.closest('[data-year]');if(b){playing=false;$('play').textContent='▶';setDate(+b.dataset.year);}};
$('fit').onclick=fit;$('contours').onclick=e=>{showContours=!showContours;e.target.classList.toggle('active',showContours);dirty=true;};$('changes').onclick=e=>{showChanges=!showChanges;e.target.classList.toggle('active',showChanges);dirty=true;};$('compare-span').onchange=()=>dirty=true;
$('events-on').onchange=e=>{eventsOn=e.target.checked;setDate(year);persist();};$('new-seed').onclick=()=>{generate(+$('seed').value||1);setDate(year);persist();};$('reset-events').onclick=()=>{city.setEvents([]);setDate(year);persist();};
$('load-example').onclick=()=>{city.setEvents(city.exampleEvents().map(e=>({...e,year:e.year/1800*city.trajectory.span})));eventsOn=true;$('events-on').checked=true;setDate(city.events[0].year+.01);persist();};
$('apply-trajectory').onclick=()=>{const progress=year/city.trajectory.span;startEra=$('start-era').value;endEra=$('end-era').value;if(ERAS.findIndex(e=>e.id===endEra)<ERAS.findIndex(e=>e.id===startEra)){endEra=startEra;$('end-era').value=endEra;}city.setEvents([]);city.configureTrajectory(startEra,endEra);selected=null;playing=false;$('play').textContent='▶';updateTimeline();setDate(progress*city.trajectory.span);fit();persist();};
document.querySelectorAll('[data-event]').forEach(b=>b.onclick=()=>{if(b.dataset.event==='abandon'){city.addEvent('abandon',year);eventsOn=true;$('events-on').checked=true;setDate(year);persist();return;}armed=b.dataset.event;$('map-message').hidden=false;canvas.style.cursor='crosshair';playing=false;$('play').textContent='▶';});
canvas.addEventListener('pointerdown',e=>{drag={x:e.clientX,y:e.clientY,cx,cy,moved:false};canvas.setPointerCapture(e.pointerId);});
canvas.addEventListener('pointermove',e=>{if(!drag)return;const dx=e.clientX-drag.x,dy=e.clientY-drag.y;if(Math.abs(dx)+Math.abs(dy)>4)drag.moved=true;if(drag.moved){cx=drag.cx-dx/zoom;cy=drag.cy-dy/zoom;dirty=true;}});
canvas.addEventListener('pointerup',e=>{if(drag&&!drag.moved){const r=canvas.getBoundingClientRect(),p=world(e.clientX-r.left,e.clientY-r.top);if(armed){city.addEvent(armed,year,p.x,p.y);armed=null;eventsOn=true;$('events-on').checked=true;$('map-message').hidden=true;canvas.style.cursor='';setDate(year);persist();}else{const hits=city.lotIndex.get({x0:p.x-12,x1:p.x+12,y0:p.y-12,y1:p.y+12}).filter(l=>{const s=city.state(l,year,eventsOn);return s.phase!=='unbuilt'&&s.phase!=='vacant';});hits.sort((a,b)=>Math.hypot(a.x-p.x,a.y-p.y)-Math.hypot(b.x-p.x,b.y-p.y));selected=hits[0]&&Math.hypot(hits[0].x-p.x,hits[0].y-p.y)<Math.max(18,hits[0].w)?hits[0]:null;inspect();dirty=true;}}drag=null;});
canvas.addEventListener('wheel',e=>{e.preventDefault();const r=canvas.getBoundingClientRect(),sx=e.clientX-r.left,sy=e.clientY-r.top,p=world(sx,sy);zoom=clamp(zoom*Math.exp(-e.deltaY*.0013),.18,4);cx=p.x-(sx-width/2)/zoom;cy=p.y-(sy-height/2)/zoom;dirty=true;},{passive:false});
window.addEventListener('keydown',e=>{if(e.key==='Escape'){armed=null;$('map-message').hidden=true;canvas.style.cursor='';}if(e.code==='Space'&&e.target.tagName!=='INPUT'&&e.target.tagName!=='SELECT'){e.preventDefault();$('play').click();}});
window.addEventListener('resize',resize);window.addEventListener('pagehide',persist);window.demo={setDate,get year(){return year;},get eventsOn(){return eventsOn;},get camera(){return{cx,cy,zoom,width,height};},select(id){selected=city.allLots.find(p=>p.id===id);inspect();dirty=true;},fit,render:draw};resize();
let saved=null;try{saved=JSON.parse(localStorage.getItem('worldgen-city-history-v2'));}catch{}
for(const id of['start-era','end-era'])$(id).innerHTML=ERAS.map(e=>`<option value="${e.id}">${e.name}</option>`).join('');
if(ERAS.some(e=>e.id===saved?.startEra))startEra=saved.startEra;if(ERAS.some(e=>e.id===saved?.endEra))endEra=saved.endEra;try{trajectory(startEra,endEra);}catch{startEra='classical';endEra='modern';}$('start-era').value=startEra;$('end-era').value=endEra;
generate(Number.isFinite(saved?.seed)?saved.seed:90731);if(Array.isArray(saved?.events))city.setEvents(saved.events);if(saved?.eventsOn===false){eventsOn=false;$('events-on').checked=false;}$('seed').value=city.seed;setDate(Number.isFinite(saved?.year)?saved.year:city.trajectory.span*.78);fit();
function tick(t){if(playing&&lastFrame){setDate(year+Math.min(.1,(t-lastFrame)/1000)*+$('speed').value);if(year>=city.trajectory.span){playing=false;$('play').textContent='▶';}}if(dirty)draw();lastFrame=t;requestAnimationFrame(tick);}requestAnimationFrame(tick);
