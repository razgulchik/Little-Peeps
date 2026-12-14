import assert from 'node:assert/strict';
import fs from 'node:fs';
import {ages, currencies, defs, emptyStock, keys, perks, price, startingWallet, stride} from './game-data.mjs';
import {styles} from './production.mjs';

const roman=['I','II','III','IV','V','VI','VII','VIII','IX','X'];
const escape=value=>String(value).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;');
const amounts=values=>values.map((value,i)=>value?`${value} ${currencies[i]}`:'').filter(Boolean).join(' + ');
function table(columns,rows) {
  const head=columns.map(c=>`<th scope="col">${escape(c)}</th>`).join('');
  const body=rows.map(([first,...rest])=>
    `<tr><th scope="row">${escape(first)}</th>${rest.map(v=>`<td>${escape(v)}</td>`).join('')}</tr>`).join('\n');
  return `<div class="scroll"><table><thead><tr>${head}</tr></thead><tbody>${body}</tbody></table></div>`;
}

export function writeExample(file,run,zones,fill) {
  const stock=emptyStock(),overview=[],sections=[];
  const rows=run.rows.slice(0,10), last=rows.at(-1);
  let transactions=0,sales=0,previousSpend=currencies.map(()=>0);
  for(const row of rows) {
    const age=roman[row.age-1], biome=row.age===1?'Meadow Start':['Meadow','Forest','Desert'][zones[row.age-1].terrain];
    const ledger=[], spending=currencies.map(()=>0);
    for(const [,key,pos,change] of run.trace.filter(([a])=>a===row.age)) {
      const d=defs[key], sale=change<0;
      const quote=price(key,sale?stock[key]-1:stock[key]);
      const cost=sale?-quote*d.refund:quote;
      stock[key]+=change;
      assert(stock[key]>=0);
      spending[d.cur]+=cost;
      const origin=d.edge?Math.floor(pos/2):pos;
      const coords=`${origin%stride-128}, ${Math.floor(origin/stride)-128}`;
      ledger.push([++transactions,(sale?'Sell ':'')+d.name,stock[key]+Number(key==='House'),
        `${Math.abs(cost)} ${currencies[d.cur]}${sale?' refunded':''}`,coords,d.edge?(pos%2?'Horizontal':'Vertical'):'—']);
      if(sale) sales++;
    }
    assert.deepEqual(stock,row.n);
    assert.deepEqual(spending,row.spent.map((v,i)=>v-previousSpend[i]));
    previousSpend=row.spent;
    overview.push([age,biome,amounts(ages[row.age])||'Free',amounts(spending)||'0',stock.Wheat,stock.Bamboo,row.houses,
      `${row.used} / ${row.free}`,row.perk?perks[row.perk].title:'—']);
    const inventory=keys.map(k=>[defs[k].name,stock[k]+Number(k==='House')]).filter(([,count])=>count>0)
      .map(([name,count])=>`${name} ×${count}`).join(', ');
    sections.push(`<section id="age-${row.age}"><h2>Age ${age} · ${biome}</h2>
      ${table(['Order','Building','Copies after transaction','Price','Grid x, y','Fence direction'],ledger)}
      <p><strong>Closing town.</strong> ${escape(inventory)}, plus the starter Pier.</p></section>`);
  }
  const title=`One settlement through Ages I–${roman[last.age-1]} at ${fill}% fill`;
  fs.writeFileSync(file,`<!doctype html>
<html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Little Peeps · ${title}</title>
<style>
  :root { color-scheme:light dark; --bg:light-dark(#fafbf8,#142119); --ink:light-dark(#192b21,#edf4ee); --soft:light-dark(#4c5e53,#c0d2c5); --line:light-dark(#c6d3c8,#405547); --link:light-dark(#285d3d,#a6d5ae) }
  *{box-sizing:border-box} body{margin:auto;max-width:1250px;padding:24px clamp(14px,4vw,50px) 55px;background:var(--bg);color:var(--ink);font:16px/1.5 system-ui,sans-serif}
  h1,h2{line-height:1.2;letter-spacing:-.025em} h2{margin:1.5em 0 .5em} p{max-width:93ch;color:var(--soft)} strong{color:var(--ink)} a{color:var(--link)}
  .scroll{overflow-x:auto}table{width:100%;border-collapse:collapse;font-variant-numeric:tabular-nums;font-size:.9rem}th,td{text-align:left;border-bottom:1px solid var(--line);padding:.4em .6em}thead th{color:var(--link)}
  @media print{body{max-width:none;padding:0;font-size:10pt} table{font-size:9pt}.scroll{overflow:visible}section{break-inside:avoid}}
</style><main>
<h1>${title}</h1>
<p>Seed ${run.seed} uses the ${styles[run.profile].name.toLowerCase()} style. The town starts with ${amounts(startingWallet)}, one House and a Pier. The fill target uses all dry cells available before paid construction. Water, natural obstacles and starter footprints are excluded. Fences occupy edges and Bridges span water.</p>
<h2>Age fees, construction and standing crops</h2>
${table(['Age','New biome','Fee to enter','Spent on buildings this age','Wheat','Bamboo','Houses incl. starter','Paid / free dry cells','Perk drawn'],overview)}
<p><strong>Through Age ${roman[last.age-1]}, construction cost ${amounts(last.spent)}.</strong> Age fees totaled ${amounts(last.ageSpend)||'0'}.</p>
<h2>All ${transactions} ${sales?'transactions':'purchases'} in order</h2>
<p>Coordinates give the placement origin. House counts include the starter House. Each age ends with the complete inventory.</p>
${sections.join('\n')}
<p><a href="settlements-by-age.html">Explore all buildings and ages at ${fill}% fill</a></p>
</main></html>\n`);
}
