// Placed grids (phase 6): areas, explicit rows with fr, line numbers and spans across rows; the cells Chrome resolved
// are kept (itemRule.area), unsupported combinations stay static with the reason.
// node "Tools~/tests/grid.test.mjs"
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const here=path.dirname(fileURLToPath(import.meta.url));
const compiler=path.join(here,'..','viceui.mjs');
const fixtures=path.join(here,'fixtures');
const work=fs.mkdtempSync(path.join(fixtures,'.grid-'));
const compile=(file,mode='build')=>{
 const r=spawnSync(process.execPath,[compiler,file,path.join(work,'out'),mode,'--json'],{encoding:'utf8',maxBuffer:64e6,windowsHide:true});
 try{return JSON.parse(r.stdout)}catch{throw Error('compiler output: '+r.stdout.slice(0,400)+r.stderr.slice(0,400))}
};
const source=fs.readFileSync(path.join(fixtures,'Grid.html'),'utf8').replaceAll('url(fonts/','url(../fonts/');
const variant=(name,html)=>{const f=path.join(work,name+'.html');fs.writeFileSync(f,html);return f};
const nodes=file=>{const all=new Map();(function f(n){all.set(n.id,n);for(const c of n.children||[])f(c)})(JSON.parse(fs.readFileSync(file,'utf8')));return all};
try{
 const report=compile(path.join(fixtures,'Grid.html'));
 assert.equal(report.ok,true,JSON.stringify(report.issues));
 assert.ok(!report.issues.some(i=>['VUI061','VUI031'].includes(i.code)),JSON.stringify(report.issues));
 const all=nodes(path.join(work,'out','Grid.json'));
 const app=all.get('app').layouts[0];
 assert.deepEqual([app.placed,app.tracks,app.rowTracks],[true,[260,-1],[0,-1,0]]);
 assert.deepEqual(['head','side','body','foot'].map(id=>all.get(id).items[0].area),[[0,2,0,1],[0,1,1,1],[1,1,1,1],[0,2,2,1]]);
 // The icon spans both rows of its card and keeps its own height; the name stretches over its cell.
 const icon=all.get('c1-icon').items[0];
 assert.deepEqual([icon.area,icon.y.auto,icon.y.size],[[0,1,0,2],false,64]);
 assert.equal(all.get('c1-name').items[0].y.auto,true);
 // Line numbers and spans: a card placed with grid-column and grid-row.
 const lines=compile(variant('Lines',source.replace('.icon{grid-area:icon;','.icon{grid-column:1 / 2;grid-row:1 / span 2;').replace('.card h3{grid-area:name;','.card h3{grid-column:2;grid-row:1;').replace('.card p{grid-area:price;','.card p{grid-column:-2;grid-row:2;')));
 assert.equal(lines.ok,true,JSON.stringify(lines.issues));
 const placed=nodes(path.join(work,'out','Lines.json'));
 assert.deepEqual(['c1-icon','c1-name','c1-price'].map(id=>placed.get(id).items[0].area),[[0,1,0,2],[1,1,0,1],[1,1,1,1]]);
 // An item centred inside its area and a list in a placed grid stay where Chrome put them, with the reason.
 const centred=compile(variant('Centred',source.replace('.icon{grid-area:icon;','.icon{grid-area:icon;align-self:center;')),'validate');
 assert.match(centred.issues.find(i=>i.code==='VUI061'&&i.id==='c1')?.message||'',/align-self/,JSON.stringify(centred.issues.map(i=>[i.code,i.id])));
 // A dense catalog of auto-filled columns stays live: its rows are placed again at runtime (no line given in the CSS).
 const dense=compile(variant('Dense',source.replace('.catalog{display:grid;','.catalog{display:grid;grid-auto-flow:row dense;')));
 assert.equal(dense.ok,true,JSON.stringify(dense.issues));
 const packed=nodes(path.join(work,'out','Dense.json'));
 assert.deepEqual([packed.get('catalog').layouts[0].dense,packed.get('catalog').layouts[0].track,packed.get('c1').items[0].definite],[true,220,0]);
 // Container queries are applied as at export and reported (VUI068): Unity does not switch them at runtime.
 // Container queries become container states; a condition Unity cannot switch is reported (VUI068).
 const queried=compile(variant('Queried',source.replace('</style>','.body{container-type:inline-size}@container (max-width: 1400px){.catalog{gap:4px}}</style>')));
 assert.equal(queried.ok,true,JSON.stringify(queried.issues));
 const states=nodes(path.join(work,'out','Queried.json'));
 assert.deepEqual(states.get('body').container,{bounds:[1400.001],natural:1});
 assert.deepEqual(states.get('catalog').cq.map(c=>c.layoutRule.gapX),[4,12]);
 const odd=compile(variant('Odd',source.replace('</style>','.body{container-type:size}@container (orientation: portrait){.catalog{gap:4px}}</style>')),'validate');
 assert.deepEqual([...new Set(odd.issues.filter(i=>i.code==='VUI068').map(i=>i.id))],['body']);
 console.log('Grid OK — areas, fr rows, row spans with own heights, line numbers, unsupported alignment kept static, dense lists live, @container states');
}finally{fs.rmSync(work,{recursive:true,force:true})}
