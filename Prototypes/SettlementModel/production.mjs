import { ageYields, choiceCount, perks, prefab, prefabIntArray, sources } from './game-data.mjs';

// Model inputs, in the same units across all three styles. Profile frequencies are unknown.
export const styles = [
  {name:'Crop grower', hits:18, horizon:5, field:1.55, workshop:.85, progress:.42, explore:.035, routing:1, reserve:.15, thrift:.78, plant:.75, tryNew:.18},
  {name:'Expansion first', hits:22, horizon:3.5, field:1, workshop:1, progress:.72, explore:.015, routing:.75, reserve:.25, thrift:.53, plant:.32, tryNew:.32},
  {name:'Workshop builder', hits:20, horizon:8, field:.95, workshop:1.45, progress:.52, explore:.09, routing:1.15, reserve:.20, thrift:.36, plant:.18, tryNew:.70}
];
export const crops=['Wheat','Bamboo'];
export const racks=['','Rack_Farmer','Rack_Lumberjack','Rack_Hunter','Rack_Miner','Rack_Blacksmith'];
const houseSlots=prefab('House','capacity'), geese=prefab('GooseCoop','flockSize'), alpacas=prefab('Stable','maxAnimals');
const millRate=60/prefab('Mill','secondsPerSack'), sackBatch=prefab('Mill','capacity');
const marketRate=60/prefab('Market','secondsPerItem'), charges=prefab('Bloomery','chargesToSmelt');
const baseMarketHits=prefab('Market','hitsPerVisit');
const riceGrow=prefab('RicePaddy','growTime'), tavernCycle=prefab('Tavern','stayDuration')+prefab('Tavern','drunkDuration');
const sluiceStep=prefab('Sluice','secondsPerStage');
const sluiceStages=prefabIntArray('Sluice','payoutByStage');
const sum=a=>a.reduce((x,y)=>x+y,0);

