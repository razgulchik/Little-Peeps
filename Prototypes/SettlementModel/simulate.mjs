import assert from 'node:assert/strict';
import { ages, defs, dry, emptyStock, keys, offerings, price, startingWallet } from './game-data.mjs';
import { Island, random } from './island.mjs';
import { ageEconomy, crops, drawPerk, styles } from './production.mjs';

const total=a=>a.reduce((s,x)=>s+x,0);
const normal=a=>{const s=total(a);return a.map(x=>x/(s||1));};
const offerMix=Array(5).fill(0);
for(const row of offerings) normal(row).forEach((v,r)=>offerMix[r]+=v/offerings.length);
function priorities(age,style,recent) {
  const current=normal(ages[Math.min(20,age+1)]), following=normal(ages[Math.min(20,age+2)]);
  // Construction keeps spending food and wood even in ages whose entry fee asks for neither.
  const prior=[16,20,11,2,1];
  const materials=normal(prior.map((v,r)=>v+recent[r]));
  if(age===20) return materials.map((v,r)=>.03+.55*v+.45*offerMix[r]);
  return materials.map((v,r)=>.03+(1-style.progress)*(.72*v+.28*offerMix[r])+
    style.progress*(.78*current[r]+.22*following[r]));
}
function waitFor(cost,wallet,rate) {
  return cost.reduce((wait,v,r)=>{
    const short=v-wallet[r];
    return short>1e-7 ? Math.max(wait,rate[r]>0 ? short/rate[r] : Infinity) : wait;
  },0);
}
const basket=(cur,amount)=>{const x=[0,0,0,0,0];x[cur]=amount;return x;};
const isShop=k=>!crops.includes(k)&&k!=='House'&&!k.startsWith('Rack_')&&k!=='Quarry';
export const defaultFill=40;
export function simulate(zones,seed,profile,settings={}) {
  // Independent streams preserve matched islands/tastes when running the no-draft sensitivity.
  const rng=random(91771*seed+profile*19609), perkRng=random(28933*seed+profile*7639);
  const island=new Island(random(51239*seed+profile*4423));
  const style={...styles[profile]};
  style.hits*= (.85+.30*rng())*(settings.traffic??1);
  const taste=Object.fromEntries(keys.map(k=>[k,.82+.36*rng()]));
  const fieldSplit=Math.exp((rng()-.5)*1.10); taste.Wheat*=fieldSplit; taste.Bamboo/=fieldSplit;
  const draftStart=2+Math.floor(perkRng()*2);
  const levels={}, n=emptyStock(), wallet=[...startingWallet], spent=Array(5).fill(0), ageSpend=Array(5).fill(0);
  const rows=[], first={}, trace=settings.trace?[]:null, structureSpend=emptyStock();
  const fillFraction=settings.quota??defaultFill/100;
  let elapsed=0;
  for(let age=1;age<=zones.length;age++) {
    island.expand(zones[age-1]);
    const start={...n};
    const draft=settings.drafts!==false && age>=draftStart && (age-draftStart)%2===0;
    const perk=draft?drawPerk(levels,age,perkRng,style):null;
    const economy=ageEconomy(age,levels,style,island);
    const earlier=rows.at(-3)?.spent??[0,0,0,0,0];
    const priority=priorities(age,style,spent.map((v,r)=>v-earlier[r])), target=Math.round(island.free*fillFraction);
    const next=age<20?ages[age+1]:[0,0,0,0,0];
    const output=()=>economy.rates(n,priority);
    let rate=output();
    const net=()=>rate.map(v=>v*(1-style.reserve));
    const gates=()=>next.map((cost,r)=>wallet[r]+1e-7<cost && rate[r]<=0);
    const bought=emptyStock(), sold=emptyStock();
    let routing=0, tryWorkshop=rng()<style.tryNew;
    function purchase(cost,acct) {
      const flow=net(), time=waitFor(cost,wallet,flow);
      assert(Number.isFinite(time),`Unfunded purchase on seed ${seed}, age ${age}`);
      elapsed+=time;
      for(let r=0;r<5;r++) {
        wallet[r]+=flow[r]*time-cost[r]; acct[r]+=cost[r];
        assert(wallet[r]>=-1e-6); wallet[r]=Math.max(0,wallet[r]);
      }
    }
    function choices(remaining,gateOnly=false) {
      const blocked=gates();
      const possible=[];
      for(const k of dry) {
        const d=defs[k];
        if(d.age>age || (d.perk&&!economy.rice) || (d.max&&n[k]>=d.max)) continue;
        if(d.claims.length>remaining && !gateOnly) continue;
        const quote=price(k,n[k]), cost=basket(d.cur,quote), funding=waitFor(cost,wallet,net());
        if(!Number.isFinite(funding)) continue;
        let pos=island.site(k),sales=[];
        if(pos===null&&!gateOnly) continue;
        n[k]++; const after=output(); n[k]--;
        const opens=blocked.some((b,r)=>b&&after[r]>0);
        if(gateOnly && !opens) continue;
        if(pos===null) {
          const site=island.reclaimable(k);
          if(!site) continue;
          pos=site.pos; sales=site.sales;
        }
        let benefit=0;
        for(let r=0;r<5;r++) benefit+=priority[r]*Math.log((.9+after[r])/(.9+rate[r]));
        // A player may try a new, working producer once. Specialized equipment needs useful work.
        if(isShop(k)&&!n[k]&&after.some((v,r)=>v>rate[r]+.05)) benefit+=style.explore;
        // A first rack and its later fields can be bought in either order. Repeats need current crew.
        if(!n[k]&&(k==='Rack_Farmer'||k==='Rack_Lumberjack')) benefit+=.025;
        const earnTime=quote/Math.max(.35,net()[d.cur]);
        const delay=1+(.65*funding+.35*earnTime)/style.horizon;
        const preference=taste[k]*(crops.includes(k)?style.field:isShop(k)?style.workshop:1);
        // People also compare the return on a cheap repeat with an expensive new building.
        // Treat a unit of a scarce construction currency as more expensive than one earned quickly.
        const meanRate=rate.filter(v=>v>0).reduce((s,x)=>s+x,0)/Math.max(1,rate.filter(v=>v>0).length);
        const equivalent=quote*Math.sqrt((1+meanRate)/(1+rate[d.cur]));
        const score=benefit*preference/(delay*Math.pow(2+equivalent,style.thrift)*(1+.23*(d.claims.length-1)));
        const field=k==='Wheat'||k==='Rack_Farmer'?'Wheat':k==='Bamboo'||k==='Rack_Lumberjack'?'Bamboo':null;
        let farmReturn=0;
        if(field && (!k.startsWith('Rack_') || (n[field]>0 && n[k]<(n.House+1)*economy.capacity))) {
          const r=field==='Wheat'?0:1;
          // For a player extending a working strip, measure incremental output of that resource.
          // Only fund the strip if its own gain repays the quote within the planning horizon.
          const gain=after[r]-rate[r];
          if(gain>0 && quote/gain<=style.horizon && funding<=.4)
            farmReturn=(gain/Math.max(1,quote))*taste[field]*(.75+priority[r]);
        }
        const trial=!n[k] && isShop(k) && age-d.age<=2 && funding<.65*style.horizon &&
          after.some((v,r)=>v>rate[r]+.15);
        possible.push({k,pos,cost,score,opens,funding,farmReturn,trial,sales});
      }
      return possible.sort((a,b)=>Number(b.opens)-Number(a.opens)||b.score-a.score);
    }
    function buy(option) {
      const {k,pos,cost}=option;
      if(!Object.hasOwn(first,k)) first[k]={age,wheat:n.Wheat,bamboo:n.Bamboo};
      purchase(cost,spent); structureSpend[k]+=cost[defs[k].cur];
      island.place(k,pos); n[k]++; bought[k]++;
      trace?.push([age,k,pos,1]); rate=output();
    }
    function sell(b) {
      const k=b.key,d=defs[k]; island.remove(k,b.pos); n[k]--; sold[k]++;
      const refund=price(k,n[k])*d.refund;
      wallet[d.cur]+=refund; spent[d.cur]-=refund; structureSpend[k]-=refund;
      trace?.push([age,k,b.pos,-1]); rate=output();
    }
    function clearForGate(k) {
      const needed=island.used+defs[k].claims.length-target;
      if(needed<=0) return true;
      // When an unavoidable six-cell Market overruns the rounded target, sell small replaceable fields.
      // Keep producers that constitute the last source of an age currency.
      const pool=island.buildings.filter(b=>crops.includes(b.key)).reverse();
      if(pool.length<needed) return false;
      for(const b of pool.slice(0,needed)) sell(b);
      return true;
    }
    while(island.used<target||gates().some(Boolean)) {
      const remaining=target-island.used;
      const options=choices(remaining);
      const gate=options[0]?.opens?options[0]:gates().some(Boolean)?choices(remaining,true)[0]:null;
      if(gate) {
        const spare=remaining-defs[gate.k].claims.length;
        const interim=gate.funding>.4 && options.find(o=>o.funding<.01 && o.farmReturn>0 &&
          defs[o.k].cur!==defs[gate.k].cur && defs[o.k].claims.length<=spare);
        if(interim) { buy(interim); continue; }
        for(const b of gate.sales) sell(b);
        if(!clearForGate(gate.k)) break;
        buy(gate); continue;
      }
      if(!options.length) break;
      let choice=options[0];
      if(tryWorkshop) {
        const newShops=options.filter(o=>o.trial);
        if(newShops.length) {
          const trial=newShops[Math.floor(rng()**2*newShops.length)];
          buy(trial); tryWorkshop=false; continue;
        }
      }
      const farm=options.filter(o=>o.farmReturn>0).sort((a,b)=>b.farmReturn-a.farmReturn)[0];
      if(farm && rng()<style.plant) { buy(farm); continue; }
      if(choice.funding>.25) {
        // While saving, a player can spend another currency on a useful building immediately.
        // Keep a fraction of the preferred option's value, then reconsider the whole plan.
        const ready=options.find(o=>o.funding<=.05 && o.score>Math.max(0,choice.score*.14)
          && (defs[o.k].cur!==defs[choice.k].cur || choice.funding>1));
        if(ready && rng()<Math.min(.98,.66+style.plant*.4)) choice=ready;
      }
      buy(choice);
    }
    // Water crossings and guiding edges are optional. Buy each only if the modeled additional
    // throughput earns the quote within the player's horizon and the previous town can fund it.
    while(routing<12) {
      const candidates=[];
      for(const k of ['Fence','Bridge']) {
        if(age<defs[k].age || (k==='Bridge'&&n[k]>=island.riverSections)) continue;
        const pos=k==='Fence'?island.fenceSite():island.site(k);
        if(pos===null) continue;
        const quote=price(k,n[k]), cost=basket(defs[k].cur,quote);
        n[k]++; const after=output(); n[k]--;
        const gain=after.reduce((s,v,r)=>s+(v-rate[r])*priority[r],0);
        const payback=quote*priority[defs[k].cur]/Math.max(1e-12,gain);
        if(payback<style.horizon*style.routing && waitFor(cost,wallet,net())<style.horizon*.25)
          candidates.push({k,pos,cost,score:1/payback});
      }
      if(!candidates.length) break;
      buy(candidates.sort((a,b)=>b.score-a.score)[0]); routing++;
    }
    assert.equal(island.used,dry.reduce((s,k)=>s+n[k]*defs[k].claims.length,0));
    assert.equal(island.terrain.size-island.occupied.size,island.free-island.used);
    for(const k of keys) assert.equal(n[k],start[k]+bought[k]-sold[k]);
    const reachesNext=Number.isFinite(waitFor(next,wallet,net()));
    rows.push({age,start,n:{...n},bought,sold,free:island.free,used:island.used,target,
      spent:[...spent],structureSpend:{...structureSpend},ageSpend:[...ageSpend],perk,rice:economy.rice,houses:n.House+1,population:(n.House+1)*economy.capacity,
      elapsed,reachesNext});
    if(!reachesNext) break;
    if(age<20) {
      purchase(next,ageSpend);
      economy.grants.forEach((v,r)=>wallet[r]+=v);
    }
  }
  return {seed,profile,rows,first,trace};
}
