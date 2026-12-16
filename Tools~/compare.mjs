// Pixel comparison of rendered frame pairs (reference vs candidate) with zones taken from the real element
// bounds of both renders. Never resizes, blurs or shifts a frame before measuring: frames of different
// sizes stop the comparison with an error.
//
//   node compare.mjs <run.json> [--before <older run.json>] [--out <dir>] [--require-exact]
//
// run.json: { run, labels?:{original,vice}, pairs?:{original,vice}, frames:[{ id, size:[w,h], original, vice,
// zones:[{name,kind,o:[x,y,w,h],v:[x,y,w,h]}], ... }] } ("original" is the reference, "vice" the candidate; paths are
// relative to run.json; labels name both sides in the report, by default «Оригинал» and «ViceUI»). Writes report.json,
// report.md, index.html, diff/ and crops/ next to run.json (or to --out). Exit code: 0 report written,
// 1 a pair could not be compared (missing frame, size mismatch, errors recorded in run.json) or, with
// --require-exact, a pair is not pixel-identical; 2 invalid arguments.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {decode,encode,blank,blit} from './png.mjs';

export const THRESHOLD=24;

// Channel statistics inside a rectangle (whole frame by default). RGB and alpha are reported separately.
export function measure(a,b,rect=[0,0,a.width,a.height],mask=null){
 if(a.width!==b.width||a.height!==b.height)throw Error('Frame sizes differ: '+a.width+'x'+a.height+' vs '+b.width+'x'+b.height);
 const [x0,y0,x1,y1]=clip(rect,a.width,a.height);
 let pixels=0,changed=0,above=0,max=0,sum=0,alphaChanged=0,alphaMax=0;
 for(let y=y0;y<y1;y++)for(let x=x0;x<x1;x++){
  const p=y*a.width+x;
  if(mask&&!mask[p])continue;
  const i=p*4;
  pixels++;
  const dr=Math.abs(a.data[i]-b.data[i]),dg=Math.abs(a.data[i+1]-b.data[i+1]),db=Math.abs(a.data[i+2]-b.data[i+2]);
  const da=Math.abs(a.data[i+3]-b.data[i+3]);
  const m=Math.max(dr,dg,db);
  sum+=dr+dg+db;
  if(m||da)changed++;
  if(m>max)max=m;
  if(m>THRESHOLD)above++;
  if(da){alphaChanged++;if(da>alphaMax)alphaMax=da}
 }
 return {pixels,changed,maxChannel:max,meanChannel:pixels?sum/(pixels*3):0,above,aboveShare:pixels?above/pixels:0,
  changedShare:pixels?changed/pixels:0,alphaChanged,alphaMax};
}

function clip([x,y,w,h],W,H){
 return [Math.max(0,Math.floor(x)),Math.max(0,Math.floor(y)),Math.min(W,Math.ceil(x+w)),Math.min(H,Math.ceil(y+h))];
}

function union(a,b){
 if(!a)return b;if(!b)return a;
 const x=Math.min(a[0],b[0]),y=Math.min(a[1],b[1]);
 return [x,y,Math.max(a[0]+a[2],b[0]+b[2])-x,Math.max(a[1]+a[3],b[1]+b[3])-y];
}

const round=(v,d=2)=>Math.round(v*10**d)/10**d;
const spread=o=>Math.max(Math.abs(o.dx),Math.abs(o.dy),Math.abs(o.dw),Math.abs(o.dh));

// |a-b| per channel (plain) and an amplified view where every changed pixel is visible.
function diffImages(a,b){
 const plain=blank(a.width,a.height),boost=blank(a.width,a.height);
 for(let i=0;i<a.data.length;i+=4){
  const d=[0,1,2].map(c=>Math.abs(a.data[i+c]-b.data[i+c]));
  const m=Math.max(...d,Math.abs(a.data[i+3]-b.data[i+3]));
  plain.data[i]=d[0];plain.data[i+1]=d[1];plain.data[i+2]=d[2];plain.data[i+3]=255;
  if(m){
   const k=Math.min(255,64+m*8);
   boost.data[i]=k;boost.data[i+1]=m>THRESHOLD?k:Math.round(k*.35);boost.data[i+2]=m>THRESHOLD?40:k;
  }
  boost.data[i+3]=255;
 }
 return {plain,boost};
}

