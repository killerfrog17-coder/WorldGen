import Delaunator from 'delaunator';
import {trajectory,growthDate} from './trajectory.mjs';

export const W=2800,H=2200,DAY=1/365;
export const clamp=(v,a=0,b=1)=>Math.min(b,Math.max(a,v));
export const lerp=(a,b,t)=>a+(b-a)*t;
export function hash(seed,...values){let h=seed|0;for(const v of values){h=Math.imul(h^(v|0),0x45d9f3b);h^=h>>>16;}return(h>>>0)/4294967296;}
const smooth=t=>t*t*(3-2*t);
export function noise(seed,x,y){const ix=Math.floor(x),iy=Math.floor(y),a=smooth(x-ix),b=smooth(y-iy);return lerp(lerp(hash(seed,ix,iy),hash(seed,ix+1,iy),a),lerp(hash(seed,ix,iy+1),hash(seed,ix+1,iy+1),a),b);}
export function distanceSegment(p,a,b){const dx=b.x-a.x,dy=b.y-a.y,t=clamp(((p.x-a.x)*dx+(p.y-a.y)*dy)/(dx*dx+dy*dy||1));return Math.hypot(p.x-a.x-t*dx,p.y-a.y-t*dy);}
export function corners(p){const ca=Math.cos(p.angle),sa=Math.sin(p.angle);return[[-1,-1],[1,-1],[1,1],[-1,1]].map(([x,y])=>({x:p.x+ca*x*p.w/2-sa*y*p.h/2,y:p.y+sa*x*p.w/2+ca*y*p.h/2}));}
function intersects(a,b){for(const poly of[a,b])for(let i=0;i<4;i++){const j=(i+1)%4,dx=poly[j].y-poly[i].y,dy=poly[i].x-poly[j].x;let amin=Infinity,amax=-Infinity,bmin=Infinity,bmax=-Infinity;for(const p of a){const q=p.x*dx+p.y*dy;amin=Math.min(amin,q);amax=Math.max(amax,q);}for(const p of b){const q=p.x*dx+p.y*dy;bmin=Math.min(bmin,q);bmax=Math.max(bmax,q);}if(amax<bmin||bmax<amin)return false;}return true;}
export class SpatialIndex{
 constructor(size=100){this.size=size;this.cells=new Map();}
 put(item,box){const s=this.size;for(let x=Math.floor(box.x0/s);x<=Math.floor(box.x1/s);x++)for(let y=Math.floor(box.y0/s);y<=Math.floor(box.y1/s);y++){const key=x+','+y;if(!this.cells.has(key))this.cells.set(key,[]);this.cells.get(key).push(item);}}
 get(box){const s=this.size,out=new Set();for(let x=Math.floor(box.x0/s);x<=Math.floor(box.x1/s);x++)for(let y=Math.floor(box.y0/s);y<=Math.floor(box.y1/s);y++)for(const item of this.cells.get(x+','+y)||[])out.add(item);return[...out];}
}
const box=(x,y,r)=>({x0:x-r,y0:y-r,x1:x+r,y1:y+r});
function upperBound(items,time){let a=0,b=items.length;while(a<b){const m=(a+b)>>>1;if(items[m].year<=time)a=m+1;else b=m;}return a;}

