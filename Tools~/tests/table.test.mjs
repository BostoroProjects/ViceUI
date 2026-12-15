// Tables (phase 6): a live table (rows stack, cells keep their column widths and stretch to the tallest cell), header
// cells sticky inside the table, unsupported tables kept static with the reason, auto column widths reported.
// node "Tools~/tests/table.test.mjs"
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const here=path.dirname(fileURLToPath(import.meta.url));
const compiler=path.join(here,'..','viceui.mjs');
const fixtures=path.join(here,'fixtures');
const work=fs.mkdtempSync(path.join(fixtures,'.table-'));
const compile=(file,mode='build')=>{
 const r=spawnSync(process.execPath,[compiler,file,path.join(work,'out'),mode,'--json'],{encoding:'utf8',maxBuffer:64e6,windowsHide:true});
 try{return JSON.parse(r.stdout)}catch{throw Error('compiler output: '+r.stdout.slice(0,400)+r.stderr.slice(0,400))}
};
const source=fs.readFileSync(path.join(fixtures,'Table.html'),'utf8').replaceAll('url(fonts/','url(../fonts/');
const variant=(name,html)=>{const f=path.join(work,name+'.html');fs.writeFileSync(f,html);return f};
try{
 const report=compile(path.join(fixtures,'Table.html'));
 assert.equal(report.ok,true,JSON.stringify(report.issues));
 assert.deepEqual(report.recognized.tables,['prices']);
 assert.ok(!report.issues.some(i=>['VUI061','VUI067','VUI031'].includes(i.code)),JSON.stringify(report.issues));
 const json=JSON.parse(fs.readFileSync(path.join(work,'out','Table.json'),'utf8'));
 const all=new Map();(function f(n){all.set(n.id,n);for(const c of n.children||[])f(c)})(json);
 const table=all.get('prices');
 // The header row paints over the body that scrolls under it, the layout keeps the document order.
 assert.deepEqual(table.children.map(c=>c.id),['rows','prices.tfoot','prices.thead']);
 assert.equal(table.layouts[0].ordered,true);
 assert.deepEqual(table.layouts.map(l=>[l.mode,l.gapY,l.top]),[['column',2,2]]);
 assert.deepEqual(all.get('r1').layouts.map(l=>[l.mode,l.gapX]),[['row',2]]);
 assert.deepEqual(['n1','p1','total'].map(id=>[all.get(id).items[0].x.auto,Math.round(all.get(id).items[0].x.size)]),[[false,514],[false,120],[false,636]]);
 assert.deepEqual(all.get('h1').sticky,{on:true,top:0,limit:'prices'});
 assert.equal(all.get('rows').repeat,'rows');
 // table-layout:auto with bound texts: the column widths are Chrome's for the exported texts (VUI067).
 const auto=compile(variant('Auto',source.replace('table-layout:fixed;','')),'validate');
 assert.deepEqual([...new Set(auto.issues.filter(i=>i.code==='VUI067').map(i=>i.id))],['prices']);
 // A table with a caption keeps the table where Chrome put it, with the reason.
 const spans=compile(variant('Span',source.replace(' data-list="rows"','').replace(/ data-row="r\d"/g,'').replace('<table id="prices">','<table id="prices"><caption id="cap">Прайс</caption>')),'validate');
 assert.match(spans.issues.find(i=>i.code==='VUI061'&&i.id==='prices')?.message||'',/caption/,JSON.stringify(spans.issues.map(i=>[i.code,i.id,i.message.slice(0,140)])));
 console.log('Table OK — live rows and cells, sticky header cells inside the table, list body, VUI067, a captioned table kept static');
}finally{fs.rmSync(work,{recursive:true,force:true})}
