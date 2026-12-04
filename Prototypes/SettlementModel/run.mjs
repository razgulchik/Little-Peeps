import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {gunzipSync} from 'node:zlib';
import {parseArgs} from 'node:util';
import {directory,keys,defs,dry,ages,currencies} from './game-data.mjs';
import {styles} from './production.mjs';
import {defaultFill,simulate} from './simulate.mjs';
import {writeExample} from './example.mjs';

const {values}=parseArgs({options:{
  seeds:{type:'string',default:'240'},out:{type:'string'},traffic:{type:'string',default:'1'},fill:{type:'string',default:String(defaultFill)},
  mix:{type:'string',default:'1,1,1'},'no-drafts':{type:'boolean',default:false},trace:{type:'string'}
}});
const count=Number(values.seeds), traffic=Number(values.traffic), fill=Number(values.fill);
assert(Number.isFinite(fill)&&fill>0&&fill<=100,'Use a fill percentage greater than 0 and at most 100');
const out=path.resolve(values.out??(fill===20?directory:path.join(directory,`fill-${fill}`)));
assert(Number.isInteger(count)&&count>=1&&count<=240,'Use 1–240 seeds'); assert(Number.isFinite(traffic)&&traffic>0);
const weights=values.mix.split(',').map(Number);
assert(weights.length===styles.length && weights.every(w=>Number.isFinite(w)&&w>=0) && weights.some(w=>w>0),
  'Supply nonnegative crop, expansion and workshop weights with a positive total');
const islands=JSON.parse(gunzipSync(fs.readFileSync(path.join(directory,'islands.json.gz'))));
const histories=[];
const exampleSeed=24, exampleProfile=1;
for(let seed=1;seed<=count;seed++) {
  const zones=islands[String(seed).padStart(3,'0')]; assert.equal(zones.length,20);
  for(const profile of styles.keys()) {
    const trace=!!values.trace || (seed===exampleSeed && profile===exampleProfile);
    histories.push(simulate(zones,seed,profile,{quota:fill/100,traffic,drafts:!values['no-drafts'],trace}));
  }
}
const sum=a=>a.reduce((s,v)=>s+v,0);
function weightedMean(values,weights) {
  return values.length?sum(values.map((v,i)=>v*weights[i]))/sum(weights):null;
}
function distribution(values,weights) {
  const sorted=values.map((value,i)=>[value,weights[i]]).sort((a,b)=>a[0]-b[0]);
  const mass=sum(weights);
  function at(q) {
    if(!sorted.length) return null;
    let carried=0;
    for(const [v,w] of sorted) { carried+=w; if(carried>=mass*q-1e-10*mass) return v; }
    return sorted.at(-1)[0];
  }
  return [weightedMean(values,weights),at(.10),at(.50),at(.90)];
}
function csv(rows) {
  const quote=x=>('"'+String(x).replaceAll('"','""')+'"');
  return rows.map(row=>row.map(v=>v===null?'':typeof v==='number'?Number(v.toFixed(5)):quote(v)).join(',')).join('\n')+'\n';
}
const groups=['All styles',...styles.map(s=>s.name)], summaries={},firsts={};
const byAge=[['Style','Age','Histories','Mean free dry cells','Mean paid dry cells','Mean individual occupation fraction','Rounded quota met',
  'Mean cumulative building spend net of sales','Mean cumulative age spend',...currencies.map(c=>'Mean cumulative building '+c)]];
const byBuilding=[['Style','Age','Histories','Building','Dry cells per copy','Opening mean paid copies','New purchases, mean','Sales, mean',
  'Closing mean paid copies','Closing P10','Closing median','Closing P90','Fraction owning a paid copy','Mean occupied dry cells',
  'Construction currency','Mean cumulative spend on this building net of sales']];
