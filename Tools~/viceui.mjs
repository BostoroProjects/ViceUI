import {audit,autoIds,autoBehaviour,autoMarkers} from './diagnostics.mjs';
import {launch,findBrowser,pngSize} from './chrome.mjs';
import {parseMedia,constants,evaluate,flatten,regions,signature} from './media.mjs';
import {pageText,resolveFonts} from './text.mjs';
import {normalize as cssNormalize,evaluate as cssEvaluate} from './cssmath.mjs';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import {fileURLToPath,pathToFileURL} from 'node:url';
const [input,output,mode='build']=process.argv.slice(2);
const source=input&&path.resolve(input);
const name=source&&path.basename(source,'.html');
if(!name||!/^\w+$/.test(name)||!name.match(/^[a-zA-Z]/)||path.extname(source)!=='.html'||
   !output||!['build','validate'].includes(mode))
 throw Error('viceui.mjs Screen.html OutputDirectory [build|validate] [--json]');
const out=path.resolve(output);
const browserPath=findBrowser();
if(!browserPath) throw Error('Set VICEUI_BROWSER to a Chrome or Edge executable');
if(mode==='build')fs.mkdirSync(out,{recursive:true});
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'viceui-'));
// JSON format: 1 = 0.4.x (widths only); 2 = viewports, media conditions and adaptive fit;
// 3 = exact text: font chains, typography for every text node and the browser's line boxes.
const FORMAT=3, VERSION='0.4.13-preview.3';

// Skyline packing shared by the page (fixed screens) and Node (adaptive screens).
// Keeps the previous candidate widths and also tries narrower, more closely spaced layouts.
function packTiles(sorted){
  const maxSize=2048, gutter=2;
  const minWidth=sorted.reduce((w,t)=>Math.max(w,t.w+2*gutter),0);
  const limits=new Set();
  for(let w=512;w<=maxSize;w+=128)limits.add(w);
  limits.add(minWidth);
  for(let w=Math.ceil(minWidth/32)*32;w<=maxSize;w+=32)limits.add(w);
  let best;
  for(const limit of limits){
   if(limit<minWidth||limit>maxSize)continue;
   const skyline=new Uint16Array(limit);
   const positions=[];
   let w=0,h=0;
   for(const t of sorted){
    const span=t.w+2*gutter,height=t.h+2*gutter;
    let x=-1,y=maxSize+1;
    // Sliding maximum of the skyline under the candidate tile.
    const queue=[];
    let head=0;
    for(let i=0;i<limit;i++){
     while(queue.length>head && skyline[queue.at(-1)]<=skyline[i])queue.pop();
     queue.push(i);
     if(queue[head]<=i-span)head++;
     if(i+1<span)continue;
     const peak=skyline[queue[head]];
     if(peak<y){x=i+1-span;y=peak;if(!y)break}
    }
    if(x<0||y+height>maxSize)break;
    skyline.fill(y+height,x,x+span);
    w=Math.max(w,x+span);h=Math.max(h,y+height);
    positions.push([x+gutter,y+gutter]);
   }
   if(positions.length===sorted.length&&(!best||w*h<best.w*best.h))best={w,h,positions};
  }
  return best||null;
}

