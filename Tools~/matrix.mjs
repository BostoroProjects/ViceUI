// Window-size matrix for Vice UI screens, measured in Chrome with the same formula and @media
// conditions that Unity uses. Writes JSON, screenshots and an HTML page; exits 1 on any failure.
//
//   node "Tools~/matrix.mjs" <ScreenDirectory> <Screen|--all> [--size 1280x1024] [--out <dir>] [--background #rrggbb] [--fit-shots] [--json]
//
// --background paints the window behind the page in an opaque colour (default: transparent), so a frame can be
// compared pixel for pixel with a Unity frame captured on the same background. --fit-shots draws the screenshot of a
// fixed screen the way Unity shows it in that window: <main> scaled by min(W/w, H/h) and centred, with the @media
// profile of the window (measurements are taken before and stay in CSS pixels of the unscaled page).
//
// For each window size it records the scale and CSS viewport, Chrome's actual innerWidth,
// innerHeight and devicePixelRatio, the result of every @media rule, the selected profile,
// rectangles of all exported elements in CSS and window pixels, overflow and clipping problems.
// Adaptive screens also run one live page through narrow, ultrawide and back, and sweep every
// width and height threshold one pixel before, on and after it in both directions.
import fs from 'node:fs';
import path from 'node:path';
import {spawnSync} from 'node:child_process';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {launch,pngSize} from './chrome.mjs';
import {parseMedia,evaluate,signature,viewportFor} from './media.mjs';

export const MATRIX=[
 ['near-square and 4:3',[[1280,1024],[1024,768],[1600,1200]]],
 ['16:10',[[1280,800],[1680,1050],[1920,1200]]],
 ['monitor and laptop',[[1280,720],[1366,768],[1600,900],[1920,1080]]],
 ['high resolution',[[2560,1440],[3840,2160]]],
 ['wide and ultrawide',[[2560,1080],[3440,1440],[3840,1080],[5120,1440]]],
 ['free resize',[[1437,891],[1919,1079],[1921,1081]]]
];
export const TALL=[900,1200];   // engine check on adaptive screens, not a phone layout

const args=process.argv.slice(2);
const flag=(name)=>{const i=args.indexOf(name);if(i<0)return null;const v=args[i+1];args.splice(i,2);return v};
const sizes=[];
for(let v;(v=flag('--size'));){
 const m=/^(\d+)x(\d+)$/.exec(v);
 if(!m){console.error('--size expects WIDTHxHEIGHT');process.exit(2)}
 sizes.push([+m[1],+m[2]]);
}
const outRoot=flag('--out');
const fitShots=args.includes('--fit-shots');
if(fitShots)args.splice(args.indexOf('--fit-shots'),1);
const backgroundText=flag('--background');
let background=null;
if(backgroundText){
 const m=/^#([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})$/i.exec(backgroundText);
 if(!m){console.error('--background expects #rrggbb');process.exit(2)}
 background={r:parseInt(m[1],16),g:parseInt(m[2],16),b:parseInt(m[3],16),a:1};
}
const json=args.includes('--json');
const [directory,target]=args.filter(a=>a!=='--json');
if(!directory||!target||!/^([a-zA-Z]\w*|--all)$/.test(target)){
 console.error('node matrix.mjs ScreenDirectory Screen|--all [--size WxH]... [--out dir] [--json]');
 process.exit(2);
}
const dir=path.resolve(directory);
const compiler=fileURLToPath(new URL('viceui.mjs',import.meta.url));
const names=target==='--all'?fs.readdirSync(dir).filter(f=>/^[a-zA-Z]\w*\.html$/.test(f)).sort().map(f=>f.slice(0,-5)):[target];
const stamp=new Date().toISOString().replace(/[:.]/g,'-').slice(0,19);
const out=path.resolve(outRoot||path.join('output','ViceUI','matrix',stamp));
fs.mkdirSync(out,{recursive:true});

