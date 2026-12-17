// compare.mjs on small synthetic frames: «1:1» only at zero changed pixels, size mismatch is an error, zones and
// visible offsets, labels of both sides in the report.
// node "Tools~/tests/compare.test.mjs"
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import {compareRun,measure} from '../compare.mjs';
import {encode,blank} from '../png.mjs';

const dir=fs.mkdtempSync(path.join(os.tmpdir(),'vice-compare-'));
const frame=(w,h,boxes)=>{
 const img=blank(w,h);
 for(let i=0;i<img.data.length;i+=4){img.data[i]=5;img.data[i+1]=5;img.data[i+2]=8;img.data[i+3]=255}
 for(const [x,y,bw,bh,c] of boxes)for(let yy=y;yy<y+bh;yy++)for(let xx=x;xx<x+bw;xx++){const i=(yy*w+xx)*4;img.data.set([...c,255],i)}
 return img;
};
const save=(name,img)=>fs.writeFileSync(path.join(dir,name),encode(img));
try{
 save('a.png',frame(64,48,[[10,10,20,10,[255,0,0]]]));
 save('same.png',frame(64,48,[[10,10,20,10,[255,0,0]]]));
 save('moved.png',frame(64,48,[[13,10,20,10,[255,0,0]]]));
 save('tint.png',frame(64,48,[[10,10,20,10,[250,0,0]]]));
 save('small.png',frame(32,48,[]));
 const zone={name:'box',kind:'geometry',o:[10,10,20,10],v:[10,10,20,10]};
 fs.writeFileSync(path.join(dir,'run.json'),JSON.stringify({run:'t',labels:{original:'Chrome',vice:'ViceUI'},pairs:{original:'page',vice:'prefab'},frames:[
  {id:'same',size:[64,48],original:'a.png',vice:'same.png',zones:[zone]},
  {id:'moved',size:[64,48],original:'a.png',vice:'moved.png',zones:[zone]},
  {id:'tint',size:[64,48],original:'a.png',vice:'tint.png',zones:[zone]},
  {id:'size',size:[64,48],original:'a.png',vice:'small.png',zones:[zone]}]}));
 const r=compareRun(path.join(dir,'run.json'),{images:false});
 const by=Object.fromEntries(r.pairs.map(p=>[p.id,p]));
 assert.equal(by.same.exact,true);assert.equal(by.same.verdict,'1:1');
 assert.equal(by.moved.exact,false);assert.equal(by.moved.layoutMatches,false);
 assert.equal(by.moved.zones[0].inkOffset.dx,3);
 assert.equal(by.tint.exact,false);assert.equal(by.tint.layoutMatches,true);
 assert.equal(by.tint.frame.maxChannel,5);assert.equal(by.tint.frame.above,0);assert.equal(by.tint.frame.changed,200);
 assert.match(by.size.errors.join(),/frame sizes differ/);
 assert.deepEqual(r.totals,{pairs:4,exact:1,layoutOnly:1,different:1,failed:1});
 assert.deepEqual(r.labels,{original:'Chrome',vice:'ViceUI'});
 const html=fs.readFileSync(path.join(dir,'index.html'),'utf8'),md=fs.readFileSync(path.join(dir,'report.md'),'utf8');
 assert.match(html,/Только отличия/);assert.match(md,/Эталон: Chrome — page/);assert.match(md,/Кандидат: ViceUI — prefab/);
 // Matching foreground pixels must not hide a misplaced hit box.
 fs.writeFileSync(path.join(dir,'rect.json'),JSON.stringify({run:'bounds',frames:[{id:'bounds',size:[64,48],original:'a.png',vice:'tint.png',zones:[{...zone,v:[13,10,20,10]}]}]}));
 assert.equal(compareRun(path.join(dir,'rect.json'),{images:false,out:path.join(dir,'bounds')}).pairs[0].layoutMatches,false);
 // Default labels without run.labels.
 fs.writeFileSync(path.join(dir,'run2.json'),JSON.stringify({run:'t2',frames:[{id:'same',size:[64,48],original:'a.png',vice:'same.png'}]}));
 assert.deepEqual(compareRun(path.join(dir,'run2.json'),{images:false,out:path.join(dir,'two')}).labels,{original:'Оригинал',vice:'ViceUI'});
 assert.throws(()=>measure({width:2,height:2,data:new Uint8Array(16)},{width:3,height:2,data:new Uint8Array(24)}),/Frame sizes differ/);
 console.log('Compare OK — 1:1 only at zero difference, offsets, tint without shift, size mismatch, labels');
}finally{fs.rmSync(dir,{recursive:true,force:true})}
