import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

export const directory = path.dirname(fileURLToPath(import.meta.url));
const assets = path.resolve(directory, '../../Assets/Little Peeps');
const scripts = path.join(assets, 'ScriptableObjects');
const read = file => fs.readFileSync(file, 'utf8');
const field = (s, k, fallback = '') => s.match(new RegExp('^[ \\t]*' + k + ':[ \\t]*(.*)$', 'm'))?.[1].trim() ?? fallback;
const number = (s, k, fallback = 0) => Number(field(s, k, fallback));
function files(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(entry => {
    const file = path.join(dir, entry.name);
    return entry.isDirectory() ? files(file) : entry.name.endsWith('.asset') ? [file] : [];
  });
}
const guidName = new Map();
const inFolder = name => files(path.join(scripts, name)).sort();
for (const file of [...inFolder('StructureDef'), ...inFolder('ResourceSourceDef'), ...inFolder('Perks')])
  guidName.set(field(read(file + '.meta'), 'guid'), path.basename(file, '.asset'));
const resolve = text => guidName.get(text.match(/guid: (\w+)/)?.[1]);
const refs = text => [...text.matchAll(/^-?\s*- \{fileID: 11400000, guid: (\w+)/gm)].map(m => guidName.get(m[1]));
export const currencies = ['Food', 'Wood', 'Stone', 'Metal', 'Coins'];
function amounts(text) {
  const result = [0, 0, 0, 0, 0];
  for (const m of text.matchAll(/- resourceType: (\d+)\s+amount: ([\d.]+)/g)) result[+m[1]] += +m[2];
  return result;
}
export const keys = refs(read(path.join(scripts, 'BuildMode/Build Palette Def.asset')));
export const defs = {};
export const stride = 512;
for (const file of inFolder('StructureDef')) {
  const t = read(file);
  if (!field(t, 'id')) continue;
  const key = path.basename(file, '.asset');
  const [, w, h] = field(t, 'size').match(/x: (\d+), y: (\d+)/).map(Number);
  const mask = Buffer.from(field(t, 'cells'), 'hex');
  const shape = [];
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    if (mask.length !== w * h || !mask.some(Boolean) || mask[y * w + x]) shape.push(y * stride + x);
  }
  const terrain = Buffer.from(field(t, 'allowedTerrain'), 'hex');
  const allowed = [];
  for (let offset = 0; offset < terrain.length; offset += 4) allowed.push(terrain.readInt32LE(offset));
  const cost = amounts(t);
  assert(cost.filter(Boolean).length <= 1, 'Multiple cost currencies require a basket quote');
  const waterEdge = new Set();
  const ring = new Set();
  for (const p of shape) {
    for (const q of [p-1, p+1, p-stride, p+stride]) if (!shape.includes(q)) waterEdge.add(q);
    for (const dx of [-1, 0, 1]) for (const dy of [-1, 0, 1]) {
      const q = p + dx + stride * dy;
      if (!shape.includes(q)) ring.add(q);
    }
  }
  const border = number(t,'border');
  const claims = [...shape];
  if (border) {
    const all = new Set(shape);
    for (const p of shape) for (let x=-border;x<=border;x++) for(let y=-border;y<=border;y++) all.add(p+x+y*stride);
    claims.splice(0, claims.length, ...all);
  }
  defs[key] = {key, name: field(t, 'displayName') || key, shape, claims, waterEdge:[...waterEdge], ring:[...ring], allowed,
    water: !!number(t,'isWater'), onWater: !!number(t,'onWater'), edge: !!number(t,'placement'),
    nearWater: !!number(t,'needsWaterSide'), neighbours: refs(t.match(/  needsNeighbour:\s*\n((?:  - \{[^\n]+\r?\n)+)/)?.[1] ?? ''),
    age: Math.max(1,number(t,'requiredAge')), perk: !!number(t,'lockedUntilPerk'), max: number(t,'maxCount'),
    cur: Math.max(0,cost.findIndex(Boolean)), base: Math.max(...cost), flat: number(t,'costStepFlat'),
    pct: number(t,'costStepPercent'), exp: !!number(t,'exponentialCostGrowth'), refund:number(t,'sellRefundPercent',.5)};
}
export const dry = keys.filter(k => !defs[k].edge && !defs[k].onWater);
export const emptyStock = () => Object.fromEntries(keys.map(k => [k,0]));
assert(keys.length === new Set(keys).size && dry.length === 19);
// Match the single-precision arithmetic and the one rounding step in StructurePrice.At.
const f = Math.fround;
export function price(k, paid) {
  const d=defs[k], n=paid + Number(k==='House');
  const base=f(f(d.base)+f(n*f(d.flat)));
  const factor=d.exp ? f(Math.pow(Math.max(0,f(1+f(d.pct))),n)) : f(1+f(n*f(d.pct)));
  return Math.max(0,Math.floor(f(f(f(base*factor)+.5)+f(.0001))));
}
export const sources = {};
for (const file of inFolder('ResourceSourceDef')) {
  const t=read(file), yields=Array(6).fill(0);
  for (const m of t.matchAll(/- worker: (\d+)\s+amount: ([\d.]+)/g)) yields[+m[1]]=+m[2];
  sources[path.basename(file,'.asset')]={cur:number(t,'resource'),yields,regrow:number(t,'regrowTime'), hits:number(t,'hitsToDeplete')};
}
export const prefab = (key,prop) => {
  const t=read(path.join(assets,'Prefabs/Buildings',key+'.prefab'));
  const raw=field(t,prop); assert(raw.length,`Missing ${key}.${prop}`); return Number(raw);
};
export function prefabIntArray(key,prop) {
  const bytes=Buffer.from(field(read(path.join(assets,'Prefabs/Buildings',key+'.prefab')),prop),'hex');
  assert(bytes.length>0 && bytes.length%4===0);
  return Array.from({length:bytes.length/4},(_,i)=>bytes.readInt32LE(4*i));
}
export const ages=[null,[0,0,0,0,0]], ageYields=[null,1];
for (let a=2; a<=20; a++) {
  const t=read(path.join(scripts,`Ages/Age ${a}.asset`));
  ages.push(amounts(t));
  const modifiers=[...t.matchAll(/- id: (\d+)[\s\S]*?kind: (\d+)\s+value: ([-\d.]+)/g)];
  assert(modifiers.every(m=>m[1]==='0' && m[2]==='1'),'Age yield schema changed');
  ageYields.push(ageYields.at(-1)+modifiers.reduce((n,m)=>n + +m[3],0));
}
const schedule=read(path.join(scripts,'OfferingDef/Offering Schedule Def.asset'));
export const offerings=schedule.split(/^  - segments: /m).slice(1).map(amounts);
export const startingWallet=amounts(read(path.join(scripts,'StartConfig/Start Config.asset')));
export const perks={};
const active=refs(read(path.join(scripts,'Perks/Perk Catalogue Def.asset')));
for(const file of inFolder('Perks')) {
  const key=path.basename(file,'.asset'), t=read(file);
  if(!active.includes(key)) continue;
  const mods=t.split(/^  - id: /m).slice(1).map(block=>({
    id:Number(block.split(/\s/)[0]), role:number(block,'unitScope'), any:!!number(block,'anyProfession'),
    cur:number(block,'resourceScope'), source:resolve(field(block,'sourceScope')), building:resolve(field(block,'structureScope')),
    percent:!!number(block,'kind'), steps:[...(block.split('steps:')[1]??'').matchAll(/^    - ([-\d.]+)/gm)].map(m=>+m[1])}));
  perks[key]={id:field(t,'id'), key, title:field(t,'title',key), min:number(t,'minAge'),max:number(t,'maxAge'),grade:number(t,'grade'),weight:number(t,'weight'),
    levels:number(t,'levels',1),requires:resolve(field(t,'requires')),
    meta:field(t,'requiresUpgrade').includes('guid:'), mods};
}
export const choiceCount=number(read(path.resolve(assets,'../Scenes/SampleScene.unity')),'choicesOffered');
assert(choiceCount>0);
