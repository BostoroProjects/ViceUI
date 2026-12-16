// matrix.mjs screenshots for pixel comparison with Unity frames: opaque window colour (--background), <main> of a
// fixed screen fitted into the window as Unity shows it (--fit-shots), finite animations shot at their end.
// node "Tools~/tests/matrix.test.mjs"
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {decode} from '../png.mjs';

const here=path.dirname(fileURLToPath(import.meta.url));
const tool=path.join(here,'..','matrix.mjs');
const fixtures=path.join(here,'fixtures');
const out=fs.mkdtempSync(path.join(os.tmpdir(),'vice-matrix-'));
const run=(...args)=>spawnSync(process.execPath,[tool,fixtures,'Shot',...args],{encoding:'utf8',windowsHide:true});
try{
 const r=run('--size','1280x720','--size','1920x1080','--size','2560x1080','--background','#102030','--fit-shots','--out',out);
 assert.equal(r.status,0,r.stderr+r.stdout);
 const px=(img,x,y)=>{const i=(y*img.width+x)*4;return [...img.data.slice(i,i+4)]};
 const near=(a,b)=>a.every((v,i)=>Math.abs(v-b[i])<=1);
 // The box is the red quarter at (960,540) of a 1920x1080 page; Unity fits main by min(W/1920,H/1080), centred.
 for(const [W,H] of [[1280,720],[1920,1080],[2560,1080]]){
  const img=decode(fs.readFileSync(path.join(out,'Shot-'+W+'x'+H+'.png')));
  assert.equal(img.width,W);assert.equal(img.height,H);
  const s=Math.min(W/1920,H/1080),ox=(W-1920*s)/2,oy=(H-1080*s)/2;
  const x0=ox+960*s,y0=oy+540*s,x1=x0+480*s,y1=y0+270*s;
  assert.deepEqual(px(img,1,1),[16,32,48,255],W+'x'+H+': window colour');
  assert.ok(near(px(img,Math.floor(ox+10),Math.floor(oy+10)),[16,32,48,255]),W+'x'+H+': page without background shows the window colour');
  assert.deepEqual(px(img,Math.round((x0+x1)/2),Math.round((y0+y1)/2)),[255,0,0,255],W+'x'+H+': animation at its end');
  assert.deepEqual(px(img,Math.ceil(x0)+1,Math.ceil(y0)+1),[255,0,0,255],W+'x'+H+': fitted top-left');
  assert.deepEqual(px(img,Math.floor(x1)-2,Math.floor(y1)-2),[255,0,0,255],W+'x'+H+': fitted bottom-right');
  assert.ok(near(px(img,Math.floor(x0)-2,Math.floor(y0)-2),[16,32,48,255]),W+'x'+H+': nothing outside the fitted box');
  if(Math.floor(x1)+2<W)assert.ok(near(px(img,Math.floor(x1)+2,Math.round((y0+y1)/2)),[16,32,48,255]),W+'x'+H+': right edge');
 }
 const report=JSON.parse(fs.readFileSync(path.join(out,'matrix.json'),'utf8'));
 const box=report.screens[0].sizes.find(e=>e.window[0]===1280).nodes.find(n=>n.id==='box');
 // Measurements stay those of the settled, unscaled page.
 assert.deepEqual([box.x,box.y,box.w,box.h],[960,540,480,270]);
 // Without --fit-shots the page is shot as Chrome lays it out in the window (no scaling).
 const plain=fs.mkdtempSync(path.join(os.tmpdir(),'vice-matrix-'));
 assert.equal(run('--size','1280x720','--background','#102030','--out',plain).status,0);
 const img=decode(fs.readFileSync(path.join(plain,'Shot-1280x720.png')));
 assert.deepEqual(px(img,1000,600),[255,0,0,255]);
 fs.rmSync(plain,{recursive:true,force:true});
 // Invalid colour: exit 2 with a message.
 const bad=run('--background','red','--out',out);
 assert.equal(bad.status,2);assert.match(bad.stderr,/--background expects #rrggbb/);
 console.log('Matrix screenshots OK — background, fitted main at 3 sizes, settled animation, invalid colour');
}finally{fs.rmSync(out,{recursive:true,force:true})}