const settle=async page=>{ await page.evaluate('for(const a of document.getAnimations()){const t=a.effect&&a.effect.getComputedTiming();if(t&&isFinite(t.endTime)){a.pause();a.currentTime=t.endTime}}',false); };
// Runs inside the page: actual viewport, rule results and rectangles of exported elements.
function probe(texts){
 const main=document.querySelector('main');
 const bounds=main.getBoundingClientRect();
 const nodes=[],problems=[];
 for(const el of [main,...main.querySelectorAll('[id]')]){
  if(el.closest('[data-layer]')&&el!==main)continue;
  const s=getComputedStyle(el),r=el.getBoundingClientRect();
  const shown=s.display!=='none'&&r.width>0&&r.height>0&&!el.closest('[data-hidden]');
  nodes.push({id:el.id,shown,x:r.left,y:r.top,w:r.width,h:r.height});
  if(!shown||el===main)continue;
  const text=[...el.childNodes].some(n=>n.nodeType===3&&n.textContent.trim());
  if(text&&!['hidden','clip'].includes(s.overflowX)&&(el.scrollWidth>el.clientWidth+1||el.scrollHeight>el.clientHeight+1))
   problems.push({id:el.id,kind:'text-overflow',message:'text needs '+el.scrollWidth+'x'+el.scrollHeight+' in '+el.clientWidth+'x'+el.clientHeight});
  const clip=el.parentElement?.closest('[data-clip],[data-scroll]');
  if(!clip&&(r.left<bounds.left-.51||r.top<bounds.top-.51||r.right>bounds.right+.51||r.bottom>bounds.bottom+.51))
   problems.push({id:el.id,kind:'outside-screen',message:'['+[r.left,r.top,r.right,r.bottom].map(v=>Math.round(v)).join(', ')+'] outside main'});
 }
 return {innerWidth,innerHeight,dpr:devicePixelRatio,media:texts.map(t=>matchMedia(t).matches),nodes,problems,
  main:{x:bounds.left,y:bounds.top,w:bounds.width,h:bounds.height}};
}

function pageHtml(source){
 return fs.readFileSync(source,'utf8')
  .replace('<link rel="stylesheet" href="library.css">',()=>'<style>'+fs.readFileSync(path.join(path.dirname(source),'library.css'),'utf8')+'</style>')
  .replace('<head>','<head><base href="'+pathToFileURL(source).href+'">');
}

