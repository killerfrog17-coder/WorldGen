// Illustrative reference dates for this isolated experiment, not the game's calendar.
export const ERAS=[
 {id:'paleolithic',name:'Late Paleolithic',start:-20000,end:-10000},
 {id:'mesolithic',name:'Mesolithic',start:-10000,end:-6000},
 {id:'neolithic',name:'Neolithic',start:-6000,end:-3000},
 {id:'bronze',name:'Bronze Age',start:-3000,end:-800},
 {id:'iron',name:'Iron Age',start:-800,end:-500},
 {id:'classical',name:'Classical',start:-500,end:500},
 {id:'medieval',name:'Medieval',start:500,end:1500},
 {id:'early-modern',name:'Early modern',start:1500,end:1800},
 {id:'industrial',name:'Industrial',start:1800,end:1950},
 {id:'modern',name:'Modern',start:1950,end:2025}
];
const DEVELOPMENT=[[-Infinity,.012],[-8000,.03],[-3500,.12],[-800,.28],[500,.22],[1500,.6],[1800,2],[1950,3]];
export function referenceDate(year){const n=Math.round(year);return n<0?`${Math.abs(n).toLocaleString()} BCE`:`${Math.max(1,n).toLocaleString()} CE`;}
export function eraAt(year){return ERAS.find(e=>year>=e.start&&year<e.end)?.name??(year<ERAS[0].start?'Paleolithic':'Modern');}
export function trajectory(startId='classical',endId='modern'){
 const start=ERAS.find(e=>e.id===startId),end=ERAS.find(e=>e.id===endId);
 if(!start||!end||end.end<=start.start)throw new Error('The ending era must follow the starting era.');
 return{startId,endId,startYear:start.start,endYear:end.end,span:end.end-start.start};
}
export function growthDate(units,startYear){
 let remaining=units,year=startYear;
 for(let i=0;i<DEVELOPMENT.length;i++){
  const[begin,rate]=DEVELOPMENT[i],end=DEVELOPMENT[i+1]?.[0]??Infinity;if(year>=end)continue;
  const at=Math.max(year,begin),capacity=(end-at)*rate;if(remaining<=capacity)return at+remaining/rate-startYear;
  remaining-=capacity;year=end;
 }
 throw new Error('Unreachable growth-clock interval');
}
