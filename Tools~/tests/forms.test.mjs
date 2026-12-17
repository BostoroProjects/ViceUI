import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {spawnSync} from 'node:child_process';
const dir=fs.mkdtempSync(path.join(os.tmpdir(),'vice-form-'));
const file=path.join(dir,'Probe.html');
function probe(body,head='',attributes=''){
 fs.writeFileSync(file,'<!doctype html><html><head>'+head+'<style>*{margin:0}main{width:1920px;height:1080px}input,textarea{appearance:none;width:100px;height:40px}</style></head><body><main '+attributes+'>'+body+'</main></body></html>');
 const r=spawnSync(process.execPath,[fileURLToPath(new URL('../viceui.mjs',import.meta.url)),file,dir,'build','--json'],{encoding:'utf8',windowsHide:true});
 return JSON.parse(r.stdout);
}
try{
 assert.equal(probe('<input type="number" min="-1" step=".25" required><textarea maxlength="8"></textarea>').ok,true);
 const data=JSON.parse(fs.readFileSync(path.join(dir,'Probe.json')));
 assert.equal(data.children[0].spec.step,.25);
 assert.equal(data.children[1].spec.maxLength,8);
 const solid=probe('<input><button>OK</button>', '<style>main{background:#12111b}</style>', 'data-fit="adaptive" data-interaction data-slice="1"');
 assert(solid.ok,JSON.stringify(solid.issues));
 const {tile,children}=JSON.parse(fs.readFileSync(path.join(dir,'Probe.json')));
 assert.deepEqual(children.map(c=>c.spec.customAppearance),[true,false]);
 assert.deepEqual([tile.slice,tile.w,tile.h],[1,4,4]);
 for(const [body,msg] of [['<input type="radio">','group name'],['<input type="number" step="-2">','positive'],['<button data-open="gone">X</button>','unknown data-open'],['<label for="absent">X</label>','VUI082']]){
  const result=probe(body);
  assert(!result.ok && JSON.stringify(result.issues).includes(msg),JSON.stringify(result.issues));
 }
 const pinned=probe('<div id="pin"></div>','<style>main{width:100vw!important;height:100vh!important;position:relative}#pin{position:absolute;bottom:0;right:0;width:60px;height:32px;animation:slide 1s linear both}@keyframes slide{from{transform:translateX(50%)}to{transform:none}}</style>','data-fit="adaptive"');
 assert(!pinned.ok && JSON.stringify(pinned.issues).includes('percentage translations'),JSON.stringify(pinned.issues));
 const badMatch=probe('<input>','','data-match="2"');
 assert(!badMatch.ok && JSON.stringify(badMatch.issues).includes('data-match'),JSON.stringify(badMatch.issues));
 const anim=probe('<div id="spin"></div>', '<style>#spin{width:20px;height:20px;animation:spin 2s linear -.5s 1.25 alternate both}@keyframes spin{from{opacity:0}to{opacity:1}}</style>');
 assert(anim.ok,JSON.stringify(anim.issues));
 const track=JSON.parse(fs.readFileSync(path.join(dir,'Probe.json'))).children[0].track;
 assert.deepEqual([track.repeats,track.lastCycle,track.delay,track.alternate],[2,.25,-.5,true]);
 assert.equal(track.frames[30].alpha,.75);
 fs.writeFileSync(path.join(dir,'nested.css'),'main {\n  paddding:3px;\n  display:flex;\n  display:impossible;\n}');
 fs.writeFileSync(path.join(dir,'outer.css'),'@import "nested.css";');
 const linked=probe('<input>','<link rel="stylesheet" href="outer.css">');
 assert(linked.ok,JSON.stringify(linked.issues));
 for(const [code,line] of [['VUI090',2],['VUI091',4]])
  assert(linked.issues.some(i=>i.code===code&&i.line===line&&i.source.endsWith('nested.css')),JSON.stringify(linked.issues));
 console.log('Form export and four invalid variants, nested CSS file and line OK');
}finally{fs.rmSync(dir,{recursive:true,force:true})}