const results=[];
let failures=0;
const browser=await launch();
const tmp=fs.mkdtempSync(path.join(out,'.page-'));
try{
 for(const name of names){
  const source=path.join(dir,name+'.html');
  const screen={screen:name,ok:true,sizes:[],live:null,sweeps:[],errors:[]};
  results.push(screen);
  const compiled=spawnSync(process.execPath,[compiler,source,dir,'validate','--json'],{encoding:'utf8',maxBuffer:64e6,windowsHide:true});
  let report;
  try{report=JSON.parse(compiled.stdout)}catch{report={ok:false,issues:[{message:compiled.stderr}]}}
  if(!report.ok){
   screen.ok=false;failures++;
   screen.errors.push('compile: '+report.issues.filter(i=>i.severity==='error').map(i=>i.message).join('; '));
   continue;
  }
  const adaptive=report.fit==='adaptive',reference=report.reference;
  const texts=report.media.map(m=>m.text),trees=texts.map(parseMedia);
  Object.assign(screen,{fit:report.fit,legacy:report.legacy,reference,match:report.match,linearMatch:report.linearMatch,minScale:report.minScale,maxScale:report.maxScale,
   profiles:report.viewports,signatures:report.signatures,rules:texts});
  const file=path.join(tmp,name+'.html');
  fs.writeFileSync(file,pageHtml(source));
  const url=pathToFileURL(file).href;
  const list=sizes.length?sizes:[...MATRIX.flatMap(([,s])=>s),...(adaptive?[TALL]:[])];
  const pick=(w,h)=>{
   if(report.legacy){
    const metric=Math.min(w,h*16/9);let best=0;
    report.widths.forEach((v,i)=>{if(Math.abs(v-metric)<Math.abs(report.widths[best]-metric))best=i});
    return {profile:best,exact:true,signature:signature(trees,w,h)};
   }
   const sig=signature(trees,w,h),index=report.signatures.indexOf(sig);
   return {profile:index,exact:index>=0,signature:sig};
  };
  for(const [W,H] of list){
   const entry={window:[W,H],ok:true,errors:[]};
   screen.sizes.push(entry);
   let viewport,scale;
   if(adaptive){
    ({scale,viewport}=viewportFor([W,H],reference,report.minScale,report.maxScale,report.match,report.linearMatch));
   }else{
    scale=Math.min(W/reference[0],H/reference[1]);
    viewport=[W,H];
   }
   // Chrome takes integer CSS viewports; the rounding is recorded and stays below one CSS pixel.
   const vw=Math.max(1,Math.round(viewport[0])),vh=Math.max(1,Math.round(viewport[1]));
   const dpr=adaptive?scale:1;
   Object.assign(entry,{scale,viewport,chromeViewport:[vw,vh],dpr});
   const chosen=adaptive?pick(viewport[0],viewport[1]):pick(W,H);
   Object.assign(entry,chosen);
   if(!chosen.exact){entry.ok=false;entry.errors.push('no compiled profile for @media results '+chosen.signature)}
   const page=await browser.open(url,{width:vw,height:vh,scale:dpr,background});
   try{
    // The layout is measured and shot settled: finite animations (an opening sequence) are paused at their end, so a
    // slow first page in the virtual time budget is not caught mid-animation, then the page draws one more frame
    // (while virtual time stands still the screenshot would read the previous one). Endless animations run on.
    await settle(page);
    await page.advance(100);
    const data=await page.evaluate('('+probe+')('+JSON.stringify(texts)+')');
    entry.inner=[data.innerWidth,data.innerHeight];entry.chromeDpr=data.dpr;
    if(data.innerWidth!==vw||data.innerHeight!==vh){entry.ok=false;entry.errors.push('Chrome viewport '+data.innerWidth+'x'+data.innerHeight+' instead of '+vw+'x'+vh)}
    const expected=trees.map(t=>evaluate(t,vw,vh));
    data.media.forEach((m,i)=>{if(m!==expected[i]){entry.ok=false;entry.errors.push('@media "'+texts[i]+'" is '+m+' in Chrome, '+expected[i]+' in Vice UI')}});
    entry.media=data.media;
    // Window pixels: adaptive screens scale CSS pixels by dpr; fixed screens fit main into the window.
    const ox=adaptive?0:(W-scale*data.main.w)/2,oy=adaptive?0:(H-scale*data.main.h)/2;
    entry.nodes=data.nodes.map(n=>({...n,px:[ox+(n.x-data.main.x)*scale,oy+(n.y-data.main.y)*scale,n.w*scale,n.h*scale]}));
    entry.problems=data.problems;
    if(adaptive&&data.problems.length){entry.ok=false;entry.errors.push(...data.problems.map(p=>p.id+': '+p.kind+' '+p.message))}
    if(fitShots&&!adaptive&&(Math.abs(scale-1)>1e-9||Math.abs(ox)>1e-9||Math.abs(oy)>1e-9)){
     await page.evaluate('(()=>{const m=document.querySelector("main");m.style.transformOrigin="0 0";m.style.transform="translate('+(ox-data.main.x)+'px,'+(oy-data.main.y)+'px) scale('+scale+')"})()',false);
     await page.advance(100);
     entry.fitted={scale,offset:[ox,oy]};
    }
    // Keep the CSS viewport at its measured integer size. Request the exact physical
    // window from Chrome when fractional DPR rounds the backing surface differently.
    const clip=adaptive&&(Math.round(vw*dpr)!==W||Math.round(vh*dpr)!==H)
     ?{x:0,y:0,width:W/dpr,height:H/dpr,scale:1}:undefined;
    const png=await page.screenshot(clip);
    entry.screenshot=[...pngSize(png)];
    if(entry.screenshot[0]!==W||entry.screenshot[1]!==H)throw Error('Expected '+W+'x'+H+', got '+entry.screenshot.join('x'));
    entry.file=name+'-'+W+'x'+H+'.png';
    fs.writeFileSync(path.join(out,entry.file),png);
   }catch(e){entry.ok=false;entry.errors.push(e.message)}
   finally{await page.close()}
   if(!entry.ok){screen.ok=false;failures++}
  }
  if(adaptive){
   // One live page: 1920x1080, narrow, ultrawide and back. The final state must equal the first.
   const steps=[[1920,1080],[1024,768],[3840,1080],[1920,1080]].map(([W,H])=>({W,H,...viewportFor([W,H],reference,report.minScale,report.maxScale,report.match,report.linearMatch)}));
   const page=await browser.open(url,{width:Math.round(steps[0].viewport[0]),height:Math.round(steps[0].viewport[1]),scale:steps[0].scale});
   try{
    const states=[];
    for(const st of steps){
     await page.resize(Math.round(st.viewport[0]),Math.round(st.viewport[1]),st.scale);
     await settle(page);
     states.push(await page.evaluate('('+probe+')('+JSON.stringify(texts)+')'));
    }
    const a=states[0].nodes,b=states.at(-1).nodes;
    const moved=a.filter((n,i)=>['x','y','w','h'].some(k=>Math.abs(n[k]-b[i][k])>.01)||n.shown!==b[i].shown).map(n=>n.id);
    screen.live={steps:steps.map(s=>[s.W,s.H]),signatures:states.map(s=>s.media.map(m=>m?'1':'0').join('')),restored:!moved.length,moved};
    if(moved.length){screen.ok=false;failures++;screen.errors.push('live resize did not restore: '+moved.join(', '))}
    // Threshold sweeps on the same page, in CSS pixels at scale 1, both directions.
    const thresholds={w:new Set(),h:new Set()};
    (function scan(n){if(n.op==='test'&&n.feature!=='aspect')thresholds[n.feature[0]].add(n.value);for(const k of n.kids||[])scan(k)})({op:'root',kids:trees});
    for(const axis of ['w','h'])for(const t of thresholds[axis]){
     const seq=[-1,0,1,0,-1].map(d=>Math.round(t)+d);
     const marks=[];
     for(const v of seq){
      const w=axis==='w'?v:reference[0],h=axis==='h'?v:reference[1];
      await page.resize(w,h,1);
      const got=await page.evaluate(JSON.stringify(texts)+'.map(q=>matchMedia(q).matches)');
      const want=trees.map(tr=>evaluate(tr,w,h));
      const ok=got.every((g,i)=>g===want[i]);
      marks.push({size:[w,h],signature:got.map(g=>g?'1':'0').join(''),ok,profile:pick(w,h).profile});
      if(!ok){screen.ok=false;failures++;screen.errors.push('sweep '+axis+'='+v+': Chrome and Vice UI disagree')}
     }
     screen.sweeps.push({axis:axis==='w'?'width':'height',threshold:t,marks});
    }
   }finally{await page.close()}
  }
 }
}finally{
 await browser.close();
 fs.rmSync(tmp,{recursive:true,force:true});
}

