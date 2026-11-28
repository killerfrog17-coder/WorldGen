import {chromium} from 'playwright';
import assert from 'node:assert/strict';
import fs from 'node:fs';
const output='artifacts/city-history-demo';fs.mkdirSync(output,{recursive:true});
const browser=await chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true});
try{
 const page=await browser.newPage({viewport:{width:1500,height:1050},deviceScaleFactor:1}),errors=[];page.on('pageerror',e=>errors.push(String(e)));
 await page.goto(process.env.CITY_HISTORY_URL||'http://127.0.0.1:8879/experiments/city-history/');await page.waitForFunction(()=>window.demo?.stats);
 assert.equal(await page.evaluate(async()=>(await fetch('/.git/config')).status),404);
 assert.equal(await page.evaluate(()=>window.demo.city.events.length),0,'Ordinary cities must not automatically be destroyed');
 const span=await page.evaluate(()=>window.demo.city.trajectory.span);
 await page.evaluate(t=>{window.demo.setDate(t);window.demo.fit();window.demo.render();},span);
 assert((await page.evaluate(()=>window.demo.stats.occupied))>0);await page.screenshot({path:`${output}/continuing.png`});
 await page.selectOption('#start-era','mesolithic');await page.selectOption('#end-era','neolithic');await page.locator('#apply-trajectory').click();
 assert.deepEqual(await page.evaluate(()=>({start:window.demo.city.trajectory.startYear,end:window.demo.city.trajectory.endYear})),{start:-10000,end:-3000});
 assert.equal(await page.locator('#time').getAttribute('max'),'7000');assert.equal(await page.evaluate(()=>window.demo.city.events.length),0);
 await page.selectOption('#start-era','classical');await page.selectOption('#end-era','modern');await page.locator('#apply-trajectory').click();
 const initial=await page.evaluate(()=>{window.demo.setDate(480);return JSON.stringify(window.demo.city.snapshot(480));});
 await page.evaluate(()=>{window.demo.setDate(2400);window.demo.setDate(480);});assert.equal(await page.evaluate(()=>JSON.stringify(window.demo.city.snapshot(480))),initial);
 await page.getByRole('button',{name:'+1 day',exact:true}).click();assert(Math.abs(await page.evaluate(()=>window.demo.year)-(480+1/365))<1e-8);
 await page.locator('#load-example').click();assert.equal(await page.evaluate(()=>window.demo.city.events.length),3);
 const eventTimes=await page.evaluate(()=>window.demo.city.events.map(e=>e.year)),[fire,quake,abandon]=eventTimes;
 const scenes=[];
 for(const[year,name]of[[35,'founding'],[fire+.25,'fire'],[fire+11,'rebuilding'],[abandon-.01,'city'],[abandon+.01,'abandoned'],[abandon+500,'ruins']]){
  await page.evaluate(t=>{window.demo.setDate(t);window.demo.render();},year);scenes.push({year,name,referenceYear:await page.evaluate(()=>window.demo.city.trajectory.startYear+window.demo.year),...await page.evaluate(()=>window.demo.stats)});await page.screenshot({path:`${output}/${name}.png`});
 }
 assert(scenes.find(s=>s.name==='fire').ruin>0);assert.equal(scenes.at(-1).occupied,0);assert(scenes.at(-1).ruin>0);
 await page.evaluate(t=>window.demo.setDate(t-1),fire);
 const target=await page.evaluate(t=>{const d=window.demo,c=d.camera,p=d.city.lots.find(p=>p.events.some(e=>e.id===1)&&d.city.state(p,t-1).phase==='occupied'&&Math.abs((p.x-c.cx)*c.zoom)<c.width*.4&&Math.abs((p.y-c.cy)*c.zoom)<c.height*.4);return{id:p.id,sx:(p.x-c.cx)*c.zoom+c.width/2,sy:(p.y-c.cy)*c.zoom+c.height/2};},fire);
 const bounds=await page.locator('#map').boundingBox();await page.mouse.click(bounds.x+target.sx,bounds.y+target.sy);await page.waitForFunction(id=>document.querySelector('#inspect-heading').textContent===id,target.id);
 await page.locator('#year-number').fill(String(fire+.25));await page.locator('#year-number').press('Tab');await page.waitForFunction(t=>window.demo.year===t,fire+.25);assert.equal(await page.locator('#building-status').textContent(),'RUIN');await page.screenshot({path:`${output}/inspector.png`});
 await page.locator('#reset-events').click();assert.equal(await page.evaluate(()=>window.demo.city.events.length),0);
 await page.evaluate(()=>window.demo.setDate(610));const old=await page.evaluate(()=>JSON.stringify(window.demo.city.snapshot(250)));
 await page.getByRole('button',{name:'Place a fire',exact:true}).click();await page.mouse.click(bounds.x+bounds.width*.45,bounds.y+bounds.height*.5);assert.equal(await page.evaluate(()=>window.demo.city.events.length),1);assert.equal(await page.evaluate(()=>JSON.stringify(window.demo.city.snapshot(250))),old);
 const custom=await page.evaluate(()=>JSON.stringify(window.demo.city.events));await page.reload();await page.waitForFunction(()=>window.demo?.stats);assert.equal(await page.evaluate(()=>JSON.stringify(window.demo.city.events)),custom);assert.equal(await page.evaluate(()=>window.demo.city.trajectory.startId),'classical');assert.equal(await page.evaluate(()=>window.demo.year),610);
 await page.locator('#seed').fill('42');await page.getByRole('button',{name:'Generate',exact:true}).click();await page.waitForFunction(()=>window.demo.city.seed===42);
 assert.deepEqual(errors,[]);fs.writeFileSync(`${output}/browser-results.json`,JSON.stringify({passed:true,trajectory:{start:'classical',end:'modern',span},optionalDisasterTimes:eventTimes,scenes,errors,checks:['no default abandonment','start/end era selection','direct dates','day controls','parcel inspector','optional disasters','past invariance','clear events','saved scenario reload','seed regeneration','restricted host']},null,2));
 console.log(JSON.stringify({passed:true,trajectory:{start:'classical',end:'modern',span},scenes:scenes.map(s=>({name:s.name,year:s.year,occupied:s.occupied,ruin:s.ruin})),errors},null,2));
}finally{await browser.close();}
