import assert from 'node:assert/strict';
import { defs, stride } from './game-data.mjs';

const encode=(x,y)=>(y+128)*stride+x+128;
const north=stride;
export const steps=[1,-1,north,-north];
export function random(seed) {
  return () => {
    seed=(seed+0x6d2b79f5)>>>0;
    let x=Math.imul(seed^(seed>>>15),1|seed);
    x^=x+Math.imul(x^(x>>>7),61|x);
    return ((x^(x>>>14))>>>0)/4294967296;
  };
}
export class Island {
  terrain=new Map(); occupied=new Map(); water=new Set(); fences=new Set(); wild={}; buildings=[];
  free=0; used=0; riverSections=0;
  constructor(rng) { this.rng=rng; }
  expand(zone) {
    for(const [x,y] of zone.land) {
      assert(Math.max(Math.abs(x),Math.abs(y))<120);
      const p=encode(x,y); assert(!this.terrain.has(p)); this.terrain.set(p,zone.terrain);
    }
    let blocked=0, river=false;
    for(const feature of zone.features) {
      const d=defs[feature.key], p=encode(feature.x,feature.y);
      if(feature.key==='House') this.home=p;
      this.wild[feature.key]=(this.wild[feature.key]??0)+1;
      for(const delta of d.claims) {
        const cell=p+delta; assert(this.terrain.has(cell) && !this.occupied.has(cell));
        this.occupied.set(cell,feature);
        if(d.water) { this.water.add(cell); river=true; } blocked++;
      }
    }
    assert.equal(zone.land.length-blocked,zone.free);
    this.free+=zone.free; this.riverSections+=Number(river);
    // Place flexible cards off meadow/waterfront when possible; keep farms near the existing town.
    // Jitter prevents every run from making the identical row of plantings.
    const anchors=[this.home,...this.buildings.filter(b=>b.key==='House').map(b=>b.pos)];
    const rows=[...this.terrain.keys()].map(p=>{
      const distance=Math.min(...anchors.map(q=>Math.abs((q%stride)-(p%stride))+Math.abs(Math.floor(q/stride)-Math.floor(p/stride))));
      const waterfront=steps.some(step=>this.water.has(p+step));
      const base=.28*distance+this.rng()*3;
      return {p, regular:base+Number(waterfront)*5, flexible:base+Number(waterfront)*5+Number(this.terrain.get(p)===0)*4};
    });
    this.regular=rows.sort((a,b)=>a.regular-b.regular).map(r=>r.p);
    this.flexible=rows.sort((a,b)=>a.flexible-b.flexible).map(r=>r.p);
    this.indices={};
  }
  edgeLegal(edge) {
    const p=Math.floor(edge/2), q=p-(edge%2 ? north : 1);
    return !this.fences.has(edge) && (this.terrain.has(p)||this.terrain.has(q))
      && (!this.occupied.has(p)||this.occupied.get(p)!==this.occupied.get(q));
  }
  legal(k,p) {
    const d=defs[k];
    for(const a of d.claims) {
      const q=p+a;
      if(!this.terrain.has(q)) return false;
      if(d.onWater && d.shape.includes(a)) {
        if(!defs[this.occupied.get(q)?.key]?.water) return false;
      } else if(this.occupied.has(q)) return false;
      if(d.shape.includes(a) && d.allowed.length && !d.allowed.includes(this.terrain.get(q))) return false;
      if(this.fences.size && ((d.claims.includes(a+1) && this.fences.has((q+1)*2))
        || (d.claims.includes(a+north) && this.fences.has((q+north)*2+1)))) return false;
    }
    if(d.nearWater && !d.waterEdge.some(a=>this.water.has(p+a))) return false;
    return !d.neighbours.length || d.ring.some(a=>d.neighbours.includes(this.occupied.get(p+a)?.key));
  }
  site(k) {
    const d=defs[k], spots=(d.allowed.length===1 || d.nearWater) ? this.regular : this.flexible;
    for(let i=this.indices[k]??0;i<spots.length;i++) {
      const p=spots[i];
      if(!this.legal(k,p)) continue;
      if(d.onWater && ![1,north].some(step=>[p-step,p+step].every(q=>this.terrain.has(q)&&!this.water.has(q)))) continue;
      this.indices[k]=i; return p;
    }
    this.indices[k]=spots.length; return null;
  }
  fenceSite() {
    // Guide a peep along a productive strip, or enclose livestock. Fences can meet or flank a building.
    for(const b of this.buildings) {
      if(!['Wheat','Bamboo','GooseCoop','Stable','Sawmill'].includes(b.key)) continue;
      for(const q of defs[b.key].shape) {
        const p=b.pos+q;
        for(const edge of [p*2,(p+1)*2,p*2+1,(p+north)*2+1]) if(this.edgeLegal(edge)) return edge;
      }
    }
    return null;
  }
  reclaimable(k) {
    const d=defs[k]; let best=null;
    for(const p of this.regular) {
      const displaced=new Set(), edges=new Set();
      for(const a of d.claims) {
        const q=p+a, b=this.occupied.get(q);
        if(b) displaced.add(b);
        if(d.claims.includes(a+1) && this.fences.has(2*(q+1))) edges.add(2*(q+1));
        if(d.claims.includes(a+north) && this.fences.has(2*(q+north)+1)) edges.add(2*(q+north)+1);
      }
      if([...displaced].some(b=>b.pos===undefined || !(b.key==='Wheat'||b.key==='Bamboo'||b.key.startsWith('Rack_')))) continue;
      const cost=displaced.size+edges.size;
      if(!cost || (best&&cost>=best.cost)) continue;
      for(const b of displaced) for(const a of defs[b.key].claims) this.occupied.delete(b.pos+a);
      for(const e of edges) this.fences.delete(e);
      const fits=this.legal(k,p);
      for(const e of edges) this.fences.add(e);
      for(const b of displaced) for(const a of defs[b.key].claims) this.occupied.set(b.pos+a,b);
      if(fits) best={pos:p,cost,sales:[...displaced,...[...edges].map(pos=>({key:'Fence',pos}))]};
    }
    return best;
  }
  remove(k,p) {
    if(k==='Fence') { assert(this.fences.delete(p)); return; }
    const b=this.occupied.get(p); assert.equal(b?.key,k);
    this.buildings.splice(this.buildings.indexOf(b),1);
    for(const a of defs[k].claims) this.occupied.delete(b.pos+a);
    this.used-=defs[k].claims.length;
    this.indices={};
  }
  place(k,p) {
    if(k==='Fence') { assert(this.edgeLegal(p)); this.fences.add(p); return; }
    assert(this.legal(k,p),`Illegal ${k} placement`);
    const b={key:k,pos:p}; this.buildings.push(b);
    const d=defs[k]; for(const a of d.claims) this.occupied.set(p+a,b);
    if(!d.onWater) this.used+=d.claims.length;
  }
}