// Bounds of the visible content of a zone: pixels that differ from the zone's background, taken as the most
// frequent colour on the zone's outer ring. Element boxes of two engines need not match (a UI Toolkit label
// hugs its text, a CSS label may span the card), the drawn content must.
// Intensity-weighted centre of the visible content (sub-pixel): tells a real shift from an anti-aliased edge.
export function centroid(img,[x0,y0,x1,y1],bg){
 let w=0,sx=0,sy=0;
 for(let y=y0;y<y1;y++)for(let x=x0;x<x1;x++){
  const i=(y*img.width+x)*4;
  const d=Math.max(Math.abs(img.data[i]-bg[0]),Math.abs(img.data[i+1]-bg[1]),Math.abs(img.data[i+2]-bg[2]));
  if(d>2){w+=d;sx+=d*(x+.5);sy+=d*(y+.5)}
 }
 return w?[sx/w,sy/w,w]:null;
}

export function ink(img,[x0,y0,x1,y1],tolerance=20){
 if(x1-x0<3||y1-y0<3)return null;
 const counts=new Map();
 const add=(x,y)=>{const i=(y*img.width+x)*4,k=(img.data[i]<<16)|(img.data[i+1]<<8)|img.data[i+2];counts.set(k,(counts.get(k)||0)+1)};
 for(let x=x0;x<x1;x++){add(x,y0);add(x,y1-1)}
 for(let y=y0+1;y<y1-1;y++){add(x0,y);add(x1-1,y)}
 let bg=0,best=-1;
 for(const [k,n] of counts)if(n>best){best=n;bg=k}
 const br=bg>>16&255,bgc=bg>>8&255,bb=bg&255;
 let minX=Infinity,minY=Infinity,maxX=-1,maxY=-1;
 for(let y=y0;y<y1;y++)for(let x=x0;x<x1;x++){
  const i=(y*img.width+x)*4;
  if(Math.max(Math.abs(img.data[i]-br),Math.abs(img.data[i+1]-bgc),Math.abs(img.data[i+2]-bb))>tolerance){
   if(x<minX)minX=x;if(x>maxX)maxX=x;if(y<minY)minY=y;if(y>maxY)maxY=y;
  }
 }
 if(maxX<0)return null;
 const box=[minX,minY,maxX-minX+1,maxY-minY+1];
 box.bg=[br,bgc,bb];
 return box;
}

function crop(img,[x0,y0,x1,y1]){
 const out=blank(x1-x0,y1-y0);
 blit(out,img,x0,y0,x1-x0,y1-y0,0,0);
 return out;
}

