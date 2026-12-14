import {audit} from './diagnostics.mjs';
import {spawnSync} from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import {pathToFileURL} from 'node:url';
const [input,output,mode='build']=process.argv.slice(2);
const source=input&&path.resolve(input);
const name=source&&path.basename(source,'.html');
if(!name||!/^\w+$/.test(name)||!name.match(/^[a-zA-Z]/)||path.extname(source)!=='.html'||
   !output||!['build','validate'].includes(mode))
 throw Error('viceui.mjs Screen.html OutputDirectory [build|validate] [--json]');
const out=path.resolve(output);
const browser=[process.env.VICEUI_BROWSER,'C:/Program Files/Google/Chrome/Application/chrome.exe',
 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(p=>p&&fs.existsSync(p));
if(!browser) throw Error('Set VICEUI_BROWSER to a Chrome or Edge executable');
if(mode==='build')fs.mkdirSync(out,{recursive:true});
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'viceui-'));

function extract(paint){
 if(paint)for(const sheet of document.styleSheets)for(const rule of sheet.cssRules){
  if(rule instanceof CSSMediaRule && rule.media.mediaText.includes('width'))
   rule.media.mediaText=rule.media.mediaText.replace(/\((min|max)-width:\s*([\d.]+)px\)/g,
    (_,op,limit)=>(op==='min'?1920>=+limit:1920<=+limit)?'(min-width:0px)':'(max-width:0px)');
 }
 const ids=new Set(), tiles=new Map(), jobs=[];
 // Keep the previous candidate widths and also try narrower, more closely spaced layouts.
 function pack(){
  const sorted=[...tiles.values()].sort((a,b)=>b.h-a.h||b.w-a.w);
  if(!sorted.length)return {w:0,h:0};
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
  if(!best)throw Error('atlas exceeds 2048, reduce data-fx samples or decoration sizes');
  sorted.forEach((t,i)=>{[t.x,t.y]=best.positions[i]});
  return best;
 }
 const screen=document.querySelector('main');
 if(document.documentElement.dataset.viceError)throw Error(document.documentElement.dataset.viceError);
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
 const identity={a:1,b:0,c:0,d:1,tx:0,ty:0,px:.5,py:.5};
 // Sample the browser's interpolation, including timing functions and intermediate keys.
 for(const a of screen.getAnimations({subtree:true})){
  if(!(a instanceof CSSAnimation))continue;
  if(a.effect.target.closest('[data-layer]'))throw Error('data-layer requires static artwork');
  const el=a.effect.target,t=a.effect.getTiming();
  const fx=el.hasAttribute('data-fx');
  const paintFrames=[];
  if(a.effect.getKeyframes().some(f=>Object.keys(f).some(k=>!['offset','computedOffset','easing','composite','transform','transformOrigin','opacity',...(fx?paintProps:[])].includes(k))))
   throw Error(el.id+': unsupported keyframe property, use data-fx for shadow, colour or position');
  if(tracks.has(el)||!t.duration||!(t.iterations===Infinity||Number.isInteger(t.iterations)&&t.iterations>0&&t.iterations<=100000))
   throw Error(el.id+': use one animation with nonzero duration and whole repeats or infinite');
  const paused=getComputedStyle(el).animationPlayState==='paused';
  if(el.closest('[data-timeline]')&&(t.iterations===Infinity||paused))
   throw Error(el.id+': use finite running clips and pause the timeline as a group');
  const frames=[];
  a.pause();
  // Store a single forward cycle; Unity evaluates the delay, direction and fill.
  a.effect.updateTiming({delay:0,iterations:1,direction:'normal',fill:'both'});
  for(let i=0;i<=40;i++){
   a.currentTime=t.duration*i/40;
   const style=getComputedStyle(el),m=new DOMMatrix(style.transform==='none'?'':style.transform);
   const p=pose(el,style,m);
   const [ox,oy]=style.transformOrigin.split(' ').map(parseFloat);
   frames.push({pose:p,x:m.e+(ox-el.offsetWidth/2)*(1-m.a),y:-m.f-(oy-el.offsetHeight/2)*(1-m.d),sx:m.a,sy:m.d,alpha:+style.opacity});
  }
  if(fx){
   const count=samples(el);
   for(let i=0;i<count;i++){
    a.currentTime=t.duration*i/(count-1);
    paintFrames.push(paintStyle(getComputedStyle(el)));
   }
   paints.set(el,paintFrames);
  }
  tracks.set(el,{seconds:t.duration/1000,delay:t.delay/1000,loop:t.iterations===Infinity,
   repeats:Number.isFinite(t.iterations)?t.iterations:1,reverse:t.direction.includes('reverse'),
   alternate:t.direction.startsWith('alternate'),backwards:['both','backwards'].includes(t.fill),
   forwards:['both','forwards'].includes(t.fill),paused,frames});
  a.cancel();
 }
 const buttons=[...screen.querySelectorAll('button')];
 const delays=new Map(buttons.map(b=>[b,parseFloat(getComputedStyle(b).transitionDelay)]));
 const curves=new Map(buttons.map(b=>[b,getComputedStyle(b).transitionTimingFunction.split(/,(?![^(]*\))/)[0]]));
 const durations=new Map(buttons.map(b=>[b,Math.max(...getComputedStyle(b).transitionDuration.split(',').map(v=>parseFloat(v)))]));
 for(const sheet of document.styleSheets)for(const rule of sheet.cssRules){
  if(rule.selectorText&&/:(hover|focus|active|disabled)\b/.test(rule.selectorText))
   rule.selectorText=rule.selectorText.replace(/:(hover|focus|active|disabled)\b/g,'[data-vice-state="$1"]');
 }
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
 function walk(el,parent,scroll=false){
  const r=el.getBoundingClientRect(), s=getComputedStyle(el), id=el.id;
  const fail=m=>{throw Error(id+': '+m)};
  if(!/^[-\w]+$/.test(id)||ids.has(id)) fail('missing/duplicate id');
  ids.add(id);
  if(!r.width||!r.height||r.left<parent.left-.51||r.top<parent.top-.51||r.right>parent.right+.51||(!scroll&&r.bottom>parent.bottom+.51))fail('outside parent or empty');
  const control=el.tagName==='SELECT'?'select':el.tagName==='INPUT'?el.type:'';
  if(control&&!['select','text','range','checkbox'].includes(control))fail('unsupported control');
  if(control==='range'&&el.step&&!['1','any'].includes(el.step))fail('range step must be 1 or any');
  if(control==='select'&&(el.multiple||!el.options.length))fail('select requires a single choice and at least one option');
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
   const grid=s.display==='grid';
   if(!grid&&(s.display!=='flex'||!['row','column'].includes(s.flexDirection)||!(s.flexWrap==='nowrap'||(s.flexDirection==='row'&&s.flexWrap==='wrap'))))
    fail('data-layout supports grid, flex row with optional wrap or nowrap column');
   if(!['normal','start','end','flex-start','flex-end','center','space-between','space-around','space-evenly'].includes(s.justifyContent)||
      !['normal','start','end','flex-start','flex-end','center','stretch'].includes(s.alignItems))
    fail('unsupported alignment');
   const inset=side=>px(s['padding'+side])+px(s['border'+side+'Width']);
   layoutRule={wrap:!grid&&s.flexWrap==='wrap',content:s.alignContent,mode:grid?'grid':s.flexDirection,align:s.alignItems,justify:s.justifyContent,
    gapX:px(s.columnGap),gapY:px(s.rowGap),left:inset('Left'),right:inset('Right'),top:inset('Top'),bottom:inset('Bottom')};
   if(grid){
    const spec=typed('grid-template-columns');
    const m=spec.match(/^repeat\((auto-fit|auto-fill|\d+),\s*(?:(\d+(?:\.\d+)?)px|minmax\((\d+(?:\.\d+)?)px,\s*1fr\)|1fr)\)$/);
    const parts=spec.split(/\s+/);
    const explicit=parts.length>0&&parts.every(v=>/^[\d.]+(px|fr)$/.test(v)&&px(v)>0);
    if((!m&&!explicit)||!s.gridAutoRows.endsWith('px')||!px(s.gridAutoRows)||s.gridAutoFlow!=='row'||typed('grid-template-rows')!=='none')
     fail('expected px/fr columns or repeat with grid-auto-rows in px: '+spec);
    if(explicit)Object.assign(layoutRule,{columns:parts.length,rowHeight:px(s.gridAutoRows),tracks:parts.map(v=>px(v)*(v.endsWith('fr')?-1:1))});
    else Object.assign(layoutRule,{columns:Number(m[1])||0,fit:m[1]==='auto-fit',fraction:!m[2],
     track:Number(m[2]||m[3]||0),rowHeight:px(s.gridAutoRows)});
    if(!layoutRule.columns&&!layoutRule.track)fail('auto grid needs a minimum track width');
   }
  }
  let pin;
  const z=(s.position!=='static'||owner)?Number(s.zIndex)||0:0;
  if(owner&&s.position==='absolute'){
   if(el.offsetParent!==el.parentElement||tracks.has(el))fail('absolute child needs a positioned data-layout parent and no keyframes');
   function anchors(low,high,dim){
    const a=typed(low),b=typed(high),v=typed(dim);
    for(const k of [a,b,v])if(!/^(auto|-?[\d.]+(px|%))$/.test(k))fail('absolute insets and size need px or %');
    if(a==='auto'&&b==='auto')fail('specify at least one inset on each axis');
    const ratio=k=>k.endsWith('%')?px(k)/100:0;
    const start=a==='auto'?1-ratio(b)-ratio(v):ratio(a);
    const end=v==='auto'&&b!=='auto'?1-ratio(b):start+ratio(v);
    return [start,end];
   }
   const [ax,bx]=anchors('left','right','width'),[ay,by]=anchors('top','bottom','height');
   pin={pinned:true,ax,bx,ay,by,x:r.left-parent.left-ax*parent.width,y:r.top-parent.top-ay*parent.height,
    w:r.width-(bx-ax)*parent.width,h:r.height-(by-ay)*parent.height};
  }else if(owner){
   if(tracks.has(el)||!['static','relative'].includes(s.position)||s.order!=='0')
    fail('data-layout children require normal flow or absolute positioning, without order or animation');
   const p=getComputedStyle(el.parentElement);
   if(p.display==='grid'){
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
     const min=typed('min-'+dim),max=typed('max-'+dim);
     if(!/^(auto|[\d.]+(px|%))$/.test(v)||!(min==='auto'||min.endsWith('px'))||!(max==='none'||max.endsWith('px')))
      fail('expected auto, px or % sizes and px limits on '+dim);
     const percent=v.endsWith('%');
     return {size:v==='auto'?measured:px(v)/(percent?100:1),percent,auto:v==='auto',
      min:px(min),max:max==='none'?1e7:px(max),before:px(s['margin'+lo]),after:px(s['margin'+hi]),
      offset:s.position==='relative'?px(s[lo.toLowerCase()]):0};
    }
    if(!['auto','normal','stretch','center','start','end','flex-start','flex-end'].includes(s.alignSelf))fail('unsupported align-self');
    itemRule={align:s.alignSelf,x:axis('width','Left','Right',r.width,p.flexDirection==='row'),
     y:axis('height','Top','Bottom',r.height,p.flexDirection==='column'),grow:+s.flexGrow,shrink:+s.flexShrink};
   }
  }
  const list=el.hasAttribute('data-scroll');
  const {list:repeat='',row='',field='',loc=''}=el.dataset;
  if(repeat&&((!flow&&!live)||!el.querySelector(':scope > [data-row]')))fail('data-list requires data-layout or data-flow and at least one example row');
  if(row&&!el.parentElement.hasAttribute('data-list'))fail('row outside data-list');
  const drag=el.hasAttribute('data-drag');
  if(drag&&(!row||el.tagName!=='BUTTON'))fail('data-drag requires a repeated button');
  const typography=el.hasAttribute('data-type');
  let typeStyle;
  if(typography){
   if(control||el.tagName==='IMG'||el.hasAttribute('data-static')||live||flow||[...el.children].some(child=>child.tagName!=='BR'))
    fail('data-type accepts plain text and br only');
   if(!['normal','nowrap','pre','pre-wrap','pre-line'].includes(s.whiteSpace))fail('unsupported white-space');
   if(!['left','right','center','start','end'].includes(s.textAlign)||s.direction!=='ltr')fail('use left, center or right alignment in LTR text');
   if(!['none','uppercase','lowercase'].includes(s.textTransform))fail('use uppercase, lowercase or none');
   const lines=parseInt(s.webkitLineClamp)||0;
   const hidden=['hidden','clip'].includes(s.overflowX);
   const ellipsis=lines>0||s.textOverflow==='ellipsis';
   if(ellipsis&&!hidden)fail('ellipsis requires overflow:hidden');
   if(ellipsis&&!lines&&s.whiteSpace!=='nowrap')fail('use nowrap for ellipsis or -webkit-line-clamp for multiple lines');
   if(lines&&(s.webkitBoxOrient!=='vertical'||s.lineHeight==='normal'||s.whiteSpace==='nowrap'))
    fail('line clamp needs vertical -webkit-box, wrapping and explicit line-height');
   const inset=side=>px(s['padding'+side])+px(s['border'+side+'Width']);
   typeStyle={space:s.whiteSpace,word:px(s.wordSpacing),line:px(s.lineHeight),lines,
    left:inset('Left'),right:inset('Right'),top:inset('Top'),bottom:inset('Bottom'),
    decoration:s.textDecorationLine,italic:s.fontStyle==='italic',transform:s.textTransform,
    overflow:ellipsis?'ellipsis':hidden?'clip':'strict'};
   if(lines&&r.height+.51<lines*typeStyle.line+typeStyle.top+typeStyle.bottom)fail('not enough height for clamped lines');
  }
  const caption=()=>el.closest('[data-hidden]')?el.textContent.trim():el.innerText.trim();
  if(loc&&!caption())fail('provide fallback text for data-loc');
  if(list&&flow!=='column')fail('data-scroll requires data-flow with flex-direction:column');
  if(s.transform!=='none'&&!readMatrix(s).isIdentity)fail('remove !important from transform');
  const flat=el.hasAttribute('data-static');
  const composite=el.hasAttribute('data-composite');
  const filtered=s.filter!=='none';
  const bakedImage=el.tagName==='IMG'&&(filtered||flat);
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
  if(!typography&&!flat&&!control&&el.children.length&&Array.from(el.childNodes).some(n=>n.nodeType===3&&n.textContent.trim()))fail('wrap text in a span');
  let text=control||flat||el.children.length||el.tagName==='IMG'?'':caption();
  if(typography){
   const parts=[''];
   for(const child of el.childNodes){
    if(child.nodeName==='BR')parts.push('');
    else if(child.nodeType===3)parts[parts.length-1]+=child.textContent;
   }
   text=parts.map(v=>s.whiteSpace.startsWith('pre')&&s.whiteSpace!=='pre-line'?v:
    s.whiteSpace==='pre-line'?v.split('\n').map(line=>line.replace(/[ \t]+/g,' ').trim()).join('\n'):
    v.replace(/[ \t\r\n]+/g,' ').trim()).join('\n');
   if(!text)fail('provide nonempty fallback text');
  }
  if(text&&(!typography||typeStyle.overflow==='strict')&&(el.scrollWidth>el.clientWidth+1||el.scrollHeight>el.clientHeight+1))fail('text overflow');
  if(text&&s.textShadow!='none')fail('text-shadow requires data-static');
  if(el.tagName==='IMG'&&!el.naturalWidth)fail('missing image');
  const color=str=>{
   if(!/^rgba?\(/.test(str))fail('use sRGB');
   const [r,g,b,a=1]=str.match(/[.\d]+/g).map(Number);
   return {r:r/255,g:g/255,b:b/255,a};
  };
  const pseudo=['::before','::after'].some(p=>!['none','normal'].includes(getComputedStyle(el,p).content));
  const edges=['Top','Left','Right','Bottom'].map(k=>s['border'+k]);
  const fx=el.hasAttribute('data-fx'),clip=el.hasAttribute('data-clip');
  const clipsToBox=s.overflow==='hidden'||(s.overflow==='clip'&&s.overflowClipMargin==='0px'&&
   ['Top','Right','Bottom','Left'].every(side=>parseFloat(s['border'+side+'Width'])===0));
  if(clip&&(!clipsToBox||flat||control||el.hasAttribute('data-bleed')))
   fail('data-clip requires a live container without bleed and either overflow:hidden or borderless overflow:clip with zero clip margin');
  if(fx&&(flat||control||pseudo||el.hasAttribute('data-slice')||(!paints.has(el)&&!(el.hasAttribute('data-states')&&durations.get(el)>0))))
   fail('data-fx needs keyframes or a data-states button with timed transition, without static, slice or pseudo-elements');
  const decorated=composite||filtered||fx||flat||pseudo||s.backgroundImage!='none'||s.boxShadow!='none'||s.borderRadius!='0px'||s.clipPath!='none'||s.maskImage!='none'||edges.some(e=>parseFloat(e));
  function allocate(target,variant){
   const s=getComputedStyle(target);
   const edges=['Top','Left','Right','Bottom'].map(k=>s['border'+k]);
   const pad=Number(el.dataset.bleed||0);
   if(!Number.isInteger(pad)||pad<0||pad>128)fail('invalid data-bleed');
   if(s.boxShadow!='none'&&!pad&&s.boxShadow.split(/,(?![^(]*\))/).some(shadow=>!shadow.includes('inset')))fail('set data-bleed for outer shadow');
   if(/blur\(|drop-shadow\(/.test(s.filter)&&!pad)fail('set data-bleed for filter blur or drop-shadow');
   if(s.filter!=='none'&&el.hasAttribute('data-slice'))fail('filtered decorations cannot use data-slice');
   const slice=Number(el.dataset.slice||0);
   if(!Number.isInteger(slice)||slice<0||slice&&(flat||pseudo||pad||s.backgroundImage!='none'||s.boxShadow!='none'||s.maskImage!='none'||s.clipPath!='none'||2*slice+2>Math.min(r.width,r.height)))
    fail('data-slice needs a plain rounded background and sufficient space');
   const w=slice?2*slice+2:Math.ceil(r.width)+2*pad,h=slice?w:Math.ceil(r.height)+2*pad;
   // A glow baked for one backdrop must not be reused over a different colour.
   const parentStyle=el.parentElement&&getComputedStyle(el.parentElement);
   const backdrop=pad&&parentStyle&&parentStyle.backgroundImage==='none'&&parentStyle.opacity==='1'&&s.opacity==='1'
    ?color(parentStyle.backgroundColor):null;
   const key=fx?JSON.stringify([w,h,pad,backdrop,paintStyle(s),s.background,s.mask,s.clipPath,s.borderRadius,...edges]):composite||bakedImage||flat||pseudo||s.backgroundImage!='none'||s.maskImage!='none'||s.clipPath!='none'?id+':'+variant:
    JSON.stringify([w,h,pad,slice,backdrop,s.filter,s.backgroundColor,s.backgroundClip,s.borderRadius,s.boxShadow,...edges]);
   let tile=tiles.get(key);
   if(!tile){
    tile={w,h,pad,backdrop,slice};
    tiles.set(key,tile);
    jobs.push({el:target,tile,r:slice?{width:w,height:h}:r,flat});
   }
   return tile;
  }
  const tile=decorated&&!control?allocate(el,'normal'):null;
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
  if(el.tagName==='BUTTON'&&el.hasAttribute('data-states')){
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
  if(image&&tile)fail('wrap image or use data-static');
  const track=tracks.get(el);
  const affine=transforms.has(el)||states.some(({pose:p})=>p.b||p.c||p.tx||p.ty||p.a<0||p.d<0||
   (p.a!==1&&p.px!==.5)||(p.d!==1&&p.py!==.5))||!!track?.frames.some(f=>f.pose.b||f.pose.c);
  if(affine&&(row||clip||el===screen))fail('transform an inner wrapper instead of main, a repeated root or data-clip');
  if(!affine&&track)for(const f of track.frames)delete f.pose;
  const children=flat||control||typography?[]:Array.from(el.children).filter(c=>!c.dataset.viceCopy&&!layers.includes(c)).map(c=>walk(c,r,list));
  if(layoutRule?.mode==='grid'&&layoutRule.columns&&children.some(c=>c.itemRule?.span>layoutRule.columns))
   fail('grid-column span exceeds explicit column count');
  if(children.some(c=>c.z)){
   if(flow||repeat)fail('use z-index inside an individual row instead of sorting a list');
   if(live){
    layoutRule.ordered=true;
    children.forEach((c,i)=>{if(c.itemRule)c.itemRule.order=i});
   }
   children.sort((a,b)=>a.z-b.z);
  }
  const nextTheme=el.hasAttribute('data-next-theme');
  if(nextTheme&&(!themes.length||el.tagName!=='BUTTON'))fail('data-next-theme requires a button and declared themes');
  if(themes.length&&(paintFrames.length||unfiltered))fail('theme variants do not support animated paint or filter toggles');
  return {id,nextTheme,z,pin,text,timeline,paused:el.dataset.timeline==='paused',replay,toggle,latched:toggle&&el.getAttribute('aria-pressed')==='true',transitionDelay:delays.get(el)||0,typography,typeStyle,unfiltered,filterButton:toggles[0]?.id,affine,pose:affine?(transforms.get(el)||identity):undefined,paintFrames,hoverFrames,clip,layoutRule,itemRule,button:el.tagName==='BUTTON',image,tile,alpha:+s.opacity,states,duration:durations.get(el)||0,track:tracks.get(el),flow,list,
   repeat,row,field,loc,drag,upper:el.hasAttribute('data-upper'),hidden:el.hasAttribute('data-hidden'),
   gapX:parseFloat(s.columnGap)||0,gapY:parseFloat(s.rowGap)||0,control,disabled:!!el.disabled,
   value:el.value||'',checked:!!el.checked,placeholder:el.placeholder||'',min:+el.min||0,max:el.max?+el.max:100,step:el.step==='any'?0:+el.step||1,
   options:el.options?Array.from(el.options,o=>o.text):[],index:el.selectedIndex||0,
   x:r.left-parent.left,y:r.top-parent.top,w:r.width,h:r.height,bg:color(s.backgroundColor),ink:color(s.color),size:parseFloat(s.fontSize),
   family:s.fontFamily.split(',')[0].replace(/["']/g,''),spacing:parseFloat(s.letterSpacing)||0,wrap:s.whiteSpace!='nowrap'&&(!typography||s.whiteSpace!=='pre'),bold:+s.fontWeight>=600,align:typography&&s.textAlign==='end'?'right':s.textAlign,
   children};
 }
 const layout=walk(screen,bounds);
 layout.widths=[1920,...(screen.dataset.widths||'').split(/\s+/).filter(Boolean).map(Number)];
 if(layout.widths.some(w=>!Number.isInteger(w)||w<640||w>4096)||layout.widths.length>6)throw Error('Invalid data-widths');
 layout.themes=themes;
 layout.version='0.4.12';
 const packed=pack();
 layout.atlasWidth=packed.w;layout.atlasHeight=packed.h;layout.tiles=tiles.size;
 if(paint){
  // Keep selector ancestry and inherited variables. Hidden ancestors still lay out.
  const style=document.createElement('style');
  style.textContent='* , *::before, *::after {visibility:hidden!important;animation:none!important;transition:none!important} html,body{background:none!important;overflow:hidden!important} [data-paint], [data-paint]::before,[data-paint]::after,[data-paint][data-static] *,[data-paint][data-static] *::before,[data-paint][data-static] *::after{visibility:visible!important}';
  style.textContent+=' [data-paint][data-composite] :is([data-layer],[data-layer] *),[data-paint][data-composite] :is([data-layer],[data-layer] *)::before,[data-paint][data-composite] :is([data-layer],[data-layer] *)::after{visibility:visible!important}';
  style.textContent+=' [data-vice-off] :is([data-layer],[data-layer] *),[data-vice-off] :is([data-layer],[data-layer] *)::before,[data-vice-off] :is([data-layer],[data-layer] *)::after{filter:none!important;backdrop-filter:none!important;mix-blend-mode:normal!important;background-blend-mode:normal!important}';
  document.head.append(style);
  for(const {el,tile:t,r,flat} of jobs){
   el.setAttribute('data-paint','');
   el.style.cssText+=';position:fixed!important;inset:auto!important;margin:0!important;box-sizing:border-box!important;opacity:1!important;left:'+(t.x+t.pad)+'px!important;top:'+(t.y+t.pad)+'px!important;width:'+r.width+'px!important;height:'+r.height+'px!important;';
   // Padding and minimum sizes can push the far borders outside a nine-slice tile.
   if(t.slice)el.style.cssText+=';padding:0!important;min-width:0!important;min-height:0!important';
   if(!flat&&!el.hasAttribute('data-composite'))el.style.webkitTextFillColor='transparent';
  }
 }
 return layout;
}
const json=mode==='validate'&&process.argv.includes('--json');
const report={screen:name,source,ok:false,profiles:[],issues:[]};
let current={}, original='';
function sourceLine(id){
 if(!id)return null;
 const matches=[...original.matchAll(/\sid\s*=\s*["']([^"']+)["']/gi)].filter(m=>m[1]===id);
 return matches.length===1?original.slice(0,matches[0].index+1).split('\n').length:null;
}
try{
 let variant='',outputName=name;
 original=fs.readFileSync(mode==='validate'&&process.argv.includes('--stdin')?0:source,'utf8');
 if(!original.includes('</body>'))throw Error('Expected closing </body> for compiler injection');
 const html=original.replace('<link rel="stylesheet" href="library.css">',()=>'<style>'+fs.readFileSync(path.join(path.dirname(source),'library.css'),'utf8')+'</style>').replace('<head>', '<head><base href="'+pathToFileURL(path.resolve(source)).href+'">');
 const temp=path.join(tmp,'index.html');
 function run(kind,w,h){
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
  const inject=kind==='browser-narrow'?'<style>#board{width:940px!important}</style>':kind==='browser-off'?'<script>for(const panel of document.querySelectorAll("[data-composite]"))panel.setAttribute("data-vice-off","")</script>':kind==='browser'||mid?snapshot:'<script>window.addEventListener("load",async()=>{await document.fonts.ready;let issues=[];try{if(!'+shot+')issues=('+audit.toString()+')();const layout=('+extract.toString()+')('+shot+');if(!'+shot+')document.body.textContent="VICE_START"+encodeURIComponent(JSON.stringify({layout,issues,theme:document.querySelector("main")?.dataset.theme}))+"VICE_END"}catch(e){document.body.textContent="VICE_START"+encodeURIComponent(JSON.stringify({error:e.message,issues}))+"VICE_END"}})</script>';
  const switchTheme=variant?'<script>document.querySelector("main").dataset.theme="'+variant+'"</script>':'';
  fs.writeFileSync(temp,html.replace('</body>',switchTheme+inject+'</body>'));
  const png=path.join(tmp,kind+'.png');
  const result=spawnSync(browser,['--headless','--no-first-run','--disable-extensions','--force-device-scale-factor=1','--hide-scrollbars','--default-background-color=00000000','--window-size='+w+','+h,'--user-data-dir='+path.join(tmp,'profile'),shot?'--screenshot='+png:'--dump-dom','--virtual-time-budget=3000',pathToFileURL(temp).href],{encoding:'utf8',timeout:30000,windowsHide:true,maxBuffer:8000000});
  if(result.status!==0)throw result.error||Error(result.stderr);
  if(!shot)return result.stdout;
  const bytes=fs.readFileSync(png);
  if(bytes.readUInt32BE(16)!==w||bytes.readUInt32BE(20)!==h)throw Error('Unexpected screenshot dimensions');
  fs.writeFileSync(out+'/'+outputName+'-'+kind+'.png',bytes);
 }
 function read(width){
 current={width,theme:variant||null};
 const dom=run('layout',width,Math.round(width*9/16));
 const data=dom.match(/VICE_START(%7B[^<]+?)VICE_END/);
 if(!data)throw Error('No layout returned from browser');
 const {layout,error,issues,theme}=JSON.parse(decodeURIComponent(data[1]));
 current.theme=theme||variant||null;
 for(const item of issues){
  const line=sourceLine(item.id);
  report.issues.push({...current,...item,line});
  if(!json)console.error(source+(line?':'+line:'')+' '+width+' '+item.code+' '+(item.id||item.tag)+' '+item.property+' '+item.message);
 }
 if(issues.some(i=>i.severity==='error'))throw Error('DOM validation failed');
 if(error)throw Error(error);
 report.profiles.push({...current,tiles:layout.tiles,atlas:[layout.atlasWidth,layout.atlasHeight]});
 return layout;
 }
 const layout=read(1920);
 const alternatives=layout.widths.slice(1).map(read);
 let buttons=0;
 function bind(base,others,root){
  if(base.button)buttons++;
  if(others.some(n=>!n||n.id!==base.id||n.children.length!==base.children.length))
   throw Error('Different DOM across widths at '+base.id);
  const boxes=[base,...others].map(n=>n.pin||({x:n.x,y:n.y,w:n.w,h:n.h,gapX:n.gapX,gapY:n.gapY,
   cellW:n.flow==='row'?n.children[0]?.w:0,cellH:n.flow==='row'?n.children[0]?.h:0}));
  const profiles=[base,...others];
  if(base.typography&&others.some(n=>JSON.stringify(n.typeStyle)!==JSON.stringify(base.typeStyle)||n.size!==base.size||n.spacing!==base.spacing))
   throw Error(base.id+': keep typography settings consistent across width profiles');
  if(others.some(n=>n.affine!==base.affine||JSON.stringify(n.pose)!==JSON.stringify(base.pose)||
     (base.affine&&JSON.stringify(n.states.map(s=>s.pose))!==JSON.stringify(base.states.map(s=>s.pose)))))
   throw Error(base.id+': keep transforms identical across width profiles');
  if(profiles.some(n=>!!n.pin!==!!base.pin||!!n.itemRule!==!!base.itemRule||!!n.layoutRule!==!!base.layoutRule))
   throw Error(base.id+': keep the same layout hierarchy across profiles');
  if(base.layoutRule)base.layouts=profiles.map(n=>n.layoutRule);
  if(base.itemRule)base.items=profiles.map(n=>n.itemRule);
  delete base.layoutRule;
  delete base.itemRule;
  if((base.layouts&&others.length)||boxes.some(b=>JSON.stringify(b)!==JSON.stringify(boxes[0]))){
   if(root||base.track)throw Error(base.id+': keep main and animated nodes fixed across profiles');
   base.boxes=boxes;
  }
  base.children.forEach((c,i)=>bind(c,others.map(n=>n.children[i]),false));
 }
 // Palettes may change colours and atlas pixels but not layout, behaviour or text.
 function compatible(a,b){
  const ignore=new Set(['ink','bg','tile','children','states','hoverFrames','atlasWidth','atlasHeight','tiles']);
  for(const key of Object.keys(a))if(!ignore.has(key)&&JSON.stringify(a[key])!==JSON.stringify(b[key]))
   throw Error(variant+' changes '+key+' on '+a.id);
  if(a.children.length!==b.children.length||a.states.length!==b.states.length||
     a.tile?.slice!==b.tile?.slice||a.tile?.pad!==b.tile?.pad||a.hoverFrames.length!==b.hoverFrames.length||
     (!a.tile&&!a.button&&!a.image&&Boolean(a.bg.a)!==Boolean(b.bg.a)))
   throw Error(variant+' changes structure on '+a.id);
  a.states.forEach((state,i)=>{
   const other=b.states[i];
   if(state.alpha!==other.alpha||JSON.stringify(state.pose)!==JSON.stringify(other.pose))
    throw Error(variant+' changes button geometry on '+a.id);
  });
  a.children.forEach((child,i)=>compatible(child,b.children[i]));
 }
 for(const theme of layout.themes.slice(1)){
  variant=theme;
  outputName=name+'-'+theme;
  const alt=read(1920);
  compatible(layout,alt);
  layout.widths.slice(1).forEach((width,i)=>compatible(alternatives[i],read(width)));
  if(mode==='build'){
   run('browser',alt.w,alt.h);
   if(alt.tiles)run('atlas',alt.atlasWidth,alt.atlasHeight);
   fs.writeFileSync(out+'/'+outputName+'.json',JSON.stringify(alt,null,2));
  }
 }
 variant='';
 outputName=name;
 current={};
 bind(layout,alternatives,true);
 if(mode==='build'){
  run('browser',layout.w,layout.h);
  if(name==='Layout')run('browser-narrow',layout.w,layout.h);
  if(name==='Filters')run('browser-off',layout.w,layout.h);
  if(['Effects','Transforms','Motion'].includes(name))run('browser-mid',layout.w,layout.h);
  if(layout.tiles)run('atlas',layout.atlasWidth,layout.atlasHeight);
  fs.writeFileSync(out+'/'+name+'.json',JSON.stringify(layout,null,2));
 }
 Object.assign(report,{ok:true,version:layout.version,buttons});
 if(!json)console.log(name,layout.w,layout.h,'buttons:',buttons,'atlas tiles:',layout.tiles);
}catch(e){
 if(!json)throw e;
 const id=e.message.match(/^([-\w]+): /)?.[1]||null;
 if(!report.issues.some(i=>i.severity==='error'))report.issues.push({...current,id,line:sourceLine(id),severity:'error',code:'VUI100',message:e.message});
 process.exitCode=1;
}finally{
 if(json)console.log(JSON.stringify(report));
 fs.rmSync(tmp,{recursive:true,force:true,maxRetries:3})}
