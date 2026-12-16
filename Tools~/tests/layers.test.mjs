// Layers (phase 6): painting order by z-index and stacking contexts, click areas, group opacity.
// node "Tools~/tests/layers.test.mjs"
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const here=path.dirname(fileURLToPath(import.meta.url));
const compiler=path.join(here,'..','viceui.mjs');
const fixtures=path.join(here,'fixtures');
const work=fs.mkdtempSync(path.join(fixtures,'.layers-'));
const compile=(file,mode='build')=>{
 const r=spawnSync(process.execPath,[compiler,file,path.join(work,'out'),mode,'--json'],{encoding:'utf8',maxBuffer:64e6,windowsHide:true});
 try{return JSON.parse(r.stdout)}catch{throw Error('compiler output: '+r.stdout.slice(0,400)+r.stderr.slice(0,400))}
};
const variant=(name,html)=>{const f=path.join(work,name+'.html');fs.writeFileSync(f,html.replaceAll('url(fonts/','url(../fonts/'));return f};
const nodes=json=>{const all=new Map();(function f(n){all.set(n.id,n);for(const c of n.children||[])f(c)})(json);return all};
try{
 const report=compile(path.join(fixtures,'Layers.html'));
 assert.equal(report.ok,true,JSON.stringify(report.issues));
 const json=JSON.parse(fs.readFileSync(path.join(work,'out','Layers.json'),'utf8'));
 const all=nodes(json),kids=id=>all.get(id).children.map(c=>c.id);
 // The header holds a menu with z-index 5: the header paints after the cards it covers; the dialog (50) last.
 assert.deepEqual(kids('main').slice(-3),['cards','bar','dialog']);
 // Equal z-index keeps document order; positioned z-index auto comes before positive ones.
 assert.deepEqual(kids('cards'),['c4','c2','c3','c1']);
 // A stacking context keeps its child's z-index 100 inside: peer (2) after ctx (1).
 assert.deepEqual(kids('pair'),['ctx','peer']);assert.deepEqual(kids('ctx'),['inner']);
 // Click areas: what covers a control in Chrome blocks in Unity; the glass with pointer-events:none does not.
 for(const id of ['label','menu','dialog','ctx','inner','peer'])assert.equal(all.get(id).block,true,id+' blocks');
 for(const id of ['glass','bar','buttons','buy'])assert.equal(all.get(id).block,undefined,id+' does not block');
 assert.equal(all.get('mute').inert,true);assert.equal(all.get('buy').inert,undefined);
 // Group opacity over overlapping parts is drawn as one layer (flatten); a single box (c1) fades on its own.
 const source=fs.readFileSync(path.join(fixtures,'Layers.html'),'utf8').replaceAll('url(fonts/','url(../fonts/');
 const faded=path.join(work,'Faded.html');
 fs.writeFileSync(faded,source.replace('.cards{display:flex;','.cards{display:flex;opacity:.5;').replace('.c1{','.c1{opacity:.8;'));
 assert.equal(compile(faded).ok,true);
 const flat=nodes(JSON.parse(fs.readFileSync(path.join(work,'out','Faded.json'),'utf8')));
 assert.equal(flat.get('cards').flatten,true);assert.equal(flat.get('c1').flatten,undefined);
 // A transparent box over a control keeps letting the clicks through in Unity (as before) and is reported (VUI069).
 const veiled=compile(variant('Veiled',source.replace('<div class="ghost"','<div id="veil" style="position:absolute;left:40px;top:500px;width:200px;height:60px"></div><div class="ghost"')),'build');
 assert.equal(veiled.ok,true,JSON.stringify(veiled.issues));
 assert.ok(veiled.issues.some(i=>i.code==='VUI069'&&i.id==='veil'),JSON.stringify(veiled.issues.map(i=>[i.code,i.id])));
 assert.equal(nodes(JSON.parse(fs.readFileSync(path.join(work,'out','Veiled.json'),'utf8'))).get('veil').block,undefined);
 // CSS glow compensation may use an opaque ancestor through a clear anchor, never
 // through a gradient, a partially opaque panel or a sibling intersecting the halo.
 const glow=variant('GlowBackdrops',`<!doctype html><html><head><style>
 *{margin:0}main{width:900px;height:240px;background:#12111b;position:relative}
 section{position:absolute;top:70px;width:110px;height:80px}
 article{width:110px;height:80px;background:#351c32;box-shadow:0 0 20px #ff38979a}
 </style></head><body><main id="root">
 <section style="left:60px"><article id="clear"></article></section>
 <section style="left:260px;background:linear-gradient(red,blue)"><article id="gradient"></article></section>
 <section style="left:460px;background:rgba(20,30,40,.5)"><article id="translucent"></article></section>
 <section style="left:660px;top:60px;background:#ff00ff"></section>
 <section style="left:660px"><article id="overlap"></article></section>
 </main></body></html>`);
 const g=compile(glow);
 assert.equal(g.ok,true,JSON.stringify(g.issues));
 const glows=nodes(JSON.parse(fs.readFileSync(path.join(work,'out','GlowBackdrops.json'),'utf8')));
 assert.deepEqual(glows.get('clear').tile.backdrop,{r:18/255,g:17/255,b:27/255,a:1});
 for(const id of ['gradient','translucent','overlap'])assert.notEqual(glows.get(id).tile.backdrop?.a,1,id);
 console.log('Layers OK — stacking contexts, click areas, opacity, overlays, shadow backdrops');
}finally{fs.rmSync(work,{recursive:true,force:true})}