export function comparePair(frame,base,outDir,options={}){
 const result={id:frame.id,size:frame.size,lang:frame.lang,state:frame.state,t:frame.t,focus:frame.focus,
  background:frame.background,note:frame.note,reference:frame.reference,scale:frame.scale,hits:frame.hits,errors:[]};
 let a,b;
 try{
  a=decode(fs.readFileSync(path.join(base,frame.original)));
  b=decode(fs.readFileSync(path.join(base,frame.vice)));
 }catch(e){result.errors.push('frame: '+e.message);return result}
 if(frame.size&&(a.width!==frame.size[0]||a.height!==frame.size[1]))result.errors.push('reference frame is '+a.width+'x'+a.height+', expected '+frame.size.join('x'));
 if(a.width!==b.width||a.height!==b.height){result.errors.push('frame sizes differ: '+a.width+'x'+a.height+' vs '+b.width+'x'+b.height);return result}
 result.frame=measure(a,b);
 result.exact=result.frame.changed===0;
 const scale=frame.scale?.original||1;
 const pad=Math.ceil(8*scale);
 const masks={geometry:new Uint8Array(a.width*a.height),text:new Uint8Array(a.width*a.height),decor:new Uint8Array(a.width*a.height)};
 result.zones=[];
 for(const z of frame.zones||[]){
  const zone={name:z.name,kind:z.kind,o:z.o&&z.o.map(v=>round(v)),v:z.v&&z.v.map(v=>round(v))};
  if(!z.o||!z.v){zone.missing=!z.o?'reference':'candidate';result.zones.push(zone);continue}
  zone.offset={dx:round(z.v[0]-z.o[0]),dy:round(z.v[1]-z.o[1]),dw:round(z.v[2]-z.o[2]),dh:round(z.v[3]-z.o[3])};
  const box=union(z.o,z.v);
  zone.box=[box[0]-pad,box[1]-pad,box[2]+2*pad,box[3]+2*pad].map(v=>round(v));
  zone.stats=measure(a,b,zone.box);
  const [x0,y0,x1,y1]=clip(zone.box,a.width,a.height);
  const io=ink(a,[x0,y0,x1,y1]),iv=ink(b,[x0,y0,x1,y1]);
  zone.ink={o:io,v:iv};
  if(io&&iv){
   zone.inkOffset={dx:iv[0]-io[0],dy:iv[1]-io[1],dw:iv[2]-io[2],dh:iv[3]-io[3]};
   // centres measured against the reference's background in both frames
   const co=centroid(a,[x0,y0,x1,y1],io.bg),cv=centroid(b,[x0,y0,x1,y1],io.bg);
   if(co&&cv)zone.centre={dx:round(cv[0]-co[0]),dy:round(cv[1]-co[1]),weight:round(cv[2]/co[2],3)};
  }
  else if(io||iv)zone.inkMissing=io?'candidate':'reference';
  const mask=masks[z.kind]||masks.decor;
  for(let y=y0;y<y1;y++)mask.fill(1,y*a.width+x0,y*a.width+x1);
  result.zones.push(zone);
 }
 result.kinds={};
 for(const [kind,mask] of Object.entries(masks)){
  const zs=result.zones.filter(z=>z.kind===kind&&z.inkOffset);
  result.kinds[kind]={...measure(a,b,undefined,mask),
   maxOffset:zs.length?Math.max(...zs.map(z=>spread(z.inkOffset))):0,
   maxBoxOffset:Math.max(0,...result.zones.filter(z=>z.kind===kind&&z.offset).map(z=>spread(z.offset)))};
 }
 // Layout: both measured bounds and the visible content of every zone within one physical pixel (anti-aliasing can move an edge by one).
 result.layoutMatches=frame.regionOnly||!result.zones.length?null:result.zones.every(z=>!z.missing&&!z.inkMissing&&spread(z.offset)<=1&&(!z.inkOffset||spread(z.inkOffset)<=1));
 if(!options.noImages){
  fs.mkdirSync(path.join(outDir,'diff'),{recursive:true});
  fs.mkdirSync(path.join(outDir,'crops'),{recursive:true});
  if(!result.exact){
   const {plain,boost}=diffImages(a,b);
   fs.writeFileSync(path.join(outDir,'diff',frame.id+'-plain.png'),encode(plain));
   fs.writeFileSync(path.join(outDir,'diff',frame.id+'-boost.png'),encode(boost));
   result.diff={plain:'diff/'+frame.id+'-plain.png',boost:'diff/'+frame.id+'-boost.png'};
   // the four zones with the most pixels above the threshold (then most changed), both renders and the difference
   // small zones only (a zone over 6 % of the frame, such as the whole window, says nothing when enlarged)
   const worst=result.zones.filter(z=>z.stats&&z.stats.changed&&z.stats.pixels<=a.width*a.height*.06)
    .sort((p,q)=>q.stats.above-p.stats.above||q.stats.changed-p.stats.changed).slice(0,4);
   result.crops=[];
   worst.forEach((z,n)=>{
    const r=clip(z.box,a.width,a.height);
    if(r[2]<=r[0]||r[3]<=r[1])return;
    const names=['o','v','d'].map(k=>'crops/'+frame.id+'-'+n+'-'+k+'.png');
    fs.writeFileSync(path.join(outDir,names[0]),encode(crop(a,r)));
    fs.writeFileSync(path.join(outDir,names[1]),encode(crop(b,r)));
    fs.writeFileSync(path.join(outDir,names[2]),encode(crop(boost,r)));
    result.crops.push({zone:z.name,box:r,original:names[0],vice:names[1],diff:names[2]});
   });
  }
 }
 return result;
}

