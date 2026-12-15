// Plain HTML (phase 5): one <main> root, generated ids for unnamed elements, adaptive mode for a page that
// follows the window, diagnostics for a missing or doubled root and for explicit ids, a warning when a rebuild
// renames generated ids.
// node "Tools~/tests/plain.test.mjs"
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import {spawnSync} from 'node:child_process';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {launch} from '../chrome.mjs';
import {autoIds} from '../diagnostics.mjs';

const here=path.dirname(fileURLToPath(import.meta.url));
const compiler=path.join(here,'..','viceui.mjs');
const fixtures=path.join(here,'fixtures');
const work=fs.mkdtempSync(path.join(fixtures,'.plain-'));   // next to the fixture fonts
const compile=(file,mode='validate')=>{
 const r=spawnSync(process.execPath,[compiler,file,path.join(work,'out'),mode,'--json'],{encoding:'utf8',maxBuffer:64e6,windowsHide:true});
 try{return JSON.parse(r.stdout)}catch{throw Error('compiler output: '+r.stdout.slice(0,400)+r.stderr.slice(0,400))}
};
const source=fs.readFileSync(path.join(fixtures,'Plain.html'),'utf8');
const variant=(name,html)=>{const f=path.join(work,name+'.html');fs.writeFileSync(f,html.replaceAll('url(fonts/','url(../fonts/'));return f};
try{
 const expected=['main','main.header','main.header.h1','main.section','main.section.article','main.section.article.h2','main.section.article.p'];
 // 1. The example from the task compiles without a single id besides the two buttons.
 const first=compile(path.join(fixtures,'Plain.html'));
 assert.equal(first.ok,true,JSON.stringify(first.issues));
 assert.equal(first.fit,'adaptive');
 assert.deepEqual(first.generated,expected);
 assert.ok(!first.issues.some(i=>i.code==='VUI002'||i.code==='VUI010'),'no id or attribute complaints');
 // 2. Same ids at other window sizes and after a theme switch; inline parts of a text block get none.
 const browser=await launch();
 try{
  for(const [w,h,theme] of [[1920,1080,''],[640,900,''],[3440,1440,'ice']]){
   const page=await browser.open(pathToFileURL(path.join(fixtures,'Plain.html')).href,{width:w,height:h});
   if(theme)await page.evaluate('document.querySelector("main").dataset.theme='+JSON.stringify(theme));
   assert.deepEqual(await page.evaluate('('+autoIds+')()'),expected,w+'x'+h+' '+theme);
   assert.equal(await page.evaluate('document.querySelector("strong").id'),'');
   assert.equal(await page.evaluate('document.querySelector("main").dataset.fit'),'adaptive');
   await page.close();
  }
  // A canvas of fixed size keeps the fixed mode; explicit ids anchor the names below them.
  const fixed=source.replace('.shop {','.shop { width: 1920px; height: 1080px;').replace('<section class="cards">','<section class="cards" id="cards">');
  const page=await browser.open(pathToFileURL(variant('Fixed',fixed)).href,{width:1920,height:1080});
  const ids=await page.evaluate('('+autoIds+')()');
  assert.equal(await page.evaluate('document.querySelector("main").dataset.fit||""'),'');
  assert.deepEqual(ids.slice(-3),['cards.article','cards.article.h2','cards.article.p']);
  await page.close();
 }finally{await browser.close()}
 // 3. Diagnostics: the root, explicit ids.
 const noMain=compile(variant('NoMain',source.replace('<main class="shop">','<div class="shop app">').replace('</main>','</div>')));
 assert.equal(noMain.ok,false);
 const v1=noMain.issues.find(i=>i.code==='VUI001');
 assert.ok(v1&&/root here is <div class="shop app">/.test(v1.message)&&/Change that tag to <main>/.test(v1.message),JSON.stringify(noMain.issues));
 const twoMains=compile(variant('TwoMains',source.replace('</main>','</main><main><p>2</p></main>')));
 assert.match(twoMains.issues.find(i=>i.code==='VUI001').message,/the document has 2/);
 const dup=compile(variant('Duplicate',source.replace('<h2>','<h2 id="buy">')));
 assert.ok(dup.issues.some(i=>i.code==='VUI003'&&i.id==='buy'));
 const dotted=compile(variant('Dotted',source.replace('<h2>','<h2 id="card.title">')));
 assert.ok(dotted.issues.some(i=>i.code==='VUI002'&&i.id==='card.title'),'explicit ids keep their alphabet');
 // 4. Build, then rebuild after a structural change: the renamed generated ids are reported.
 const built=compile(path.join(fixtures,'Plain.html'),'build');
 assert.equal(built.ok,true,JSON.stringify(built.issues));
 const json=JSON.parse(fs.readFileSync(path.join(work,'out','Plain.json'),'utf8'));
 const autos=[];(function walk(n){if(n.auto)autos.push(n.id);for(const c of n.children||[])walk(c)})(json);
 assert.deepEqual(autos,expected);
 const changed=variant('Plain',source.replace('<h2>Куртка</h2>','<figure><h2>Куртка</h2></figure>'));
 const rebuilt=compile(changed,'build');
 assert.equal(rebuilt.ok,true,JSON.stringify(rebuilt.issues));
 const w=rebuilt.issues.find(i=>i.code==='VUI060');
 assert.ok(w&&/main\.section\.article\.h2/.test(w.message)&&/new: main\.section\.article\.figure/.test(w.message),JSON.stringify(rebuilt.issues));
 assert.deepEqual(rebuilt.renamed.gone,['main.section.article.h2']);
 console.log('Plain HTML OK — generated ids stable across sizes and themes, adaptive by default, root and id diagnostics, rename warning');
}finally{fs.rmSync(work,{recursive:true,force:true})}