for(const [index,group] of groups.entries()) {
  const h=histories.filter(run=>index?run.profile===index-1:weights[run.profile]>0);
  const weight=run=>index?1:weights[run.profile];
  summaries[group]=[]; firsts[group]={};
  for(const [shop,crop] of [['Mill','wheat'],['Sawmill','bamboo']]) {
    const buyers=h.filter(s=>s.first[shop]),first=buyers.map(s=>s.first[shop]),w=buyers.map(weight);
    firsts[group][shop]={buyers:first.length,runs:h.length,age:distribution(first.map(f=>f.age),w),fields:distribution(first.map(f=>f[crop]),w)};
  }
  for(let age=1;age<=20;age++) {
    const reached=h.filter(run=>run.rows.length>=age),stage=reached.map(run=>run.rows[age-1]),w=reached.map(weight);
    assert(stage.length>0,`No histories reached age ${age}`);
    const avg=f=>weightedMean(stage.map(f),w);
    const budget=avg(r=>sum(r.spent)),agePaid=avg(r=>sum(r.ageSpend)),capital=currencies.map((_,r)=>avg(s=>s.spent[r]));
    const free=avg(r=>r.free),used=avg(r=>r.used),occ=avg(r=>r.used/r.free),met=stage.filter(r=>r.target===r.used).length;
    const ageTotal=ages.slice(1,age+1).reduce((v,c)=>v+sum(c),0); assert(Math.abs(agePaid-ageTotal)<1e-6);
    byAge.push([group,age,stage.length,free,used,occ,met,budget,agePaid,...capital]);
    const buildings={};
    for(const k of keys) {
      const size=dry.includes(k)?defs[k].claims.length:0, stats=distribution(stage.map(r=>r.n[k]),w);
      const start=avg(r=>r.start[k]),added=avg(r=>r.bought[k]),sold=avg(r=>r.sold[k]),owned=avg(r=>Number(r.n[k]>0));
      assert(Math.abs(start+added-sold-stats[0])<1e-8);
      const spend=avg(r=>r.structureSpend[k]);
      buildings[k]={start,added,sold,mean:stats[0],lo:stats[1],median:stats[2],hi:stats[3],owned,spend};
      byBuilding.push([group,age,stage.length,defs[k].name,size,start,added,sold,...stats,owned,stats[0]*size,currencies[defs[k].cur],spend]);
    }
    assert(Math.abs(sum(dry.map(k=>buildings[k].mean*defs[k].claims.length))-used)<1e-8);
    assert(Math.abs(sum(keys.map(k=>buildings[k].spend))-budget)<1e-6);
    summaries[group].push({age,n:stage.length,free,used,occ,met,budget,agePaid,capital,buildings,
      rice:avg(r=>Number(r.rice)),population:avg(r=>r.population)});
  }
}
const report={groups,summaries,firsts,keys,display:Object.fromEntries(keys.map(k=>[k,defs[k].name])),
  sizes:Object.fromEntries(keys.map(k=>[k,dry.includes(k)?defs[k].claims.length:0])),count,traffic,weights,fill,drafts:!values['no-drafts']};
fs.mkdirSync(out,{recursive:true});
fs.writeFileSync(path.join(out,'building-counts.csv'),csv(byBuilding));
fs.writeFileSync(path.join(out,'age-totals.csv'),csv(byAge));
const template=fs.readFileSync(path.join(directory,'report-template.html'),'utf8');
const readme=path.relative(out,path.join(directory,'README.md')).split(path.sep).map(encodeURIComponent).join('/');
const example=histories.find(h=>h.seed===exampleSeed && h.profile===exampleProfile);
const exampleFile='example-build-ages-1-10.html';
if(example) writeExample(path.join(out,exampleFile),example,islands[String(exampleSeed).padStart(3,'0')],fill);
const exampleLink=example?`<a href="${exampleFile}">Follow one town through Ages I–X</a>`:'';
fs.writeFileSync(path.join(out,'settlements-by-age.html'),template.replace('MODEL_README',readme).replace('MODEL_EXAMPLE_LINK',exampleLink)
  .replace('MODEL_REPORT_DATA',JSON.stringify(report).replaceAll('<','\\u003c')));
if(values.trace) {
  fs.mkdirSync(path.dirname(path.resolve(values.trace)),{recursive:true});
  fs.writeFileSync(values.trace,JSON.stringify(histories.map(h=>({seed:h.seed,profile:h.profile,steps:h.trace}))));
}
const agesReached=histories.filter(h=>h.rows.length===20).length;
const missed=histories.flatMap(h=>h.rows.filter(r=>r.used!==r.target).map(r=>[h.seed,h.profile,r.age,r.used,r.target]));
console.log(JSON.stringify({fill,completed:agesReached,histories:histories.length,ageSnapshots:histories.reduce((s,h)=>s+h.rows.length,0),
  quotaMisses:missed.length,examples:missed.slice(0,10),profiles:groups.slice(1),firsts:firsts['All styles']}));