const pct=v=>(v*100).toFixed(v>0&&v<.0001?5:3)+' %';

export function markdown(report){
 const lines=['# Сравнение пар · '+report.run,'',report.header||'',
  ...(report.pairsInfo?['','Эталон: '+report.labels.original+' — '+report.pairsInfo.original,'Кандидат: '+report.labels.vice+' — '+report.pairsInfo.vice]:[]),
  '','| Кадр | Размер | Изменено пикс. | Макс. | Средн. | > 24/255 | Геометрия | Итог |','|---|---|---:|---:|---:|---:|---|---|'];
 for(const p of report.pairs){
  if(p.errors.length){lines.push('| '+p.id+' | '+(p.size||[]).join('×')+' | — | — | — | — | — | ❌ '+p.errors.join('; ')+' |');continue}
  const f=p.frame;
  lines.push('| '+p.id+' | '+p.size.join('×')+' | '+f.changed+' ('+pct(f.changedShare)+') | '+f.maxChannel+' | '+f.meanChannel.toFixed(3)+' | '+pct(f.aboveShare)+' | '+
   (p.layoutMatches===null?'нет замера':p.layoutMatches?'совпала (±1 px)':'видимое смещение до '+Math.max(...Object.values(p.kinds).map(k=>k.maxOffset))+' px')+' | '+(p.exact?'1:1':p.verdict)+' |');
 }
 return lines.join('\n')+'\n';
}

function verdict(p){
 if(p.errors.length)return 'ошибка';
 if(p.exact)return '1:1';
 if(p.layoutMatches===null)return 'кадры различаются, геометрия не измерялась';
 if(p.layoutMatches)return 'расположение совпало (±1 px), отличается изображение';
 return 'отличаются расположение и изображение';
}

