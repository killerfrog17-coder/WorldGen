import assert from 'node:assert/strict';
import {City,DAY,corners} from './model.mjs';

const city=new City(90731),baseline=JSON.stringify(city.snapshot(480));
city.snapshot(1420);city.snapshot(35);city.snapshot(1000000);city.snapshot(540.25);
assert.equal(JSON.stringify(city.snapshot(480)),baseline,'Date jumps must not mutate earlier layouts or building states');
assert.equal(JSON.stringify(new City(90731).snapshot(480)),baseline,'Regeneration must reproduce the same city');
assert(city.snapshot(35).some(p=>p[1]==='occupied'),'The founding preset must contain an actual settlement');
const before=city.snapshot(480),after=city.snapshot(480+DAY);
const identityChanges=before.filter((r,i)=>r[2]!==after[i][2]).length;
assert(identityChanges<city.lots.length*.005,'A day step must not reroll the neighborhood');
for(const p of city.lots){
 assert(p.birth>=p.road.birth,'Buildings require an already available street');
 assert(corners(p).every(q=>city.dry(q.x,q.y,10)&&city.slope(q.x,q.y)<.22),'A footprint crosses water or unsuitable terrain');
 assert.equal(city.state(p,p.birth-DAY,false).phase,'unbuilt');
 assert.equal(city.state(p,p.birth+p.buildYears*.5,false).phase,'construction');
 assert.equal(city.state(p,p.birth+p.buildYears+.01,false).phase,'occupied');
 const start=city.state(p,920-1e-5),later=city.state(p,1420);
 if(start.phase!=='unbuilt'&&start.phase!=='vacant'){
  assert.equal(later.phase,'ruin');assert.equal(later.start,start.start);assert.equal(later.material,start.material);assert.equal(later.ruinAge,500);
 }else assert.equal(later.phase,start.phase,'Abandonment must not create a building which was absent');
}
const natural=city.lots.find(p=>p.birth<200),cycleEnd=natural.birth+natural.period;
assert.equal(city.state(natural,cycleEnd-1e-5,false).phase,'vacant','Replacement must include a vacant interval');
assert.equal(city.state(natural,cycleEnd+DAY,false).phase,'construction','A new roof cannot appear fully built');
const burned=city.lots.find(p=>p.events.some(e=>e.id===1));assert(burned,'Example fire must affect an occupied building');
const event=burned.events.find(e=>e.id===1);assert.equal(city.state(burned,540+DAY).phase,'disaster');assert.equal(city.state(burned,541).phase,'ruin');assert.equal(city.state(burned,event.rebuild+DAY).phase,'construction');
const preEvent=JSON.stringify(city.snapshot(250));city.addEvent('fire',600,city.origin.x,city.origin.y);assert.equal(JSON.stringify(city.snapshot(250)),preEvent,'Adding a future event must not rewrite the past');
const control=new City(90731);
// Compare small state records rather than serializing the cyclic street graph.
const independent=control.lots.find(p=>Math.hypot(p.x-control.origin.x,p.y-control.origin.y)>700&&p.birth<600);
assert(independent);const stable=control.snapshot(610,false).find(r=>r[0]===independent.id),unaffected=control.snapshot(610).find(r=>r[0]===independent.id);control.addEvent('fire',600,control.origin.x,control.origin.y);assert.deepEqual(control.snapshot(610,false).find(r=>r[0]===independent.id),stable,'Disabled events must leave the natural timeline intact');assert.deepEqual(control.snapshot(610).find(r=>r[0]===independent.id),unaffected,'A local fire must not change an unrelated parcel');
const sample=city.lots[Math.floor(city.lots.length/2)];const t=performance.now();for(let i=0;i<20000;i++)city.state(sample,1000000+i);const elapsed=performance.now()-t;
console.log(JSON.stringify({passed:true,seed:city.seed,roads:city.roads.length,parcels:city.lots.length,landmarks:city.landmarks.length,prepareMs:city.prepareMs,dayIdentityChanges:identityChanges,dateQueries:20000,dateQueryMs:elapsed,scope:'Determinism, direct date jumps, terrain admission, lifecycle transitions, local fire and frozen abandonment layout; not urban realism acceptance'},null,2));
