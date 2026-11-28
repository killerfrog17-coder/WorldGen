import {chromium} from 'playwright';
import assert from 'node:assert/strict';
import fs from 'node:fs';

const output='artifacts/city-history-demo';fs.mkdirSync(output,{recursive:true});
const browser=await chromium.launch({executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',headless:true});
try{
 const page=await browser.newPage({viewport:{width:1500,height:1050},deviceScaleFactor:1}),errors=[];page.on('pageerror',e=>errors.push(String(e)));
 await page.goto(process.env.CITY_HISTORY_URL||'http://127.0.0.1:8879/experiments/city-history/');await page.waitForFunction(()=>window.demo?.stats);
 assert.equal(await page.evaluate(async()=>(await fetch('/.git/config')).status),404,'The demo host must not serve the rest of the repository');
 const original=await page.evaluate(()=>JSON.stringify(window.demo.city.snapshot(480)));
 const scenes=[];
 for(const[year,name]of[[35,'founding'],[480,'city'],[540.25,'fire'],[551,'rebuilding'],[920.01,'abandoned'],[1420,'ruins']]){
  await page.evaluate(t=>window.demo.setDate(t),year);await page.waitForFunction(t=>window.demo.year===t,year);await page.evaluate(()=>window.demo.render());
  scenes.push({year,name,...await page.evaluate(()=>window.demo.stats)});await page.screenshot({path:`${output}/${name}.png`});
 }
 assert(scenes[0].occupied>0,'The first settlement must be visible');assert(scenes[1].occupied>scenes[0].occupied);assert(scenes[2].ruin>0,'The fire must visibly destroy buildings');assert(scenes[3].occupied>scenes[2].occupied,'Recovery must restore occupied buildings');assert.equal(scenes[5].occupied,0,'No inhabitants remain after abandonment');assert(scenes[5].ruin>0);
 await page.getByRole('button',{name:'480 River city',exact:false}).click();
 assert.equal(await page.evaluate(()=>JSON.stringify(window.demo.city.snapshot(480))),original,'UI date jumps must restore the original state');
 const target=await page.evaluate(()=>{const d=window.demo,c=d.camera,p=d.city.lots.find(p=>p.events.some(e=>e.id===1)&&d.city.state(p,480).phase==='occupied'&&Math.abs((p.x-c.cx)*c.zoom)<c.width*.4&&Math.abs((p.y-c.cy)*c.zoom)<c.height*.4);return{id:p.id,sx:(p.x-c.cx)*c.zoom+c.width/2,sy:(p.y-c.cy)*c.zoom+c.height/2};});
 const bounds=await page.locator('#map').boundingBox();await page.mouse.click(bounds.x+target.sx,bounds.y+target.sy);await page.waitForFunction(id=>document.querySelector('#inspect-heading').textContent===id,target.id);
 await page.getByRole('button',{name:'+1 day',exact:true}).click();assert(Math.abs(await page.evaluate(()=>window.demo.year)-(480+1/365))<1e-8);assert.equal(await page.locator('#inspect-heading').textContent(),target.id);
 await page.locator('#year-number').fill('540.25');await page.locator('#year-number').press('Tab');await page.waitForFunction(()=>window.demo.year===540.25);assert.equal(await page.locator('#building-status').textContent(),'RUIN');await page.screenshot({path:`${output}/inspector.png`});
 await page.evaluate(()=>window.demo.setDate(610));const old=await page.evaluate(()=>JSON.stringify(window.demo.city.snapshot(250)));const count=await page.evaluate(()=>window.demo.city.events.length);
 await page.getByRole('button',{name:'Place a fire',exact:true}).click();await page.mouse.click(bounds.x+bounds.width*.45,bounds.y+bounds.height*.5);assert.equal(await page.evaluate(()=>window.demo.city.events.length),count+1);assert.equal(await page.evaluate(()=>JSON.stringify(window.demo.city.snapshot(250))),old);
 const custom=await page.evaluate(()=>JSON.stringify(window.demo.city.events));await page.reload();await page.waitForFunction(()=>window.demo?.stats);assert.equal(await page.evaluate(()=>JSON.stringify(window.demo.city.events)),custom,'Reload must retain exceptional events');assert.equal(await page.evaluate(()=>window.demo.year),610);
 await page.locator('#seed').fill('42');await page.getByRole('button',{name:'Generate',exact:true}).click();await page.waitForFunction(()=>window.demo.city.seed===42);assert.notEqual(await page.evaluate(()=>JSON.stringify(window.demo.city.snapshot(480))),original);
 assert.deepEqual(errors,[]);fs.writeFileSync(`${output}/browser-results.json`,JSON.stringify({passed:true,scenes,errors,checks:['time presets','day controls','parcel inspector','local fire','past unchanged by new event','saved scenario reload','seed regeneration','restricted host']},null,2));
 console.log(JSON.stringify({passed:true,scenes:scenes.map(s=>({year:s.year,occupied:s.occupied,construction:s.construction,ruin:s.ruin,queryMs:s.queryMs,renderMs:s.renderMs})),errors},null,2));
}finally{await browser.close();}