export function page(report){
 const data=JSON.stringify(report).replace(/</g,'\\u003c');
 return `<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Сравнение · ${report.run}</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#120e17;color:#f1e6f6;font:14px/1.45 system-ui,sans-serif}
header{position:sticky;top:0;z-index:2;background:#1d1524;border-bottom:1px solid #4a3255;padding:10px 20px;display:flex;flex-wrap:wrap;gap:14px;align-items:center}
header h1{font-size:18px;margin:0 auto 0 0}select,input,button{font:inherit;color:inherit;background:#2a1f33;border:1px solid #6b4a78;border-radius:5px;padding:5px 8px}
main{padding:16px 20px;max-width:2000px;margin:auto}.pair{border:1px solid #3d2b47;border-radius:8px;margin:0 0 18px;padding:12px;background:#17111d}
.pair h2{font-size:15px;margin:0 0 8px;display:flex;gap:10px;flex-wrap:wrap;align-items:baseline}.ok{color:#7fe0a0}.bad{color:#ff8fa8}.warn{color:#ffd27a}
.view{position:relative;width:100%;background:#000;--split:50%}.view img{display:block;width:100%;height:auto}.view .top{position:absolute;inset:0;clip-path:inset(0 calc(100% - var(--split)) 0 0)}
.view::after{content:"";position:absolute;top:0;bottom:0;left:var(--split);width:1px;background:#ff3fa8}.view.diffmode::after,.view.diffmode .top{display:none}
.tools{display:flex;gap:12px;align-items:center;flex-wrap:wrap;margin:6px 0}.tools input[type=range]{flex:1;min-width:200px}
table{border-collapse:collapse;margin:8px 0;font-size:13px}td,th{border:1px solid #3d2b47;padding:3px 7px;text-align:right}th{background:#241a2c}td:first-child,th:first-child{text-align:left}
.crops{display:flex;flex-wrap:wrap;gap:16px}.crop figure{margin:0}.crop img{image-rendering:pixelated;border:1px solid #3d2b47;background:#000}
.crop figcaption{font-size:12px;color:#c6b3cf}code{background:#2a1f33;padding:1px 5px;border-radius:4px}details{margin:6px 0}
</style>
<header><h1>Сравнение пар · ${report.run}</h1>
<label><input type="checkbox" id="only"> Только отличия</label>
<select id="size"><option value="">Все размеры</option></select><select id="lang"><option value="">Все языки</option></select>
<select id="state"><option value="">Все состояния</option></select><span id="count"></span></header>
<main><p id="summary"></p><div id="list"></div></main>
<script>
const R=${data};
const $=s=>document.querySelector(s),pc=v=>(v*100).toFixed(v>0&&v<.0001?5:3)+' %';
for(const [id,key] of [['size',p=>p.size.join('×')],['lang',p=>p.lang],['state',p=>p.state+(p.t!==100?' t'+p.t:'')]]){
 for(const v of [...new Set(R.pairs.map(key))])$('#'+id).add(new Option(v,v));
 $('#'+id).onchange=render;
}
$('#only').onchange=render;
$('#summary').innerHTML=R.header_html||'';
function row(name,s,off,box){return '<tr><td>'+name+'</td><td>'+s.pixels+'</td><td>'+s.changed+'</td><td>'+s.maxChannel+'</td><td>'+s.meanChannel.toFixed(3)+'</td><td>'+pc(s.aboveShare)+'</td><td>'+(off??'')+'</td><td>'+(box??'')+'</td></tr>'}
function card(p){
 const el=document.createElement('section');el.className='pair';
 if(p.errors.length){el.innerHTML='<h2><b>'+p.id+'</b><span class="bad">'+p.errors.join('; ')+'</span></h2>';return el}
 const f=p.frame,cls=p.exact?'ok':p.layoutMatches?'warn':'bad';
 let h='<h2><b>'+p.id+'</b><span class="'+cls+'">'+p.verdict+'</span><span>'+p.size.join('×')+' · '+p.lang+' · '+p.state+' · t '+p.t+' % · фокус: '+p.focus+' · фон '+p.background+'</span></h2>';
 if(p.note)h+='<p class="warn">'+p.note+'</p>';
 if(p.hits){
  const yn=v=>v?'<span class="ok">да</span>':'<span class="bad">нет</span>';
  const t=(k,name)=>p.hits[k]&&p.hits[k]!=='null'?name+' ('+p.hits[k].point.map(Math.round).join(', ')+'): '+R.labels.original+' '+yn(p.hits[k].original)+', '+R.labels.vice+' '+yn(p.hits[k].vice):'';
  h+='<p>Попадание в первую карточку · '+[t('originalCentre','центр: '+R.labels.original),t('viceCentre','центр: '+R.labels.vice)].filter(Boolean).join(' · ')+'</p>';
 }
 if(p.before)h+='<p>До исправлений ('+p.before.run+'): изменено '+p.before.changed+', выше порога '+pc(p.before.aboveShare)+' → сейчас '+f.changed+', '+pc(f.aboveShare)+'</p>';
 h+='<div class="tools"><span>'+R.labels.original+'</span><input type="range" min="0" max="100" value="50"><span>'+R.labels.vice+'</span><select><option value="">Наложение</option><option value="plain">Разница</option><option value="boost">Усиленная разница</option></select></div>';
 h+='<div class="view"><img loading="lazy" class="bottom" src="'+p.vice+'"><img loading="lazy" class="top" src="'+p.original+'"></div>';
 h+='<table><tr><th>Область</th><th>Пикселей</th><th>Изменено</th><th>Макс.</th><th>Средн.</th><th>&gt; 24/255</th><th>Видимое смещение x, y, w, h</th><th>Рамки элементов (справочно)</th></tr>'+row('Весь кадр',f);
 for(const [k,name] of [['geometry','Геометрия'],['text','Текст'],['decor','Декор']])if(p.kinds[k].pixels)h+=row(name+' (все зоны)',p.kinds[k],'до '+p.kinds[k].maxOffset+' px','до '+p.kinds[k].maxBoxOffset.toFixed(2)+' px');
 h+='</table><details><summary>Зоны ('+p.zones.length+')</summary><table><tr><th>Зона</th><th>Пикселей</th><th>Изменено</th><th>Макс.</th><th>Средн.</th><th>&gt; 24/255</th><th>Видимое смещение x, y, w, h</th><th>Рамки элементов</th></tr>';
 for(const z of p.zones){
  if(z.missing){h+='<tr><td>'+z.name+'</td><td colspan="7" class="bad">нет: '+(z.missing==='reference'?R.labels.original:R.labels.vice)+'</td></tr>';continue}
  const io=z.inkOffset?[z.inkOffset.dx,z.inkOffset.dy,z.inkOffset.dw,z.inkOffset.dh].join(', '):z.inkMissing?'<span class="bad">не видно: '+(z.inkMissing==='reference'?R.labels.original:R.labels.vice)+'</span>':'—';
  h+=row(z.name+' · '+z.kind,z.stats,io+(z.centre?' · центр '+z.centre.dx+', '+z.centre.dy:''),[z.offset.dx,z.offset.dy,z.offset.dw,z.offset.dh].join(', '));
 }
 h+='</table></details>';
 if(p.crops?.length){
  h+='<div class="crops">';
  for(const c of p.crops){const w=Math.min(4,Math.max(1,Math.floor(560/(c.box[2]-c.box[0]))));
   h+='<div class="crop"><figcaption>'+c.zone+' ×'+w+'</figcaption><div style="display:flex;gap:6px">'+
   ['original','vice','diff'].map(k=>'<figure><img loading="lazy" src="'+c[k]+'" width="'+(c.box[2]-c.box[0])*w+'"><figcaption>'+({original:R.labels.original,vice:R.labels.vice,diff:'разница'})[k]+'</figcaption></figure>').join('')+'</div></div>';}
  h+='</div>';
 }
 h+='<p>Воспроизвести: <code>'+p.repro+'</code></p>';
 el.innerHTML=h;
 const view=el.querySelector('.view'),range=el.querySelector('input[type=range]'),mode=el.querySelector('select'),bottom=el.querySelector('.bottom');
 range.oninput=()=>view.style.setProperty('--split',range.value+'%');
 mode.onchange=()=>{view.classList.toggle('diffmode',!!mode.value);bottom.src=mode.value?p.diff[mode.value]:p.vice};
 if(p.exact)mode.disabled=true;
 return el;
}
function render(){
 const only=$('#only').checked,s=$('#size').value,l=$('#lang').value,st=$('#state').value;
 const list=R.pairs.filter(p=>(!only||!p.exact)&&(!s||p.size.join('×')===s)&&(!l||p.lang===l)&&(!st||p.state+(p.t!==100?' t'+p.t:'')===st));
 $('#list').replaceChildren(...list.map(card));
 $('#count').textContent=list.length+' из '+R.pairs.length;
}
render();
</script></html>`;
}