export function drawPerk(levels,age,rng,style) {
  const eligible=Object.values(perks).filter(p=>p.grade===0 && !p.meta && p.weight>0 && p.min<=age && (!p.max||age<=p.max)
    && (!p.requires || levels[p.requires]) && (levels[p.key]??0)<p.levels);
  const cards=[];
  while(cards.length<choiceCount && eligible.length) {
    let r=rng()*sum(eligible.map(p=>p.weight));
    let i=0; while(i<eligible.length-1 && (r-=eligible[i].weight)>=0) i++;
    cards.push(eligible.splice(i,1)[0]);
  }
  // When one of their three real cards fits their strategy, players lean toward it.
  const score=p=>rng() + (['unlock_rice_paddy','plentiful_harvest','bamboo_jungle','green_thumbs'].includes(p.id) ? .40*style.field : 0)
    + (['milling','forging_heat','shopping_spree','tempered_picks'].includes(p.id) ? .33*style.workshop : 0);
  const picked=cards.map(p=>[score(p),p]).sort((a,b)=>b[0]-a[0])[0]?.[1];
  if(picked) levels[picked.key]=(levels[picked.key]??0)+1;
  return picked?.key??null;
}
const levelSteps=(m,l)=>m.steps.slice(0,l).reduce((a,b)=>a+b,0);
export function ageEconomy(age,levels,style,island) {
  const mods=Object.entries(levels).flatMap(([k,l])=>perks[k].mods.map(m=>({...m,value:levelSteps(m,l)})));
  function stat(id,base,scope=()=>true) {
    let flat=0,pct=0;
    for(const m of mods) if(m.id===id && scope(m)) { if(m.percent) pct+=m.value; else flat+=m.value; }
    return (base+flat)*(1+pct);
  }
  const global=ageYields[age]+stat(0,1)-1;
  const capacity=Math.max(1,Math.floor(stat(10,houseSlots)+1e-6));
  const perBuilding=mods.filter(m=>m.id===17);
  const grants=Array.from({length:5},(_,r)=>stat(21,0,m=>m.cur===r));
  const tax=Array.from({length:5},(_,r)=>stat(22,0,m=>m.cur===r));
  const sourceData={};
  for(const [k,d] of Object.entries(sources)) {
    const production=Array.from({length:6},(_,r)=>{
      if(!d.yields[r]) return [0,0];
      const applies=m=>(m.any || m.role===r) && d.cur===m.cur && (!m.source || m.source===k);
      const flat=mods.filter(m=>m.id===1&&!m.percent&&applies(m)).reduce((a,m)=>a+m.value,d.yields[r]);
      const percent=mods.filter(m=>m.id===1&&m.percent&&applies(m)).reduce((a,m)=>a+m.value,1);
      return [flat,percent];
    });
    sourceData[k]={cur:d.cur,production,regrow:Math.max(1,stat(5,d.regrow,m=>!m.source||m.source===k))};
  }
  const speed=stat(2,1,m=>m.any), stamina=stat(4,1), rest=stat(3,1);
  const contactBudget=style.hits*speed*(stamina/(stamina+.35*rest))*1.35;
  const wildlife=island.wild;
  const naturals=k=>wildlife[k]??0;
  // Discount distant wild patches as the island expands. A cultivated site is placed on purpose.
  const wildPatch=n=>n/(1+Math.max(0,n-2)*.20);
  const local=k=>wildPatch(naturals(k));
  const marketHits=1+.20*(stat(11,baseMarketHits)-1);
  const den=(source,base)=>Math.max(1,Math.floor(stat(12,base,m=>!m.source||m.source===source)));
  const flock=den('Goose',geese), herd=den('Alpaka',alpacas);
  const standardCap=k=>60*sources[k].hits/sourceData[k].regrow;
  const extra=mods.filter(m=>m.id===18 && !m.percent);
  const brambles=Object.keys(levels).some(k=>perks[k].id==='bramble_rails');
  const rice=Object.keys(levels).some(k=>perks[k].id==='unlock_rice_paddy');
  const speedByRole=Array.from({length:6},(_,r)=>stat(2,1,m=>!m.any&&m.role===r));
  function rates(n, demand) {
    const population=capacity*(n.House+1);
    const missed=9+Math.sqrt(island.free)*.48;
    // Rates below are opportunities per minute capped by authored refill, crew and assumed contact quality.
    const raw=[];
    function source(k,count,exposure,cap,amount=1,building=k) {
      if(count>0) raw.push({k,count,exposure:count*exposure,cap:count*cap,amount,building,d:sourceData[k]});
    }
    for(const k of ['Bush','Mushrooms','Birch','Rock']) source(k,local(k),.85,standardCap(k));
    source('Tree',wildPatch(naturals('Tree')+4*naturals('Forest')),.48,standardCap('Tree'));
    source('Fox',local('Hole_Fox')*den('Fox',1),.82,2); source('Boar',local('Hole_Boar')*den('Boar',1),.82,2);
    for(const k of crops) source(k,n[k],1.95*style.field,standardCap(k));
    source('Quarry',n.Quarry,1.5,standardCap('Quarry'));
    source('RicePaddy',n.RicePaddy,1.3*style.field,60/(riceGrow+sourceData.RicePaddy.regrow)*.78);
    source('Market',n.Market,2.1,marketRate/marketHits,marketHits);
    source('Goose',n.GooseCoop*flock,.83,2,1,'GooseCoop');
    source('Alpaka',n.Stable*herd,.97,standardCap('Alpaka'),1,'Stable');
    source('Mill',n.Mill,1.6*style.workshop,millRate/Math.min(3,sackBatch),Math.min(3,sackBatch));
    source('Sawmill',n.Sawmill,2.05*style.workshop,30,.76);
    source('Bloomery',n.Bloomery,1.9*style.workshop,12,1/(1+charges));
    source('Smithy',n.Smithy,2.1*style.workshop,12);
    source('Sluice',n.Sluice,1.3*style.workshop,60/(sluiceStages.length*sluiceStep),sluiceStages.at(-1));
    source('Tavern',n.Tavern,1.6,Math.min(12,60*population/(tavernCycle*Math.max(1,n.Tavern))));
    if(brambles) source('Bramble',n.Fence,.18,standardCap('Bramble'),1,'Fence');
    const perResource=[0,0,0,0,0];
    for(const m of perBuilding) perResource[m.cur]+=m.value*(m.building ? ((n[m.building]??wildlife[m.building]??0)+Number(m.building==='House')) : sum(Object.values(n))+1);
    // Both crops are passable. A planted strip can pay along the way to a rock or a workshop.
    // A resident has a finite crossing budget shared by all planted fields, as well as stop contacts.
    const planted=s=>s.k==='Wheat'||s.k==='Bamboo'||s.k==='RicePaddy';
    const fieldDenom=Array(6).fill(4+.46*Math.sqrt(island.free));
    const workerWeight=[.6,0,0,0,0,0], denom=Array(6).fill(missed);
    for(let r=0;r<6;r++) {
      if(r && !n[racks[r]]) continue;
      let productive=0, fieldWork=0;
      for(const s of raw) {
        const [flat,pct]=s.d.production[r];
        // An incompatible encounter still consumes part of the route.
        const opportunity=s.exposure*flat*(pct+perResource[s.d.cur])*s.amount*demand[s.d.cur];
        if(planted(s)) { fieldDenom[r]+=s.exposure*(flat ? 1 : .15); fieldWork+=opportunity; continue; }
        denom[r]+=s.exposure*(flat ? 1 : .33); productive+=opportunity;
      }
      // Tools limit concurrency. Once the desired shifts can be staffed, another idle tool
      // adds no income. Racks do not create workers or manufacture demand for their own jobs.
      if(r) workerWeight[r]=.26+Math.sqrt(Math.max(0,productive/denom[r]+.75*fieldWork/fieldDenom[r]))*1.7;
    }
    // Allocate fractional outings among ordinary workers and the available tools. One tool can equip
    // at most one resident and all six assignments sum to the available population.
    const workers=[population,0,0,0,0,0], active=workerWeight.map((w,i)=>w>0?i:-1).filter(i=>i>=0);
    let remaining=population;
    while(active.length) {
      const total=sum(active.map(i=>workerWeight[i]));
      const over=active.find(i=>i!==0 && remaining*workerWeight[i]/total>n[racks[i]]);
      if(over===undefined) { for(const i of active) workers[i]=remaining*workerWeight[i]/total; break; }
      workers[over]=n[racks[over]]; remaining-=workers[over]; active.splice(active.indexOf(over),1);
    }
    const contact=contactBudget*(1+style.routing*(.09*(1-Math.exp(-n.Fence/8))+.10*Math.min(n.Bridge,island.riverSections)/Math.max(1,island.riverSections)));
    const visits=workers.map((w,r)=>w*contact*speedByRole[r]/denom[r]);
    const crosses=workers.map((w,r)=>w*contact*speedByRole[r]*.75/fieldDenom[r]);
    const result=tax.map(t=>t*population*.8*global);
    for(const s of raw) {
      let hits=0,earn=0;
      for(let r=0;r<6;r++) {
        const [flat,pct]=s.d.production[r];
        if(!flat || !workers[r]) continue;
        const h=(planted(s)?crosses[r]:visits[r])*s.exposure; hits+=h;
        earn+=h*flat*Math.max(0,pct+perResource[s.d.cur]);
      }
      if(!hits) continue;
      const cap=Math.min(1,s.cap/hits);
      result[s.d.cur]+=cap*earn*s.amount*global;
      for(const m of extra) if(m.building===s.building) result[m.cur]+=cap*hits*s.amount*m.value*global;
    }
    return result;
  }
  return {rates,rice,grants,capacity};
}