// CSS border-image sources: their natural size decides the nine-slice tile, so it is read
// before extraction (images decode asynchronously).
async function borderImages(){
 for(const el of document.querySelectorAll('main, main *')){
  const src=getComputedStyle(el).borderImageSource;
  if(src==='none')continue;
  const url=src.match(/^url\("?(.*?)"?\)$/)?.[1];
  if(!url){el.dataset.viceBorderImage='gradient';continue}
  const img=new Image();
  img.src=url;
  try{await img.decode()}catch{}
  el.dataset.viceBorderImage=img.naturalWidth+'x'+img.naturalHeight;
 }
}
function extract(paint,frozen,chunk,plan,liveBackgrounds=[]){
 // Every media list in document order: stylesheet media, @import media and @media rules,
 // including rules nested in @supports, @layer and @container blocks.
 function mediaLists(){
  const lists=[];
  function rules(list){
   for(const rule of list){
    if(rule instanceof CSSImportRule){
     if(rule.media.length)lists.push(rule.media);
     if(rule.styleSheet)rules(rule.styleSheet.cssRules);
    }else if(rule instanceof CSSMediaRule){lists.push(rule.media);rules(rule.cssRules)}
    else if(rule.cssRules)rules(rule.cssRules);
   }
  }
  for(const sheet of document.styleSheets){
   if(sheet.ownerNode?.dataset?.viceInternal!==undefined)continue;
   if(sheet.media.length)lists.push(sheet.media);
   rules(sheet.cssRules);
  }
  return lists;
 }
 const media=mediaLists().map(m=>({text:m.mediaText,matches:matchMedia(m.mediaText).matches}));
 // The atlas page has a different viewport, so freeze each rule to the profile's result.
 if(paint&&frozen)mediaLists().forEach((m,i)=>{m.mediaText=frozen[i]?'all':'not all'});
 const viewport={width:innerWidth,height:innerHeight,dpr:devicePixelRatio};
 const ids=new Set(), tiles=new Map(), jobs=[];
 function pack(){
  const sorted=[...tiles.values()].sort((a,b)=>b.h-a.h||b.w-a.w);
  if(!sorted.length)return {w:0,h:0};
  const best=packTiles(sorted);
  // Only the reference profile is painted; other profiles report the overflow instead.
  if(!best){if(paint)throw Error('atlas exceeds 2048, reduce data-fx samples or decoration sizes');return null}
  sorted.forEach((t,i)=>{[t.x,t.y]=best.positions[i]});
  return best;
 }
 {const st=document.createElement('style');st.textContent='[data-vice-nopseudo]::before,[data-vice-nopseudo]::after{display:none!important}';document.head.append(st)}
 const screen=document.querySelector('main');
 if(document.documentElement.dataset.viceError)throw Error(document.documentElement.dataset.viceError);
 const fit=screen.dataset.fit||'fixed';
 if(!['fixed','adaptive'].includes(fit))throw Error('data-fit must be fixed or adaptive');
 const adaptive=fit==='adaptive';
 if(adaptive&&screen.dataset.widths)throw Error('data-widths belongs to data-fit="fixed"; adaptive screens take profiles from @media rules');
 if(screen.querySelector('vice-use'))throw Error('Unexpanded component. Include library.js and templates.js');
 const themes=screen.dataset.themes?.trim().split(/\s+/)||[];
 if(themes.length&&(themes.length<2||themes.length>6||new Set(themes).size!==themes.length||
    themes.some(t=>!/^[a-z][a-z0-9-]*$/.test(t))||!themes.includes(screen.dataset.theme)))
  throw Error('data-themes needs 2..6 unique names and an active data-theme');
 if(screen.querySelector('template[data-repeat]'))throw Error('Unexpanded template. Check templates.js and the preview data');
 const tracks=new Map(), paints=new Map();
 const paintProps=['filter','boxShadow','backgroundColor','backgroundPositionX','backgroundPositionY','maskPosition','maskPositionX','maskPositionY','borderLeftColor','borderRightColor','borderTopColor','borderBottomColor'];
 const paintStyle=style=>Object.fromEntries(paintProps.filter(k=>style[k]).map(k=>[k,style[k]]));
 function samples(el){
  const n=Number(el.dataset.fx);
  if(!Number.isInteger(n)||n<3||n>41)throw Error(el.id+': data-fx needs 3..41 samples');
  return n;
 }
 // Read transforms before disabling them for layout. The atlas always stores the local rectangle.
 function pose(el,s,m){
  if(!m.is2D||s.perspective!=='none'||s.rotate!=='none'||s.scale!=='none'||s.translate!=='none')
   throw Error(el.id+': use 2D transform functions, without perspective or individual transform properties');
  const [ox,oy]=s.transformOrigin.split(' ').map(parseFloat);
  const size=(dim,lo,hi)=>{
   const value=parseFloat(s[dim]);
   if(!Number.isFinite(value))return dim==='width'?el.offsetWidth:el.offsetHeight;
   return value+(s.boxSizing==='border-box'?0:['padding'+lo,'padding'+hi,'border'+lo+'Width','border'+hi+'Width'].reduce((sum,k)=>sum+parseFloat(s[k]),0));
  };
  return {a:m.a,b:m.b,c:m.c,d:m.d,tx:m.e,ty:m.f,
   px:ox/(size('width','Left','Right')||1),py:oy/(size('height','Top','Bottom')||1)};
 }
 const readMatrix=s=>new DOMMatrix(s.transform==='none'?'':s.transform);
 const relativeMotion=new Set();
 const identity={a:1,b:0,c:0,d:1,tx:0,ty:0,px:.5,py:.5};
 // Sample the browser's interpolation, including timing functions and intermediate keys.
 for(const a of screen.getAnimations({subtree:true})){
  if(!(a instanceof CSSAnimation))continue;
  if(a.effect.target.closest('[data-layer]'))throw Error('data-layer requires static artwork');
  const el=a.effect.target;
  const fx=el.hasAttribute('data-fx');
  const paintFrames=[];
  if(a.effect.getKeyframes().some(f=>Object.keys(f).some(k=>!['offset','computedOffset','easing','composite','transform','transformOrigin','opacity',...(fx?paintProps:[])].includes(k))))
   throw Error(el.id+': unsupported keyframe property, use data-fx for shadow, colour or position');
  if(tracks.has(el))continue;
  const siblings=screen.getAnimations({subtree:true}).filter(other=>other instanceof CSSAnimation&&other.effect.target===el);
  const keys=anim=>anim.effect.getKeyframes();
  const opacityOnly=anim=>keys(anim).some(k=>'opacity' in k)&&keys(anim).every(k=>Object.keys(k).every(p=>['offset','computedOffset','easing','composite','opacity'].includes(p)));
  const main=siblings.find(anim=>!opacityOnly(anim))||a,t=main.effect.getTiming();
  const clock=timing=>({seconds:timing.duration/1000,delay:timing.delay/1000,loop:timing.iterations===Infinity,
   repeats:Number.isFinite(timing.iterations)?Math.ceil(timing.iterations):1,
   lastCycle:Number.isFinite(timing.iterations)?timing.iterations%1:0,reverse:timing.direction.includes('reverse'),
   alternate:timing.direction.startsWith('alternate'),backwards:['both','backwards'].includes(timing.fill),
   forwards:['both','forwards'].includes(timing.fill)});
  let opacityClock;
  for(const other of siblings){
   if(keys(other).some(k=>/translate(?:X|Y|3d)?\([^)]*%/i.test(k.transform||'')))relativeMotion.add(el);
   const timing=other.effect.getTiming();
   if(other.playState!==main.playState)throw Error(el.id+': use the same play state or separate wrappers');
   if(JSON.stringify(timing)!==JSON.stringify(t)){
    if(!opacityOnly(other)||siblings.some(x=>x!==other&&keys(x).some(k=>'opacity' in k)))
     throw Error(el.id+': independent clocks need disjoint opacity and transform channels, use nested wrappers');
    if(!timing.duration||!(timing.iterations===Infinity||timing.iterations>0&&timing.iterations<=100000))
     throw Error(el.id+': opacity needs positive duration and 0 < iterations <= 100000 or infinite');
    opacityClock=clock(timing);
   }
   if(other.effect.getKeyframes().some(f=>Object.keys(f).some(k=>!['offset','computedOffset','easing','composite','transform','transformOrigin','opacity',...(fx?paintProps:[])].includes(k))))
    throw Error(el.id+': unsupported parallel keyframe property');
  }
  if(!t.duration||!(t.iterations===Infinity||t.iterations>0&&t.iterations<=100000))
   throw Error(el.id+': use one animation with nonzero duration and 0 < iterations <= 100000 or infinite');
  const paused=main.playState==='paused';
  if(el.closest('[data-timeline]')&&(t.iterations===Infinity||opacityClock?.loop||paused))
   throw Error(el.id+': use finite running clips and pause the timeline as a group');
  const frames=[];
  for(const other of siblings)other.pause();
  // Store a single forward cycle; Unity evaluates the delay, direction and fill.
  for(const other of siblings)other.effect.updateTiming({delay:0,iterations:1,direction:'normal',fill:'both'});
  for(let i=0;i<=40;i++){
   for(const other of siblings)other.currentTime=other.effect.getTiming().duration*i/40;
   const style=getComputedStyle(el),m=new DOMMatrix(style.transform==='none'?'':style.transform);
   const p=pose(el,style,m);
   const [ox,oy]=style.transformOrigin.split(' ').map(parseFloat);
   frames.push({pose:p,x:m.e+(ox-el.offsetWidth/2)*(1-m.a),y:-m.f-(oy-el.offsetHeight/2)*(1-m.d),sx:m.a,sy:m.d,alpha:+style.opacity});
  }
  if(fx){
   const count=samples(el);
   for(let i=0;i<count;i++){
    for(const other of siblings)other.currentTime=t.duration*i/(count-1);
    paintFrames.push(paintStyle(getComputedStyle(el)));
   }
   paints.set(el,paintFrames);
  }
  tracks.set(el,{...clock(t),opacityClock,paused,frames});
  for(const other of siblings)other.cancel();
 }
 const buttons=[...screen.querySelectorAll('button,a[href],summary')];
 const order=new Map([...screen.querySelectorAll('button,a[href],summary,input,textarea,select')].map((el,i)=>[el,i]));
 // Chrome computes the easing curve. Keep property-specific times, including CSS list repetition.
 const transitions=new Map(),curvesByName=new Map();
 for(const button of buttons){
  const s=getComputedStyle(button),props=s.transitionProperty.split(/,\s*/);
  const times=s.transitionDuration.split(',').map(parseFloat),waits=s.transitionDelay.split(',').map(parseFloat);
  if(!times.some(t=>t>0))continue;
  const easings=s.transitionTimingFunction.split(/,(?![^(]*\))/).map(e=>e.trim());
  const channels=['transform','opacity','background-color','color'].map(property=>{
   const i=props.findLastIndex(p=>p===property||p==='all'||p==='background'&&property==='background-color');
   if(i<0)return {seconds:0,delay:0};
   const easing=easings[i%easings.length];
   if(!curvesByName.has(easing)){
    const effect=new KeyframeEffect(null,[],{duration:1000,easing,fill:'both'});
    const anim=new Animation(effect);
    const samples=Array.from({length:101},(_,j)=>{anim.currentTime=j*10;return effect.getComputedTiming().progress});
    curvesByName.set(easing,samples);
   }
   return {seconds:times[i%times.length],delay:waits[i%waits.length],steps:easing.startsWith('steps('),samples:curvesByName.get(easing)};
  });
  transitions.set(button,channels);
 }
 const delays=new Map(buttons.map(b=>[b,parseFloat(getComputedStyle(b).transitionDelay)]));
 const linkedRules=screen.hasAttribute('data-interaction')||screen.hasAttribute('data-vice-fit')||screen.hasAttribute('data-auto');
 const curves=new Map(buttons.map(b=>[b,getComputedStyle(b).transitionTimingFunction.split(/,(?![^(]*\))/)[0]]));
 const durations=new Map(buttons.map(b=>[b,Math.max(...getComputedStyle(b).transitionDuration.split(',').map(v=>parseFloat(v)))]));
 // State rules anywhere (also inside @media, @supports, @layer and nested rules) apply to the state copies below.
 // :focus-visible is the keyboard and gamepad focus, the focus state of a game button.
 (function states(list){
  for(const rule of list){
   if(linkedRules&&rule.selectorText?.includes(':focus-within'))rule.selectorText=rule.selectorText.replaceAll(':focus-within','[data-vice-within]');
   if(rule.selectorText&&/:(valid|invalid|checked)\b/.test(rule.selectorText))
    rule.selectorText=rule.selectorText.replace(/:(valid|invalid|checked)\b/g,(_,key)=>':is(:where(:not([data-vice-probe])):'+key+',[data-vice-'+key+'])');
   if(rule.selectorText&&/:(hover|focus|focus-visible|active|disabled)(?![-\w])/.test(rule.selectorText))
    rule.selectorText=rule.selectorText.replace(/:(hover|focus-visible|focus|active|disabled)(?![-\w])/g,(m,k)=>'[data-vice-state="'+(k==='focus-visible'?'focus':k)+'"]');
   if(rule.cssRules)states(rule.cssRules);
  }
 })([...document.styleSheets].flatMap(sheet=>{try{return [...sheet.cssRules]}catch{return []}}));
 const freeze=document.createElement('style');
 freeze.textContent='*{transition:none!important;animation:none!important}';
 document.head.append(freeze);
 const transforms=new Map();
 for(const el of [screen,...screen.querySelectorAll('[id]')]){
  if(el.closest('[data-layer]')||el.parentElement.closest('[data-static]'))continue;
  const s=getComputedStyle(el);
  if(s.transform==='none'&&s.perspective==='none'&&s.rotate==='none'&&s.translate==='none'&&s.scale==='none')continue;
  transforms.set(el,pose(el,s,readMatrix(s)));
 }
 for(const el of transforms.keys())el.setAttribute('data-vice-local','');
 freeze.textContent+='[data-vice-local]{transform:matrix(1,0,0,1,0,0)!important}';
 const bounds=screen.getBoundingClientRect();
 // A subtree removed by display:none in this profile. The tree shape stays identical so
 // profiles can be merged; geometry comes from the profiles where the node is shown.
 function stub(el){
  const id=el.id;
  if(!/^[-\w]+$/.test(id)||ids.has(id))throw Error(id+': missing/duplicate id');
  ids.add(id);
  const leaf=el.hasAttribute('data-static')||el.tagName==='SELECT'||el.tagName==='INPUT'||el.hasAttribute('data-type')||viceText.rich(el);
  const layered=el.hasAttribute('data-composite');
  return {id,profileHidden:true,children:leaf?[]:[...el.children].filter(c=>!c.dataset.viceCopy&&!(layered&&c.hasAttribute('data-layer'))).map(stub)};
 }
 const texts=[],textIssues=[];
 // Some Chrome builds report flex-start/flex-end as flow-start/flow-end in computed styles.
 const flowless=x=>x==='flow-start'?'flex-start':x==='flow-end'?'flex-end':x;
 // Typography of a text node. data-type keeps the strict 0.4 checks; other text follows the
 // browser and reports what Unity cannot reproduce.
 // Where a flex or grid container puts its anonymous text item: vertical position of the
 // line box and, for a single line, the horizontal one.
 function place(s,align,el){
  const v=x=>(x=flowless(x),['center','safe center','unsafe center'].includes(x)?'center':['flex-end','end','last baseline','self-end'].includes(x)?'bottom':'top');
  const h=x=>(x=flowless(x),['center','safe center','unsafe center','space-around','space-evenly'].includes(x)?'center':['flex-end','end','right','self-end'].includes(x)?'right':null);
  if(s.display==='flex'||s.display==='inline-flex'){
   const row=!s.flexDirection.startsWith('column'),rev=s.flexDirection.endsWith('reverse');
   if(row)return {valign:v(s.alignItems),align:h(s.justifyContent)||(rev&&s.justifyContent==='normal'?'right':align)};
   return {valign:rev&&['normal','flex-start'].includes(flowless(s.justifyContent))?'bottom':v(s.justifyContent),align:h(s.alignItems)||align};
  }
  if(s.display==='grid'||s.display==='inline-grid')
   return {valign:v(s.alignItems==='normal'?s.alignContent:s.alignItems),align:h(s.justifyItems)||h(s.justifyContent)||align};
  // A button centres its content block vertically whatever its display (Chrome lays it out
  // as an anonymous flex box); author flex or grid alignment is read above.
  if(el&&el.tagName==='BUTTON')return {valign:'center',align};
  return {valign:s.display==='table-cell'&&s.verticalAlign==='middle'?'center':'top',align};
 }
 function typeOf(el,s,r,strict,fail){
  const note=(code,property,message)=>textIssues.push({code,id:el.id,property,message});
  const px=v=>parseFloat(v)||0;
  let space=s.whiteSpace;
  if(!['normal','nowrap','pre','pre-wrap','pre-line','break-spaces'].includes(space)){
   if(strict)fail('unsupported white-space');
   note('VUI046','white-space',space+' is read as normal');space='normal';
  }
  if(space==='break-spaces'){
   if(strict)fail('unsupported white-space');
   note('VUI046','white-space','break-spaces is read as pre-wrap');space='pre-wrap';
  }
  let align=s.textAlign==='start'||s.textAlign==='-webkit-auto'?'left':s.textAlign==='end'?'right':s.textAlign;
  if(!['left','right','center'].includes(align)||s.direction!=='ltr'){
   if(strict)fail('use left, center or right alignment in LTR text');
   align=align==='justify'?'left':align==='-webkit-center'?'center':'left';
  }
  let transform=s.textTransform;
  if(!['none','uppercase','lowercase','capitalize'].includes(transform)){
   if(strict)fail('use uppercase, lowercase or none');
   note('VUI046','text-transform',transform+' is not exported');transform='none';
  }
  const hidden=['hidden','clip'].includes(s.overflowX);
  // Chrome may report another display for a clamped -webkit-box; the orient decides.
  const box=s.webkitBoxOrient==='vertical'&&(s.display.includes('-webkit-box')||s.display==='flow-root'||s.display==='block');
  const lines=box?parseInt(s.webkitLineClamp)||0:0;
  if(strict&&parseInt(s.webkitLineClamp)&&!box)fail('line clamp needs vertical -webkit-box, wrapping and explicit line-height');
  const ellipsis=lines>0||s.textOverflow==='ellipsis'&&hidden&&(space==='nowrap'||space==='pre');
  if(strict&&(lines>0||s.textOverflow==='ellipsis')&&!hidden)fail('ellipsis requires overflow:hidden');
  if(strict&&s.textOverflow==='ellipsis'&&!lines&&s.whiteSpace!=='nowrap')fail('use nowrap for ellipsis or -webkit-line-clamp for multiple lines');
  if(lines&&(s.lineHeight==='normal'||space==='nowrap')){
   if(strict)fail('line clamp needs vertical -webkit-box, wrapping and explicit line-height');
   note('VUI046','line-clamp','line clamp needs wrapping and an explicit line-height');
  }
  const inset=side=>px(s['padding'+side])+px(s['border'+side+'Width']);
  const style={space,word:px(s.wordSpacing),line:px(s.lineHeight),lines,align,
   left:inset('Left'),right:inset('Right'),top:inset('Top'),bottom:inset('Bottom'),
   decoration:s.textDecorationLine,
   italic:s.fontStyle!=='normal',transform,
   wordBreak:s.wordBreak,overflowWrap:s.overflowWrap,hyphens:s.hyphens,indent:px(s.textIndent),
   ...place(s,align,el),
   overflow:ellipsis?'ellipsis':hidden?'clip':'strict'};
  // Explicit permission to shrink the font when a value does not fit (Unity only; CSS has no
  // such rule). Without it text keeps its CSS size.
  if(el.dataset.shrink!==undefined){
   const v=Number(el.dataset.shrink);
   if(!(v>0&&v<1))fail('data-shrink expects the smallest allowed size as a ratio between 0 and 1, for example 0.8');
   style.shrink=v;
  }
  // A positioned box or a flex or grid item sized by its text (shrink-to-fit width, auto
  // height) keeps following it in Unity. A live container (ViceLayout) sizes its items itself;
  // elsewhere the label resizes its own box.
  const parentDisplay=el.parentElement?getComputedStyle(el.parentElement).display:'';
  // So is a text in an inline box of its own in block flow (a span on its line): its box is as wide as its text.
  if(['absolute','fixed'].includes(s.position)||/flex|grid/.test(parentDisplay)||s.display==='inline'&&/^(block|flow-root|list-item)$/.test(parentDisplay)){
   const f=viceText.fit(el,r);
   if(f){
    if(f.width){style.fitWidth=f.width;style.growX=f.growX}
    // An inline box is as tall as its font's content area, not its line: only its width follows the text.
    if(f.growY&&s.display!=='inline'){style.fitHeight=true;style.growY=f.growY}
   }
  }
  if(style.indent)note('VUI046','text-indent','text-indent is not exported');
  if(s.fontVariantCaps!=='normal')note('VUI046','font-variant-caps',s.fontVariantCaps+' is not exported');
  if(s.fontFeatureSettings!=='normal')note('VUI046','font-feature-settings','font-feature-settings is not exported');
  if(s.fontStretch!=='100%'&&s.fontStretch!=='normal')note('VUI046','font-stretch','font-stretch is not exported');
  if(lines&&r.height+.51<lines*style.line+style.top+style.bottom)fail('not enough height for clamped lines');
  return style;
 }
 const paintKeys=new Map(),paintBounds=new Map(),raisedBounds=new Map(),placedEdges=new Map();
 // Click areas: in Chrome a box that covers a button takes its clicks; in Unity only graphics marked as raycast
 // targets do. Each control is probed on a grid of points: whatever Chrome hits there instead of the control (a label,
 // a dialog, a backdrop) becomes a raycast target in Unity (block). Overlays that are not over a control yet but sit
 // above the page (position absolute or fixed with a positive z-index: menus, dialogs) block too.
 const blockers=new Set(),passes=new Map();
 const draws=el=>{const cs=getComputedStyle(el);
  return el.matches('img,svg,canvas,video')||cs.backgroundColor.replace(/\s/g,'')!=='rgba(0,0,0,0)'||cs.backgroundImage!=='none'||
   cs.borderImageSource!=='none'||[...el.childNodes].some(n=>n.nodeType===3&&n.textContent.trim())};
 for(const c of screen.querySelectorAll('button,a[href],summary,input,select,textarea')){
  if(c.closest('[data-vice-invisible]'))continue;
  const q=c.getBoundingClientRect();
  const cs=getComputedStyle(c);
  if(!q.width||!q.height||cs.pointerEvents==='none'||cs.visibility!=='visible')continue;
  for(let i=1;i<6;i++)for(let j=1;j<4;j++){
   const x=q.left+q.width*i/6,y=q.top+q.height*j/4;
   if(x<0||y<0||x>=innerWidth||y>=innerHeight)continue;
   let hit=document.elementFromPoint(x,y);
   if(!hit||hit===c||c.contains(hit)||hit.contains(c))continue;
   while(hit&&hit!==screen&&!hit.id)hit=hit.parentElement;
   if(!hit||hit===screen||!screen.contains(hit)||hit.closest('[data-vice-invisible]'))continue;
   // A box that draws nothing (a transparent page or area laid over the controls) keeps letting the clicks through,
   // as Unity always did; VUI069 says that the browser would stop them.
   if(draws(hit))blockers.add(hit);else if(!passes.has(hit))passes.set(hit,c.id);
  }
 }
 for(const el of screen.querySelectorAll('*')){
  const cs=getComputedStyle(el);
  if(['absolute','fixed'].includes(cs.position)&&Number(cs.zIndex)>0&&cs.pointerEvents!=='none'&&!el.closest('button')&&!el.closest('[data-vice-invisible]'))blockers.add(el);
 }
 // Paint outside the border box per side [top, right, bottom, left] in CSS px: outer box shadows, the outline,
 // drop-shadow and blur filters, text shadows of baked text, pseudo-elements and the boxes of baked descendants.
 // A baked tile grows by these pads, so nothing is cut at its edge (data-bleed is a lower limit on every side).
 const pxList=v=>(String(v).replace(/(?:rgba?|hsla?|color|lab|lch|oklab|oklch)\([^()]*\)/g,'').match(/-?(?:\d+\.?\d*|\.\d+)(?:e-?\d+)?px/g)||[]).map(parseFloat);
 const cssList=v=>!v||v==='none'?[]:v.split(/,(?![^(]*\))/).map(x=>x.trim());
 const shadowsOf=v=>cssList(v).map(sh=>{const [x=0,y=0,blur=0,spread=0]=pxList(sh);return {x,y,blur,spread,inset:/\binset\b/.test(sh)}});
 function transformedBox(ps,x0,y0,w,h){
  if(ps.transform==='none')return [x0,y0,x0+w,y0+h];
  const m=new DOMMatrix(ps.transform),[ox=0,oy=0]=ps.transformOrigin.split(' ').map(parseFloat);
  const pts=[[0,0],[w,0],[0,h],[w,h]].map(([x,y])=>m.transformPoint(new DOMPoint(x-ox,y-oy))).map(p=>[p.x+ox+x0,p.y+oy+y0]);
  return [Math.min(...pts.map(p=>p[0])),Math.min(...pts.map(p=>p[1])),Math.max(...pts.map(p=>p[0])),Math.max(...pts.map(p=>p[1]))];
 }
 function inkOf(el,s,w,h,own=true){
  const ink=[0,0,0,0],px=v=>parseFloat(v)||0;
  const grow=(t,r,b,l)=>{ink[0]=Math.max(ink[0],t);ink[1]=Math.max(ink[1],r);ink[2]=Math.max(ink[2],b);ink[3]=Math.max(ink[3],l)};
  // Skia blurs a shadow with sigma = blur / 2; three sigmas hold all but the last 1/255.
  for(const sh of shadowsOf(s.boxShadow))if(!sh.inset){const e=sh.spread+1.5*sh.blur;grow(e-sh.y,e+sh.x,e+sh.y,e-sh.x)}
  if(s.outlineStyle!=='none'&&px(s.outlineWidth)>0){const e=Math.max(0,px(s.outlineOffset)+px(s.outlineWidth));grow(e,e,e,e)}
  // Pseudo-elements: their boxes (positioned against this box when it is positioned), transforms and own effects.
  if(own)for(const p of ['::before','::after']){
   const ps=getComputedStyle(el,p);
   if(['none','normal'].includes(ps.content)||ps.display==='none')continue;
   // Pseudo-elements do not match *, so they keep box-sizing:content-box unless a rule says otherwise.
   const extraW=ps.boxSizing==='border-box'?0:px(ps.paddingLeft)+px(ps.paddingRight)+px(ps.borderLeftWidth)+px(ps.borderRightWidth);
   const extraH=ps.boxSizing==='border-box'?0:px(ps.paddingTop)+px(ps.paddingBottom)+px(ps.borderTopWidth)+px(ps.borderBottomWidth);
   const pw=px(ps.width)+extraW,ph=px(ps.height)+extraH,bl=px(s.borderLeftWidth),bt=px(s.borderTopWidth),br=px(s.borderRightWidth),bb=px(s.borderBottomWidth);
   let x0=bl+px(s.paddingLeft),y0=bt+px(s.paddingTop);
   if(ps.position==='absolute'&&s.position!=='static'){
    x0=ps.left!=='auto'?bl+px(ps.left)+px(ps.marginLeft):w-br-px(ps.right)-px(ps.marginRight)-pw;
    y0=ps.top!=='auto'?bt+px(ps.top)+px(ps.marginTop):h-bb-px(ps.bottom)-px(ps.marginBottom)-ph;
   }else if(ps.position==='relative'){x0+=px(ps.left)-px(ps.right);y0+=px(ps.top)-px(ps.bottom)}
   const [a,b,c,d]=transformedBox(ps,x0,y0,pw,ph),inner=inkOf(el,ps,pw,ph,false);
   const t=1.5*Math.max(0,...shadowsOf(ps.textShadow).map(sh=>sh.blur+Math.abs(sh.x)+Math.abs(sh.y)));
   grow(-b+inner[0]+t,c-w+inner[1]+t,d-h+inner[2]+t,-a+inner[3]+t);
  }
  // Shadows of text that is baked with the box (static decoration).
  if(own&&el.hasAttribute('data-static'))for(const sh of shadowsOf(s.textShadow)){const e=1.5*sh.blur;grow(e-sh.y,e+sh.x,e+sh.y,e-sh.x)}
  if(own&&el.hasAttribute('data-static')){
   // Descendants: a box that clips (overflow, clip-path, an inline <svg> viewport) keeps its contents inside.
   const box=el.getBoundingClientRect();
   (function visit(parent){
    for(const d of parent.children){
     const ds=getComputedStyle(d);
     if(ds.display==='none')continue;
     const rr=d.getBoundingClientRect();
     if(ds.visibility!=='hidden'&&(rr.width||rr.height)){
      const di=inkOf(d,ds,rr.width,rr.height);
      const ts=1.5*Math.max(0,...shadowsOf(ds.textShadow).map(sh=>sh.blur+Math.abs(sh.x)+Math.abs(sh.y)));
      grow(box.top-rr.top+di[0]+ts,rr.right-box.right+di[1]+ts,rr.bottom-box.bottom+di[2]+ts,box.left-rr.left+di[3]+ts);
     }
     if(d instanceof SVGElement||ds.overflow!=='visible'||ds.clipPath!=='none')continue;
     visit(d);
    }
   })(s.overflow!=='visible'||s.clipPath!=='none'?document.createElement('i'):el);
  }
  // Filters apply in order to everything above: blur(r) has sigma r, and so has drop-shadow(x y r) in Chrome
  // (box-shadow and text-shadow use r / 2).
  for(const m of s.filter==='none'?[]:s.filter.matchAll(/(drop-shadow|blur)\(((?:[^()]|\([^()]*\))*)\)/g)){
   if(m[1]==='blur'){const e=3*(pxList(m[2])[0]||0);for(let i=0;i<4;i++)ink[i]+=e}
   else{const [x=0,y=0,b=0]=pxList(m[2]),e=3*b;grow(ink[0]+e-y,ink[1]+e+x,ink[2]+e+y,ink[3]+e-x)}
  }
  return ink;
 }
 const padsOf=(el,s,w,h)=>{
  const bleed=Number(el.dataset.bleed||0);
  return inkOf(el,s,w,h).map(v=>Math.max(bleed,v>.01?Math.ceil(v)+1:0));
 };
 // Corner radii [horizontal, vertical] of each corner in px; null when one is a percentage (it follows the size).
 const radiiOf=s=>{
  const out={};
  for(const k of ['TopLeft','TopRight','BottomRight','BottomLeft']){
   const v=s['border'+k+'Radius'];
   if(v.includes('%'))return null;
   const [a,b=a]=v.split(' ').map(parseFloat);
   out[k]=[a||0,b||0];
  }
  return out;
 };
 // Nine-slice insets [top, right, bottom, left] of the border box that hold every part of the painting that
 // changes along an edge: radii, borders, the corners of outer and inset shadows. Between them a plain box is the
 // same in every row and column, so the middle can stretch.
 function insetsOf(s){
  const R=radiiOf(s);
  if(!R)return null;
  const px=v=>parseFloat(v)||0;
  const ins=[Math.max(R.TopLeft[1],R.TopRight[1],px(s.borderTopWidth)),Math.max(R.TopRight[0],R.BottomRight[0],px(s.borderRightWidth)),
   Math.max(R.BottomLeft[1],R.BottomRight[1],px(s.borderBottomWidth)),Math.max(R.TopLeft[0],R.BottomLeft[0],px(s.borderLeftWidth))];
  const base=[...ins];
  for(const sh of shadowsOf(s.boxShadow)){
   const e=Math.max(0,sh.spread)+1.5*sh.blur;
   const bw=sh.inset?[px(s.borderTopWidth),px(s.borderRightWidth),px(s.borderBottomWidth),px(s.borderLeftWidth)]:[0,0,0,0];
   const reach=[base[0]+Math.abs(sh.y)+e+bw[0],base[1]+Math.abs(sh.x)+e+bw[1],base[2]+Math.abs(sh.y)+e+bw[2],base[3]+Math.abs(sh.x)+e+bw[3]];
   // A shadow's corner varies along the edge next to it: the vertical reach applies to the top and bottom insets,
   // the horizontal reach to the left and right ones.
   for(let i=0;i<4;i++)ins[i]=Math.max(ins[i],reach[i]);
  }
  return ins.map(v=>Math.ceil(v)+1);
 }
 // A box whose painting is plain (colours, solid or double borders, px radii, shadows, outline) is the same along its
 // straight middles: its tile can be cut to the corners and two middle pixels.
 const plainPaint=(el,s)=>s.backgroundImage==='none'&&s.filter==='none'&&s.maskImage==='none'&&s.clipPath==='none'&&
  !['::before','::after'].some(p=>!['none','normal'].includes(getComputedStyle(el,p).content))&&
  !['Top','Right','Bottom','Left'].some(k=>['dashed','dotted'].includes(s['border'+k+'Style'])&&parseFloat(s['border'+k+'Width'])>0)&&
  !(['dashed','dotted'].includes(s.outlineStyle)&&parseFloat(s.outlineWidth)>0)&&!el.hasAttribute('data-static');
 // Live CSS backgrounds: gradient layers that ViceBackground paints in Unity at the box's current size, so their
 // direction, centre, extent, tiles and positions follow the box as in Chrome. Returns null when a layer is not one
 // it reproduces (url images, blend modes, attachment fixed, hints next to a repeating end).
 function backgroundOf(s){
  if(s.backgroundImage==='none'||s.backgroundBlendMode.split(',').some(v=>v.trim()!=='normal'))return null;
  const len=v=>{
   v=v.trim();let m;
   if((m=/^(-?[\d.e-]+)px$/.exec(v)))return {px:+m[1],pct:0};
   if((m=/^(-?[\d.e-]+)%$/.exec(v)))return {px:0,pct:+m[1]};
   if((m=/^calc\((-?[\d.e-]+)% ([+-]) ([\d.e-]+)px\)$/.exec(v)))return {px:(m[2]==='-'?-1:1)*m[3],pct:+m[1]};
   if((m=/^calc\((-?[\d.e-]+)px \+ (-?[\d.e-]+)%\)$/.exec(v)))return {px:+m[1],pct:+m[2]};
   if(v==='0')return {px:0,pct:0};
   return null;
  };
  const color=v=>{const m=/^rgba?\(([\d.]+), ([\d.]+), ([\d.]+)(?:, ([\d.]+))?\)$/.exec(v);return m?{r:m[1]/255,g:m[2]/255,b:m[3]/255,a:m[4]===undefined?1:+m[4]}:null};
  const split=v=>{const out=[];let depth=0,cur='';for(const ch of v){if(ch==='('||ch==='[')depth++;if(ch===')'||ch===']')depth--;if(ch===','&&!depth){out.push(cur.trim());cur=''}else cur+=ch}if(cur.trim())out.push(cur.trim());return out};
  const words=v=>{const out=[];let depth=0,cur='';for(const ch of v){if(ch==='(')depth++;if(ch===')')depth--;if(ch===' '&&!depth){if(cur)out.push(cur);cur=''}else cur+=ch}if(cur)out.push(cur);return out};
  const box=v=>({'border-box':0,'padding-box':1,'content-box':2})[v.trim()];
  const images=split(s.backgroundImage),sizes=split(s.backgroundSize),posX=split(s.backgroundPositionX),posY=split(s.backgroundPositionY),
   repeats=split(s.backgroundRepeat),origins=split(s.backgroundOrigin),clips=split(s.backgroundClip),attach=split(s.backgroundAttachment);
  const at=(list,i)=>list[i%list.length];
  const layers=[];
  for(const [i,image] of images.entries()){
   if(image==='none')continue;
   if(at(attach,i)!=='scroll')return null;
   const m=/^(repeating-)?(linear|radial|conic)-gradient\((.*)\)$/.exec(image);
   if(!m)return null;
   const L={type:m[2],repeating:!!m[1],angle:180,cx:0,cy:0,circle:false,extent:'farthest-corner',rx:{px:0,pct:0},ry:{px:0,pct:0},
    atX:{px:0,pct:50},atY:{px:0,pct:50},from:0,stops:[]};
   const args=split(m[3]);
   let first=args[0];
   const isStop=v=>/^(rgba?\()/.test(v)||/^(-?[\d.e-]+(px|%|deg)|calc\()/.test(v);
   if(!/^rgba?\(/.test(first)){
    args.shift();
    const w=words(first);
    if(L.type==='linear'){
     if(w[0]==='to'){
      L.cx=w.includes('right')?1:w.includes('left')?-1:0;L.cy=w.includes('bottom')?1:w.includes('top')?-1:0;
      if(!L.cx)L.angle=L.cy>0?180:0;else if(!L.cy)L.angle=L.cx>0?90:270;else L.angle=null;
      if(L.angle!==null)L.cx=L.cy=0;else L.angle=0;
     }else{const a=/^(-?[\d.e-]+)deg$/.exec(w[0]);if(!a)return null;L.angle=+a[1]}
    }else{
     let k=w.indexOf('at');
     const head=k<0?w:w.slice(0,k),tail=k<0?[]:w.slice(k+1);
     if(L.type==='conic'){
      if(head[0]==='from'){const a=/^(-?[\d.e-]+)deg$/.exec(head[1]||'');if(!a)return null;L.from=+a[1]}
      else if(head.length)return null;
     }else{
      const extents=['closest-side','closest-corner','farthest-side','farthest-corner'];
      const lens=head.filter(h=>!['circle','ellipse'].includes(h)&&!extents.includes(h));
      if(head.includes('circle'))L.circle=true;
      if(head.find(h=>extents.includes(h)))L.extent=head.find(h=>extents.includes(h));
      if(lens.length){
       const a=len(lens[0]),b=lens[1]?len(lens[1]):null;
       if(!a||lens[1]&&!b||lens.length>2)return null;
       L.extent='';L.rx=a;L.ry=b||a;if(!b)L.circle=true;
      }
      if(L.circle&&L.extent===''&&(L.rx.pct))return null;
     }
     if(tail.length){if(tail.length!==2)return null;const x=len(tail[0]),y=len(tail[1]);if(!x||!y)return null;L.atX=x;L.atY=y}
    }
   }
   // Colour stops: a colour with up to two positions, or a lone position (an interpolation hint).
   for(const a of args){
    const w=words(a);
    const c=color(w[0]);
    if(!c){
     if(w.length!==1)return null;
     const p=L.type==='conic'?(/^(-?[\d.e-]+)deg$/.exec(w[0])?{px:0,pct:parseFloat(w[0])/3.6}:len(w[0])):len(w[0]);
     if(!p||L.type==='conic'&&p.px)return null;
     L.stops.push({c:{r:0,g:0,b:0,a:0},px:p.px,pct:p.pct,set:true,hint:true});continue;
    }
    const ps=w.slice(1).map(v=>L.type==='conic'&&/deg$/.test(v)?{px:0,pct:parseFloat(v)/3.6}:len(v));
    if(ps.some(p=>!p)||L.type==='conic'&&ps.some(p=>p.px))return null;
    if(!ps.length)L.stops.push({c,px:0,pct:0,set:false,hint:false});
    for(const p of ps)L.stops.push({c,px:p.px,pct:p.pct,set:true,hint:false});
   }
   if(L.stops.length<1||L.stops[0].hint||L.stops.at(-1).hint)return null;
   const size=words(at(sizes,i));
   const axis=v=>v==='auto'?{kind:'auto',len:{px:0,pct:0}}:['cover','contain'].includes(v)?{kind:v,len:{px:0,pct:0}}:(x=>x?{kind:'len',len:x}:null)(len(v));
   const sx=axis(size[0]),sy=size[1]?axis(size[1]):size[0]==='cover'||size[0]==='contain'?axis(size[0]):axis('auto');
   if(!sx||!sy)return null;
   const rep=words(at(repeats,i)),rx=rep[0],ry=rep[1]||(rx==='repeat-x'?'no-repeat':rx==='repeat-y'?'repeat':rx);
   const px=len(at(posX,i)),py=len(at(posY,i));
   if(!px||!py)return null;
   Object.assign(L,{sizeX:sx.kind,sizeY:sy.kind,sw:sx.len,sh:sy.len,posX:px,posY:py,
    repX:rx==='repeat-x'?'repeat':rx==='repeat-y'?'no-repeat':rx,repY:ry,origin:box(at(origins,i)),clip:box(at(clips,i))});
   if(L.origin===undefined||L.clip===undefined)return null;
   layers.push(L);
  }
  const radius=k=>{const [a,b=a]=s['border'+k+'Radius'].split(' ');return [len(a),len(b)]};
  const radii=['TopLeft','TopRight','BottomRight','BottomLeft'].flatMap(radius);
  if(radii.some(v=>!v))return null;
  const px=v=>parseFloat(v)||0;
  if(!layers.length)return null;
  return {color:color(s.backgroundColor)||{r:0,g:0,b:0,a:0},clip:box(at(clips,images.length-1)),layers,radii,
   border:['Top','Right','Bottom','Left'].map(k=>s['border'+k+'Style']==='none'?0:px(s['border'+k+'Width'])),
   padding:['Top','Right','Bottom','Left'].map(k=>px(s['padding'+k]))};
 }
 // The shape that clips a box (ViceShape): clip-path, or overflow clipping with rounded corners, and a gradient
 // mask-image. Null when nothing clips to a shape; {error} for a form Unity does not reproduce.
 function shapeOf(el,s,exportsChildren){
  const len=v=>{v=String(v).trim();let m;
   if((m=/^(-?[\d.e-]+)px$/.exec(v)))return {px:+m[1],pct:0};
   if((m=/^(-?[\d.e-]+)%$/.exec(v)))return {px:0,pct:+m[1]};
   if((m=/^calc\((-?[\d.e-]+)% ([+-]) ([\d.e-]+)px\)$/.exec(v)))return {px:(m[2]==='-'?-1:1)*m[3],pct:+m[1]};
   if(v==='0')return {px:0,pct:0};
   return null};
  const px=v=>parseFloat(v)||0;
  const words=v=>{const out=[];let depth=0,cur='';for(const ch of v){if(ch==='(')depth++;if(ch===')')depth--;if(ch===' '&&!depth){if(cur)out.push(cur);cur=''}else cur+=ch}if(cur)out.push(cur);return out};
  const four=list=>[list[0],list[1]??list[0],list[2]??list[0],list[3]??list[1]??list[0]];
  const pos=w=>{const k={left:'0%',center:'50%',right:'100%',top:'0%',bottom:'100%'};const x=len(k[w[0]]||w[0]),y=len(k[w[1]]||w[1]);return x&&y?{x,y}:null};
  const borders=[px(s.borderTopWidth),px(s.borderRightWidth),px(s.borderBottomWidth),px(s.borderLeftWidth)];
  const pads=[px(s.paddingTop),px(s.paddingRight),px(s.paddingBottom),px(s.paddingLeft)];
  let shape=null;
  if(s.clipPath!=='none'){
   const m=/^(polygon|circle|ellipse|inset)\((.*)\)(?:\s+(border-box|padding-box|content-box))?$/.exec(s.clipPath);
   if(!m)return {error:'clip-path '+s.clipPath+' (use polygon, circle, ellipse or inset; url() and path() are not reproduced)'};
   const reference=m[3]==='padding-box'?borders:m[3]==='content-box'?borders.map((b,i)=>b+pads[i]):[0,0,0,0];
   shape={kind:m[1],reference};
   const body=m[2].trim();
   if(m[1]==='polygon'){
    const parts=body.split(/,(?![^(]*\))/).map(p=>p.trim()).filter(p=>!/^(nonzero|evenodd)$/.test(p));
    shape.points=parts.map(p=>{const w=words(p);const x=len(w[0]),y=len(w[1]);return x&&y?{x,y}:null});
    if(shape.points.some(p=>!p))return {error:'clip-path '+s.clipPath};
   }else if(m[1]==='inset'){
    const [box,round]=body.split(/\s+round\s+/);
    const ins=four(words(box).map(len));
    if(ins.some(v=>!v))return {error:'clip-path '+s.clipPath};
    shape.inset=ins;
    if(round){
     const [h,v=h]=round.split('/').map(x=>four(words(x.trim()).map(len)));
     if(h.some(x=>!x)||v.some(x=>!x))return {error:'clip-path '+s.clipPath};
     shape.radii=[0,1,2,3].flatMap(i=>[h[i],v[i]]);
    }
   }else{
    const w=words(body),k=w.indexOf('at'),head=k<0?w:w.slice(0,k),tail=k<0?['50%','50%']:w.slice(k+1);
    shape.at=pos(tail);
    if(!shape.at)return {error:'clip-path '+s.clipPath};
    if(!head.length||head.every(h=>['closest-side','farthest-side'].includes(h)))shape.extent=head[0]||'closest-side';
    else{shape.extent='';shape.rx=len(head[0]);shape.ry=len(head[1]||head[0]);if(!shape.rx||!shape.ry)return {error:'clip-path '+s.clipPath}}
   }
  }else if(exportsChildren&&(s.overflowX!=='visible'||s.overflowY!=='visible')&&['TopLeft','TopRight','BottomRight','BottomLeft'].some(k=>px(s['border'+k+'Radius'])>0)){
   // Overflow clips to the padding box with the inner radii (outer radius less the border).
   const radii=['TopLeft','TopRight','BottomRight','BottomLeft'].flatMap((k,i)=>{const [a,b=a]=s['border'+k+'Radius'].split(' ');
    const h=[borders[3],borders[1],borders[1],borders[3]][i],v=[borders[0],borders[0],borders[2],borders[2]][i];
    const lh=len(a),lv=len(b);return lh&&lv?[{px:lh.px-h,pct:lh.pct},{px:lv.px-v,pct:lv.pct}]:[null,null]});
   if(radii.some(v=>!v))return {error:'border-radius '+s.borderRadius};
   shape={kind:'box',reference:borders,radii};
  }
  if(s.maskImage!=='none'&&exportsChildren){
   const [mx='0%',my='0%']=s.maskPosition.split(',')[0].trim().split(' ');
   const spec=backgroundOf({backgroundImage:s.maskImage,backgroundBlendMode:'normal',backgroundSize:s.maskSize,backgroundPositionX:mx,backgroundPositionY:my,
    backgroundRepeat:s.maskRepeat,backgroundOrigin:s.maskOrigin,backgroundClip:s.maskClip==='no-clip'?'border-box':s.maskClip,backgroundAttachment:'scroll',backgroundColor:'rgba(0, 0, 0, 0)',
    borderTopLeftRadius:'0px',borderTopRightRadius:'0px',borderBottomRightRadius:'0px',borderBottomLeftRadius:'0px',
    borderTopStyle:s.borderTopStyle,borderRightStyle:s.borderRightStyle,borderBottomStyle:s.borderBottomStyle,borderLeftStyle:s.borderLeftStyle,
    borderTopWidth:s.borderTopWidth,borderRightWidth:s.borderRightWidth,borderBottomWidth:s.borderBottomWidth,borderLeftWidth:s.borderLeftWidth,
    paddingTop:s.paddingTop,paddingRight:s.paddingRight,paddingBottom:s.paddingBottom,paddingLeft:s.paddingLeft});
   if(!spec)return {error:'mask-image '+s.maskImage+' (gradients only)'};
   shape=shape||{kind:'box',reference:[0,0,0,0]};
   shape.gradient=spec;shape.soft=true;
  }
  return shape;
 }
 // CSS filter functions as colour matrices on straight sRGB (r, g, b, a rows and an offset each), in order; blur(r)
 // as a Gaussian of sigma r. drop-shadow() and url() over live contents are not reproduced.
 function filterOf(text){
  const out=[];let blur=0,shadows=null;
  const num=v=>{v=v.trim();return v.endsWith('%')?parseFloat(v)/100:v.endsWith('deg')?parseFloat(v):v.endsWith('turn')?parseFloat(v)*360:v.endsWith('rad')?parseFloat(v)*180/Math.PI:parseFloat(v)};
  const m=(r,g,b,a=[0,0,0,1,0],off=[0,0,0,0])=>[...r.slice(0,4),...g.slice(0,4),...b.slice(0,4),...a.slice(0,4),r[4]||0,g[4]||0,b[4]||0,a[4]||0];
  for(const f of text.matchAll(/([a-z-]+)\(((?:[^()]|\([^()]*\))*)\)/g)){
   const [,name,arg]=f;const v=arg===''?NaN:num(arg);
   if(name==='blur'){if(shadows)return {error:'filter: blur() after drop-shadow() over live contents is not reproduced'};blur+=parseFloat(arg)||0;continue}
   if(name==='url')return {error:'filter url() over live contents is not reproduced: put it on a static decoration (data-static) or a leaf'};
   if(name==='drop-shadow'){
    const c=/rgba?\(([\d.]+), ([\d.]+), ([\d.]+)(?:, ([\d.]+))?\)/.exec(arg);
    const [x=0,y=0,b=0]=pxList(arg);
    (shadows||(shadows=[])).push({color:c?{r:c[1]/255,g:c[2]/255,b:c[3]/255,a:c[4]===undefined?1:+c[4]}:{r:0,g:0,b:0,a:1},x,y,blur:b});
    continue;
   }
   if(shadows)return {error:'filter: a colour function after drop-shadow() over live contents is not reproduced; put drop-shadow() last'};
   const k=Number.isNaN(v)?1:v;
   if(name==='brightness')out.push(m([k,0,0,0,0],[0,k,0,0,0],[0,0,k,0,0]));
   else if(name==='contrast'){const o=.5-.5*k;out.push(m([k,0,0,0,o],[0,k,0,0,o],[0,0,k,0,o]))}
   else if(name==='invert'){const a=Math.min(1,k),d=1-2*a;out.push(m([d,0,0,0,a],[0,d,0,0,a],[0,0,d,0,a]))}
   else if(name==='opacity')out.push(m([1,0,0,0,0],[0,1,0,0,0],[0,0,1,0,0],[0,0,0,Math.min(1,k),0]));
   else if(name==='saturate')out.push(m([.213+.787*k,.715-.715*k,.072-.072*k,0,0],[.213-.213*k,.715+.285*k,.072-.072*k,0,0],[.213-.213*k,.715-.715*k,.072+.928*k,0,0]));
   else if(name==='grayscale'){const g=1-Math.min(1,k);out.push(m([.2126+.7874*g,.7152-.7152*g,.0722-.0722*g,0,0],[.2126-.2126*g,.7152+.2848*g,.0722-.0722*g,0,0],[.2126-.2126*g,.7152-.7152*g,.0722+.9278*g,0,0]))}
   else if(name==='sepia'){const q=1-Math.min(1,k);out.push(m([.393+.607*q,.769-.769*q,.189-.189*q,0,0],[.349-.349*q,.686+.314*q,.168-.168*q,0,0],[.272-.272*q,.534-.534*q,.131+.869*q,0,0]))}
   else if(name==='hue-rotate'){const a=(Number.isNaN(v)?0:v)*Math.PI/180,c=Math.cos(a),n=Math.sin(a);
    out.push(m([.213+c*.787-n*.213,.715-c*.715-n*.715,.072-c*.072+n*.928,0,0],[.213-c*.213+n*.143,.715+c*.285+n*.140,.072-c*.072-n*.283,0,0],[.213-c*.213-n*.787,.715-c*.715+n*.715,.072+c*.928+n*.072,0,0]))}
   else return {error:'filter '+name+'() is not reproduced'};
  }
  if(out.length>8)return {error:'more than 8 colour filters in one filter'};
  return {matrices:out.flat(),blur,shadows:shadows||undefined};
 }
 function walk(el,parent,scroll=false,clipped=false){
  const r=el.getBoundingClientRect(), s=getComputedStyle(el), id=el.id;
  const fail=m=>{throw Error(id+': '+m)};
  if(adaptive&&el!==screen&&s.display==='none')return stub(el);
  if(!(el.hasAttribute('data-vice-auto')?/^[-\w]+(\.[-\w]+)*$/:/^[-\w]+$/).test(id)||ids.has(id)) fail('missing/duplicate id');
  ids.add(id);
  // A child of a clipping container (data-clip) may reach beyond it: Unity's mask cuts it as overflow does.
  // An absolutely positioned box (a menu, a tooltip) may hang outside its parent: uGUI draws it there unmasked.
  const hangs=['absolute','fixed'].includes(s.position);
  if(!r.width||!r.height||!clipped&&!hangs&&(r.left<parent.left-.51||r.top<parent.top-.51||r.right>parent.right+.51||(!scroll&&r.bottom>parent.bottom+.51)))fail('outside parent or empty');
  const control=el.matches('select,textarea,progress,meter')?el.localName:el.tagName==='INPUT'?el.type:'';
  if(control&&!['progress','meter','select','textarea','search','password','number','radio','text','range','checkbox'].includes(control))fail('unsupported control '+control);
  if(['range','number'].includes(control)){
   if(el.step&&el.step!=='any'&&!(Number(el.step)>0))fail('step must be positive or any');
   if(el.max&&el.min&&+el.max<+el.min)fail('max must be >= min');
  }
  if(control==='select'&&(!el.options.length||el.multiple&&el.options.length>31))fail('select requires options, up to 31 for multiple');
  if(control==='radio'&&!el.name)fail('radio requires a group name');
  if(el.dataset.open&&!screen.querySelector('#'+CSS.escape(el.dataset.open)))fail('unknown data-open target '+el.dataset.open);
  if(tracks.has(el)&&(el.hasAttribute('data-states')||el.parentElement?.hasAttribute('data-flow')))fail('animate an inner wrapper instead');
  const flow=el.hasAttribute('data-flow')?(s.flexDirection==='column'?'column':'row'):'';
  if(flow&&s.display!=='flex')fail('data-flow needs a flex container');
  if(flow==='row'&&Array.from(el.children).some(c=>c.offsetWidth!==el.firstElementChild.offsetWidth||c.offsetHeight!==el.firstElementChild.offsetHeight))fail('data-flow rows need equal cell sizes');
  const timeline=el.hasAttribute('data-timeline'),toggle=el.hasAttribute('data-toggle'),replay=el.hasAttribute('data-replay');
  if(timeline&&(el.parentElement.closest('[data-timeline]')||!['','paused'].includes(el.dataset.timeline)||el.querySelector('[data-list]')))
   fail('use a single timeline on a fixed group, optionally data-timeline="paused"');
  if(toggle&&(el.tagName!=='BUTTON'||!el.hasAttribute('data-states')||!['false','true'].includes(el.getAttribute('aria-pressed'))))
   fail('data-toggle requires a data-states button with aria-pressed="true" or "false"');
  if(replay&&(el.tagName!=='BUTTON'||!el.parentElement.hasAttribute('data-timeline')))
   fail('data-replay needs a button directly under a timeline');
  if(timeline&&![...tracks.keys()].some(node=>el.contains(node)))fail('no animations in timeline');
  if(el.hasAttribute('data-states')&&delays.get(el)<0)fail('use a nonnegative transition-delay');
  const live=el.hasAttribute('data-layout');
  const owner=el.parentElement?.hasAttribute('data-layout');
  let layoutRule,itemRule;
  const typed=k=>el.computedStyleMap().get(k)?.toString()||'';
  const px=v=>parseFloat(v)||0;
  if(live){
   if(flow||control||el.hasAttribute('data-static')||el.hasAttribute('data-bleed')||!el.children.length)
    fail('data-layout requires a container without flow, control, static or bleed');
   const table=el.hasAttribute('data-vice-table');
   const grid=s.display==='grid',block=el.hasAttribute('data-vice-block')||table;
   const reverse=!grid&&!block&&s.flexDirection.endsWith('-reverse');
   if(!grid&&!block&&(s.display!=='flex'||!['row','column','row-reverse','column-reverse'].includes(s.flexDirection)||!(s.flexWrap==='nowrap'||(['row','column'].includes(s.flexDirection)&&['wrap','wrap-reverse'].includes(s.flexWrap)))))
    fail('data-layout supports grid, flex row or column with optional wrap and nowrap row-reverse or column-reverse');
   if(!block&&!['normal','start','end','flex-start','flex-end','center','space-between','space-around','space-evenly'].includes(flowless(s.justifyContent))||
      !['normal','start','end','flex-start','flex-end','center','stretch',...(s.flexDirection==='row'&&s.flexWrap==='nowrap'?['baseline']:[])].includes(flowless(s.alignItems)))
    fail('unsupported alignment: justify-content '+s.justifyContent+', align-items '+s.alignItems);
   const inset=side=>px(s['padding'+side])+px(s['border'+side+'Width']);
   if(table){
    // A table (column of row groups), a row group (column of rows) or a row (cells side by side): the spacing is
    // what Chrome measured (border-spacing, borders and paddings of the table), so the separate and the collapsed
    // border models come out alike.
    const kids=[...el.children].filter(c=>!['none','table-column','table-column-group'].includes(getComputedStyle(c).display)).map(c=>c.getBoundingClientRect());
    const row=s.display==='table-row';
    const first=kids[0],last=kids[kids.length-1];
    const gap=kids.length>1?(row?kids[1].left-kids[0].right:kids[1].top-kids[0].bottom):0;
    layoutRule={wrap:false,content:'normal',mode:row?'row':'column',align:'stretch',justify:'flex-start',table:true,
     gapX:row?gap:0,gapY:row?0:gap,left:first.left-r.left,right:r.right-(row?last.right:first.right),top:first.top-r.top,bottom:r.bottom-(row?first.bottom:last.bottom)};
   }else
   layoutRule=block?{wrap:false,content:'normal',mode:'column',align:'stretch',justify:'flex-start',block:true,collapse:true,
    gapX:0,gapY:0,left:inset('Left'),right:inset('Right'),top:inset('Top'),bottom:inset('Bottom')}:
    {wrap:!grid&&s.flexWrap.startsWith('wrap'),crossReverse:!grid&&s.flexWrap==='wrap-reverse'||undefined,content:s.alignContent,mode:grid?'grid':s.flexDirection.replace('-reverse',''),reverse:reverse||undefined,align:flowless(s.alignItems),justify:flowless(s.justifyContent),
    gapX:px(s.columnGap),gapY:px(s.rowGap),left:inset('Left'),right:inset('Right'),top:inset('Top'),bottom:inset('Bottom')};
   const placedGrid=grid&&(typed('grid-template-rows')!=='none'||s.gridTemplateAreas!=='none'||s.gridAutoFlow!=='row'||
    [...el.children].some(c=>{const cs=getComputedStyle(c);return cs.position!=='absolute'&&((cs.gridColumn!=='auto'&&!/^span \d+( \/ auto)?$/.test(cs.gridColumn))||cs.gridRow!=='auto')}));
   if(placedGrid){
    // Kinds of the tracks as authored (px, fr as a negative weight, 0 for auto), repeat() expanded, line names dropped;
    // tracks beyond them are implicit (grid-auto-columns / grid-auto-rows). Chrome's resolved sizes give the cells.
    const kinds=k=>{const v=typed(k);if(v==='none')return [];
     let t=v.replace(/\[[^\]]*\]/g,' '),prev;do{prev=t;t=t.replace(/repeat\((\d+),([^()]*(\([^()]*\)[^()]*)*)\)/g,(_,n,body)=>(' '+body).repeat(+n)+' ')}while(t!==prev);
     return (t.match(/minmax\([^)]*\)|\S+/g)||[]).map(x=>{let m;
      if(m=/^([\d.]+)px$/.exec(x))return +m[1];
      if(m=/^([\d.]+)fr$/.exec(x))return -m[1];
      if(/^(auto|min-content|max-content)$/.test(x))return 0;
      if(m=/^minmax\(\s*(?:[\d.]+px|auto|0)\s*,\s*([\d.]+)(px|fr)\s*\)$/.exec(x))return m[2]==='px'?+m[1]:-m[1];
      fail('unsupported grid track '+x+' in '+k);})};
    const sizes=v=>v==='none'?[]:v.split(/\s+/).map(px);
    const cols=sizes(s.gridTemplateColumns),rowsUsed=sizes(s.gridTemplateRows);
    // repeat(auto-fill|auto-fit, …) columns: as many as fit, counted again at runtime (layoutRule.track).
    const autoRepeat=typed('grid-template-columns').match(/^repeat\((auto-fill|auto-fit),\s*(?:minmax\(([\d.]+)px,\s*1fr\)|([\d.]+)px)\)$/);
    const colKinds=autoRepeat?[]:kinds('grid-template-columns'),rowKinds=kinds('grid-template-rows');
    const autoRow=typed('grid-auto-rows'),autoCol=typed('grid-auto-columns');
    // Auto columns keep the width Chrome gave them; implicit rows follow grid-auto-rows (px or auto).
    const tracks=autoRepeat?[]:cols.map((w,i)=>i<colKinds.length?(colKinds[i]===0?w:colKinds[i]):(autoCol.endsWith('px')?px(autoCol):w));
    const rowTracks=rowsUsed.map((h,i)=>i<rowKinds.length?rowKinds[i]:(autoRow.endsWith('px')?px(autoRow):0));
    if(!['normal','start','stretch','flex-start'].includes(s.justifyContent)||!['normal','start','stretch','flex-start'].includes(s.alignContent))
     fail('a placed grid needs justify-content and align-content at the start');
    Object.assign(layoutRule,{placed:true,columns:cols.length,tracks,rowTracks,rowHeight:autoRow.endsWith('px')?px(autoRow):0,
     dense:s.gridAutoFlow.includes('dense')||undefined,columnFlow:s.gridAutoFlow.startsWith('column')||undefined,
     ...(autoRepeat?{columns:0,track:+(autoRepeat[2]||autoRepeat[3]),fraction:!!autoRepeat[2],fit:autoRepeat[1]==='auto-fit'}:{})});
    if(autoRepeat&&s.gridAutoFlow.startsWith('column'))fail('repeat(auto-fill) with column flow is not exported');
    // Cell edges as Chrome laid them out, for the items to find their cells.
    const x0=r.left+inset('Left'),y0=r.top+inset('Top');
    const colEdges=[x0],rowEdgesPx=[y0];
    cols.forEach((w,i)=>colEdges.push(colEdges[i]+w+(i<cols.length-1?px(s.columnGap):0)));
    rowsUsed.forEach((h,i)=>rowEdgesPx.push(rowEdgesPx[i]+h+(i<rowsUsed.length-1?px(s.rowGap):0)));
    placedEdges.set(el,{colEdges,rowEdges:rowEdgesPx,gapX:px(s.columnGap),gapY:px(s.rowGap)});
   }else
   if(grid){
    const spec=typed('grid-template-columns');
    const m=spec.match(/^repeat\((auto-fit|auto-fill|\d+),\s*(?:(\d+(?:\.\d+)?)px|minmax\((\d+(?:\.\d+)?)px,\s*1fr\)|1fr)\)$/);
    const parts=spec.split(/\s+/);
    const explicit=parts.length>0&&parts.every(v=>/^[\d.]+(px|fr)$/.test(v)&&px(v)>0);
    // grid-auto-rows in px, or auto: each row as tall as its tallest item (rowHeight 0 in the JSON).
    const autoRows=typed('grid-auto-rows')==='auto';
    if((!m&&!explicit)||!autoRows&&(!s.gridAutoRows.endsWith('px')||!px(s.gridAutoRows))||s.gridAutoFlow!=='row'||typed('grid-template-rows')!=='none')
     fail('expected px/fr columns or repeat with grid-auto-rows in px or auto: '+spec);
    const rowHeight=autoRows?0:px(s.gridAutoRows);
    if(explicit)Object.assign(layoutRule,{columns:parts.length,rowHeight,tracks:parts.map(v=>px(v)*(v.endsWith('fr')?-1:1))});
    else Object.assign(layoutRule,{columns:Number(m[1])||0,fit:m[1]==='auto-fit',fraction:!m[2],
     track:Number(m[2]||m[3]||0),rowHeight});
    if(!layoutRule.columns&&!layoutRule.track)fail('auto grid needs a minimum track width');
   }
  }
  let pin;
  // A sticky box paints above the boxes that scroll under it (positioned, z-index auto: after the in-flow ones).
  const z=(s.position!=='static'||owner)?Number(s.zIndex)||(s.position==='sticky'&&s.zIndex==='auto'?.5:0):0;
  // CSS painting order inside a stacking context: in-flow boxes, then positioned ones (z-index auto or 0) in tree
  // order, then positive z-index. A box that is not a stacking context lets the layers of its descendants compete
  // with its siblings (a menu with z-index 5 inside a header covers the section after the header), so its key is
  // the highest key in its subtree; a stacking context keeps its descendants inside (paintKey below).
  const flexItem=/flex|grid/.test(getComputedStyle(el.parentElement).display);
  const positioned=s.position!=='static'||flexItem&&s.zIndex!=='auto';
  const ownPaint=positioned?(Number(s.zIndex)||0)+.5:0;
  const context=el===screen||positioned&&s.zIndex!=='auto'||['fixed','sticky'].includes(s.position)||+s.opacity<1||
   s.transform!=='none'||s.filter!=='none'||s.isolation==='isolate'||s.mixBlendMode!=='normal';
  const placed=adaptive&&el!==screen&&['absolute','fixed'].includes(s.position);
  // Pinned motion uses an outer layout slot, so seeking cannot overwrite its anchors.
  // Chrome bakes percentage translations to pixels; those depend on the live dimensions.
  if(placed&&tracks.has(el)&&relativeMotion.has(el))
   fail('animated percentage translations need a fixed-size inner wrapper');
  // position:fixed deeper in the page is placed against the screen (main fills the viewport) unless an ancestor with a
  // transform, filter or contain makes itself the containing block.
  const fixedDeep=placed&&s.position==='fixed'&&el.parentElement!==screen;
  if(fixedDeep)for(let a=el.parentElement;a&&a!==screen;a=a.parentElement){const as=getComputedStyle(a);
   if(as.transform!=='none'||as.filter!=='none'||as.perspective!=='none'||/paint|layout|strict|content/.test(as.contain))fail('position:fixed inside '+(a.id||a.localName)+', whose transform, filter or contain makes it the containing block: use position:absolute there');}
  // main fills the viewport, so the initial containing block is main itself.
  const containing=fixedDeep||el.offsetParent===el.parentElement||(el.parentElement===screen&&(el.offsetParent===null||el.offsetParent===document.body));
  if(placed&&!containing)fail('absolute positioning must be relative to the parent element: add position:relative to the parent');
  if((owner&&s.position==='absolute')||placed){
   if(!placed&&(el.offsetParent!==el.parentElement||tracks.has(el)))fail('absolute child needs a positioned data-layout parent and no keyframes');
   function anchors(low,high,dim){
    const a=typed(low),b=typed(high),v=typed(dim);
    // Only the percentage share moves the anchor; pixel parts are measured from the rectangle.
    const linear=/^(?:auto|-?[\d.]+(?:px|%)|calc\(\s*-?[\d.]+%\s*[-+]\s*[\d.]+px\s*\)|calc\(\s*-?[\d.]+px\s*[-+]\s*[\d.]+%\s*\))$/;
    for(const k of [a,b,v])if(!linear.test(k))fail('absolute insets and size need px, % or calc(% ± px): '+low+'/'+high+'/'+dim+' = '+[a,b,v].join(' '));
    if(a==='auto'&&b==='auto'){
     if(!placed)fail('specify at least one inset on each axis');
     return [0,v.includes('%')?ratio(v):0];
    }
    function ratio(k){
     if(!k.includes('%'))return 0;
     if(!k.startsWith('calc'))return parseFloat(k)/100;
     const m=/^calc\(\s*(-?[\d.]+)(px|%)\s*([-+])\s*([\d.]+)(px|%)\s*\)$/.exec(k);
     return m[2]==='%'?parseFloat(m[1])/100:(m[3]==='-'?-1:1)*parseFloat(m[4])/100;
    }
    const start=a==='auto'?1-ratio(b)-ratio(v):ratio(a);
    const end=v==='auto'&&b!=='auto'?1-ratio(b):start+ratio(v);
    return [start,end];
   }
   const [ax,bx]=anchors('left','right','width'),[ay,by]=anchors('top','bottom','height');
   const cb=fixedDeep?bounds:parent;
   pin={pinned:true,ax,bx,ay,by,x:r.left-cb.left-ax*cb.width,y:r.top-cb.top-ay*cb.height,
    w:r.width-(bx-ax)*cb.width,h:r.height-(by-ay)*cb.height,screen:fixedDeep||undefined};
  }else if(owner){
   if(tracks.has(el)||!['static','relative','sticky'].includes(s.position))
    fail('data-layout children require normal flow or absolute positioning, without animation');
   const p=getComputedStyle(el.parentElement);
   if(el.parentElement.hasAttribute('data-vice-table')){
    // Inside a table: row groups and rows stretch across and are as tall as their content; a cell keeps the width
    // of its column (or columns, colspan) and stretches to the tallest cell of its row.
    const cell=s.display==='table-cell';
    const length=(size,auto)=>({size,percent:false,auto,min:0,max:1e7,before:0,after:0,autoBefore:false,autoAfter:false,offset:0});
    // A column with a width of its own (on its cell in the first row, or a <col>) keeps it; the other columns share
    // what is left of a table that grows or shrinks with its parent, equally, as table-layout:fixed does.
    let own=false;
    if(cell){
     const table=el.closest('table'),first=table.rows[0];
     let index=0;for(const c of el.parentElement.cells){if(c===el)break;index+=c.colSpan}
     let at=0;
     for(const c of first.cells){
      if(at>=index&&at<index+el.colSpan&&c.computedStyleMap().get('width')?.toString()!=='auto')own=true;
      at+=c.colSpan;
     }
     const cols=[...table.querySelectorAll('col')];
     if(cols.slice(index,index+el.colSpan).some(c=>c.computedStyleMap().get('width')?.toString()!=='auto'))own=true;
     if(el.colSpan>1&&!own)own=false;
    }
    itemRule={align:'auto',x:length(r.width,!cell),y:length(r.height,true),grow:cell&&!own?1:0,shrink:cell&&!own?1:0};
   }else if(placedEdges.has(el.parentElement)){
    // The cell Chrome resolved: the column and row lines nearest to the item's edges.
    const e=placedEdges.get(el.parentElement);
    const near=(edges,v,gap,end)=>{let best=0,d=1e9;edges.forEach((q,i)=>{const t=Math.abs((end&&i>0&&i<edges.length-1?q-gap:q)-v);if(t<d){d=t;best=i}});return best};
    if([s.marginLeft,s.marginRight,s.marginTop,s.marginBottom].some(px))fail('items of a placed grid need zero margins');
    const c0=near(e.colEdges,r.left,e.gapX,false),c1=near(e.colEdges,r.right,e.gapX,true);
    const r0=near(e.rowEdges,r.top,e.gapY,false),r1=near(e.rowEdges,r.bottom,e.gapY,true);
    if(c1<=c0||r1<=r0)fail('cannot find the grid cell of this item');
    // Its own width and height (px) keep it at the start of the cell; auto stretches it over the cell.
    const len=(dim,measured)=>{const v=typed(dim),mn=typed('min-'+dim),mx=typed('max-'+dim),own=/^[\d.]+px$/.test(v);
     return {size:own?px(v):measured,percent:false,auto:!own,min:/px$/.test(mn)?px(mn):0,max:/px$/.test(mx)?px(mx):1e7,before:0,after:0,autoBefore:false,autoAfter:false,offset:0}};
    // Lines the CSS gives (a number, a line or area name); auto and span N come from auto-placement.
    const given=v=>v!=='auto'&&!/^span\b/.test(v);
    itemRule={span:c1-c0,area:[c0,c1-c0,r0,r1-r0],definite:(given(s.gridColumnStart)?1:0)|(given(s.gridRowStart)?2:0),align:'auto',x:len('width',r.width),y:len('height',r.height),grow:0,shrink:0};
   }else if(p.display==='grid'){
    const span=s.gridColumn.match(/^span (\d+)(?: \/ auto)?$/);
    if((s.gridColumn!=='auto'&&!span)||s.gridRow!=='auto'||[s.marginLeft,s.marginRight,s.marginTop,s.marginBottom].some(px))
     fail('use grid-column:span N, automatic rows and zero margins');
    if(span&&el.parentElement.computedStyleMap().get('grid-template-columns').toString().includes('auto-'))
     fail('column spans need a fixed column count');
    itemRule={span:span?Number(span[1]):1};
   }else{
    function axis(dim,lo,hi,measured,main){
     let v=typed(dim);
     if(main&&s.flexBasis!=='auto')v=s.flexBasis;
     let min=typed('min-'+dim),max=typed('max-'+dim);
     // min-content, max-content and fit-content size the box by its content (never stretched); lengths that follow
     // the window or the parent (vw, calc(), clamp()…) are stored as Chrome's number and carried as expressions.
     const content={'min-content':'min','max-content':'max','fit-content':'fit'}[v]||'';
     const computedLength=k=>{const c=getComputedStyle(el)[k.replace(/-(\w)/g,(_,l)=>l.toUpperCase())];return c==='none'?'none':c==='auto'?'auto':c};
     const fluid=x=>/(vw|vh|vmin|vmax|calc\(|min\(|max\(|clamp\(|r?em\b)/.test(x);
     if(fluid(min)||/content$/.test(min))min=computedLength('min-'+dim);
     if(fluid(max)||/content$/.test(max))max=computedLength('max-'+dim);
     if(fluid(v))v=measured+'px';
     if(content)v='auto';
     if(!/^(auto|[\d.]+(px|%))$/.test(v)||!(min==='auto'||min.endsWith('px'))||!(max==='none'||max.endsWith('px')))
      fail('expected auto, px, %, vw/vh, calc()/min()/max()/clamp() or *-content sizes and limits on '+dim+': '+v+' / '+min+' / '+max);
     const percent=v.endsWith('%');
     // margin:auto takes the free space of the line at runtime (getComputedStyle reports the used length,
     // the typed OM keeps the keyword). Only along the main axis, as in flexbox.
     const autoBefore=main&&typed('margin-'+lo.toLowerCase())==='auto',autoAfter=main&&typed('margin-'+hi.toLowerCase())==='auto';
     return {size:v==='auto'?measured:px(v)/(percent?100:1),percent,auto:v==='auto',
      min:px(min),max:max==='none'?1e7:px(max),before:autoBefore?0:px(s['margin'+lo]),after:autoAfter?0:px(s['margin'+hi]),
      autoBefore,autoAfter,offset:s.position==='relative'?px(s[lo.toLowerCase()]):0,content:content||undefined,
      ratio:dim==='height'&&v==='auto'&&s.aspectRatio!=='auto'?(()=>{const m=s.aspectRatio.match(/([\d.]+)\s*\/\s*([\d.]+)|^(?:auto\s+)?([\d.]+)$/);return m?(m[3]?+m[3]:+m[1]/+m[2]):undefined})():undefined};
    }
    if(!['auto','normal','stretch','center','start','end','flex-start','flex-end','baseline'].includes(flowless(s.alignSelf)))fail('unsupported align-self');
    const block=el.parentElement.hasAttribute('data-vice-block');
    if(block){
     // Block flow as a column whose neighbouring margins collapse at runtime (layoutRule.collapse): items keep their
     // own margin-top and margin-bottom, the first takes the space Chrome measured from the parent's content edge
     // (a margin that collapsed through the parent is outside it), the last the space down to that edge when the
     // parent's height is auto. Boxes keep their height and do not shrink; widths stretch unless the CSS gives one.
     const ps=getComputedStyle(el.parentElement),pr=el.parentElement.getBoundingClientRect();
     const flowing=c=>!c.dataset.viceCopy&&!['absolute','fixed'].includes(getComputedStyle(c).position)&&!['SCRIPT','TEMPLATE','STYLE','LINK','META','NOSCRIPT'].includes(c.tagName);
     let prev=el.previousElementSibling;while(prev&&!flowing(prev))prev=prev.previousElementSibling;
     let next=el.nextElementSibling;while(next&&!flowing(next))next=next.nextElementSibling;
     const top=pr.top+px(ps.borderTopWidth)+px(ps.paddingTop),bottom=pr.bottom-px(ps.borderBottomWidth)-px(ps.paddingBottom);
     const y=axis('height','Top','Bottom',r.height,true),x=axis('width','Left','Right',r.width,false);
     const rel=s.position==='relative'?px(s.top):0;
     const BLOCK=['block','flex','grid','flow-root','list-item','table'];
     const isLine=c=>!BLOCK.includes(getComputedStyle(c).display)&&!c.hasAttribute('data-vice-text');
     const line=isLine(el);
     y.before=prev?px(s.marginTop):(r.top-rel)-top;
     // Down to the content edge: the margin itself, 0 when it collapsed through the parent, never the room that a
     // min-height adds below the content.
     y.after=next||el.parentElement.computedStyleMap().get('height')?.toString()!=='auto'?px(s.marginBottom):Math.max(0,Math.min(px(s.marginBottom),bottom-(r.bottom-rel)));
     y.autoBefore=y.autoAfter=false;
     let align='auto';
     if(line||prev&&isLine(prev)||next&&isLine(next)){
      // Next to a line box the margins add up: the spaces Chrome measured are kept as they are, the line item's own
      // margins never collapse (itemRule.line), its width is its own and its place in the line follows text-align.
      const pb=prev&&prev.getBoundingClientRect().bottom,nt=next&&next.getBoundingClientRect().top;
      if(line){
       y.before=prev?(r.top-rel)-pb-(isLine(prev)?0:px(getComputedStyle(prev).marginBottom)):(r.top-rel)-top;
       y.after=next?nt-(r.bottom-rel)-(isLine(next)?0:px(getComputedStyle(next).marginTop)):Math.max(0,Math.min(px(ps.lineHeight)||0,bottom-(r.bottom-rel)));
       Object.assign(x,{auto:false,percent:false,size:r.width,before:0,after:0});
       const ta=ps.textAlign;
       align=ta==='center'||ta==='-webkit-center'?'center':ta==='right'||ta==='end'?'flex-end':'flex-start';
      }
     }
     itemRule={align,x,y,grow:0,shrink:0,block:true,line:line||undefined};
    }else
    itemRule={align:flowless(s.alignSelf),x:axis('width','Left','Right',r.width,p.flexDirection.startsWith('row')),
     y:axis('height','Top','Bottom',r.height,p.flexDirection.startsWith('column')),grow:+s.flexGrow,shrink:+s.flexShrink,cssOrder:+s.order||undefined};
    // Baseline alignment in a row: the item keeps its offset from the line top that Chrome gave it.
    if(itemRule&&(itemRule.align==='baseline'||itemRule.align==='auto'&&flowless(p.alignItems)==='baseline')){
     if(!(p.flexDirection==='row'&&p.flexWrap==='nowrap'))fail('baseline alignment is exported for flex rows without wrapping');
     const pr=el.parentElement.getBoundingClientRect();
     itemRule.y.drop=r.top-px(s.marginTop)-(pr.top+px(p.borderTopWidth)+px(p.paddingTop));
    }
   }
  }
  // A live container with height:auto takes the height of its content, as in the browser.
  // In fixed screens too, so a container grows when its text gets longer at runtime.
  // A scroll view (data-vice-scroll): its items sit in a content box as large as Chrome's scroll area.
  const scroller=live?el.getAttribute('data-vice-scroll')||'':'';
  if(layoutRule)layoutRule.autoHeight=!owner&&el!==screen&&!scroller&&typed('height')==='auto'&&!(pin&&pin.ay!==pin.by);
  // position:sticky with a top offset inside a scroll view: laid out in flow, held at the top while the view scrolls.
  // It stays inside its containing block: the parent, or the table for a cell, a row or a row group (Chrome keeps a
  // sticky header cell inside the table, above its bottom spacing).
  const stickyLimit=/^table-(cell|row|row-group|header-group|footer-group)$/.test(s.display)?el.closest('table'):el.parentElement;
  const sticky=s.position==='sticky'&&el.parentElement.closest('[data-vice-scroll]')&&s.top!=='auto'?{on:true,top:px(s.top),limit:stickyLimit.id}:undefined;
  if(layoutRule?.autoHeight&&px(s.minHeight))layoutRule.minHeight=px(s.minHeight);
  const list=el.hasAttribute('data-scroll');
  const {list:repeat='',row='',field='',loc=''}=el.dataset;
  if(repeat&&((!flow&&!live)||!el.querySelector(':scope > [data-row]')))fail('data-list requires data-layout or data-flow and at least one example row'+(el.dataset.viceStatic?' — this container is not laid out again in Unity: '+el.dataset.viceStatic:''));
  if(row&&!el.parentElement.hasAttribute('data-list'))fail('row outside data-list');
  if(el.hasAttribute('data-row')&&!row)fail('data-row needs a value: the row key, for example data-row="item"');
  const drag=el.hasAttribute('data-drag');
  if(drag&&(!row||el.tagName!=='BUTTON'))fail('data-drag requires a repeated button');
  const typography=el.hasAttribute('data-type');
  if(typography&&(control||el.tagName==='IMG'||el.hasAttribute('data-static')||live||flow||[...el.children].some(child=>child.tagName!=='BR')))
   fail('data-type accepts plain text and br only');
  const caption=()=>el.closest('[data-hidden]')?el.textContent.trim():el.innerText.trim();
  if(loc&&!caption())fail('provide fallback text for data-loc');
  if(list&&flow!=='column')fail('data-scroll requires data-flow with flex-direction:column');
  if(s.transform!=='none'&&!readMatrix(s).isIdentity)fail('remove !important from transform');
  const flat=el.hasAttribute('data-static');
  const composite=el.hasAttribute('data-composite');
  // An SVG in <img> is drawn by Chrome into the atlas: Unity imports bitmaps only.
  const svgImage=el.tagName==='IMG'&&/\.svg(?:[?#].*)?$/i.test(el.currentSrc||el.src);
  // A filter over live contents (children, text, a bound or replaceable image) is applied in the game: the box is drawn
  // as one layer (ViceFlatten) through colour matrices and a blur. Static decoration keeps the filter baked.
  const liveFilter=s.filter!=='none'&&!flat&&!control&&!svgImage&&!el.hasAttribute('data-composite')&&!el.closest('[data-layer]')&&
   (el.tagName==='IMG'||el.children.length>0||!!el.textContent.trim())?filterOf(s.filter):null;
  if(liveFilter?.error)fail(liveFilter.error);
  const filtered=s.filter!=='none'&&!liveFilter;
  const bakedImage=el.tagName==='IMG'&&(filtered||flat||svgImage);
  if(svgImage&&(field||loc))fail('an SVG image is baked into the atlas and cannot be replaced by the game: use a PNG or JPG for a bound image');
  if(s.backdropFilter!=='none'||s.mixBlendMode!=='normal')
   fail('put backdrop-filter or mix-blend-mode inside data-layer in a data-composite container');
  if(el.hasAttribute('data-layer'))fail('data-layer must be a direct child of data-composite');
  if(el.hasAttribute('data-toggle-filters')&&(!el.parentElement.hasAttribute('data-composite')||el.tagName!=='BUTTON'))
   fail('data-toggle-filters requires a direct button in data-composite');
  if(filtered&&!flat&&(control||el.children.length||(!bakedImage&&el.textContent.trim())))
   fail('filter requires a decorative leaf, data-static or a data-layer');
  if(bakedImage&&(field||loc))fail('a baked image cannot be rebound');
  const layers=[...el.children].filter(c=>c.hasAttribute('data-layer'));
  const toggles=[...el.children].filter(c=>c.hasAttribute('data-toggle-filters'));
  if(composite){
   if(!layers.length||flat||flow||live||control||filtered||el.hasAttribute('data-states')||
      el.hasAttribute('data-fx')||el.hasAttribute('data-bleed')||el.hasAttribute('data-slice'))
    fail('data-composite needs a plain container with data-layer children');
   if(toggles.length>1)fail('use one filter toggle per composite');
   if(s.isolation!=='isolate'||s.overflow!=='hidden')fail('set isolation:isolate and overflow:hidden on data-composite');
   for(const [i,layer] of layers.entries()){
    if(layer!==el.children[i]||getComputedStyle(layer).position!=='absolute')fail('place absolute layers before live content');
    const reserved='button,input,select,textarea,[data-field],[data-loc],[data-states],[data-list],[data-composite],[data-toggle-filters]';
    if(layer.matches(reserved)||layer.querySelector(reserved))fail('move interactive or bound elements outside data-layer');
   }
  }
  if(flat&&el.querySelector('button,input,select,textarea'))fail('interactive descendant in static decoration');
  if(!typography&&!flat&&!control&&el.children.length&&![...el.children].every(c=>c.tagName==='BR')&&!viceText.rich(el)&&Array.from(el.childNodes).some(n=>n.nodeType===3&&n.textContent.trim()))fail('wrap text in a span');
  // Text as the DOM holds it, after CSS white-space processing and before text-transform,
  // which Unity applies to this text and to every value bound later.
  const inline=!control&&!flat&&!typography&&el.tagName!=='IMG'&&viceText.rich(el);
  const leaf=!control&&!flat&&el.tagName!=='IMG'&&([...el.children].every(child=>child.tagName==='BR')||inline);
  let text='',runs;
  if(inline){
   const r=viceText.runs(el);
   text=r.text;
   runs=r.runs.length?r.runs:undefined;
  }else if(leaf){
   const space=s.whiteSpace,keep=space.startsWith('pre')&&space!=='pre-line'||space==='break-spaces';
   const parts=[''];
   for(const child of el.childNodes){
    if(child.nodeName==='BR')parts.push('');
    else if(child.nodeType===3)parts[parts.length-1]+=child.textContent;
   }
   text=parts.map(v=>keep?v:space==='pre-line'?v.split('\n').map(line=>line.replace(/[ \t]+/g,' ').trim()).join('\n'):
    v.replace(/[ \t\r\n]+/g,' ').trim()).join('\n');
   if(typography&&!text)fail('provide nonempty fallback text');
  }
  let typeStyle,font,textLayout;
  if(text){
   typeStyle=typeOf(el,s,r,typography,fail);
   font=viceText.fontOf(s);
   if(!paint){
    textLayout=viceText.measure(el,r);
    const wraps=!['nowrap','pre'].includes(typeStyle.space);
    if(wraps&&typeStyle.overflowWrap==='normal'&&typeStyle.wordBreak!=='break-all'&&
       textLayout.lines.some(l=>l.x+l.w>r.width-typeStyle.right+.5))
     textIssues.push({code:'VUI047',id:el.id,property:'overflow-wrap',message:'A word is longer than the line. Chrome lets it overflow; Unity breaks it as overflow-wrap:anywhere would. Widen the box or set overflow-wrap:anywhere'});
    texts.push({el,node:null,font,spacing:s.letterSpacing,line:s.lineHeight,size:s.fontSize});
   }
  }
  // Only the text counts: a pseudo-element hanging outside the box (a glow, a badge) is decoration.
  if(text&&typeStyle.overflow==='strict'&&(el.scrollWidth>el.clientWidth+1||el.scrollHeight>el.clientHeight+1)&&(()=>{
   const range=document.createRange();range.selectNodeContents(el);const t=range.getBoundingClientRect(),b=el.getBoundingClientRect();
   return t.width&&(t.left<b.left-1||t.right>b.right+1||t.top<b.top-1||t.bottom>b.bottom+1);
  })())fail('text overflow');
  // text-shadow of a live label: colour, offset and blur of each shadow (ViceTextShadow); formatted parts share it.
  const textShadow=text&&s.textShadow!=='none'?cssList(s.textShadow).map(sh=>{
   const c=/rgba?\(([\d.]+), ([\d.]+), ([\d.]+)(?:, ([\d.]+))?\)/.exec(sh);
   if(!c)fail('text-shadow colour '+sh+' is not sRGB');
   const [x=0,y=0,blur=0]=pxList(sh);
   return {color:{r:c[1]/255,g:c[2]/255,b:c[3]/255,a:c[4]===undefined?1:+c[4]},x,y,blur};
  }):undefined;
  if(textShadow&&runs?.length&&[...el.querySelectorAll('*')].some(d=>getComputedStyle(d).textShadow!==s.textShadow))fail('formatted parts with their own text-shadow are not supported: give the label one text-shadow');
  if(el.tagName==='IMG'&&!el.naturalWidth)fail('image did not load: src="'+el.getAttribute('src')+'" ('+decodeURI(el.currentSrc||el.src)+')');
  const color=str=>{
   if(!/^rgba?\(/.test(str))fail('use sRGB');
   const [r,g,b,a=1]=str.match(/[.\d]+/g).map(Number);
   return {r:r/255,g:g/255,b:b/255,a};
  };
  const pseudo=['::before','::after'].some(p=>!['none','normal'].includes(getComputedStyle(el,p).content));
  const edges=['Top','Left','Right','Bottom'].map(k=>s['border'+k]);
  const fx=el.hasAttribute('data-fx'),clip=el.hasAttribute('data-clip');
  const clipsToBox=s.overflow==='hidden'||s.clipPath!=='none'||(s.overflow==='clip'&&s.overflowClipMargin==='0px'&&
   ['Top','Right','Bottom','Left'].every(side=>parseFloat(s['border'+side+'Width'])===0));
  if(clip&&(!clipsToBox||flat||control||el.hasAttribute('data-bleed')))
   fail('data-clip requires a live container without bleed and either overflow:hidden or borderless overflow:clip with zero clip margin');
  if(fx&&(flat||control||pseudo||el.hasAttribute('data-slice')||(!paints.has(el)&&!(el.hasAttribute('data-states')&&durations.get(el)>0))))
   fail('data-fx needs keyframes or a data-states button with timed transition, without static, slice or pseudo-elements');
  // CSS border-image becomes a nine-slice tile painted at the image's natural size times the
  // border scale; Unity stretches its centre and edges exactly as border-image-repeat:stretch.
  const borderImage=(()=>{
   if(s.borderImageSource==='none')return null;
   if(el.dataset.viceBorderImage==='gradient')fail('border-image needs an image url, not a gradient');
   const [nw,nh]=(el.dataset.viceBorderImage||'0x0').split('x').map(Number);
   if(!nw||!nh)fail('border-image source did not load');
   if(flat||composite||filtered||fx||pseudo||control||el.hasAttribute('data-slice')||el.hasAttribute('data-bleed')||
      s.backgroundImage!=='none'||s.boxShadow!=='none'||s.borderRadius!=='0px'||s.clipPath!=='none'||s.maskImage!=='none'||s.filter!=='none')
    fail('border-image takes a plain element: no data-static, data-bleed (use border-image-outset), pseudo-elements, filter, shadow, radius, clip, mask or background image');
   if(!/^stretch( stretch)?$/.test(s.borderImageRepeat))fail('border-image-repeat must be stretch');
   // border-image-outset: the same length on every side, drawn outside the box like data-bleed.
   const outsets=s.borderImageOutset.split(' ').map(v=>v.endsWith('px')?parseFloat(v):Number(v)*parseFloat(s.borderTopWidth));
   if(outsets.some(v=>v!==outsets[0])||!Number.isInteger(outsets[0])||outsets[0]<0||outsets[0]>128)fail('border-image-outset must be the same whole number of px on every side (0–128)');
   const outset=outsets[0];
   const parts=s.borderImageSlice.split(' ');
   const fill=parts.includes('fill');
   const sl=parts.filter(v=>v!=='fill');
   if(sl.some(v=>v.endsWith('%')))fail('border-image-slice must be numbers (image pixels), not percentages');
   const four=v=>[v[0],v[1]??v[0],v[2]??v[0],v[3]??v[1]??v[0]];
   const slices=four(sl.map(Number));
   const sides=['Top','Right','Bottom','Left'];
   const widths=four(s.borderImageWidth.split(' ')).map((v,i)=>v==='auto'?slices[i]:
    v.endsWith('px')?parseFloat(v):v.endsWith('%')?fail('border-image-width must be px, a number or auto'):Number(v)*parseFloat(s['border'+sides[i]+'Width']));
   const ratios=slices.map((v,i)=>v?widths[i]/v:null).filter(v=>v!==null);
   if(!ratios.length)fail('border-image-slice is zero on all sides');
   const k=ratios[0];
   if(ratios.some(v=>Math.abs(v-k)>.001)||widths.some((w,i)=>!slices[i]&&w))fail('border-image-width must scale every slice by the same factor');
   const w=Math.round(nw*k),h=Math.round(nh*k);
   if(Math.abs(nw*k-w)>.01||Math.abs(nh*k-h)>.01||widths.some(v=>Math.abs(v-Math.round(v))>.01))fail('border-image must give whole pixels');
   const border=widths.map(Math.round);
   if(border[1]+border[3]>=w||border[0]+border[2]>=h)fail('border-image slices leave no centre');
   if(border[1]+border[3]>r.width+2*outset+.5||border[0]+border[2]>r.height+2*outset+.5)fail('element is smaller than its border-image borders');
   if(w<=2*outset||h<=2*outset)fail('border-image-outset leaves no box');
   return {w,h,border,fill,outset};
  })();
  // Explicit slicing also lets a plain fill use the sRGB atlas instead of a quantized UI vertex color.
  const decorated=Number(el.dataset.slice)>0||borderImage||composite||filtered||fx||flat||pseudo||bakedImage||s.backgroundImage!='none'||s.boxShadow!='none'||s.borderRadius!='0px'||s.clipPath!='none'||s.maskImage!='none'||edges.some(e=>parseFloat(e));
  // Adaptive screens resize plain boxes (colour, borders, radius) at runtime. Nine-slicing
  // keeps their corners and border widths exact at every size, so it is applied automatically.
  // Cut corners: a clip-path polygon whose points sit at fixed px from the edges (8px 0,
  // calc(100% - 8px) 100% …) keeps its shape at any size when only the straight middles stretch.
  // The element is baked once at its reference size and nine-sliced around the cuts.
  const cutBorder=(()=>{
   if(!adaptive||!s.clipPath.startsWith('polygon(')||composite||filtered||fx||flat||pseudo||control||el.tagName==='IMG'||
      el.hasAttribute('data-static')||el.hasAttribute('data-slice')||el.hasAttribute('data-states')||el.hasAttribute('data-bleed')||
      s.boxShadow!=='none'||s.maskImage!=='none'||s.filter!=='none')return null;
   if(s.backgroundImage!=='none'&&!/^linear-gradient\([^()]*(?:\([^()]*\)[^()]*)*\)$/.test(s.backgroundImage))return null;
   const body=s.clipPath.slice(8,-1);
   if(/^(?:nonzero|evenodd)/.test(body)||/\)\s*\S/.test(s.clipPath.slice(s.clipPath.lastIndexOf(')')+1)))return null;
   const coord=v=>{
    let m;
    if((m=/^(-?\d+(?:\.\d+)?)px$/.exec(v)))return {end:false,d:+m[1]};
    if(v==='0%')return {end:false,d:0};
    if(v==='100%')return {end:true,d:0};
    if((m=/^calc\(100% - (\d+(?:\.\d+)?)px\)$/.exec(v)))return {end:true,d:+m[1]};
    return null;
   };
   const points=body.split(/,(?![^(]*\))/).map(p=>p.trim().split(/ (?![^(]*\))/));
   if(points.length<3||points.some(p=>p.length!==2))return null;
   const xs=points.map(p=>coord(p[0])),ys=points.map(p=>coord(p[1]));
   if(xs.some(c=>!c)||ys.some(c=>!c))return null;
   const reach=(list,end)=>Math.max(0,...list.filter(c=>c.end===end).map(c=>c.d));
   const radius=Math.max(0,...['TopLeft','TopRight','BottomLeft','BottomRight'].flatMap(k=>s['border'+k+'Radius'].split(' ').map(parseFloat)));
   const bw=k=>parseFloat(s['border'+k+'Width'])||0;
   const border=[Math.max(reach(ys,false),bw('Top'),radius),Math.max(reach(xs,true),bw('Right'),radius),
    Math.max(reach(ys,true),bw('Bottom'),radius),Math.max(reach(xs,false),bw('Left'),radius)].map(v=>Math.ceil(v)+1);
   const w=r.width,h=r.height;
   if(Math.abs(w-Math.round(w))>.01||Math.abs(h-Math.round(h))>.01)return null;
   if(border[1]+border[3]>=Math.round(w)||border[0]+border[2]>=Math.round(h))return null;
   return {w:Math.round(w),h:Math.round(h),border};
  })();
  function allocate(target,variant){
   const s=getComputedStyle(target);
   const edges=['Top','Left','Right','Bottom'].map(k=>s['border'+k]);
   const bleed=Number(el.dataset.bleed||0);
   if(!Number.isInteger(bleed)||bleed<0||bleed>128)fail('invalid data-bleed');
   if(s.filter!=='none'&&el.hasAttribute('data-slice'))fail('filtered decorations cannot use data-slice');
   // Animated paintings (data-fx) swap frames of one size: their pads stay data-bleed, as before.
   const own=shared&&(target===el||target.dataset.viceState);
   if(fx&&!bleed&&s.boxShadow!=='none'&&shadowsOf(s.boxShadow).some(sh=>!sh.inset))fail('set data-bleed for outer shadow');
   if(fx&&!bleed&&/blur\(|drop-shadow\(/.test(s.filter))fail('set data-bleed for filter blur or drop-shadow');
   const pads=fx?[bleed,bleed,bleed,bleed]:own?shared.pads:padsOf(target,s,r.width,r.height),pad=Math.max(...pads);
   if(pad>256)fail('its shadow, outline or filter reaches '+pad+'px beyond the box; keep it within 256px');
   if(borderImage){
    // One tile for every profile: the natural-size rendering does not depend on the element size.
    // Equal sources at equal sizes bake to the same pixels: one tile serves them all.
    const key='border:'+JSON.stringify([borderImage.w,borderImage.h,borderImage.outset,s.borderImageSource,s.borderImageSlice,s.borderImageWidth,s.backgroundColor,s.opacity]);
    let tile=tiles.get(key);
    if(!tile){
     const pad=borderImage.outset;
     tile={w:borderImage.w,h:borderImage.h,pad,backdrop:null,slice:0,border:borderImage.border};
     if(adaptive)tile.key=key;
     tiles.set(key,tile);
     // The box is painted at the natural size less the outset; the outset fills the tile edge.
     jobs.push({el:target,tile,r:{width:borderImage.w-2*pad,height:borderImage.h-2*pad},flat:false});
    }
    return tile;
   }
   if(cutBorder){
    const key='cut:'+JSON.stringify([cutBorder.w,cutBorder.h,s.clipPath,s.backgroundColor,s.backgroundImage,s.borderRadius,...edges]);
    let tile=tiles.get(key);
    if(!tile){
     tile={w:cutBorder.w,h:cutBorder.h,pad:0,backdrop:null,slice:0,border:cutBorder.border,key};
     tiles.set(key,tile);
     jobs.push({el:target,tile,r:{width:cutBorder.w,height:cutBorder.h},flat:false});
    }
    return tile;
   }
   const slice=el.hasAttribute('data-slice')?Number(el.dataset.slice||0):0;
   // A pattern from background-size (dots, grids, scanlines) repeats from the element origin.
   // One chunk of whole periods is baked; Unity tiles it over any size, as Chrome repeats it.
   const repeat=adaptive&&!slice&&!flat&&!pseudo&&!composite&&!fx&&!pad&&!el.hasAttribute('data-static')&&s.filter==='none'&&s.boxShadow==='none'&&
    s.borderRadius==='0px'&&s.clipPath==='none'&&s.maskImage==='none'&&!edges.some(e=>parseFloat(e))&&s.backgroundImage!=='none'&&(()=>{
     const list=v=>v.split(/,(?![^(]*\))/).map(x=>x.trim());
     const sizes=list(s.backgroundSize).map(v=>/^(\d+)px (\d+)px$/.exec(v));
     if(sizes.some(m=>!m)||sizes.some(m=>m[1]!==sizes[0][1]||m[2]!==sizes[0][2]))return null;
     if(list(s.backgroundRepeat).some(v=>v!=='repeat'&&v!=='repeat repeat'))return null;
     if(list(s.backgroundPosition).some(v=>!/^(?:0%|-?\d+(?:\.\d+)?px) (?:0%|-?\d+(?:\.\d+)?px)$/.test(v)))return null;
     if(list(s.backgroundAttachment).some(v=>v!=='scroll')||list(s.backgroundOrigin).some(v=>v!=='padding-box'))return null;
     const [W,H]=[+sizes[0][1],+sizes[0][2]];
     return W>0&&H>0?{w:W*Math.max(1,Math.ceil(128/W)),h:H*Math.max(1,Math.ceil(128/H))}:null;
    })();
   if(repeat){
    const key='repeat:'+JSON.stringify([repeat.w,repeat.h,s.backgroundImage,s.backgroundSize,s.backgroundPosition,s.backgroundColor,s.backgroundClip]);
    let tile=tiles.get(key);
    if(!tile){
     tile={w:repeat.w,h:repeat.h,pad:0,backdrop:null,slice:0,repeat:true,key};
     tiles.set(key,tile);
     jobs.push({el:target,tile,r:{width:repeat.w,height:repeat.h},flat:false});
    }
    return tile;
   }
   // An axis-aligned linear gradient with nothing else drawn looks the same stretched to any
   // size, so one tile serves every size and profile.
   const stretch=!slice&&!flat&&!pseudo&&!composite&&!fx&&!pad&&s.filter==='none'&&s.boxShadow==='none'&&
    s.borderRadius==='0px'&&s.clipPath==='none'&&s.maskImage==='none'&&!edges.some(e=>parseFloat(e))&&
    /^linear-gradient\((?:(?:0|90|180|270)deg|to (?:left|right|top|bottom)), [^()]*(?:\([^()]*\)[^()]*)*\)$/.test(s.backgroundImage)&&
    !/linear-gradient\(.*linear-gradient\(/.test(s.backgroundImage)&&['auto','auto auto'].includes(s.backgroundSize)&&s.backgroundRepeat==='repeat';
   if(stretch&&adaptive){
    const key=id+':stretch:'+variant;
    let tile=tiles.get(key);
    if(!tile){
     tile={w:Math.ceil(r.width),h:Math.ceil(r.height),pad:0,backdrop:null,slice:0,stretch:true,key};
     tiles.set(key,tile);
     jobs.push({el:target,tile,r,flat:false});
    }
    return tile;
   }
   if(!Number.isInteger(slice)||slice<0||slice&&(flat||pseudo||pad||s.backgroundImage!='none'||s.boxShadow!='none'||s.maskImage!='none'||s.clipPath!='none'||2*slice+2>Math.min(r.width,r.height)))
    fail('data-slice needs a plain rounded background and sufficient space');
   // Adaptive screens resize boxes at runtime (profiles, live layouts, text). A tile is nine-sliced so its corners,
   // borders and shadows keep their shape: a plain box is cut to its corners and two middle pixels; any other painting
   // keeps its full size and is sliced only if a render at a larger size proves it (verifySlices).
   let border=null,plain=false,box=null;
   if(adaptive&&!slice&&!el.hasAttribute('data-slice')&&!composite&&!fx&&!(target===el&&el.tagName==='IMG')&&!control&&!variant.startsWith('frame')){
    const ins=own?shared.ins:insetsOf(s);
    const W=Math.ceil(r.width),H=Math.ceil(r.height);
    if(ins){
     const hx=ins[1]+ins[3]+2<=W,vy=ins[0]+ins[2]+2<=H;
     // A box too short (or narrow) for its corners and shadows is cut in the middle along that axis: the two middle
     // rows stretch. Not exact (the shadows of both edges meet there), so only the larger render decides.
     plain=hx&&vy&&(own?shared.plain:plainPaint(target,s));
     const cut=(a,b,size)=>{const lo=Math.floor((size-2)/2);return [lo,size-2-lo]};
     const [t0,b0]=vy?[ins[0],ins[2]]:cut(ins[0],ins[2],H),[l0,r0]=hx?[ins[3],ins[1]]:cut(ins[3],ins[1],W);
     if(H>=4&&W>=4){
      box=plain?[l0+2+r0,t0+2+b0]:[W,H];
      border=[pads[0]+t0,pads[1]+r0,pads[2]+b0,pads[3]+l0];
     }
    }
   }
   const w=slice?2*slice+2:(box?box[0]:Math.ceil(r.width))+pads[1]+pads[3],h=slice?w:(box?box[1]:Math.ceil(r.height))+pads[0]+pads[2];
   // A glow baked for one backdrop must not be reused over a different colour.
   function glowBackdrop(){
    if(!pad||s.opacity!=='1'||el===screen)return null;
    // A transparent layout wrapper contributes no colour. Only reach through it if the
    // glow is over an unambiguous opaque fill, not another panel, a mask or a gradient.
    const left=r.left-pads[3],right=r.right+pads[1],top=r.top-pads[0],bottom=r.bottom+pads[2];
    for(let child=el,p=el.parentElement;p;child=p,p=p.parentElement){
     const st=getComputedStyle(p);
     if(st.opacity!=='1'||st.backgroundImage!=='none'||!/^rgba?\(/.test(st.backgroundColor))return null;
     const bg=color(st.backgroundColor);
     if(child===el&&bg.a>0)return bg; // preserve the direct-parent path
     if(st.boxShadow!=='none'||st.filter!=='none'||st.backdropFilter!=='none'||st.maskImage!=='none'||
        st.clipPath!=='none'||st.mixBlendMode!=='normal'||st.borderRadius!=='0px'||st.transform!=='none'||
        ['Top','Right','Bottom','Left'].some(side=>parseFloat(st['border'+side+'Width']))||
        ['::before','::after'].some(pseudo=>!['none','normal'].includes(getComputedStyle(p,pseudo).content)))return null;
     for(const other of p.childNodes){
      if(other===child)continue;
      if(other.nodeType===3&&other.data.trim())return null;
      if(other.nodeType!==1||other.dataset.viceCopy)continue;
      const b=other.getBoundingClientRect();
      if(b.width&&b.height&&b.left<right&&b.right>left&&b.top<bottom&&b.bottom>top)return null;
     }
     if(bg.a>0){
      const b=p.getBoundingClientRect();
      return bg.a===1&&st.backgroundClip==='border-box'&&b.left<=left&&b.right>=right&&b.top<=top&&b.bottom>=bottom?bg:null;
     }
     if(p===screen)return null;
    }
    return null;
   }
   const backdrop=glowBackdrop();
   const key=fx?JSON.stringify([w,h,pad,backdrop,paintStyle(s),s.background,s.mask,s.clipPath,s.borderRadius,...edges]):composite||bakedImage||flat||pseudo||s.backgroundImage!='none'||s.maskImage!='none'||s.clipPath!='none'?id+':'+variant:
    JSON.stringify([w,h,pads,slice,backdrop,s.filter,s.backgroundColor,s.backgroundClip,s.borderRadius,s.boxShadow,s.outline,s.outlineOffset,...edges]);
   const unique=key.startsWith(id+':');
   const fullKey=(adaptive&&unique?key+':'+w+'x'+h:key)+(border?':cut'+border.join(',')+(plain?'p':''):'');
   let tile=tiles.get(fullKey);
   if(!tile){
    tile={w,h,pad,backdrop,slice};
    if(pads.some(v=>v!==pad))tile.pads=pads;
    if(border){tile.border=border;tile.verify={box:[Math.ceil(r.width),Math.ceil(r.height)],plain,of:[],group:own?id:null}}
    if(adaptive)tile.key=fullKey;
    tiles.set(fullKey,tile);
    jobs.push({el:target,tile,r:slice?{width:w,height:h}:box?{width:box[0],height:box[1]}:r,flat});
   }
   if(tile.verify&&!tile.verify.of.includes(id))tile.verify.of.push(id);
   return tile;
  }
  // A button swaps one graphic between its state tiles: they share pads and slicing (the union of all states).
  let shared=null;
  if(adaptive&&buttons.includes(el)&&el.hasAttribute('data-states')&&!fx&&decorated){
   const list=[];
   for(const variant of ['normal','hover','active','focus','disabled',...(toggle?['latched']:[])]){
    const copy=el.cloneNode(false);
    copy.removeAttribute('data-vice-local');copy.dataset.viceState=variant;copy.dataset.viceCopy='1';
    if(toggle)copy.setAttribute('aria-pressed',String(variant==='latched'));
    copy.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none;transform:none!important';
    copy.style.setProperty('width',r.width+'px','important');copy.style.setProperty('height',r.height+'px','important');
    copy.style.setProperty('box-sizing','border-box','important');
    el.parentNode.append(copy);
    const cs=getComputedStyle(copy);
    list.push({pads:padsOf(copy,cs,r.width,r.height),ins:insetsOf(cs),plain:plainPaint(copy,cs)});
    copy.remove();
   }
   shared={pads:[0,1,2,3].map(i=>Math.max(...list.map(x=>x.pads[i]))),ins:list.some(x=>!x.ins)?null:[0,1,2,3].map(i=>Math.max(...list.map(x=>x.ins[i]))),plain:list.every(x=>x.plain)};
  }
  // A live background: the box's gradients are painted by ViceBackground at its runtime size; the rest of its painting
  // (borders, shadows, outline, pseudo-elements) is baked without the background, as an overlay tile.
  const liveEligible=adaptive&&!flat&&!composite&&!fx&&!control&&el.tagName!=='IMG'&&el.tagName!=='BUTTON'&&!el.hasAttribute('data-states')&&
   !el.hasAttribute('data-slice')&&!borderImage&&!cutBorder&&s.maskImage==='none'&&s.clipPath==='none'&&s.filter==='none'&&+s.opacity>0;
  const background=liveEligible&&liveBackgrounds.includes(id)?backgroundOf(s):null;
  // Positioned pseudo-elements over in-flow children (a sheen, a pattern, a badge): they must stay above them.
  const overPseudo=adaptive&&pseudo&&!flat&&!composite&&!fx&&!el.hasAttribute('data-states')&&el.tagName!=='BUTTON'&&!background&&!liveFilter&&
   [...el.children].some(c=>!c.dataset.viceCopy&&getComputedStyle(c).display!=='none')&&
   ['::before','::after'].some(p=>{const q=getComputedStyle(el,p);return !['none','normal'].includes(q.content)&&['absolute','fixed'].includes(q.position)});
  let tile=null,overTile=null;
  if(background){
   const copy=el.cloneNode(false);
   copy.dataset.viceCopy='1';
   copy.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none;transform:none!important;background:none!important';
   copy.style.setProperty('width',r.width+'px','important');copy.style.setProperty('height',r.height+'px','important');
   copy.style.setProperty('box-sizing','border-box','important');
   el.parentNode.append(copy);
   const cs=getComputedStyle(copy);
   const paintsMore=cs.boxShadow!=='none'||['Top','Right','Bottom','Left'].some(k=>parseFloat(cs['border'+k+'Width'])&&!['none','hidden'].includes(cs['border'+k+'Style']))||
    cs.outlineStyle!=='none'&&parseFloat(cs.outlineWidth)>0||['::before','::after'].some(p=>!['none','normal'].includes(getComputedStyle(copy,p).content));
   if(paintsMore)tile=allocate(copy,'overlay');
   if(!tile||jobs.at(-1)?.el!==copy)copy.remove();
  }else if(el.tagName==='IMG'&&!bakedImage&&!flat){
   // A live image: ViceImage draws the picture (object-fit, object-position, rounded corners); its background, border,
   // shadow and outline are baked without the picture, under it.
   const paintsBox=s.backgroundColor.replace(/\s/g,'')!=='rgba(0,0,0,0)'||s.backgroundImage!=='none'||s.boxShadow!=='none'||
    ['Top','Right','Bottom','Left'].some(k=>parseFloat(s['border'+k+'Width'])&&!['none','hidden'].includes(s['border'+k+'Style']))||s.outlineStyle!=='none'&&parseFloat(s.outlineWidth)>0;
   if(paintsBox){
    const copy=el.cloneNode(false);
    copy.dataset.viceCopy='1';
    copy.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none;transform:none!important;display:block!important;object-fit:none!important;object-position:-100000px -100000px!important';
    copy.style.setProperty('width',r.width+'px','important');copy.style.setProperty('height',r.height+'px','important');
    copy.style.setProperty('box-sizing','border-box','important');
    el.parentNode.append(copy);
    tile=allocate(copy,'overlay');
    if(jobs.at(-1)?.el!==copy)copy.remove();
   }
  }else if(liveFilter&&decorated&&!control){
   // The box's own painting without its filter: the layer applies the filter to it and to the contents at once.
   const copy=el.cloneNode(false);
   copy.dataset.viceCopy='1';
   copy.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none;transform:none!important;filter:none!important';
   copy.style.setProperty('width',r.width+'px','important');copy.style.setProperty('height',r.height+'px','important');
   copy.style.setProperty('box-sizing','border-box','important');
   el.parentNode.append(copy);
   tile=allocate(copy,'nofilter');
   if(jobs.at(-1)?.el!==copy)copy.remove();
  }else if(overPseudo&&!control){
   // Positioned ::before and ::after paint above the box's in-flow contents: the box is baked without them and the
   // pseudo-elements alone as a layer drawn after the children (node.over).
   const plain=el.cloneNode(false);
   plain.dataset.viceCopy='1';plain.setAttribute('data-vice-nopseudo','');
   plain.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none;transform:none!important';
   plain.style.setProperty('width',r.width+'px','important');plain.style.setProperty('height',r.height+'px','important');
   plain.style.setProperty('box-sizing','border-box','important');
   el.parentNode.append(plain);
   const ps=getComputedStyle(plain);
   const own=ps.backgroundColor.replace(/\s/g,'')!=='rgba(0,0,0,0)'||ps.backgroundImage!=='none'||ps.boxShadow!=='none'||ps.outlineStyle!=='none'&&parseFloat(ps.outlineWidth)>0||
    ['Top','Right','Bottom','Left'].some(k=>parseFloat(ps['border'+k+'Width'])&&!['none','hidden'].includes(ps['border'+k+'Style']));
   if(own)tile=allocate(plain,'nopseudo');
   if(!tile||jobs.at(-1)?.el!==plain)plain.remove();
   const only=el.cloneNode(false);
   only.dataset.viceCopy='1';
   only.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none;transform:none!important;background:none!important;border-color:transparent!important;box-shadow:none!important;outline:none!important;filter:none!important';
   only.style.setProperty('width',r.width+'px','important');only.style.setProperty('height',r.height+'px','important');
   only.style.setProperty('box-sizing','border-box','important');
   el.parentNode.append(only);
   overTile=allocate(only,'over');
   if(jobs.at(-1)?.el!==only)only.remove();
  }else tile=decorated&&!control?allocate(el,'normal'):null;
  if(tile?.verify&&!background&&liveEligible&&backgroundOf(s))tile.verify.live=true;
  let unfiltered;
  if(composite&&toggles.length){
   const copy=el.cloneNode(false);
   copy.dataset.viceCopy='1';
   copy.dataset.viceOff='1';
   copy.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none;transform:none!important';
   for(const layer of layers)copy.append(layer.cloneNode(true));
   el.parentElement.append(copy);
   unfiltered=allocate(copy,'unfiltered');
  }
  const states=[],paintFrames=[],hoverFrames=[];
  function bake(style,i){
   const frame=el.cloneNode(false);
   frame.dataset.viceCopy='1';
   frame.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none;transform:none!important';
   Object.assign(frame.style,style);
   el.parentElement.append(frame);
   const part=allocate(frame,'frame'+i);
   if(jobs.at(-1)?.el!==frame)frame.remove();
   return part;
  }
  if(paints.has(el)) paints.get(el).forEach((style,i)=>paintFrames.push(bake(style,i)));
  if(buttons.includes(el)&&el.hasAttribute('data-states')){
   for(const variant of ['normal','hover','active','focus','disabled',...(toggle?['latched']:[])]){
    const copy=el.cloneNode(false);
    copy.removeAttribute('data-vice-local');
    copy.dataset.viceState=variant;
    if(toggle)copy.setAttribute('aria-pressed',String(variant==='latched'));
    copy.style.cssText+=';position:fixed!important;visibility:hidden;pointer-events:none';
    copy.style.setProperty('width',r.width+'px','important');
    copy.style.setProperty('height',r.height+'px','important');
    copy.style.setProperty('box-sizing','border-box','important');
    el.parentNode.append(copy);
    const cs=getComputedStyle(copy);
    const m=new DOMMatrix(cs.transform==='none'?'':cs.transform);
    const statePose=pose(copy,cs,m);
    if(fx&&variant==='hover'){
     const count=samples(el);
     const anim=copy.animate([paintStyle(s),paintStyle(cs)],{duration:1000,easing:curves.get(el),fill:'both'});
     anim.pause();
     for(let i=0;i<count;i++){
      anim.currentTime=1000*i/(count-1);
      hoverFrames.push(bake(paintStyle(getComputedStyle(copy)),i));
     }
     anim.cancel();
    }
    const part=tile?allocate(copy,variant):null;
    states.push({pose:statePose,alpha:+cs.opacity,sx:m.a,sy:m.d,bg:color(cs.backgroundColor),ink:color(cs.color),tile:part});
    if(!part||jobs.at(-1)?.el!==copy)copy.remove();
    else { copy.style.setProperty('transform','none','important');copy.dataset.viceCopy='1'; }
   }
  }
  const image=!bakedImage&&!flat&&el.tagName==='IMG'?decodeURIComponent(new URL(el.src).pathname).split('/Assets/')[1]||fail('image outside Assets'):'';
  const picture=image?(()=>{
   const len=v=>{let m;v=v.trim();if((m=/^(-?[\d.e-]+)px$/.exec(v)))return {px:+m[1],pct:0};if((m=/^(-?[\d.e-]+)%$/.exec(v)))return {px:0,pct:+m[1]};
    if((m=/^calc\((-?[\d.e-]+)% ([+-]) ([\d.e-]+)px\)$/.exec(v)))return {px:(m[2]==='-'?-1:1)*m[3],pct:+m[1]};return null};
   const [px,py]=s.objectPosition.split(/ (?![^(]*\))/).map(len);
   if(!px||!py)fail('object-position '+s.objectPosition+' is not supported');
   const px_=v=>parseFloat(v)||0;
   const inset=[px_(s.borderTopWidth)+px_(s.paddingTop),px_(s.borderRightWidth)+px_(s.paddingRight),px_(s.borderBottomWidth)+px_(s.paddingBottom),px_(s.borderLeftWidth)+px_(s.paddingLeft)];
   // Replaced content is cut to the content box with the corners' inner radii.
   const radii=['TopLeft','TopRight','BottomRight','BottomLeft'].flatMap((k,i)=>{const [a,b=a]=s['border'+k+'Radius'].split(' ');
    const h=[inset[3],inset[1],inset[1],inset[3]][i],v=[inset[0],inset[0],inset[2],inset[2]][i];
    const lh=len(a),lv=len(b);if(!lh||!lv)fail('border-radius '+s['border'+k+'Radius']+' is not supported on an image');
    return [{px:lh.px-h,pct:lh.pct},{px:lv.px-v,pct:lv.pct}]});
   if(radii.some((v,i)=>v.pct&&(inset[0]||inset[1])))fail('a percentage border-radius on an image with a border or padding is not supported');
   return {fit:s.objectFit,x:px,y:py,inset:inset.some(Boolean)?inset:undefined,radii:radii.some(v=>v.px>0||v.pct>0)?radii:undefined};
  })():undefined;
  const track=tracks.get(el);
  const affine=!!(track&&placed)||transforms.has(el)||states.some(({pose:p})=>p.b||p.c||p.tx||p.ty||p.a<0||p.d<0||
   (p.a!==1&&p.px!==.5)||(p.d!==1&&p.py!==.5))||!!track?.frames.some(f=>f.pose.b||f.pose.c);
  if(affine&&(row||clip||el===screen))fail('transform an inner wrapper instead of main, a repeated root or data-clip');
  if(!affine&&track)for(const f of track.frames)delete f.pose;
  // A box that clips its contents to a shape (ViceShape: Mask stencil, soft mask, exact hits).
  const shape=(()=>{
   if(el.hasAttribute('data-composite'))return undefined;
   const exports=!(flat||control||typography||text)&&[...el.children].some(c=>!c.dataset.viceCopy&&getComputedStyle(c).display!=='none');
   // A leaf matters only where it takes clicks (a button, a box that blocks them): clip-path then cuts its hits.
   if(!exports&&(s.clipPath==='none'||!(el.tagName==='BUTTON'||blockers.has(el))))return undefined;
   const sh=shapeOf(el,s,exports);
   if(sh?.error){if(exports)fail(sh.error+': its contents would not be clipped');return undefined}
   if(sh&&!exports)sh.leaf=true;
   return sh||undefined;
  })();
  const children=flat||control||typography||text?[]:Array.from(el.children).filter(c=>!c.dataset.viceCopy&&!layers.includes(c)).map(c=>walk(c,r,list,clip||!!scroller));
  if(layoutRule?.mode==='grid'&&layoutRule.columns&&children.some(c=>c.itemRule?.span>layoutRule.columns))
   fail('grid-column span exceeds explicit column count');
  // CSS order changes the layout order (stable: order, then document order); z-index the painting order. Unity's
  // sibling order paints, itemRule.order restores the layout order.
  const cssOrder=live&&children.some(c=>c.itemRule?.cssOrder);
  if(cssOrder){
   if(flow||repeat)fail('use order inside an individual row instead of reordering a list');
   layoutRule.ordered=true;
   children.forEach((c,i)=>{if(c.itemRule)c.itemRule.order=(c.itemRule.cssOrder||0)*100000+i});
  }
  // Siblings change places only where it shows: the raised part of a box (its positioned layers) over a later box. Otherwise the
  // order stays as before (z-index, then document order), so a box positioned in one profile only keeps its place.
  const keys=new Map(children.map(c=>[c,paintKeys.get(c)??0]));
  const overlap=(a,b)=>{const p=raisedBounds.get(a),q=paintBounds.get(b);return p&&q&&p[0]<q[2]&&q[0]<p[2]&&p[1]<q[3]&&q[1]<p[3]};
  const shows=children.some((a,i)=>children.some((b,j)=>j>i&&keys.get(a)>keys.get(b)&&overlap(a,b)));
  const sorted=[...children].sort(shows?(a,b)=>keys.get(a)-keys.get(b):(a,b)=>a.z-b.z);
  if(sorted.some((c,i)=>c!==children[i])){
   if(flow||repeat)fail('use z-index inside an individual row instead of sorting a list');
   if(live&&!cssOrder){
    layoutRule.ordered=true;
    children.forEach((c,i)=>{if(c.itemRule)c.itemRule.order=i});
   }
   children.splice(0,children.length,...sorted);
  }
  for(const c of children)if(c.itemRule)delete c.itemRule.cssOrder;
  const nextTheme=el.hasAttribute('data-next-theme');
  if(nextTheme&&(!themes.length||el.tagName!=='BUTTON'))fail('data-next-theme requires a button and declared themes');
  if(themes.length&&(paintFrames.length||unfiltered))fail('theme variants do not support animated paint or filter toggles');
  // Keep live label colours separate from baked button artwork. Probe the real
  // subtree so descendant selectors and inherited colour use the Chrome cascade.
  function linkedText(){
   if(!linkedRules || (!control&&!buttons.includes(el)))return;
   const targets=[...el.querySelectorAll('[id]'),...screen.querySelectorAll('label[for]')].filter(t=>
    t.textContent.trim() && (el.contains(t)||t.htmlFor===el.id));
   if(!targets.length)return;
   const colors=targets.map(()=>[]);
   const ancestors=[];
   for(let a=el;a&&a!==screen.parentElement;a=a.parentElement)ancestors.push(a);
   const pressed=el.getAttribute('aria-pressed');
   for(const state of ['normal','hover','active','focus','disabled','latched']){
    el.dataset.viceState=state;
    if(pressed!=null)el.setAttribute('aria-pressed',String(state==='latched'));
    if(state==='focus')for(const a of ancestors)a.dataset.viceWithin='';
    targets.forEach((target,i)=>colors[i].push(color(getComputedStyle(target).color)));
    if(state==='focus')for(const a of ancestors)delete a.dataset.viceWithin;
   }
   delete el.dataset.viceState;
   if(pressed!=null)el.setAttribute('aria-pressed',pressed);
   const linked=targets.map((target,i)=>({id:target.id,colors:colors[i]})).filter(t=>t.colors.some(v=>JSON.stringify(v)!==JSON.stringify(t.colors[0])));
   return linked.length?linked:undefined;
  }
  const node={id,auto:el.hasAttribute('data-vice-auto')||undefined,scroll:scroller||undefined,sticky,background:background||undefined,picture,textShadow,shape,filter:liveFilter||undefined,over:overTile||undefined,
   invisible:el.hasAttribute('data-vice-invisible')||undefined,
   // Group opacity over overlapping parts: Unity draws the group into a texture and fades that (ViceFlatten).
   flatten:+s.opacity<1&&+s.opacity>0&&children.length>0&&(()=>{
    const draws=[el,...el.querySelectorAll('*')].filter(d=>{const c=getComputedStyle(d),q=d.getBoundingClientRect();
     return q.width&&q.height&&c.visibility==='visible'&&(c.backgroundColor.replace(/\s/g,'')!=='rgba(0,0,0,0)'||c.backgroundImage!=='none'||d.matches('img,svg')||[...d.childNodes].some(n=>n.nodeType===3&&n.textContent.trim()))}).map(d=>d.getBoundingClientRect());
    for(let i=0;i<draws.length;i++)for(let j=i+1;j<draws.length;j++){const p=draws[i],q=draws[j];if(p.left<q.right-.5&&q.left<p.right-.5&&p.top<q.bottom-.5&&q.top<p.bottom-.5)return true}
    return false})()||undefined,
   block:blockers.has(el)&&!['BUTTON','INPUT','SELECT','TEXTAREA'].includes(el.tagName)||undefined,inert:s.pointerEvents==='none'&&['BUTTON','INPUT','SELECT','TEXTAREA'].includes(el.tagName)||undefined,
   scrollSize:scroller?[el.scrollWidth,el.scrollHeight]:undefined,
   // An overlay scroll bar for the view: scrollbar-width (none, thin, auto) and scrollbar-color (thumb track).
   scrollbar:scroller&&s.scrollbarWidth!=='none'?(()=>{const c=s.scrollbarColor==='auto'?[]:s.scrollbarColor.match(/rgba?\([^)]*\)|#[0-9a-f]+|[a-z]+/gi)||[];
    const rgba=v=>{const m=(v||'').match(/[\d.]+/g);return m?{r:m[0]/255,g:m[1]/255,b:m[2]/255,a:m[3]===undefined?1:+m[3]}:null};
    return {width:s.scrollbarWidth==='thin'?6:10,thumb:rgba(c[0])||{r:1,g:1,b:1,a:.35},track:rgba(c[1])||{r:0,g:0,b:0,a:0}}})():undefined,nextTheme,z,pin,text,timeline,paused:el.dataset.timeline==='paused',replay,toggle,latched:toggle&&el.getAttribute('aria-pressed')==='true',transitions:transitions.get(el),transitionDelay:delays.get(el)||0,typography,typeStyle,font,textLayout,runs,unfiltered,filterButton:toggles[0]?.id,affine,pose:affine?(transforms.get(el)||identity):undefined,paintFrames,hoverFrames,clip,layoutRule,itemRule,button:buttons.includes(el),image,tile,alpha:+s.opacity,states,duration:durations.get(el)||0,track:tracks.get(el),flow,list,
   repeat,row,field,loc,drag,upper:el.hasAttribute('data-upper'),hidden:el.hasAttribute('data-hidden'),
   gapX:parseFloat(s.columnGap)||0,gapY:parseFloat(s.rowGap)||0,control,disabled:el.matches(':disabled,progress,meter'),
   interaction:el===screen&&(el.hasAttribute('data-interaction')||!!screen.querySelector('input,textarea,select,a[href],summary,[data-open]'))||undefined,
   dialogs:el===screen?[...el.querySelectorAll('dialog,[role=dialog]')].map(d=>d.id):undefined,
   binding:el.matches('label[for]')?el.htmlFor:'',
   spec:control||buttons.includes(el)&&(linkedRules||screen.querySelector('input,textarea,select,a[href],summary,[data-open]'))?{
    id:el.id,kind:control||el.localName,group:el.name||'',required:!!el.required,readOnly:!!el.readOnly,
    minLength:el.minLength,maxLength:el.maxLength,low:el.min||'',high:el.max||'',base:+el.min||(!el.min&&+el.getAttribute('value'))||0,
    step:el.step==='any'?0:+el.step||1,multiple:!!el.multiple,tab:el.tabIndex,order:order.get(el),
    labels:linkedText(),
    panels:el.matches('summary')?[...el.parentElement.children].filter(c=>c!==el).map(c=>c.id):[],
    tabPanel:el.matches('[role=tab]')?el.getAttribute('aria-controls'):'',
    validate:el.hasAttribute('data-validate'),context:el.dataset.context||'',tooltip:el.dataset.tooltip||'',
    link:el.getAttribute('href')||'',open:el.dataset.open||'',close:el.hasAttribute('data-close'),
    optionValues:el.options?[...el.options].map(o=>o.value):[],
    mask:el.options?[...el.options].reduce((m,o,i)=>o.selected?m|(1<<i):m,0):0,
    customAppearance:!!control&&s.appearance==='none',
    accent:s.accentColor==='auto'?color('rgb(255, 63, 168)'):color(s.accentColor),
    caret:control?color(s.caretColor==='auto'?s.color:s.caretColor):undefined,
    inset:control?['Left','Bottom','Right','Top'].map(side=>parseFloat(s['padding'+side])+parseFloat(s['border'+side+'Width'])):undefined,
    thumb:control&&s.getPropertyValue('--vice-thumb').trim()?color(s.getPropertyValue('--vice-thumb').trim()):undefined,
    thumbSize:control?parseFloat(s.getPropertyValue('--vice-thumb-size'))||0:0,
    hint:el.matches('input,textarea')?color(getComputedStyle(el,'::placeholder').color):undefined,
    row:el.options?color(getComputedStyle(el.options[0]).color):undefined,
    rowBg:el.options?color(getComputedStyle(el.options[0]).backgroundColor):undefined,
    skins:control?Array.from({length:20},(_,i)=>{
     const state=['','hover','active','focus','disabled'][i%5];
     el.setAttribute('data-vice-probe','');
     el.setAttribute(i%10>=5?'data-vice-invalid':'data-vice-valid','');
     if(i>=10)el.setAttribute('data-vice-checked','');
     el.setAttribute('data-vice-state',state);
     const skin={bg:color(s.backgroundColor),ink:color(s.color),edge:color(s.borderTopColor),width:parseFloat(s.borderTopWidth)};
     for(const key of ['state','probe','invalid','valid','checked'])el.removeAttribute('data-vice-'+key);
     return skin;
    }):undefined
   }:undefined,
   value:el.value==null?'':String(el.value),checked:!!el.checked,placeholder:el.placeholder||'',min:+el.min||0,max:el.max?+el.max:100,step:el.step==='any'?0:+el.step||1,
   options:el.options?Array.from(el.options,o=>o.text):[],index:el.selectedIndex||0,
   x:r.left-parent.left,y:r.top-parent.top,w:r.width,h:r.height,bg:color(s.backgroundColor),ink:color(s.color),size:parseFloat(s.fontSize),
   family:font?font.families[0]:s.fontFamily.split(',')[0].replace(/["']/g,''),spacing:parseFloat(s.letterSpacing)||0,wrap:s.whiteSpace!='nowrap'&&s.whiteSpace!=='pre',bold:+s.fontWeight>=600,align:typeStyle?typeStyle.align:s.textAlign,
   children};
  paintKeys.set(node,context?ownPaint:Math.max(ownPaint,...children.map(c=>paintKeys.get(c)??0)));
  const box=[r.left,r.top,r.right,r.bottom];
  for(const c of children){const q=paintBounds.get(c);if(q)box.splice(0,4,Math.min(box[0],q[0]),Math.min(box[1],q[1]),Math.max(box[2],q[2]),Math.max(box[3],q[3]))}
  paintBounds.set(node,box);
  // The part of the subtree that paints in a higher layer: the whole box when it is positioned itself, otherwise
  // its positioned descendants outside nested stacking contexts.
  // A sticky box may be anywhere in its containing block while the view scrolls.
  let raised=ownPaint>0?(sticky?(()=>{const q=stickyLimit.getBoundingClientRect();return [Math.min(box[0],q.left),Math.min(box[1],q.top),Math.max(box[2],q.right),Math.max(box[3],q.bottom)]})():box):null;
  if(!raised&&!context)for(const c of children){const q=raisedBounds.get(c);if(q)raised=raised?[Math.min(raised[0],q[0]),Math.min(raised[1],q[1]),Math.max(raised[2],q[2]),Math.max(raised[3],q[3])]:q}
  if(raised)raisedBounds.set(node,raised);
  return node;
 }
 if(adaptive&&(Math.abs(bounds.left)>.5||Math.abs(bounds.top)>.5||Math.abs(bounds.width-innerWidth)>.5||Math.abs(bounds.height-innerHeight)>.5)){
  // Say what keeps main from the window edges: only main is exported, so a body margin or a short main would
  // leave a part of the window that nothing in Unity covers.
  const b=getComputedStyle(document.body),h=getComputedStyle(document.documentElement);
  const why=[];
  for(const [box,cs,name] of [[document.documentElement,h,'html'],[document.body,b,'body']])
   for(const k of ['margin','padding'])if(['Top','Right','Bottom','Left'].some(side=>parseFloat(cs[k+side])))why.push(name+' has '+k+' '+cs[k]);
  const ms=getComputedStyle(screen);
  if(bounds.height<innerHeight-.5)why.push('main is '+Math.round(bounds.height)+' px tall in a '+innerHeight+' px window (add min-height:100vh)');
  if(bounds.height>innerHeight+.5)why.push('main is '+Math.round(bounds.height)+' px tall in a '+innerHeight+' px window'+(ms.boxSizing==='content-box'&&(parseFloat(ms.paddingTop)||parseFloat(ms.paddingBottom)||parseFloat(ms.borderTopWidth))?
   ' (padding and border add to min-height:100vh in content-box; use box-sizing:border-box)':' (its content is taller than the window: let an inner part scroll)'));
  if(Math.abs(bounds.width-innerWidth)>.5&&!why.length)why.push('main is '+Math.round(bounds.width)+' px wide in a '+innerWidth+' px window');
  throw Error(screen.id+': in data-fit="adaptive"'+(screen.hasAttribute('data-vice-fit')?' (chosen because main follows the window)':'')+' main must fill the viewport, for example width:100vw;height:100vh'+(why.length?': '+why.join('; '):''));
 }
 const layout=walk(screen,bounds);
 // Fonts per language: rules such as :lang(ru) may pick other faces. Only the font chain,
 // letter-spacing and line-height are recorded; the text itself comes from localization.
 const langs=(screen.dataset.langs||'').split(/\s+/).filter(Boolean);
 if(langs.length&&!paint){
  const byId=new Map();
  (function index(n){byId.set(n.id,n);for(const c of n.children||[])index(c)})(layout);
  const html=document.documentElement,own=html.lang;
  for(const lang of langs){
   html.lang=lang;
   for(const t of texts){
    const cs=getComputedStyle(t.el),f=viceText.fontOf(cs);
    const node=byId.get(t.el.id);
    const v={lang,font:f,spacing:parseFloat(cs.letterSpacing)||0,line:parseFloat(cs.lineHeight)||0,size:parseFloat(cs.fontSize)};
    (node.langs||(node.langs=[])).push(v);
   }
  }
  html.lang=own;
  for(const n of byId.values())if(n.langs&&n.langs.every(v=>JSON.stringify(v.font)===JSON.stringify(n.font)&&v.spacing===n.spacing&&v.size===n.size&&(v.line||0)===(n.typeStyle?.line||0)))delete n.langs;
 }
 // Tiles whose box sits under an ancestor that would cut or move its painting (see the paint loop). Such a tile is
 // painted in a later pass, one per level of painted boxes above it, so a painted ancestor keeps its own clip-path
 // while its painted descendants are drawn with it lifted.
 const jobEls=new Set(jobs.map(j=>j.el));
 for(const {el,tile:t} of jobs)for(let a=el.parentElement;a&&a!==document.body;a=a.parentElement){
  const as=getComputedStyle(a);
  if(as.clipPath!=='none'||as.maskImage!=='none'||as.filter!=='none'||+as.opacity<1||as.transform!=='none'||as.perspective!=='none'||/paint|layout|strict|content/.test(as.contain)||as.backdropFilter!=='none'){
   let level=1;for(let b=el.parentElement;b&&b!==document.body;b=b.parentElement)if(jobEls.has(b))level++;
   t.deep=Math.max(t.deep||0,level);break;
  }
 }
 layout.languages=langs;
 layout.textIssues=textIssues;
 layout.widths=adaptive?[]:[1920,...(screen.dataset.widths||'').split(/\s+/).filter(Boolean).map(Number)];
 if(layout.widths.some(w=>!Number.isInteger(w)||w<640||w>4096)||layout.widths.length>6)throw Error('Invalid data-widths');
 layout.themes=themes;
 layout.meta={fit,match:screen.getAttribute('data-match'),matchMode:screen.getAttribute('data-match-mode'),legacy:!!screen.dataset.widths,reference:screen.dataset.reference||'',minScale:screen.dataset.minScale||'',
  maxScale:screen.dataset.maxScale||'',range:screen.dataset.range||'',safeArea:screen.hasAttribute('data-safe-area'),media,viewport};
 const packed=adaptive?{w:0,h:0}:pack()||{w:0,h:0,overflow:true};
 layout.atlasWidth=packed.w;layout.atlasHeight=packed.h;layout.tiles=tiles.size;
 if(packed.overflow)layout.atlasOverflow=true;
 if(paint){
  // Keep selector ancestry and inherited variables. Hidden ancestors still lay out.
  const style=document.createElement('style');
  style.textContent='* , *::before, *::after {visibility:hidden!important;animation:none!important;transition:none!important} html,body{background:none!important;overflow:hidden!important} [data-paint], [data-paint]::before,[data-paint]::after,[data-paint][data-static] *,[data-paint][data-static] *::before,[data-paint][data-static] *::after{visibility:visible!important}';
  // The box's own text is drawn live, so a painted box hides it; the text of its ::before and ::after is decoration.
  style.textContent+=' [data-paint]::before,[data-paint]::after{-webkit-text-fill-color:currentcolor!important}';
  style.textContent+=' [data-paint][data-composite] :is([data-layer],[data-layer] *),[data-paint][data-composite] :is([data-layer],[data-layer] *)::before,[data-paint][data-composite] :is([data-layer],[data-layer] *)::after{visibility:visible!important}';
  style.textContent+=' [data-vice-off] :is([data-layer],[data-layer] *),[data-vice-off] :is([data-layer],[data-layer] *)::before,[data-vice-off] :is([data-layer],[data-layer] *)::after{filter:none!important;backdrop-filter:none!important;mix-blend-mode:normal!important;background-blend-mode:normal!important}';
  document.head.append(style);
  // Jobs under an ancestor that clips, masks, filters, fades or transforms its descendants (clip-path, mask, filter,
  // opacity, transform, contain) are painted in a second pass with those ancestors made plain; the first pass leaves them.
  const deep=plan?.pass||0;
  if(deep)for(const {el,tile:t} of jobs)if(plan.owned.includes(t.key)&&(t.deep||0)===deep)for(let a=el.parentElement;a&&a!==document.body;a=a.parentElement)a.setAttribute('data-vice-unclip','');
  if(deep){const st=document.createElement('style');st.textContent='[data-vice-unclip]{clip-path:none!important;mask:none!important;-webkit-mask:none!important;filter:none!important;opacity:1!important;transform:none!important;contain:none!important;perspective:none!important;backdrop-filter:none!important}';document.head.append(st)}
  for(let {el,tile:t,r,flat} of jobs){
   if(plan){
    if(!plan.owned.includes(t.key))continue;
    if((t.deep||0)!==deep)continue;
    [t.x,t.y]=plan.positions[t.key];
   }
   el.setAttribute('data-paint','');
   if(plan?.sizes?.[t.key])r={width:plan.sizes[t.key][0],height:plan.sizes[t.key][1]};
   const [padTop,,,padLeft]=t.pads||[t.pad,t.pad,t.pad,t.pad];
   el.style.cssText+=';position:fixed!important;inset:auto!important;margin:0!important;box-sizing:border-box!important;opacity:1!important;left:'+(t.x+padLeft-(chunk?.x||0))+'px!important;top:'+(t.y+padTop-(chunk?.y||0))+'px!important;width:'+r.width+'px!important;height:'+r.height+'px!important;';
   // Padding and minimum sizes can push the far borders outside a nine-slice tile.
   if(t.slice||t.border&&(!t.verify||t.verify.plain))el.style.cssText+=';padding:0!important;min-width:0!important;min-height:0!important;max-width:none!important;max-height:none!important';
   if(!flat&&!el.hasAttribute('data-composite'))el.style.webkitTextFillColor='transparent';
  }
 }
 layout.textIssues=(layout.textIssues||[]).concat([...passes].map(([el,control])=>({code:'VUI069',id:el.id,property:'pointer-events',
  message:'This box draws nothing but lies over '+control+' and takes its clicks in Chrome; Unity lets them through to the control. Give it pointer-events:none so the page behaves the same in the browser'})));
 return layout;
}
const json=process.argv.includes('--json')&&(mode==='validate'||mode==='build');
const report={screen:name,source,ok:false,profiles:[],issues:[]};
let current={}, original='', browser;
function sourceLine(id){
 if(!id)return null;
 const matches=[...original.matchAll(/\sid\s*=\s*["']([^"']+)["']/gi)].filter(m=>m[1]===id);
 return matches.length===1?original.slice(0,matches[0].index+1).split('\n').length:null;
}
function warn(code,id,property,message,extra={}){
 const line=sourceLine(id);
 report.issues.push({...current,code,severity:'warning',id,property,message,line,...extra});
 if(!json)console.error(source+(line?':'+line:'')+' '+code+' '+(id||'')+' '+property+' '+message);
}
const size=(text,what)=>{
 const m=/^\s*(\d+(?:\.\d+)?)\s*x\s*(\d+(?:\.\d+)?)\s*$/.exec(text);
 if(!m)throw Error('main: '+what+' expects WIDTHxHEIGHT, got "'+text+'"');
 return [+m[1],+m[2]];
};
const number=(text,fallback,lo,hi,what)=>{
 if(text==='')return fallback;
 const v=Number(text);
 if(!Number.isFinite(v)||v<lo||v>hi)throw Error('main: '+what+' must be between '+lo+' and '+hi);
 return v;
};
try{
 let variant='',outputName=name,freeze=null;
 original=fs.readFileSync(mode==='validate'&&process.argv.includes('--stdin')?0:source,'utf8');
 if(!original.includes('</body>'))throw Error('Expected closing </body> for compiler injection');
 const html=original.replace('<link rel="stylesheet" href="library.css">',()=>'<style>'+fs.readFileSync(path.join(path.dirname(source),'library.css'),'utf8')+'</style>').replace('<head>', '<head><base href="'+pathToFileURL(path.resolve(source)).href+'">');
 const temp=path.join(tmp,'index.html');
 browser=await launch(browserPath);
 report.browser=browser.version;
 let paintChunk=null,paintPlan=null,containerCss='';
 // Boxes whose gradients ViceBackground paints in Unity (chosen by a first build, see the end).
 const liveIds=JSON.parse(process.env.VICEUI_LIVE_BACKGROUNDS||'[]');
 // Boxes whose size changes at runtime (between or inside profiles, live layout items) and tiles that could not be sliced.
 const resized=new Set(),stretchFails=[];
 // Opens the page at an exact CSS viewport. Layout runs return the serialized DOM.
 async function run(kind,w,h){
  const shot=kind!=='layout';
  const mid=kind==='browser-mid';
  const snapshot=name==='Motion'?`<script>window.addEventListener("load",()=>{
   for(const a of document.querySelector("main").getAnimations({subtree:true})){
    if(a instanceof CSSAnimation){a.pause();a.currentTime=${mid?1100:2000}}
   }
  })</script>`:['Effects','Transforms'].includes(name)?`<script>window.addEventListener("load",()=>{
   const root=document.querySelector("main");
   if(${mid}){const b=root.querySelector("#launch");b.getBoundingClientRect();b.focus()}
   for(const a of root.getAnimations({subtree:true})){
    a.pause();a.currentTime=a.effect.getTiming().duration*(${name==='Transforms'&&mid} && a instanceof CSSTransition ? 1 : ${mid?.5:0});
   }
  })</script>`:'';
  const inject=kind==='browser-narrow'?'<style>#board{width:940px!important}</style>':kind==='browser-off'?'<script>for(const panel of document.querySelectorAll("[data-composite]"))panel.setAttribute("data-vice-off","")</script>':kind==='browser'||mid?snapshot:'<script>window.addEventListener("load",async()=>{const viceText=('+pageText.toString()+')();const fontErrors=await viceText.load();let issues=[],generated=[],recognized=null;try{('+autoMarkers.toString()+')();generated=('+autoIds.toString()+')();recognized=('+autoBehaviour.toString()+')();recognized.lists={markers:[...document.querySelectorAll("[data-vice-marker]")].map(m=>({id:m.parentElement.id,text:m.textContent})),unsupported:[...document.querySelectorAll("[data-vice-nomarker]")].map(li=>({id:li.id,style:li.getAttribute("data-vice-nomarker")}))};if(!'+shot+')issues=('+audit.toString()+')();'+packTiles.toString()+';await ('+borderImages.toString()+')();const layout=('+extract.toString()+')('+shot+','+JSON.stringify(freeze)+','+JSON.stringify(paintChunk)+','+JSON.stringify(paintPlan)+','+JSON.stringify(liveIds)+');layout.fontErrors=fontErrors;if(!'+shot+')document.body.textContent="VICE_START"+encodeURIComponent(JSON.stringify({layout,issues,generated,recognized,theme:document.querySelector("main")?.dataset.theme}))+"VICE_END"}catch(e){document.body.textContent="VICE_START"+encodeURIComponent(JSON.stringify({error:e.message,issues}))+"VICE_END"}})</script>';
  const switchTheme=variant?'<script>document.querySelector("main").dataset.theme="'+variant+'"</script>':'';
  const kickFonts='<script>for(const f of document.fonts)f.load().catch(()=>0)</script>';
  fs.writeFileSync(temp,html.replace('</body>',switchTheme+kickFonts+containerCss+inject+'</body>'));
  const page=await browser.open(pathToFileURL(temp).href,{width:w,height:h});
  try{
   if(!shot)return await page.evaluate('document.documentElement.outerHTML');
   // Every declared face starts loading with the page (see kickFonts) inside the virtual time
   // budget; a frame is never taken while one is still loading.
   if(await page.evaluate('document.fonts.status',false)!=='loaded')throw Error('Fonts are still loading after the virtual time budget');
   // Without rendered frames a running animation has no start time yet. Place it where it
   // would be had it started at navigation, as --virtual-time-budget did, and hold it there.
   await page.evaluate('for(const a of document.getAnimations()){if(a.playState==="running")a.currentTime=Math.max(a.currentTime||0,performance.now());const t=a.currentTime;a.pause();a.currentTime=t}',false);
   const bytes=await page.screenshot();
   const [pw,ph]=pngSize(bytes);
   if(pw!==w||ph!==h)throw Error('Unexpected screenshot dimensions '+pw+'x'+ph+', expected '+w+'x'+h);
   return bytes;
  }finally{await page.close()}
 }
 async function save(kind,w,h){fs.writeFileSync(out+'/'+outputName+'-'+kind+'.png',await run(kind,w,h))}
 // Paints the atlas. Fixed screens use an atlas-sized page. Adaptive screens keep the
 // reference viewport so vw, vh and percentages do not change, and paint the atlas in chunks.
 function collectTiles(node,out=[]){
  if(node.profileHidden){for(const c of node.children)collectTiles(c,out);return out}
  for(const t of [node.tile,node.over,node.unfiltered,...(node.states||[]).map(s=>s.tile),...(node.paintFrames||[]),...(node.hoverFrames||[])])
   if(t)out.push(t);
  for(const c of node.children)collectTiles(c,out);
  return out;
 }
 // Adaptive screens share one atlas across profiles. A tile belongs to the first profile that
 // uses it; that profile paints it with its own @media results and viewport.
 function planAtlas(layouts){
  const byKey=new Map(),all=layouts.map(l=>collectTiles(l));
  all.forEach((list,p)=>{for(const t of list)if(!byKey.has(t.key))byKey.set(t.key,{w:t.w,h:t.h,key:t.key,owner:p,deep:t.deep||0})});
  const sorted=[...byKey.values()].sort((a,b)=>b.h-a.h||b.w-a.w);
  const huge=sorted.filter(t=>t.w+4>2048||t.h+4>2048);
  if(huge.length)throw Error('decoration larger than the 2048 atlas: '+huge.map(t=>t.key.split(':')[0]+' '+t.w+'x'+t.h+' (profile '+t.owner+')').join(', ')+'. Nine-slice it with border-image, make it a plain gradient, or split it');
  const best=sorted.length?packTiles(sorted):{w:0,h:0,positions:[]};
  if(!best){
   const area=sorted.reduce((a,t)=>a+t.w*t.h,0);
   const top=sorted.slice().sort((a,b)=>b.w*b.h-a.w*a.h).slice(0,8).map(t=>t.key.split(':')[0]+' '+t.w+'x'+t.h+' (profile '+t.owner+')');
   throw Error('atlas exceeds 2048 ('+sorted.length+' tiles, '+Math.round(area/2048/2048*100)+'% of 2048x2048). Largest: '+top.join(', ')+'. Reduce data-fx samples or decoration sizes, or nine-slice large frames');
  }
  const positions={};
  sorted.forEach((t,i)=>{positions[t.key]=best.positions[i]});
  for(const list of all)for(const t of list)[t.x,t.y]=positions[t.key];
  Object.assign(layouts[0],{atlasWidth:best.w,atlasHeight:best.h,tiles:sorted.length});
  return {width:best.w,height:best.h,positions,tiles:sorted};
 }
 async function paint(layout,adaptive,plan,freezes,viewports){
  if(!adaptive)return save('atlas',layout.atlasWidth,layout.atlasHeight);
  const {decode,encode,blank,blit}=await import('./png.mjs');
  const atlas=blank(plan.width,plan.height);
  const saved=freeze;
  for(const p of viewports.keys()){
   const owned=plan.tiles.filter(t=>t.owner===p);
   if(!owned.length)continue;
   const [vw,vh]=viewports[p];
   freeze=freezes[p];
   for(const pass of [...new Set(owned.map(t=>t.deep||0))].sort((a,b)=>a-b)){
   const mine=owned.filter(t=>(t.deep||0)===pass);
   if(!mine.length)continue;
   paintPlan={positions:plan.positions,owned:mine.map(t=>t.key),pass};
   for(let y=0;y<atlas.height;y+=vh)for(let x=0;x<atlas.width;x+=vw){
    const inside=mine.filter(t=>{const [tx,ty]=plan.positions[t.key];return tx<x+vw&&tx+t.w>x&&ty<y+vh&&ty+t.h>y});
    if(!inside.length)continue;
    paintChunk={x,y};
    const part=decode(await run('atlas',vw,vh));
    for(const t of inside){
     const [tx,ty]=plan.positions[t.key];
     const x0=Math.max(tx,x),y0=Math.max(ty,y),x1=Math.min(tx+t.w,x+vw),y1=Math.min(ty+t.h,y+vh);
     blit(atlas,part,x0-x,y0-y,x1-x0,y1-y0,x0,y0);
    }
   }
   }
  }
  freeze=saved;paintChunk=null;paintPlan=null;
  fs.writeFileSync(out+'/'+outputName+'-atlas.png',encode(atlas));
 }
 // Nine-slice proof for adaptive screens. Every sliced tile is painted once more by Chrome at a larger size (2× the
 // width, 1.5× the height) and, for tiles cut to their corners, at the reference size. The painting is compared with
 // the tile stretched as ViceSlicedImage stretches it (bilinear in the middles). A tile that keeps its full size and
 // fails the check loses its slicing and is reported (VUI071): it stretches as a whole when the box changes size.
 function sliceSample(atlas,t,W,H){
  const [bt,br,bb,bl]=t.border,img=new Float64Array(W*H*4);
  const map=(c,dst,src,a,b)=>!a&&!b?c*src/dst:c<a?c:c>dst-b?src-(dst-c):a+(c-a)*(src-a-b)/(dst-a-b);
  const at=(x,y,k)=>{x=Math.min(t.w-1,Math.max(0,x));y=Math.min(t.h-1,Math.max(0,y));const o=((t.y+y)*atlas.width+t.x+x)*4;return atlas.data[o+k]*(k===3?1:atlas.data[o+3]/255)};
  for(let y=0;y<H;y++){
   const v=map(y+.5,H,t.h,bt,bb)-.5,y0=Math.floor(v),fy=v-y0;
   for(let x=0;x<W;x++){
    const u=map(x+.5,W,t.w,bl,br)-.5,x0=Math.floor(u),fx=u-x0;
    for(let k=0;k<4;k++)img[(y*W+x)*4+k]=(at(x0,y0,k)*(1-fx)+at(x0+1,y0,k)*fx)*(1-fy)+(at(x0,y0+1,k)*(1-fx)+at(x0+1,y0+1,k)*fx)*fy;
   }
  }
  return img;
 }
 async function verifySlices(layouts,plan,freezes,viewports,checks){
  const {decode,blank,blit}=await import('./png.mjs');
  const groups=new Map();
  layouts.forEach(l=>{for(const t of collectTiles(l))if(t.verify){if(!groups.has(t.key))groups.set(t.key,[]);groups.get(t.key).push(t)}});
  if(!groups.size)return;
  const atlas=decode(fs.readFileSync(out+'/'+outputName+'-atlas.png'));
  const owner=new Map(plan.tiles.map(t=>[t.key,t.owner]));
  const verdict=new Map();
  for(const [kind,fx,fy] of [['reference',1,1],['larger',2,1.5]]){
   let items=[...groups.values()].map(g=>g[0]).filter(t=>t.border&&(kind!=='reference'||t.verify.plain)).map(t=>{
    const p=t.pads||[t.pad,t.pad,t.pad,t.pad];
    const bw=Math.min(Math.round(t.verify.box[0]*fx),2040-p[1]-p[3]),bh=Math.min(Math.round(t.verify.box[1]*fy),2040-p[0]-p[2]);
    return {key:t.key,t,owner:owner.get(t.key)||0,bw,bh,w:bw+p[1]+p[3],h:bh+p[0]+p[2]};
   });
   // Pack in batches that fit one 2048 sheet.
   while(items.length){
    let batch=items.slice().sort((a,b)=>b.h-a.h||b.w-a.w),packed;
    while(!(packed=packTiles(batch)))batch=batch.slice(0,Math.max(1,Math.floor(batch.length/2)));
    items=items.filter(i=>!batch.includes(i));
    const sheet=blank(packed.w,packed.h),positions={};
    batch.forEach((it,i)=>{positions[it.key]=packed.positions[i]});
    const saved=freeze;
    for(const [p,pass] of [...new Set(batch.map(i=>i.owner+':'+(i.t.deep||0)))].map(k=>k.split(':').map(Number))){
     const mine=batch.filter(i=>i.owner===p&&(i.t.deep||0)===pass),[vw,vh]=viewports[p];
     freeze=freezes[p];
     paintPlan={positions,owned:mine.map(i=>i.key),sizes:Object.fromEntries(mine.map(i=>[i.key,[i.bw,i.bh]])),pass};
     for(let y=0;y<sheet.height;y+=vh)for(let x=0;x<sheet.width;x+=vw){
      if(!mine.some(i=>{const [tx,ty]=positions[i.key];return tx<x+vw&&tx+i.w>x&&ty<y+vh&&ty+i.h>y}))continue;
      paintChunk={x,y};
      const part=decode(await run('atlas',vw,vh));
      for(const i of mine){
       const [tx,ty]=positions[i.key];
       const x0=Math.max(tx,x),y0=Math.max(ty,y),x1=Math.min(tx+i.w,x+vw),y1=Math.min(ty+i.h,y+vh);
       if(x1>x0&&y1>y0)blit(sheet,part,x0-x,y0-y,x1-x0,y1-y0,x0,y0);
      }
     }
    }
    freeze=saved;paintChunk=null;paintPlan=null;
    for(const it of batch){
     const [x,y]=positions[it.key],got=sliceSample(atlas,it.t,it.w,it.h);
     let worst=0,over=0,strong=0,total=0;
     for(let j=0;j<it.h;j++)for(let i=0;i<it.w;i++){
      const o=((y+j)*sheet.width+x+i)*4,a=sheet.data[o+3],g=(j*it.w+i)*4;
      let d=Math.abs(a-got[g+3]);
      for(let k=0;k<3;k++)d=Math.max(d,Math.abs(sheet.data[o+k]*a/255-got[g+k]));
      worst=Math.max(worst,d);total+=d;if(d>24)over++;if(d>96)strong++;
     }
     if(process.env.VICE_SLICE_DEBUG){const {encode}=await import('./png.mjs');const a=blank(it.w,it.h),b=blank(it.w,it.h);blit(a,sheet,x,y,it.w,it.h,0,0);for(let k=0;k<got.length;k++)b.data[k]=k%4===3?got[k]:Math.round(got[k]*255/Math.max(1,got[k-k%4+3]));const tag=it.t.verify.of[0]+'-'+kind;fs.writeFileSync(process.env.VICE_SLICE_DEBUG+'/'+tag+'-chrome.png',encode(a));fs.writeFileSync(process.env.VICE_SLICE_DEBUG+'/'+tag+'-slice.png',encode(b))}
     // Skia antialiases a large curve a little differently from a small one: a few edge pixels may differ.
     // A smooth gradient that stretches wrongly differs a little everywhere: the mean difference catches it.
     const mean=total/(it.w*it.h),share=over/(it.w*it.h),ok=share<=.002&&strong/(it.w*it.h)<=.0005&&mean<=1;
     const prev=verdict.get(it.key);
     if(!prev||prev.ok&&!ok||!ok===!prev.ok&&worst>prev.worst)verdict.set(it.key,{ok,worst:Math.round(worst),mean:+mean.toFixed(2),share,size:[it.bw,it.bh],kind});
    }
   }
  }
  const failedGroups=new Set();
  for(const [key,v] of verdict){
   const list=groups.get(key),t=list[0];
   checks.push({ids:t.verify.of,plain:t.verify.plain,box:t.verify.box,...v,share:+v.share.toFixed(4)});
   if(v.ok)continue;
   const what=t.verify.plain?'its corners cut to a nine-slice':'the tile stretched';
   if(!t.verify.plain)for(const x of list)delete x.border;
   if(!t.verify.plain&&t.verify.group)failedGroups.add(t.verify.group);
   if(!t.verify.plain){stretchFails.push({ids:t.verify.of,box:t.verify.box,v,live:!!t.verify.live});continue}
   for(const id of t.verify.of)warn('VUI071',id,'size','Decoration is baked at '+t.verify.box.join('x')+'; at '+v.size.join('x')+' '+what+' differs from Chrome ('+
    (v.share*100).toFixed(2)+'% of pixels, up to '+v.worst+'/255). '+(t.verify.plain?'Report this box: a plain box should slice exactly':
    'It stretches as a whole when the box changes size at runtime: corners, patterns and angled or radial gradients distort'));
  }
  // The states of one button share one graphic: when one state cannot be sliced, none is.
  for(const g of groups.values())if(failedGroups.has(g[0].verify.group))for(const x of g)delete x.border;
 }
 const stripVerify=layouts=>layouts.forEach(l=>{for(const t of collectTiles(l))delete t.verify});
 async function read([width,height],extra={}){
  current={width,height,theme:variant||null};
  const dom=await run('layout',width,height);
  const data=dom.match(/VICE_START(%7B[^<]+?)VICE_END/);
  if(!data)throw Error('No layout returned from browser');
  const {layout,error,issues,generated,recognized,theme}=JSON.parse(decodeURIComponent(data[1]));
  if(generated&&!report.generated)report.generated=generated;
  if(recognized&&!report.recognized){
   report.recognized=recognized;
   for(const r of recognized.static)warn('VUI061',r.id,'layout','Stays where Chrome put it: its items are not laid out again in Unity ('+r.why+'). Text or size changes at runtime will not move them');
   for(const id of recognized.autoTables||[])warn('VUI067',id,'table-layout','Column widths stay as Chrome measured them for the exported texts; with table-layout:auto Chrome would widen a column for a longer text or another language, Unity wraps it inside the old width. Give the table table-layout:fixed (and column widths) for an exact match');
   for(const u of recognized.unclipped||[])warn('VUI064',u.id,'overflow','Content beyond this box is drawn in Unity: '+u.why);
   for(const u of recognized.lists?.unsupported||[])warn('VUI062',u.id,'list-style-type',u.style==='bound'?
    'The item is bound to game data (data-field or data-loc), so its outside marker is not added; Unity shows no marker. Put the bound text in a span inside the item':
    u.style==='decorated'?'An outside marker beside a box with a background, border, shadow or outline is not added; Unity shows no marker. Use list-style-position:inside or your own ::before':
    'The marker style '+u.style+' is not written as text; Unity shows no marker. Use disc, circle, square, decimal, decimal-leading-zero, alpha, roman or a string, or list-style:none with your own ::before');
  }
  current.theme=theme||variant||null;
  for(const item of issues){
   if(item.source?.startsWith('file:'))item.source=fileURLToPath(item.source);
   const line=item.line??(item.raw?(original.split(item.raw).length===2?original.slice(0,original.indexOf(item.raw)).split('\n').length:null):sourceLine(item.id));
   delete item.raw;
   if(extra.containerState&&item.severity!=='error')continue;
   report.issues.push({...current,...item,line});
   if(!json)console.error((item.source||source)+(line?':'+line:'')+' '+width+'x'+height+' '+item.code+' '+(item.id||item.tag)+' '+item.property+' '+item.message);
  }
  if(issues.some(i=>i.severity==='error'))throw Error('DOM validation failed');
  if(error)throw Error(error);
  for(const f of layout.fontErrors||[])
   if(!report.issues.some(i=>i.code==='VUI040'&&i.property===f.family+' '+f.weight+' '+f.style))
    report.issues.push({...current,code:'VUI040',severity:'error',id:null,property:f.family+' '+f.weight+' '+f.style,message:'@font-face failed to load: '+(f.src?decodeURIComponent(new URL(f.src).pathname):'no usable src')});
  if(layout.fontErrors?.length)throw Error('@font-face failed to load: '+layout.fontErrors.map(f=>f.family+' '+f.weight+' '+f.style).join(', '));
  delete layout.fontErrors;
  for(const t of extra.containerState?[]:layout.textIssues||[])
   if(!report.issues.some(i=>i.code===t.code&&i.id===t.id&&i.property===t.property))warn(t.code,t.id,t.property,t.message);
  delete layout.textIssues;
  const v=layout.meta.viewport;
  if(v.width!==width||v.height!==height)throw Error('Chrome laid out '+v.width+'x'+v.height+' instead of '+width+'x'+height);
  if(!extra.containerState)report.profiles.push({...current,...extra,inner:[v.width,v.height],tiles:layout.tiles,atlas:[layout.atlasWidth,layout.atlasHeight]});
  return layout;
 }

 // Paddings, gaps and margins of live layouts that follow the window or the parent (vw, vh, %, calc(), min(),
 // max(), clamp(), var(), em) are carried as expressions: the authored value is read with Chrome's own cascade
 // (CSS.getMatchedStylesForNode on a page prepared like the layout pages), normalized by cssmath.mjs, checked
 // against the computed value of this profile and stored in layoutRule.exprs / itemRule.exprs. A value that does
 // not reproduce Chrome is left as the profile's number (VUI065 reports it if it drifts).
 async function carryExpressions(tree,[width,height]){
  const targets=[];
  (function collect(n,parent){
   if(n.profileHidden)return;
   if(n.layoutRule)targets.push({node:n,kind:'container'});
   if(n.itemRule&&parent?.layoutRule&&!n.pin)targets.push({node:n,kind:'item',block:!!parent.layoutRule.block,first:parent.children.filter(c=>c.itemRule&&!c.pin)[0]===n,last:parent.children.filter(c=>c.itemRule&&!c.pin).at(-1)===n});
   for(const c of n.children||[])collect(c,n);
  })(tree,null);
  if(!targets.length)return;
  const prepass='<script>window.addEventListener("load",()=>{('+autoMarkers+')();('+autoIds+')();('+autoBehaviour+')();window.viceReady=1})</script>';
  const switchTheme=variant?'<script>document.querySelector("main").dataset.theme="'+variant+'"</script>':'';
  fs.writeFileSync(temp,html.replace('</body>',switchTheme+prepass+'</body>'));
  const page=await browser.open(pathToFileURL(temp).href,{width,height});
  try{
   if(!await page.evaluate('!!window.viceReady',false))throw Error('cascade page not prepared');
   await page.send('DOM.enable');await page.send('CSS.enable');
   const {root}=await page.send('DOM.getDocument',{depth:-1});
   const PROPS={container:['padding-left','padding-right','padding-top','padding-bottom','column-gap','row-gap'],item:['margin-left','margin-right','margin-top','margin-bottom','width','height','min-width','max-width','min-height','max-height']};
   for(const t of targets){
    const id=t.node.id;
    const {nodeId}=await page.send('DOM.querySelector',{nodeId:root.nodeId,selector:'[id="'+id.replace(/"/g,'\\"')+'"]'});
    if(!nodeId)continue;
    const m=await page.send('CSS.getMatchedStylesForNode',{nodeId});
    const sources=[...(m.matchedCSSRules||[]).map(r=>r.rule.style),...(m.inlineStyle?[m.inlineStyle]:[])];
    const authored=prop=>{
     let normal=null,important=null;
     for(const style of sources)for(const d of style.cssProperties||[]){
      if(d.name!==prop||d.disabled||d.parsedOk===false||d.value==='')continue;
      if(d.important)important=d.value;else normal=d.value;
     }
     return important??normal;
    };
    const props=PROPS[t.kind];
    const values=props.map(authored);
    if(!values.some(v=>v&&/(vw|vh|vmin|vmax|%|calc\(|min\(|max\(|clamp\(|var\(|em\b)/i.test(v)))continue;
    const ctx=await page.evaluate('(()=>{const el=document.getElementById('+JSON.stringify(id)+'),s=getComputedStyle(el),p=el.parentElement,ps=getComputedStyle(p);'+
     'const px=v=>parseFloat(v)||0,r=el.getBoundingClientRect(),pr=p.getBoundingClientRect();'+
     'const vars={};for(const name of '+JSON.stringify([...new Set(values.join(' ').match(/--[\w-]+/g)||[])])+')vars[name]=s.getPropertyValue(name);'+
     'return {em:px(s.fontSize),rem:px(getComputedStyle(document.documentElement).fontSize),vars,'+
     'computed:'+JSON.stringify(props)+'.map(k=>px(s.getPropertyValue(k))),border:["Left","Right","Top","Bottom"].map(k=>px(s["border"+k+"Width"])),'+
     'parent:el===document.querySelector("main")?innerWidth:pr.width-px(ps.paddingLeft)-px(ps.paddingRight)-px(ps.borderLeftWidth)-px(ps.borderRightWidth),'+
     'content:[r.width-px(s.paddingLeft)-px(s.paddingRight)-px(s.borderLeftWidth)-px(s.borderRightWidth),r.height-px(s.paddingTop)-px(s.paddingBottom)-px(s.borderTopWidth)-px(s.borderBottomWidth)],'+
     'parentHeight:pr.height-px(ps.paddingTop)-px(ps.paddingBottom)-px(ps.borderTopWidth)-px(ps.borderBottomWidth),'+
     'extra:s.boxSizing==="content-box"?[px(s.paddingLeft)+px(s.paddingRight)+px(s.borderLeftWidth)+px(s.borderRightWidth),px(s.paddingTop)+px(s.paddingBottom)+px(s.borderTopWidth)+px(s.borderBottomWidth)]:[0,0]}})()');
    const exprs=props.map((prop,k)=>{
     const v=values[k];
     if(!v)return '';
     const n=cssNormalize(v,ctx);
     if(!n.expr)return '';
     // The percentage base: the containing block's width for paddings and margins, the own content box for gaps.
     // Plain percentages of a size are stored as shares already; content keywords size by content.
     if(t.kind==='item'&&k>=4&&/content|^auto$|^none$|^[\d.]+%$/.test(v.trim()))return '';
     // Heights take a percentage of the parent's content height; the other values of its width.
     const vertical=t.kind==='item'&&(k===5||k===8||k===9);
     const percent=t.kind==='container'&&k===4?ctx.content[0]:t.kind==='container'&&k===5?ctx.content[1]:vertical?ctx.parentHeight:ctx.parent;
     let got;try{got=cssEvaluate(n.expr,{vw:width,vh:height,percent})}catch{return ''}
     if(Math.abs(got-ctx.computed[k])>(t.kind==="item"&&k>=4?.02:.01)){
      warn('VUI065',id,prop,'"'+v+'" gives '+(+got.toFixed(2))+' px here, Chrome uses '+(+ctx.computed[k].toFixed(2))+' px: kept as a number for this profile');
      return '';
     }
     // Paddings are stored with the border, as layoutRule.left and the others are; sizes of a content-box item with its
     // padding and border, as the item's box is.
     if(t.kind==='item'&&k>=4){const add=ctx.extra[vertical?1:0];return add?'calc('+n.expr+' + '+add+'px)':n.expr}
     return t.kind==='container'&&k<4&&ctx.border[k]?'calc('+n.expr+' + '+ctx.border[k]+'px)':n.expr;
    });
    if(!exprs.some(Boolean))continue;
    if(t.kind==='container')t.node.layoutRule.exprs=exprs;
    else{
     // In block flow the first and last items keep the space Chrome measured to the parent's edge.
     if(t.block){if(t.first)exprs[2]='';if(t.last)exprs[3]=''}
     if(exprs.slice(4).every(e=>!e))exprs.length=4;
     if(exprs.some(Boolean))t.node.itemRule.exprs=exprs;
    }
   }
  }finally{await page.close()}
 }

 // The first pass reads the page attributes and media rules at the default reference size.
 let layout=await read([1920,1080]);
 const meta=layout.meta, adaptive=meta.fit==='adaptive', legacy=meta.legacy;
 if(!adaptive&&(meta.reference||meta.minScale||meta.maxScale||meta.range||meta.safeArea))
  throw Error('main: data-reference, data-min-scale, data-max-scale, data-range and data-safe-area need data-fit="adaptive"');
 const reference=adaptive&&meta.reference?size(meta.reference,'data-reference'):[1920,1080];
 if(reference[0]!==1920||reference[1]!==1080){report.profiles.pop();layout=await read(reference)}
 if(meta.match!=null&&(!adaptive||!meta.match.trim()))throw Error('main: data-match needs data-fit="adaptive" and a value from 0 to 1');
 if(meta.matchMode!=null&&(meta.match==null||!['linear','logarithmic'].includes(meta.matchMode)))
  throw Error('main: data-match-mode needs data-match and must be linear or logarithmic');
 const linearMatch=meta.matchMode==='linear';
 const match=meta.match==null?null:number(meta.match,null,0,1,'data-match');
 const minScale=adaptive?number(meta.minScale,2/3,0,8,'data-min-scale'):0;   // 0 = no lower limit
 const maxScale=adaptive?number(meta.maxScale,0,0,16,'data-max-scale'):0;
 if(maxScale&&maxScale<minScale)throw Error('main: data-max-scale is smaller than data-min-scale');
 const range=meta.range?(()=>{const p=meta.range.trim().split(/\s+/);if(p.length!==2)throw Error('main: data-range expects "MINWxMINH MAXWxMAXH"');return p.map(v=>size(v,'data-range'))})():
  adaptive?[[Math.ceil(reference[0]/2),Math.ceil(reference[1]/2)],[reference[0]*2,reference[1]*2]]:[[640,360],[7680,4320]];

 // Media rules: one expression tree per rule, evaluated in Chrome and in Unity alike.
 const trees=meta.media.map(m=>{try{return parseMedia(m.text)}catch(e){throw Error('main: '+e.message)}});
 const fixedFeatures=trees.flatMap(t=>constants(t));
 if(fixedFeatures.length){
  const page=await browser.open('about:blank',{width:reference[0],height:reference[1]});
  for(const c of fixedFeatures){
   c.value=await page.evaluate('matchMedia('+JSON.stringify(c.text)+').matches');
   warn('VUI030',null,'@media','"'+c.text+'" is evaluated once at build time ('+c.value+'); Unity does not re-evaluate it');
  }
  await page.close();
 }
 meta.media.forEach((m,i)=>{if(evaluate(trees[i],...reference)!==m.matches)
  throw Error('main: Vice UI and Chrome disagree on "'+m.text+'" at '+reference.join('x'))});
 let viewports,points=[];
 if(legacy)viewports=layout.widths.map(w=>[w,Math.round(w*9/16)]);
 else{
  const r=regions(trees,range,reference);
  if(r.profiles.length>16)throw Error('main: @media rules give '+r.profiles.length+' layout profiles within '+range.map(v=>v.join('x')).join('..')+'; the limit is 16. Merge breakpoints or narrow data-range');
  viewports=r.profiles.map(p=>p.viewport);
  points=r.points;
  // A rule whose result is the same in every window of the range never changes the layout in Unity (a phone
  // breakpoint on a screen that is never narrower than 960 window pixels at a scale of at least 2/3).
  if(adaptive){
   const sigs=viewports.map(v=>signature(trees,...v));
   meta.media.forEach((m,i)=>{
    if(!trees[i]||constants(trees[i]).length)return;
    const values=new Set(sigs.map(sg=>sg[i]));
    if(values.size===1)warn('VUI063',null,'@media','"'+m.text+'" is '+([...values][0]==='1'?'always':'never')+' true for windows from '+range[0].join('x')+' to '+range[1].join('x')+
     ' (data-range) at scales from '+(+minScale.toFixed(3))+(maxScale?' to '+maxScale:'')+', so it never changes the layout in Unity. Move the breakpoint into that range, widen data-range or lower data-min-scale');
   });
  }
  // Boundary check: Chrome and the exported conditions agree one pixel before, on and after each threshold.
  if(trees.length){
   const page=await browser.open('about:blank',{width:reference[0],height:reference[1]});
   const texts=JSON.stringify(meta.media.map(m=>m.text));
   for(const [w,h] of points){
    await page.resize(w,h,1);
    const chrome=await page.evaluate(texts+'.map(q=>matchMedia(q).matches)');
    chrome.forEach((m,i)=>{if(m!==evaluate(trees[i],w,h))throw Error('main: Vice UI and Chrome disagree on "'+meta.media[i].text+'" at '+w+'x'+h)});
   }
   await page.close();
   report.mediaChecks=points.length*trees.length;
  }
 }
 if(layout.atlasOverflow)throw Error('atlas exceeds 2048, reduce data-fx samples or decoration sizes');
 const alternatives=[];
 for(const v of viewports.slice(1))alternatives.push(await read(v));
 // Size container queries: each @container condition splits a container's content width into states. The page is
 // read again with the container forced to a width inside each other state; the layout of its descendants in every
 // state (live layouts, item rules, display:none) is kept on the descendants (cq), the state edges on the
 // container (container.bounds: the state is the number of edges the content width reaches). Runtime:
 // ViceContainer. Captured at the reference profile.
 if(adaptive){
  const page=await browser.open('about:blank',{width:viewports[0][0],height:viewports[0][1]});
  fs.writeFileSync(temp,html.replace('</body>','<script>window.addEventListener("load",()=>{('+autoMarkers+')();('+autoIds+')();('+autoBehaviour+')();window.viceReady=1})</script></body>'));
  await page.close();
  const probe=await browser.open(pathToFileURL(temp).href,{width:viewports[0][0],height:viewports[0][1]});
  let found=[];
  try{
   found=await probe.evaluate('('+function(){
    const main=document.querySelector('main'),out=new Map();
    const edgesOf=text=>{const e=[];const px=(v,u)=>u==='em'||u==='rem'?v*16:v;
     for(const m of text.matchAll(/\(\s*(min|max)-(?:width|inline-size)\s*:\s*([\d.]+)(px|em|rem)\s*\)/g))e.push(m[1]==='min'?px(+m[2],m[3]):px(+m[2],m[3])+.001);
     for(const m of text.matchAll(/\(\s*(?:width|inline-size)\s*(>=|>|<=|<)\s*([\d.]+)(px|em|rem)\s*\)/g)){const v=px(+m[2],m[3]);e.push(m[1]==='>='||m[1]==='<'?v:v+.001)}
     return e};
    (function scan(list){for(const rule of list){
     if(rule instanceof CSSContainerRule){
      const edges=edgesOf(rule.conditionText);
      for(const r of rule.cssRules){let hits=[];try{hits=r.selectorText?[...main.querySelectorAll(r.selectorText)]:[]}catch{}
       for(const h of hits)for(let e=h.parentElement;e&&e!==document.body;e=e.parentElement){const cs=getComputedStyle(e);
        if(/inline-size|size/.test(cs.containerType)&&(!rule.containerName||cs.containerName.split(/\s+/).includes(rule.containerName))){
         if(!e.id)break;const o=out.get(e.id)||{id:e.id,edges:new Set(),bad:edges.length?'':rule.conditionText};edges.forEach(v=>o.edges.add(v));if(!edges.length)o.bad=rule.conditionText;out.set(e.id,o);break}}}
     }
     if(rule.cssRules)scan(rule.cssRules);
    }})([...document.styleSheets].flatMap(sheet=>{try{return [...sheet.cssRules]}catch{return []}}));
    return [...out.values()].map(o=>{const el=document.getElementById(o.id),cs=getComputedStyle(el);
     const width=el.getBoundingClientRect().width-['Left','Right'].reduce((a,k)=>a+parseFloat(cs['padding'+k])+parseFloat(cs['border'+k+'Width']),0);
     return {id:o.id,edges:[...o.edges].sort((a,b)=>a-b),bad:o.bad,width}});
   }+')()');
  }finally{await probe.close()}
  for(const c of found){
   if(c.bad){warn('VUI068',c.id,'@container','"@container '+c.bad+'" is applied as at export: only (min-width), (max-width) and width comparisons in px or em switch at runtime');continue}
   if(!c.edges.length)continue;
   if(viewports.length>1)warn('VUI068',c.id,'@container','The container states are captured at the reference profile '+viewports[0].join('x')+'; other @media profiles use them as they are');
   const index=w=>c.edges.filter(e=>w>=e).length;
   const natural=index(c.width);
   const pick=k=>k===0?Math.max(1,c.edges[0]-20):k===c.edges.length?c.edges[k-1]+20:(c.edges[k-1]+c.edges[k])/2;
   const states=[];
   for(let k=0;k<=c.edges.length;k++){
    if(k===natural){states.push(layout);continue}
    containerCss='<style>[id="'+c.id+'"]{width:'+pick(k).toFixed(3)+'px!important;min-width:0!important;max-width:none!important;box-sizing:content-box!important;flex:none!important}</style>';
    try{states.push(await read(viewports[0],{containerState:true}))}finally{containerCss=''}
   }
   const find=(n,id)=>{if(n.id===id)return n;for(const ch of n.children||[]){const f=find(ch,id);if(f)return f}return null};
   const base=find(layout,c.id);
   if(!base)continue;
   base.container={bounds:c.edges,natural};
   const roots=states.map(t=>find(t,c.id));
   (function attach(n,alts){
    // alts: the same node in each state, null where an ancestor is display:none in that state.
    for(const [i,ch] of (n.children||[]).entries()){
     if(ch.profileHidden){if(alts.some(a=>a&&!a.children?.[i]?.profileHidden))warn('VUI068',ch.id,'@container','display:none at export but shown in another container state: Unity keeps it hidden. Export the page in the state that shows it');continue}
     const others=alts.map(a=>a?a.children?.[i]:null);
     if(others.some((o,k)=>alts[k]&&(!o||o.id!==ch.id))){warn('VUI068',ch.id,'@container','The children differ between container states: kept as at export');continue}
     if(others.some(o=>o&&JSON.stringify([o.layoutRule,o.itemRule,!!o.profileHidden])!==JSON.stringify([ch.layoutRule,ch.itemRule,false])))
      ch.cq=others.map(o=>o?{layoutRule:o.layoutRule||ch.layoutRule,itemRule:o.itemRule||ch.itemRule,hidden:!!o.profileHidden}:{layoutRule:ch.layoutRule,itemRule:ch.itemRule,hidden:false});
     attach(ch,others.map(o=>o&&!o.profileHidden?o:null));
    }
   })(base,roots);
  }
 }
 if(adaptive)for(const [i,tree] of [layout,...alternatives].entries())await carryExpressions(tree,viewports[i]);
 [layout,...alternatives].forEach((l,i)=>{
  const got=l.meta.media.map(m=>m.matches?'1':'0').join(''),want=signature(trees,...viewports[i]);
  if(got!==want)throw Error('main: profile '+viewports[i].join('x')+' has media results '+got+' in Chrome, expected '+want);
 });
 freeze=layout.meta.media.map(m=>m.matches);
 const freezes=[layout,...alternatives].map(l=>l.meta.media.map(m=>m.matches));
 const plan=adaptive?planAtlas([layout,...alternatives]):null;

 // Inside one profile the runtime must reproduce the browser from anchors and live layouts.
 // A second sample per profile proves it or names the element that would drift.
 if(adaptive){
  const checks=[];
  viewports.forEach((v,i)=>{
   const sig=signature(trees,...v),target=[v[0]*1.2,v[1]*1.1];
   const d=p=>Math.log(p[0]/target[0])**2+Math.log(p[1]/target[1])**2;
   const sameRegion=[...points,[Math.round(target[0]),Math.round(target[1])],[Math.round(v[0]*0.9),Math.round(v[1]*0.92)]]
    .filter(p=>(p[0]!==v[0]||p[1]!==v[1])&&p[0]>=range[0][0]&&p[0]<=range[1][0]&&p[1]>=range[0][1]&&p[1]<=range[1][1]&&signature(trees,...p)===sig)
    .sort((a,b)=>d(a)-d(b));
   if(sameRegion.length)checks.push([i,sameRegion[0]]);
  });
  const all=[layout,...alternatives];
  let drift=0;
  for(const [i,p] of checks){
   let second;
   try{second=await read(p,{check:true})}
   catch(e){warn('VUI031',e.message.match(/^([-\w]+): /)?.[1]||null,'layout','Profile '+viewports[i].join('x')+' fails at '+p.join('x')+' inside the same @media profile: '+e.message);continue}
   (function compare(a,b,live,parent){
    if(!a.profileHidden&&!b.profileHidden&&a!==all[i]&&!live&&drift<20){
     const got={x:b.x,y:b.y,w:b.w,h:b.h};
     const expect=a.pin?{x:a.pin.x+a.pin.ax*parent.w,w:a.pin.w+(a.pin.bx-a.pin.ax)*parent.w,
      y:a.pin.y+a.pin.ay*parent.h,h:a.pin.h+(a.pin.by-a.pin.ay)*parent.h}:{x:a.x,y:a.y,w:a.w,h:a.h};
     if(a.layoutRule?.autoHeight){delete expect.h;if(a.pin&&a.pin.ay===1)delete expect.y}
     const off=Object.keys(expect).filter(k=>Math.abs(expect[k]-got[k])>.5);
     if(Math.abs(a.w-b.w)>.5||Math.abs(a.h-b.h)>.5)resized.add(a.id);
     if(a.tile&&!a.tile.slice&&!a.tile.border&&!a.tile.stretch&&!a.tile.repeat&&(Math.abs(a.w-b.w)>.5||Math.abs(a.h-b.h)>.5))
      warn('VUI032',a.id,'size','Painted decoration is stretched inside one @media profile ('+Math.round(a.w)+'x'+Math.round(a.h)+' → '+Math.round(b.w)+'x'+Math.round(b.h)+'). Keep its size or make it a plain box that can be nine-sliced');
     if(off.length){
      drift++;
      warn('VUI031',a.id,'geometry','Changes inside one @media profile ('+viewports[i].join('x')+' → '+p.join('x')+') but has no runtime rule: '+
       off.map(k=>k+' '+(+expect[k].toFixed(2))+' → '+(+got[k].toFixed(2))).join(', ')+
       '. Position it with insets (left/right/top/bottom) or give its parent data-layout',{profile:viewports[i]});
     }
    }
    // A live container lays its items out with fixed paddings, gaps and margins per profile. When those follow the
    // window (vw, %, clamp()), its items would drift as well: say so instead of trusting the live layout.
    if(a.layoutRule&&b.layoutRule&&!a.profileHidden&&!b.profileHidden&&drift<20){
     const keys=['left','right','top','bottom','gapX','gapY','track','rowHeight','minHeight'];
     // A carried expression is evaluated at the second window; only a value it does not reproduce drifts.
     const ctxW=parent?parent.w-(parent.layoutRule?.left||0)-(parent.layoutRule?.right||0):p[0];
     const carried=(expr,want,percent)=>{try{return Math.abs(cssEvaluate(expr,{vw:p[0],vh:p[1],percent})-want)<=.5}catch{return false}};
     const moved=keys.filter((k,idx)=>{
      const expr=a.layoutRule.exprs?.[idx];
      if(expr)return !carried(expr,b.layoutRule[k]||0,idx===4?b.w-b.layoutRule.left-b.layoutRule.right:idx===5?b.h-b.layoutRule.top-b.layoutRule.bottom:ctxW);
      return Math.abs((a.layoutRule[k]||0)-(b.layoutRule[k]||0))>.5;
     });
     const inner=b.w-(b.layoutRule.left||0)-(b.layoutRule.right||0);
     const items=(a.children||[]).map((c,k)=>[c,b.children?.[k]]).filter(([c,d])=>c.itemRule&&d?.itemRule&&
      ['x','y'].some((ax,ai)=>['before','after','size'].some((f,fi)=>{
       if(c.itemRule.block&&ax==='y'&&f!=='size')return false;
       // A flexible item (grow or shrink) along the main axis takes a share of the line: its size follows by design.
       if(f==='size'&&(c.itemRule.grow||c.itemRule.shrink)&&ax===(a.layoutRule.mode==='column'?'y':'x'))return false;
       const expr=fi<2?c.itemRule.exprs?.[ai*2+fi]:c.itemRule.exprs?.[4+ai]||'';
       if(expr)return !carried(expr,d.itemRule[ax]?.[f]||0,ai===1&&fi===2?b.h-(b.layoutRule.top||0)-(b.layoutRule.bottom||0):inner);
       return !c.itemRule[ax]?.auto||f!=='size'?Math.abs((c.itemRule[ax]?.[f]||0)-(d.itemRule[ax]?.[f]||0))>.5:false;
      })));
     if(moved.length||items.length){
      drift++;
      warn('VUI065',a.id,'layout','Its spacing changes inside one @media profile ('+viewports[i].join('x')+' → '+p.join('x')+'): '+
       [...moved.map(k=>k+' '+(+(a.layoutRule[k]||0).toFixed(2))+' → '+(+(b.layoutRule[k]||0).toFixed(2))),...items.map(([c])=>c.id+' margins or size')].join(', ')+
       '. Unity keeps the values of the profile for these; give them px, vw, vh, %, calc(), min(), max() or clamp() over those units (carried as expressions), or an @media rule per size',{profile:viewports[i]});
     }
    }
    const liveKids=!!(a.layoutRule||a.flow);
    if(!b.profileHidden)a.children.forEach((c,k)=>{if(b.children[k])compare(c,b.children[k],liveKids,b)});
   })(all[i],second,false,null);
  }
 }

 // Palettes may change colours and atlas pixels but not layout, behaviour or text.
 function compatible(a,b,managed=false){
  if(a.spec||b.spec){
   const behavior=({skins,labels,accent,caret,thumb,hint,row,rowBg,...rest}={})=>rest;
   if(JSON.stringify(behavior(a.spec))!==JSON.stringify(behavior(b.spec)))throw Error(variant+' changes control behaviour on '+a.id);
  }
  const ignore=new Set(['spec','ink','bg','tile','children','states','hoverFrames','atlasWidth','atlasHeight','tiles','meta']);
  if(a.track&&b.track&&!a.timeline&&!a.paintFrames.length&&a.track.paused===b.track.paused)ignore.add('track');
  if(a.layoutRule&&b.layoutRule&&a.layoutRule.mode===b.layoutRule.mode&&a.layoutRule.autoHeight===b.layoutRule.autoHeight){
   for(const k of ['layoutRule','gapX','gapY'])ignore.add(k);
  }
  if(managed&&a.itemRule&&b.itemRule)for(const k of ['x','y','w','h'])ignore.add(k);
  if(a.text&&!a.typography&&!a.button&&!a.control&&!a.runs?.length&&a.font&&b.font){
   if(a.family!==b.family||a.bold!==b.bold||a.size!==b.size){
    const result=resolveFonts(b.font,b.text,(code,severity,key,msg)=>{if(severity==='error')throw Error(b.id+': '+msg)});
    if(!result.faces?.length||result.missing||result.system.length)throw Error(b.id+': theme requires a local @font-face');
    b.font.faces=result.faces;
   }
   for(const k of ['size','family','font','bold','textLayout'])ignore.add(k);
  }
  for(const key of Object.keys(a))if(!ignore.has(key)&&JSON.stringify(a[key])!==JSON.stringify(b[key]))
   throw Error(variant+' changes '+key+' on '+a.id);
  if(a.profileHidden||b.profileHidden){
   if(!!a.profileHidden!==!!b.profileHidden||a.children.length!==b.children.length)throw Error(variant+' changes visibility on '+a.id);
   a.children.forEach((child,i)=>compatible(child,b.children[i],!!a.layoutRule));
   return;
  }
  if(a.children.length!==b.children.length||a.states.length!==b.states.length||
     a.tile?.slice!==b.tile?.slice||JSON.stringify(a.tile?.border)!==JSON.stringify(b.tile?.border)||a.tile?.pad!==b.tile?.pad||!!a.tile?.repeat!==!!b.tile?.repeat||a.hoverFrames.length!==b.hoverFrames.length||
     (!a.tile&&!a.button&&!a.image&&Boolean(a.bg.a)!==Boolean(b.bg.a)))
   throw Error(variant+' changes structure on '+a.id);
  a.states.forEach((state,i)=>{
   const other=b.states[i];
   if(state.alpha!==other.alpha||JSON.stringify(state.pose)!==JSON.stringify(other.pose))
    throw Error(variant+' changes button geometry on '+a.id);
  });
  a.children.forEach((child,i)=>compatible(child,b.children[i],!!a.layoutRule));
 }
 for(const theme of layout.themes.slice(1)){
  variant=theme;
  outputName=name+'-'+theme;
  const alt=await read(reference);
  if(alt.atlasOverflow)throw Error(theme+': atlas exceeds 2048, reduce data-fx samples or decoration sizes');
  compatible(layout,alt);
  const themed=[alt];
  for(const [i,v] of viewports.slice(1).entries()){const a=await read(v);compatible(alternatives[i],a);themed.push(a)}
  const themePlan=adaptive?planAtlas(themed):null;
  if(themePlan?.tiles.some(t=>t.owner>0))
   throw Error(theme+': a palette for decorations that exist only in some @media profiles is not supported yet');
  if(mode==='build'){
   await save('browser',alt.w,alt.h);
   if(alt.tiles)await paint(alt,adaptive,themePlan,themed.map(l=>l.meta.media.map(m=>m.matches)),viewports);
   if(alt.tiles&&adaptive){await verifySlices(themed,themePlan,themed.map(l=>l.meta.media.map(m=>m.matches)),viewports,[]);stripVerify(themed)}
   // The palette file mirrors the merged tree: elements hidden at the reference size take
   // their colours and tiles from the first profile that shows them.
   const filled=(function fill(nodes){
    const base=nodes.find(n=>!n.profileHidden)||nodes[0];
    return {...base,layouts:base.layoutRule?nodes.map(n=>(n.profileHidden?base:n).layoutRule):undefined,children:base.children.map((c,i)=>fill(nodes.map(n=>n.children[i])))};
   })(themed);
   delete filled.meta;
   fs.writeFileSync(out+'/'+outputName+'.json',JSON.stringify(filled,null,2));
  }
 }
 variant='';
 outputName=name;
 current={};

 // Merge the profiles into one tree. Each node keeps its geometry per profile, its
 // visibility per profile and the styles that @media rules change.
 let buttons=0;
 const same=(a,b)=>JSON.stringify(a)===JSON.stringify(b);
 function bind(nodes,root){
  const shown=nodes.map(n=>!n.profileHidden);
  const first=shown.indexOf(true);
  if(first<0)throw Error(nodes[0].id+': display:none in every profile. Use data-hidden for elements the game shows later');
  const base=nodes[first];
  if(nodes.some(n=>n.id!==base.id||n.children.length!==base.children.length))
   throw Error('Different DOM across profiles at '+base.id);
  const visible=nodes.filter(n=>!n.profileHidden);
  if(base.button)buttons++;
  if(!adaptive&&first>0&&(base.tile||base.states.some(st=>st.tile)||base.paintFrames.length||base.hoverFrames.length))
   throw Error(base.id+': decorated element is display:none at the reference size; Vice UI paints decorations for the reference profile only (VUI034)');
  const geometry=n=>n.pin||({x:n.x,y:n.y,w:n.w,h:n.h,gapX:n.gapX,gapY:n.gapY,
   cellW:n.flow==='row'?n.children[0]?.w||0:0,cellH:n.flow==='row'?n.children[0]?.h||0:0});
  const boxes=nodes.map(n=>n.profileHidden?null:geometry(n));
  boxes.forEach((b,i)=>{if(!b)boxes[i]=boxes[first]});
  if(base.typography&&visible.some(n=>!same(n.typeStyle,base.typeStyle)||n.size!==base.size||n.spacing!==base.spacing))
   throw Error(base.id+': keep typography settings consistent across width profiles');
  if(visible.some(n=>n.affine!==base.affine||!same(n.pose,base.pose)||
     (base.affine&&!same(n.states.map(s=>s.pose),base.states.map(s=>s.pose)))))
   throw Error(base.id+': keep transforms identical across width profiles');
  if(visible.some(n=>!!n.pin!==!!base.pin||!!n.itemRule!==!!base.itemRule||!!n.layoutRule!==!!base.layoutRule))
   throw Error(base.id+': keep the same layout hierarchy across profiles');
  if(base.layoutRule)base.layouts=nodes.map(n=>(n.profileHidden?base:n).layoutRule);
  if(base.itemRule)base.items=nodes.map(n=>(n.profileHidden?base:n).itemRule);
  delete base.layoutRule;
  delete base.itemRule;
  if(nodes.length>1){
   // Styles that @media may change without changing the structure.
   const pick=f=>nodes.map(n=>f(n.profileHidden?base:n));
   const sizes=pick(n=>n.size),inks=pick(n=>n.ink),bgs=pick(n=>n.bg),alphas=pick(n=>n.alpha);
   if(base.textLayout){
    const t=pick(n=>n.textLayout),ts=pick(n=>n.typeStyle),sp=pick(n=>n.spacing);
    if(t.some(v=>!same(v,t[0])))base.textLayouts=t;
    if(ts.some(v=>!same(v,ts[0]))||sp.some(v=>v!==sp[0])){base.typeStyles=ts;base.spacings=sp}
   }
   if(sizes.some(v=>v!==sizes[0]))base.sizes=sizes;
   if(inks.some(v=>!same(v,inks[0])))base.inks=inks;
   if(bgs.some(v=>!same(v,bgs[0]))){
    if(base.tile)throw Error(base.id+': background colour changes between profiles on a painted decoration; change a plain background or use data-themes');
    base.bgs=bgs;
   }
   if(alphas.some(v=>v!==alphas[0])){
    if(base.button||base.track||base.states.length)throw Error(base.id+': opacity of buttons and animated elements cannot change between profiles; wrap them');
    base.alphas=alphas;
   }
   if(adaptive){
    // A decoration whose size or look changes with @media gets its own tile per profile.
    const tiles=pick(n=>n.tile);
    if(tiles.some(t=>t?.key!==tiles[0]?.key)){
     if(tiles.some(t=>!t))throw Error(base.id+': decoration appears only in some profiles; keep a background, border or radius in every profile');
     if(base.states.length)throw Error(base.id+': button decoration changes between profiles; keep its size or give it data-slice');
     if(base.slice||tiles.some(t=>!!t.slice!==!!tiles[0].slice))throw Error(base.id+': nine-slice changes between profiles');
     base.profileTiles=tiles;
    }
   }
   if(shown.some(v=>!v))base.shown=shown;
   if(visible.some(n=>Math.abs(n.w-base.w)>.5||Math.abs(n.h-base.h)>.5))resized.add(base.id);
   if(!adaptive&&base.tile&&!base.tile.slice&&!base.tile.border&&visible.some(n=>Math.abs(n.w-base.w)>.5||Math.abs(n.h-base.h)>.5))
    warn('VUI032',base.id,'size','Painted decoration is stretched between profiles ('+visible.map(n=>Math.round(n.w)+'x'+Math.round(n.h)).join(', ')+'). Use data-slice for rounded or bordered boxes');
  }
  const differs=boxes.some(b=>!same(b,boxes[0]));
  if((base.layouts&&nodes.length>1)||differs){
   if(root&&!adaptive)throw Error(base.id+': keep main and animated nodes fixed across profiles');
   if(base.track&&differs&&!(base.affine&&base.pin?.pinned))throw Error(base.id+': keep main and animated nodes fixed across profiles');
   if(!root)base.boxes=boxes;
  }
  base.children=base.children.map((c,i)=>bind(nodes.map(n=>n.children[i]),false));
  delete base.profileHidden;
  return base;
 }
 layout=bind([layout,...alternatives],true);
 // Font files: which file each face is, whether Unity can import it and which face draws each
 // character. Problems name the text node and the characters.
 (function fonts(n){
  if(n.font){
   const issue=(code,severity,property,message)=>{
    const msg=message+(n.text?' — "'+n.text.slice(0,40)+(n.text.length>40?'…':'')+'"':'');
    if(report.issues.some(i=>i.code===code&&i.property===property&&(severity==='error'?i.id===n.id:true)))return;
    if(severity==='error'){report.issues.push({code,severity,id:n.id,property,message:msg,line:sourceLine(n.id)});if(!json)console.error(source+' '+code+' '+n.id+' '+property+' '+msg)}
    else warn(code,n.id,property,msg);
   };
   const variants=[n,...(n.langs||[]),...(n.runs||[]).map(r=>Object.assign(r,{part:n.text.slice(r.start,r.end)}))];
   for(const v of variants){
    const r=resolveFonts(v.font,v.part??n.text,issue);
    delete v.part;
    v.font.faces=r.faces;
    if(r.glyphs.length)v.font.glyphs=r.glyphs;
    if(r.system.length){
     v.font.system=r.system;
     for(const s of r.system)issue('VUI041','warning',s.family,
      '"'+s.family+'" has no @font-face rule; Chrome draws '+JSON.stringify(s.chars)+' with a system font that Unity does not have, so Unity uses the font registered for "'+s.family+'" in ViceUI settings, the project resolver or TMP\'s default font. Declare it with @font-face to match');
    }
    if(r.missing){
     v.font.missing=r.missing;
     issue('VUI043','error',[...r.missing].map(c=>'U+'+c.codePointAt(0).toString(16).toUpperCase().padStart(4,'0')).join(' '),
      'No font in "'+v.font.families.join(', ')+'" has '+JSON.stringify(r.missing)+(v.lang?' ('+v.lang+')':'')+'; Chrome falls back to a system font and Unity draws a missing glyph');
    }
    for(const [i,f] of r.faces.entries()){
     if(!r.used.has(i))continue;
     if(f.synthBold)issue('VUI044','warning',f.family+' bold','"'+f.family+'" has no face for weight '+v.font.weight+'; Chrome and Unity synthesize bold differently. Add the bold face');
     if(f.synthItalic)issue('VUI044','warning',f.family+' italic','"'+f.family+'" has no italic face; Chrome and Unity slant it differently. Add the italic face');
    }
   }
  }
  for(const c of n.children||[])fonts(c);
 })(layout);
 const fontErrors=report.issues.filter(i=>/^VUI04[0-3]$/.test(i.code)&&i.severity==='error');
 if(fontErrors.length)throw Error(fontErrors.length+' font error'+(fontErrors.length>1?'s':'')+': '+fontErrors.map(i=>i.code+' '+(i.id||'')).join(', '));
 const media=meta.media.map((m,i)=>({text:m.text,nodes:flatten(trees[i])}));
 Object.assign(layout,{format:FORMAT,version:VERSION,fit:meta.fit,legacy,
  reference:{w:reference[0],h:reference[1]},minScale,maxScale,useMatch:match!=null,linearMatch,match:match??0,safeArea:meta.safeArea,
  viewports:viewports.map(([w,h])=>({w,h})),media,signatures:viewports.map(v=>signature(trees,...v))});
 delete layout.meta;
 if(mode==='build'){
  await save('browser',layout.w,layout.h);
  if(name==='Layout')await save('browser-narrow',layout.w,layout.h);
  if(name==='Filters')await save('browser-off',layout.w,layout.h);
  if(['Effects','Transforms','Motion'].includes(name))await save('browser-mid',layout.w,layout.h);
  if(layout.tiles)await paint(layout,adaptive,plan,freezes,viewports);
  if(layout.tiles&&adaptive){report.slices=[];await verifySlices([layout,...alternatives],plan,freezes,viewports,report.slices)}
  if(adaptive)stripVerify([layout,...alternatives]);
  // Generated ids follow the structure. A rebuild after a structural change renames some of them; say which, so
  // nothing that refers to a generated name (a test, a note, a hand-made Unity reference) breaks silently.
  const previous=path.join(out,name+'.json');
  if(fs.existsSync(previous)){
   const collect=(n,set=new Set())=>{if(n.auto)set.add(n.id);for(const c of n.children||[])collect(c,set);return set};
   let old=null;
   let prior;
   try{prior=JSON.parse(fs.readFileSync(previous,'utf8'));old=collect(prior)}catch{}
   if(old){
    function keys(node,result=new Set()){
     for(const k of ['field','loc','repeat','row'])if(node[k])result.add(k+'='+node[k]);
     if((node.button||node.control)&&!node.auto)result.add('action='+node.id);
     for(const run of node.runs||[])for(const k of ['field','loc'])if(run[k])result.add(k+'='+run[k]);
     for(const child of node.children||[])keys(child,result);
     return result;
    }
    const now=keys(layout);
    for(const key of keys(prior))if(!now.has(key))warn('VUI094',null,'binding','Removed '+key+' since last build. Restore the key or update the consuming C# binding.');
   }
   if(old){
    const now=collect(layout),gone=[...old].filter(id=>!now.has(id)),added=[...now].filter(id=>!old.has(id));
    if(gone.length){
     report.renamed={gone,added};
     warn('VUI060',null,'id','The structure changed since the last build: generated ids '+gone.slice(0,8).join(', ')+(gone.length>8?' and '+(gone.length-8)+' more':'')+
      ' no longer exist'+(added.length?' (new: '+added.slice(0,8).join(', ')+(added.length>8?'…':'')+')':'')+'. Give an explicit id to any element that the game, a test or a note refers to; generated ids name places in the structure, not elements');
    }
   }
  }
  (function live(n,parent){if(n.itemRule&&parent?.layoutRule||n.layoutRule||n.text)resized.add(n.id);for(const c of n.children||[])live(c,n)})(layout,null);
  // Gradients of boxes that change size and cannot be sliced are painted live: build once more with them marked.
  const live=stretchFails.filter(f=>f.live&&f.ids.some(id=>resized.has(id))).flatMap(f=>f.ids).filter(id=>!liveIds.includes(id));
  if(live.length&&!process.env.VICEUI_LIVE_BACKGROUNDS){
   await browser.close();
   const {spawnSync}=await import('node:child_process');
   const child=spawnSync(process.execPath,process.argv.slice(1),{stdio:'inherit',env:{...process.env,VICEUI_LIVE_BACKGROUNDS:JSON.stringify(live)}});
   process.exit(child.status??1);
  }
  for(const f of stretchFails)if(f.ids.some(id=>resized.has(id)))for(const id of f.ids)
   warn('VUI071',id,'size','Decoration is baked at '+f.box.join('x')+' and this box changes size at runtime; at '+f.v.size.join('x')+' the stretched tile differs from Chrome ('+
    (f.v.share*100).toFixed(2)+'% of pixels, up to '+f.v.worst+'/255): corners, patterns and angled or radial gradients distort');
  fs.writeFileSync(out+'/'+name+'.json',JSON.stringify(layout,null,2));
 }
 Object.assign(report,{ok:true,version:VERSION,format:FORMAT,fit:meta.fit,legacy,buttons,reference,minScale,maxScale,match,linearMatch,range,
  safeArea:meta.safeArea,viewports:viewports,signatures:layout.signatures,media:layout.media,widths:layout.widths});
 if(!json)console.log(name,layout.w,layout.h,'buttons:',buttons,'atlas tiles:',layout.tiles,'profiles:',viewports.map(v=>v.join('x')).join(' '));
}catch(e){
 if(!json)throw e;
 const id=e.message.match(/^([-\w.]+): /)?.[1]||null;
 if(!report.issues.some(i=>i.severity==='error'))report.issues.push({...current,id,line:sourceLine(id),severity:'error',code:'VUI100',message:e.message});
 process.exitCode=1;
}finally{
 if(browser)await browser.close();
 for(const i of report.issues){
  i.source??=source;
  for(const k of ['line','component','instance','id','property','value','width','height','theme','state'])i[k]??=null;
  i.expected??=i.property||'successful export';
  i.actual??=i.message;
  i.fix??=i.message;
 }
 if(json)console.log(JSON.stringify(report));
 fs.rmSync(tmp,{recursive:true,force:true,maxRetries:3})}