export function compareRun(runFile,{before=null,out=null,images=true,repro=null}={}){
 const base=path.dirname(path.resolve(runFile));
 const run=JSON.parse(fs.readFileSync(runFile,'utf8'));
 const outDir=out?path.resolve(out):base;
 fs.mkdirSync(outDir,{recursive:true});
 const old=before?JSON.parse(fs.readFileSync(before,'utf8')):null;
 const oldPairs=new Map();
 if(old?.pairs)for(const p of old.pairs)oldPairs.set(p.id,p);
 const pairs=[];
 for(const frame of run.frames||[]){
  const p=comparePair(frame,base,outDir,{noImages:!images});
  p.original=path.relative(outDir,path.join(base,frame.original)).replace(/\\/g,'/');
  p.vice=path.relative(outDir,path.join(base,frame.vice)).replace(/\\/g,'/');
  p.verdict=verdict(p);
  p.repro=repro?repro(frame):frame.repro||frame.id;
  const prev=oldPairs.get(frame.id);
  if(prev?.frame)p.before={run:old.run,changed:prev.frame.changed,aboveShare:prev.frame.aboveShare,maxChannel:prev.frame.maxChannel};
  pairs.push(p);
 }
 const failed=pairs.filter(p=>p.errors.length);
 const exact=pairs.filter(p=>p.exact);
 const unmeasured=pairs.filter(p=>!p.exact&&!p.errors.length&&p.layoutMatches===null).length;
 const layout=pairs.filter(p=>!p.exact&&p.layoutMatches);
 const report={run:run.run||path.basename(base),unity:run.unity,package:run.package,plan:run.plan,
  runErrors:run.errors||[],runWarnings:run.warnings||[],threshold:THRESHOLD,
  labels:{original:run.labels?.original||'Оригинал',vice:run.labels?.vice||'ViceUI'},pairsInfo:run.pairs||null,
  totals:{pairs:pairs.length,exact:exact.length,layoutOnly:layout.length,different:pairs.length-exact.length-layout.length-failed.length-unmeasured,...(unmeasured?{unmeasured}:{}),failed:failed.length},pairs};
 report.header='Пар: '+pairs.length+' · 1:1 (ноль изменённых пикселей): '+exact.length+' · расположение совпало, изображение отличается: '+layout.length+
  ' · отличаются расположение и изображение: '+report.totals.different+(unmeasured?' · без замера геометрии: '+unmeasured:'')+' · ошибок: '+failed.length+
  (report.runErrors.length?' · ошибки прогона: '+report.runErrors.join('; '):'');
 report.header_html=report.header.replace(/</g,'&lt;')+'<br>Unity '+(run.unity||'?')+' · пакет '+(run.package?.version||'?')+' '+(run.package?.git||'')+
  ' · порог 24/255 — только для поиска, «1:1» — ноль изменённых пикселей без порога.'+
  (run.pairs?'<br>Эталон: '+report.labels.original+' — '+String(run.pairs.original).replace(/</g,'&lt;')+'<br>Кандидат: '+report.labels.vice+' — '+String(run.pairs.vice).replace(/</g,'&lt;'):'');
 fs.writeFileSync(path.join(outDir,'report.json'),JSON.stringify(report,null,1));
 fs.writeFileSync(path.join(outDir,'report.md'),markdown(report));
 fs.writeFileSync(path.join(outDir,'index.html'),page(report));
 return report;
}

const invoked=process.argv[1]&&path.resolve(process.argv[1])===fileURLToPath(import.meta.url);
if(invoked){
 const args=process.argv.slice(2);
 const opt={};let file=null;
 for(let i=0;i<args.length;i++){
  if(args[i]==='--before')opt.before=args[++i];
  else if(args[i]==='--out')opt.out=args[++i];
  else if(args[i]==='--require-exact')opt.exact=true;
  else if(args[i]==='--no-images')opt.images=false;
  else if(!file)file=args[i];
  else {console.error('Unexpected argument '+args[i]);process.exit(2)}
 }
 if(!file||!fs.existsSync(file)){console.error('Usage: node compare.mjs <run.json> [--before <report.json>] [--out dir] [--require-exact] [--no-images]');process.exit(2)}
 const report=compareRun(file,{before:opt.before,out:opt.out,images:opt.images!==false});
 console.log(report.header);
 const bad=report.totals.failed>0||report.runErrors.length>0||(opt.exact&&report.totals.exact!==report.totals.pairs);
 process.exit(bad?1:0);
}