export class City{
 constructor(seed=90731){
  const start=performance.now();this.seed=seed|0;this.roads=[];this.lots=[];this.landmarks=[];this.lotIndex=new SpatialIndex();this.roadIndex=new SpatialIndex();this.events=[];
  const names=['Narah','Veyra','Orlan','Sera','Tareth','Halven','Ruvan','Meren'];this.name=names[Math.floor(hash(seed,9)*names.length)]+"’s Crossing";
  this.generate();this.setEvents([]);this.prepareMs=performance.now()-start;
 }
 riverX(y){return 1520+160*Math.sin(y/590+this.seed*.00013)+65*Math.sin(y/230+.7);}
 riverHalf(y){return 27+8*Math.sin(y/330+.8)**2;}
 height(x,y){const river=this.riverX(y),bank=Math.abs(x-river),western=185*Math.exp(-((x-250)**2/310000+(y-500)**2/350000)),eastern=145*Math.exp(-((x-2470)**2/260000+(y-1550)**2/230000));return 6+western+eastern+19*noise(this.seed+7,x/390,y/390)+bank*.009-12*Math.exp(-((bank/65)**2));}
 slope(x,y){const d=8;return Math.hypot(this.height(x+d,y)-this.height(x-d,y),this.height(x,y+d)-this.height(x,y-d))/(2*d);}
 dry(x,y,buffer=0){return x>25&&x<W-25&&y>25&&y<H-25&&Math.abs(x-this.riverX(y))>this.riverHalf(y)+buffer;}
 suitable(p){return corners(p).every(q=>this.dry(q.x,q.y,10)&&this.slope(q.x,q.y)<.22);}
 generate(){
  const seed=this.seed,nodes=[];let id=0;
  for(let gy=0;gy<25;gy++)for(let gx=0;gx<32;gx++){
   const x=43+gx*87+(hash(seed,gx,gy,1)-.5)*59,y=37+gy*88+(hash(seed,gx,gy,2)-.5)*59;
   if(this.dry(x,y,17)&&this.slope(x,y)<.25)nodes.push({x,y,id:id++,neighbors:[],distance:Infinity});
  }
  this.nodes=nodes;const target={x:this.riverX(H*.53)-155,y:H*.53};let origin=nodes[0];for(const n of nodes)if(Math.hypot(n.x-target.x,n.y-target.y)<Math.hypot(origin.x-target.x,origin.y-target.y))origin=n;this.origin=origin;
  const tri=Delaunator.from(nodes,p=>p.x,p=>p.y),candidate=new Map();
  for(let i=0;i<tri.triangles.length;i++){
   const a=tri.triangles[i],b=tri.triangles[i%3===2?i-2:i+1],key=Math.min(a,b)+':'+Math.max(a,b);if(candidate.has(key))continue;
   const p=nodes[a],q=nodes[b],length=Math.hypot(p.x-q.x,p.y-q.y);if(length>220)continue;
   const mid={x:(p.x+q.x)/2,y:(p.y+q.y)/2};let blocked=false;
   // Relative-neighborhood edges keep the planar network connected while
   // removing gratuitous triangle diagonals. Layout is prepared only once.
   for(const r of nodes){if(r===p||r===q)continue;if(Math.max((r.x-p.x)**2+(r.y-p.y)**2,(r.x-q.x)**2+(r.y-q.y)**2)<length*length-.001){blocked=true;break;}}
   if(blocked)continue;
   let water=false,maxSlope=0;for(let k=0;k<=12;k++){const t=k/12,x=lerp(p.x,q.x,t),y=lerp(p.y,q.y,t);water||=!this.dry(x,y);maxSlope=Math.max(maxSlope,this.slope(x,y));}
   if(maxSlope>.26)continue;
   const crossing=Math.round(mid.y/600)*600;
   if(water&&Math.abs(mid.y-crossing)>95)continue;
   candidate.set(key,{a:p,b:q,length,water,crossing,id:Math.min(a,b)*1024+Math.max(a,b),cost:length*(1+maxSlope*7)});
  }
  const bridges=new Map();for(const edge of candidate.values())if(edge.water){const old=bridges.get(edge.crossing);if(!old||old.length>edge.length)bridges.set(edge.crossing,edge);}
  for(const edge of candidate.values()){
   if(edge.water&&bridges.get(edge.crossing)!==edge)continue;
   edge.a.neighbors.push({node:edge.b,edge});edge.b.neighbors.push({node:edge.a,edge});this.roads.push(edge);
  }
  origin.distance=0;const visited=new Set();for(let k=0;k<nodes.length;k++){
   let next=null;for(const n of nodes)if(!visited.has(n)&&Number.isFinite(n.distance)&&(!next||n.distance<next.distance))next=n;
   if(!next)break;visited.add(next);for(const {node,edge} of next.neighbors)if(node.distance>next.distance+edge.cost){node.distance=next.distance+edge.cost;node.parent=edge;}
  }
  this.roads=this.roads.filter(e=>Number.isFinite(e.a.distance)&&Number.isFinite(e.b.distance));
  for(const e of this.roads){e.birth=Math.max(0,Math.max(e.a.distance,e.b.distance)/1.85-36);e.width=e.a.parent===e||e.b.parent===e?5.6:3.7;this.roadIndex.put(e,{x0:Math.min(e.a.x,e.b.x)-15,y0:Math.min(e.a.y,e.b.y)-15,x1:Math.max(e.a.x,e.b.x)+15,y1:Math.max(e.a.y,e.b.y)+15});}
  // Exceptional civic buildings have permanent plots and authored broad dates.
  const specs=[['Market hall',80,-30,15,26,18],['River temple',185,150,-170,32,24],['Hill court / palace',405,-270,-220,47,36],['Public amphitheatre',665,-390,270,66,49]];
  for(let i=0;i<specs.length;i++){
   const[name,birth,dx,dy,w,h]=specs[i];let pick=null;
   for(const n of nodes){if(!Number.isFinite(n.distance))continue;const p={x:n.x+24,y:n.y+22,w,h,angle:hash(seed,n.id,91)*.6-.3};if(!this.suitable(p))continue;if(this.landmarks.some(l=>Math.hypot(l.x-p.x,l.y-p.y)<110))continue;const score=Math.hypot(p.x-origin.x-dx,p.y-origin.y-dy);if(!pick||score<pick.score)pick={...p,score};}
   if(pick)this.landmarks.push({...pick,id:'L'+i,number:90000+i,name,birth,period:3000,landmark:true,style:i,events:[],buildYears:6+i*3});
  }
  // Parcels are permanent street-frontage addresses, not annual noise samples.
  const proposals=[];
  for(const e of this.roads){if(e.water)continue;const angle=Math.atan2(e.b.y-e.a.y,e.b.x-e.a.x),nx=-Math.sin(angle),ny=Math.cos(angle),slots=Math.floor((e.length-27)/19);
   for(let i=0;i<slots;i++)for(const side of[-1,1]){
    const number=e.id*64+i*2+(side===1?1:0),r=n=>hash(seed,number,n),t=(15+(i+.5)*(e.length-30)/slots)/e.length,w=9+r(1)*7,h=10+r(2)*12,offset=e.width/2+h/2+2.5+r(3)*2.5;
    const p={id:'P'+number.toString(36),number,x:lerp(e.a.x,e.b.x,t)+nx*side*offset,y:lerp(e.a.y,e.b.y,t)+ny*side*offset,w,h,angle,birth:e.birth+5+r(4)*42,period:95+r(5)*185,buildYears:1+r(6)*3.3,events:[],road:e};
    if(!this.suitable(p)||this.landmarks.some(l=>Math.hypot(l.x-p.x,l.y-p.y)<Math.max(l.w,l.h)*.75+12))continue;
    p.corners=corners(p);let collision=false;
    for(const road of this.roadIndex.get(box(p.x,p.y,40))){if(road===e)continue;for(const corner of[p,...p.corners])if(distanceSegment(corner,road.a,road.b)<road.width*.5+2){collision=true;break;}if(collision)break;}
    if(!collision)proposals.push(p);
   }
  }
  proposals.sort((a,b)=>hash(seed,a.number,99)-hash(seed,b.number,99));
  for(const p of proposals){if(this.lotIndex.get(box(p.x,p.y,26)).some(q=>intersects(p.corners,q.corners)))continue;this.lots.push(p);this.lotIndex.put(p,box(p.x,p.y,22));}
  const firstLot=this.lots.reduce((best,p)=>!best||Math.hypot(p.x-origin.x,p.y-origin.y)<Math.hypot(best.x-origin.x,best.y-origin.y)?p:best,null),firstStreet=firstLot?.road;
  if(firstStreet){firstStreet.birth=0;for(const endpoint of[firstStreet.a,firstStreet.b]){let n=endpoint;while(n.parent){n.parent.birth=0;n=n.parent.a===n?n.parent.b:n.parent.a;}}for(const p of this.lots)if(p.road===firstStreet)p.birth=3+hash(seed,p.number,188)*20;}
  for(const l of this.landmarks){l.corners=corners(l);this.lotIndex.put(l,box(l.x,l.y,50));}
  this.lots.sort((a,b)=>a.number-b.number);this.allLots=[...this.lots,...this.landmarks];
  for(const p of[...this.roads,...this.allLots])p.growthBirth=p.birth;
 }
 configureTrajectory(startId,endId){
  this.trajectory=trajectory(startId,endId);const start=this.trajectory.startYear;
  for(const road of this.roads)road.birth=growthDate(road.growthBirth,start);
  for(const p of this.allLots){p.birth=p.growthBirth<30&&!p.landmark?p.growthBirth:growthDate(p.growthBirth,start);if(p.landmark)p.birth=Math.max(p.birth,[-4500,-3500,-3000,-300][p.style]-start);}
  this.setEvents(this.events);
 }
 exampleEvents(){const o=this.origin;return[
  {id:1,type:'fire',name:'The great riverside fire',year:540,x:o.x-95,y:o.y+30,radius:310},
  {id:2,type:'quake',name:'The eastern earthquake',year:780,x:o.x+410,y:o.y-140,radius:620},
  {id:3,type:'abandon',name:'Burial and abandonment',year:920,x:o.x,y:o.y,radius:5000}
 ];}
 setEvents(events){
  this.events=events.map(e=>({...e})).sort((a,b)=>a.year-b.year||a.id-b.id);this.abandonment=this.events.find(e=>e.type==='abandon');
  for(const p of this.allLots){p.events=[];for(const e of this.events){
   if(e.type==='abandon'||e.year<p.birth)continue;const d=Math.hypot(p.x-e.x,p.y-e.y);if(d>e.radius)continue;
   const prior=p.events.at(-1);if(prior&&e.year<prior.rebuild)continue;
   const before=this.naturalState(p,e.year-1e-7,prior?.rebuild??p.birth,prior?.id??0);
   if(before.phase==='unbuilt'||before.phase==='vacant')continue;
   const intensity=clamp(1-d/e.radius),materialFactor=before.material==='timber'?1:.66,vulnerability=e.type==='fire'?(.32+.65*intensity)*materialFactor:.2+.6*intensity;
   if(hash(this.seed,p.number,e.id,87)<vulnerability)p.events.push({...e,before,rebuild:e.year+3+hash(this.seed,p.number,e.id,42)*8});
  }}
 }
 addEvent(type,year,x=this.origin.x,y=this.origin.y){const id=Math.max(0,...this.events.map(e=>e.id))+1;this.setEvents([...this.events,{id,type,year,x,y,radius:type==='abandon'?5000:type==='fire'?300:600,name:type==='fire'?'Local fire':type==='quake'?'Earthquake':'Abandonment'}]);}
 naturalState(p,time,anchor=p.birth,version=0){
  if(time<p.birth||time<anchor)return{phase:'unbuilt',p};
  const cycle=p.landmark?0:Math.floor((time-anchor)/p.period),start=anchor+cycle*p.period,age=time-start,end=p.landmark?Infinity:start+p.period;
  const r=n=>hash(this.seed,p.number,cycle+version*313,n),vacant=1+r(20)*4.5,demolition=.35+r(21)*.6;
  let phase='occupied',progress=1;if(age<p.buildYears){phase='construction';progress=clamp(age/p.buildYears);}else if(time>end-vacant){phase='vacant';progress=0;}else if(time>end-vacant-demolition){phase='demolition';progress=clamp((end-vacant-time)/demolition);}
  const reference=this.trajectory?this.trajectory.startYear+start:null,material=p.landmark||(reference===null?start>260:reference>-3500&&r(26)>.3)?'stone':'timber',style=reference===null?Math.floor(start/280):reference< -3500?0:reference<500?1:reference<1500?2:reference<1800?3:reference<1950?4:5;
  return{p,phase,progress,start,end,cycle,version,material,ruinAge:0,style,height:p.landmark?12+3*p.style:3+r(24)*2+((reference===null?start>350:reference> -500)?Math.floor(r(25)*3)*2.4:0),identity:p.id+':'+version+':'+cycle,reason:cycle?'Scheduled replacement on the same parcel':'Original construction'};
 }
 liveState(p,time){
  const index=upperBound(p.events,time);if(!index)return this.naturalState(p,time);
  const e=p.events[index-1],original=e.before,rebuild=e.rebuild;
  if(time<rebuild)return{...original,p,phase:time<e.year+2/365?'disaster':'ruin',progress:1,ruinAge:time-e.year,reason:e.name,event:e,rebuild,identity:p.id+':destroyed:'+e.id};
  return{...this.naturalState(p,time,rebuild,e.id),event:e,rebuild,reason:'Rebuilt after '+e.name.toLowerCase()};
 }
 state(p,time,events=true){
  const abandon=events?this.abandonment:null;
  if(abandon&&time>=abandon.year){const frozen=this.liveState(p,abandon.year-1e-7);if(frozen.phase==='unbuilt'||frozen.phase==='vacant')return{...frozen,reason:'No building stood here when the city was abandoned'};return{...frozen,phase:'ruin',ruinAge:time-abandon.year,progress:frozen.progress,reason:abandon.name,event:abandon,frozenYear:abandon.year,identity:frozen.identity+':abandoned'};}
  return events?this.liveState(p,time):this.naturalState(p,time);
 }
 roadState(road,time,events=true){const a=events?this.abandonment:null;return{visible:road.birth<=Math.min(time,a?.year??Infinity),decay:a&&time>a.year?clamp((time-a.year)/850):0};}
 visible(bounds){return this.lotIndex.get(bounds);}
 snapshot(time,events=true){return this.allLots.map(p=>{const s=this.state(p,time,events);return[p.id,s.phase,s.identity||'',s.start||0,s.progress||0,s.ruinAge||0];});}
 describe(p,time,events=true){
  const s=this.state(p,time,events),milestones=[{year:p.birth,text:'Parcel first developed'}];
  if(s.start>p.birth+.01)milestones.push({year:s.start,text:'Current building construction begins'});
  if(s.start!==undefined)milestones.push({year:s.start+p.buildYears,text:'Construction complete'});
  if(events)for(const e of p.events)milestones.push({year:e.year,text:e.name});
  if(events&&this.abandonment)milestones.push({year:this.abandonment.year,text:this.abandonment.name});
  return{s,milestones:milestones.sort((a,b)=>a.year-b.year)};
 }
}