const summary={created:new Date().toISOString(),browser:browser.version,ok:failures===0,failures,screens:results};
fs.writeFileSync(path.join(out,'matrix.json'),JSON.stringify(summary,null,1));
const esc=s=>String(s).replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
const rows=results.flatMap(s=>s.sizes.map(e=>`<tr class="${e.ok?'ok':'bad'}"><td>${esc(s.screen)}</td><td>${e.window.join('×')}</td><td>${e.scale.toFixed(4)}</td><td>${e.viewport.map(v=>v.toFixed(1)).join('×')}</td><td>${(e.inner||[]).join('×')}</td><td>${esc(e.signature)} → ${e.profile>=0?s.profiles[e.profile].join('×'):'none'}</td><td>${e.ok?'✅':'❌ '+esc(e.errors.join('; '))}</td><td>${e.file?`<a href="${e.file}"><img src="${e.file}"></a>`:''}</td></tr>`));
fs.writeFileSync(path.join(out,'matrix.html'),`<!doctype html><meta charset="utf-8"><title>Vice UI matrix</title><style>
body{font:14px sans-serif;background:#140c1a;color:#eee}table{border-collapse:collapse}td,th{border:1px solid #444;padding:4px 8px;vertical-align:top}img{max-width:240px}
.bad{background:#3a1020}label{display:block;margin:8px 0}body.only .ok{display:none}</style>
<h1>Vice UI · window matrix</h1><p>${esc(summary.created)} · ${esc(summary.browser)} · ${summary.ok?'✅ all passed':'❌ '+failures+' failures'}</p>
<label><input type="checkbox" onchange="document.body.classList.toggle('only',this.checked)"> Only differences</label>
<table><tr><th>Screen</th><th>Window</th><th>Scale</th><th>CSS viewport</th><th>Chrome</th><th>@media → profile</th><th>Result</th><th>Frame</th></tr>${rows.join('')}</table>
${results.filter(s=>s.live).map(s=>`<h2>${esc(s.screen)} live resize</h2><p>${s.live.steps.map(v=>v.join('×')).join(' → ')}: ${s.live.restored?'✅ restored':'❌ moved: '+esc(s.live.moved.join(', '))}</p>`).join('')}`);
if(json)console.log(JSON.stringify(summary));
else{
 for(const s of results)console.log(s.screen,s.ok?'OK':'FAILED',s.sizes.filter(e=>e.ok).length+'/'+s.sizes.length,'sizes',s.live?'live '+(s.live.restored?'restored':'MOVED'):'',s.sweeps.length?s.sweeps.length+' sweeps':'',...s.errors.slice(0,3));
 console.log(failures?'FAIL '+failures:'PASS','→',path.join(out,'matrix.html'));
}
process.exitCode=failures?1:0;
