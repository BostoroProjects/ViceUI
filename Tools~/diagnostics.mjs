// Names every element of the exported tree that has no id, before audit() and extract() run in the page.
// A generated id is the nearest explicit id above (or "main") followed by the tag path below it, a tag counted
// among its siblings from the second on: main.header.h1, cards.article-2.p. It depends only on the structure, so
// themes and window sizes of one document give the same ids, and the dots keep it apart from author ids, which
// allow only letters, digits, _ and -. Inline parts of a text block (strong, em, span…) stay without ids, as do
// the insides of data-static, controls and composite layers. Returns the generated ids in document order.
export function autoIds(){
 const main=document.querySelector('main');
 if(!main||document.querySelectorAll('main').length!==1)return [];
 // A plain page whose <main> follows the window (no data-fit, no data-widths, no width or height in px from the
 // author) is laid out like data-fit="adaptive": at 1920×1080 reference pixels, scaled to the window. A canvas
 // drawn at a fixed size keeps the fixed mode. data-vice-fit records that the mode was chosen here.
 if(!main.dataset.fit&&main.dataset.widths===undefined){
  let fixed=false;
  const sized=style=>['width','height'].some(k=>/^\d+(\.\d+)?px$/.test(style.getPropertyValue(k).trim()));
  (function scan(list){
   for(const rule of list){
    if(rule instanceof CSSStyleRule){try{if(main.matches(rule.selectorText)&&sized(rule.style))fixed=true}catch{}}
    if(rule.cssRules)scan(rule.cssRules);
   }
  })([...document.styleSheets].flatMap(sheet=>{try{return [...sheet.cssRules]}catch{return []}}));
  if(sized(main.style))fixed=true;
  if(!fixed){main.dataset.fit='adaptive';main.setAttribute('data-vice-fit','')}
 }
 for(const b of main.querySelectorAll('button[aria-pressed]:not([data-toggle])')){
  b.setAttribute('data-states',''); b.setAttribute('data-toggle','');
 }
 for(const d of main.querySelectorAll('details')){
  const summary=d.querySelector(':scope>summary');
  if(!summary)continue;
  if(!d.open)for(const body of d.children)if(body!==summary)body.setAttribute('data-hidden','');
  d.open=true;
 }
 for(const dialog of main.querySelectorAll('dialog:not([open])')){
  dialog.setAttribute('data-hidden','');dialog.open=true;
 }
 const made=[];
 const SKIP=['SCRIPT','TEMPLATE','STYLE','LINK','META','NOSCRIPT'];
 const INLINE=['SPAN','STRONG','B','EM','I','U','S','SMALL','SUB','SUP','BR','MARK','CODE','DEL','INS','Q','ABBR','DFN','KBD','SAMP','VAR','CITE','TIME','DATA','A','BDI','BDO','WBR'];
 const name=(el,id)=>{el.id=id;el.setAttribute('data-vice-auto','');made.push(id)};
 // Loose text next to boxes (<li>Item<ul>…</ul></li>, <div>Price <b>12</b><button>Buy</button></div>) becomes
 // its own text node: each run of text and inline formatting is wrapped in a span, which then gets a name below.
 // A block of text with inline formatting only stays one text node, as before.
 const inlineOnly=c=>INLINE.includes(c.tagName)&&!c.id&&getComputedStyle(c).display.startsWith('inline');
 for(const el of [main,...main.querySelectorAll('*')]){
  if(el.closest('[data-static],input,select,textarea,[data-type]')||SKIP.includes(el.tagName)||el.matches('button'))continue;
  const kids=[...el.childNodes];
  if(!kids.some(n=>n.nodeType===3&&n.textContent.trim()))continue;
  const elements=kids.filter(n=>n.nodeType===1&&!SKIP.includes(n.tagName));
  if(!elements.length||elements.every(c=>c.tagName==='BR')||elements.every(inlineOnly)&&!/flex|grid/.test(getComputedStyle(el).display))continue;
  let run=[];
  const flush=()=>{
   if(run.some(n=>n.textContent.trim())){
    const span=document.createElement('span');
    span.setAttribute('data-vice-text','');
    el.insertBefore(span,run[0]);
    for(const n of run)span.appendChild(n);
   }
   run=[];
  };
  for(const n of kids){
   if(n.nodeType===3||n.nodeType===1&&inlineOnly(n))run.push(n);
   else flush();
  }
  flush();
 }
 function textBlock(el){
  const all=[...el.querySelectorAll('*')];
  return all.length&&all.every(c=>INLINE.includes(c.tagName)&&!c.id&&getComputedStyle(c).display.startsWith('inline'))&&
   all.some(c=>c.tagName!=='BR')&&!/flex|grid/.test(getComputedStyle(el).display)&&el.textContent.trim();
 }
 function visit(el,anchor,path){
  if(!el.id)name(el,anchor+(path.length?'.'+path.join('.'):''));
  else if(!el.hasAttribute('data-vice-auto')){anchor=el.id;path=[]}
  if(el.matches('[data-static],input,select,textarea'))return;
  if(el.hasAttribute('data-type')||el.children.length&&[...el.children].every(c=>c.tagName==='BR'))return;
  if(textBlock(el))return;
  const count={};
  for(const child of el.children){
   if(SKIP.includes(child.tagName))continue;
   if(el.hasAttribute('data-composite')&&child.hasAttribute('data-layer'))continue;
   const tag=child.localName;
   count[tag]=(count[tag]||0)+1;
   visit(child,anchor,[...path,tag+(count[tag]>1?'-'+count[tag]:'')]);
  }
 }
 if(!main.id)name(main,'main');
 visit(main,main.id,[]);
 return made;
}

// Recognition for plain pages (main laid out adaptively by default, or <main data-auto>): what an author of a 0.4
// screen marks by hand is read from the HTML and CSS. A button whose own :hover, :focus, :focus-visible, :active or
// :disabled rule exists gets data-states; a flex or grid container that Unity can lay out again gets data-layout.
// Explicit attributes win, and screens written with them get nothing added. A container left static is returned
// with the reason, so the report can say why its items will not move in Unity.
export function autoBehaviour(){
 const result={states:[],layouts:[],blocks:[],tables:[],static:[],clips:[],scrolls:[],unclipped:[]};
 const main=document.querySelector('main');
 if(!main||document.querySelectorAll('main').length!==1)return result;
 // visibility:hidden keeps the box's place but draws nothing: the box is exported drawn (to capture its look) and
 // marked data-vice-invisible, Unity hides it with a CanvasGroup. A box made visible inside a hidden one is marked
 // data-vice-revealed (Unity cannot show it while its group is hidden).
 const seen=new Map([main,...main.querySelectorAll('*')].map(e=>[e,getComputedStyle(e).visibility]));
 for(const el of main.querySelectorAll('*')){
  if(el.closest('[data-hidden]'))continue;
  const v=seen.get(el),pv=seen.get(el.parentElement);
  if(v==='hidden'&&pv!=='hidden')el.setAttribute('data-vice-invisible','');
  else if(v==='visible'&&pv==='hidden')el.setAttribute('data-vice-revealed','');
 }
 for(const el of main.querySelectorAll('[data-vice-invisible]'))el.style.setProperty('visibility','visible','important');
 const autoLayout=main.hasAttribute('data-vice-fit')||main.hasAttribute('data-auto');
 if(!autoLayout&&!main.hasAttribute('data-interaction'))return result;
 const STATE=/:(hover|focus|focus-visible|active|disabled)(?![-\w])/g;
 // A grid whose items are not simply flowed row by row (areas, explicit rows, lines, spans across rows, dense or
 // column flow): its items keep the cells Chrome resolved (itemRule.area).
 const placedGrid=el=>{const s=getComputedStyle(el),m=el.computedStyleMap();
  return m.get('grid-template-rows')?.toString()!=='none'||s.gridTemplateAreas!=='none'||s.gridAutoFlow!=='row'||
   [...el.children].some(c=>{const cs=getComputedStyle(c);return cs.position!=='absolute'&&((cs.gridColumn!=='auto'&&!/^span \d+( \/ auto)?$/.test(cs.gridColumn))||cs.gridRow!=='auto')})};
 const selectors=[];
 const split=text=>{const out=[];let depth=0,start=0;for(let i=0;i<text.length;i++){const c=text[i];if(c==='('||c==='[')depth++;else if(c===')'||c===']')depth--;else if(c===','&&!depth){out.push(text.slice(start,i));start=i+1}}out.push(text.slice(start));return out.map(t=>t.trim()).filter(Boolean)};
 (function scan(list){
  for(const rule of list){
   if(rule instanceof CSSStyleRule&&STATE.test(rule.selectorText))for(const sel of split(rule.selectorText))if(sel.match(STATE))selectors.push(sel.replace(STATE,''));
   STATE.lastIndex=0;
   if(rule.cssRules)scan(rule.cssRules);
  }
 })([...document.styleSheets].flatMap(sheet=>{try{return [...sheet.cssRules]}catch{return []}}));
 for(const button of main.querySelectorAll('button:not([data-states])')){
  if(button.closest('[data-static]'))continue;
  // A state rule on the button's ::before or ::after changes the button too (its states are baked with them).
  if(selectors.some(sel=>{try{return button.matches(sel.replace(/::?(before|after)\s*$/,'')||'*')}catch{return false}})){
   button.setAttribute('data-states','');button.setAttribute('data-vice-states','');result.states.push(button.id);
  }
 }
 if(!autoLayout)return result;
 // Block flow: a block whose children are boxes stacked one under another (block, flex, grid, list items, loose text
 // already wrapped by autoIds) is laid out again as a column, with the spaces Chrome measured between them, so a
 // longer text or a hidden section moves what follows. Floats, inline content and tables keep their place.
 const BLOCKS=['block','flow-root','flex','grid','list-item','table'];
 for(const el of [main,...main.querySelectorAll('*')]){
  if(el.hasAttribute('data-layout')||el.hasAttribute('data-flow')||el.closest('[data-static]')||el.matches('button,input,select,textarea,table,thead,tbody,tfoot,tr,td,th,img'))continue;
  const s=getComputedStyle(el);
  if(!['block','flow-root','list-item'].includes(s.display)||el.hasAttribute('data-bleed'))continue;
  const kids=[...el.children].filter(c=>!['SCRIPT','TEMPLATE','STYLE','LINK','META','NOSCRIPT'].includes(c.tagName));
  if(!kids.length||[...el.childNodes].some(n=>n.nodeType===3&&n.textContent.trim()))continue;
  let why='';
  const flowKids=kids.filter(c=>!['absolute','fixed'].includes(getComputedStyle(c).position)&&getComputedStyle(c).display!=='none');
  if(!flowKids.length)continue;
  const inlineBox=c=>!BLOCKS.includes(getComputedStyle(c).display)&&!c.hasAttribute('data-vice-text');
  for(const [k,c] of flowKids.entries()){
   const cs=getComputedStyle(c);
   if(cs.float!=='none'){why=c.localName+' floats';break}
   // An inline-level box (a button, an inline-block) may stand alone on its line between blocks.
   if(inlineBox(c)&&(k>0&&inlineBox(flowKids[k-1])||k<flowKids.length-1&&inlineBox(flowKids[k+1]))){why=c.localName+' shares its line with another inline box';break}
   if(inlineBox(c)&&!/^inline-(block|flex|grid|table)$/.test(cs.display)){why=c.localName+' is display:'+cs.display;break}
   if(!['static','relative','sticky'].includes(cs.position)){why=c.localName+' is position:'+cs.position;break}
   if(c.getAnimations().length){why=c.localName+' is animated';break}
  }
  if(why){if(flowKids.length>1){result.static.push({id:el.id,why});el.setAttribute('data-vice-static',why)}continue}
  // Absolutely positioned children need their containing block as parent (a positioned block); fixed ones are placed
  // against the screen wherever they are.
  if(kids.some(c=>getComputedStyle(c).position==='absolute')&&s.position==='static')continue;
  el.setAttribute('data-layout','');el.setAttribute('data-vice-block','');result.blocks.push(el.id);
 }
 // Tables: the table, its row groups and its rows are live (data-vice-table). Rows stack with the spacing Chrome
 // measured, cells keep Chrome's column widths and stretch to the tallest cell of their row, so a longer text, an
 // added or a hidden row moves what follows. Columns are not measured again (table-layout:fixed in effect).
 for(const table of main.querySelectorAll('table')){
  if(table.closest('[data-static]')||table.hasAttribute('data-layout')||table.parentElement.closest('table'))continue;
  const rows=[...table.rows];
  let why='';
  if(table.caption)why='table has a caption';
  else if(rows.some(r=>[...r.cells].some(c=>c.rowSpan>1)))why='a cell spans rows (rowspan)';
  else if(getComputedStyle(table).display!=='table')why='table is display:'+getComputedStyle(table).display;
  else if(rows.some(r=>getComputedStyle(r).display!=='table-row'||[...r.cells].some(c=>getComputedStyle(c).display!=='table-cell')))why='rows or cells are not displayed as table rows and cells';
  else if(rows.some(r=>r.parentElement===table))why='rows outside a row group';
  else if(table.querySelector('table'))why='a table inside a cell';
  if(why){result.static.push({id:table.id,why});table.setAttribute('data-vice-static',why);continue}
  for(const el of [table,...table.tBodies,table.tHead,table.tFoot,...rows].filter(Boolean)){el.setAttribute('data-layout','');el.setAttribute('data-vice-table','')}
  result.tables.push(table.id);
  if(getComputedStyle(table).tableLayout!=='fixed'&&table.querySelector('[data-field],[data-loc],[data-list],[data-langs]'))(result.autoTables||=[]).push(table.id);
 }
 const ok=(v,list)=>list.includes(v.replace(/^flow-/,'flex-'));
 for(const el of main.querySelectorAll('*')){
  if(el.hasAttribute('data-layout')||el.hasAttribute('data-flow')||el.closest('[data-static]')||el.matches('button,input,select,textarea'))continue;
  const s=getComputedStyle(el);
  if(!/^(flex|grid|inline-flex|inline-grid)$/.test(s.display)||!el.children.length)continue;
  let why='';
  const grid=s.display.endsWith('grid');
  if(s.display.startsWith('inline'))why='inline-'+(grid?'grid':'flex')+' container';
  else if(!grid&&!(['row','column'].includes(s.flexDirection)&&['nowrap','wrap','wrap-reverse'].includes(s.flexWrap)||['column','row-reverse','column-reverse'].includes(s.flexDirection)&&s.flexWrap==='nowrap'))why='flex-direction '+s.flexDirection+' with flex-wrap '+s.flexWrap;
  else if(!ok(s.justifyContent,['normal','start','end','flex-start','flex-end','center','space-between','space-around','space-evenly']))why='justify-content '+s.justifyContent;
  else if(!ok(s.alignItems,['normal','start','end','flex-start','flex-end','center','stretch',...(s.flexDirection==='row'&&s.flexWrap==='nowrap'?['baseline']:[])]))why='align-items '+s.alignItems;
  else if(el.hasAttribute('data-bleed'))why='data-bleed';
  else if(grid&&placedGrid(el)){
   // A placed grid: areas, lines, row spans, dense or column flow. Chrome resolves the places; Unity keeps them and
   // sizes the tracks again (px, fr, auto).
   const tracks=k=>{const v=el.computedStyleMap().get(k)?.toString()||'none';if(v==='none')return true;
    let t=v.replace(/\[[^\]]*\]/g,' '),prev;do{prev=t;t=t.replace(/repeat\(\d+,([^()]*(\([^()]*\)[^()]*)*)\)/g,' $1 ')}while(t!==prev);
    return (t.match(/minmax\([^)]*\)|\S+/g)||[]).every(x=>/^([\d.]+(px|fr)|auto|min-content|max-content|minmax\(\s*([\d.]+px|auto|0)\s*,\s*[\d.]+(px|fr)\s*\))$/.test(x))};
   const autoRepeat=/^repeat\((auto-fill|auto-fit),\s*(minmax\([\d.]+px,\s*1fr\)|[\d.]+px)\)$/.test(el.computedStyleMap().get('grid-template-columns')?.toString()||'');
   if(!autoRepeat&&!tracks('grid-template-columns'))why='grid-template-columns '+s.gridTemplateColumns;
   else if(!tracks('grid-template-rows'))why='grid-template-rows '+el.computedStyleMap().get('grid-template-rows');
   else if(!/^([\d.]+px|auto)$/.test(el.computedStyleMap().get('grid-auto-rows')?.toString()||''))why='grid-auto-rows '+s.gridAutoRows+' (use px or auto)';
   else if(!['normal','start','stretch','flex-start'].includes(s.justifyContent)||!['normal','start','stretch','flex-start'].includes(s.alignContent))why='justify-content '+s.justifyContent+' / align-content '+s.alignContent;
   else if(el.querySelector(':scope > [data-row]')&&(s.gridAutoFlow.startsWith('column')||[...el.querySelectorAll(':scope > [data-row]')].some(r=>{const rs=getComputedStyle(r);return !/^(auto|span \d+)$/.test(rs.gridColumnStart)||!/^(auto|span \d+)$/.test(rs.gridRowStart)})))why='a data-list whose rows are placed by line or flow by column';
  }
  else if(grid){
   const spec=el.computedStyleMap().get('grid-template-columns')?.toString()||'';
   const parts=spec.split(/\s+/);
   const repeat=/^repeat\((auto-fit|auto-fill|\d+),\s*(?:(\d+(?:\.\d+)?)px|minmax\((\d+(?:\.\d+)?)px,\s*1fr\)|1fr)\)$/.test(spec);
   const explicit=parts.length>0&&parts.every(v=>/^[\d.]+(px|fr)$/.test(v)&&parseFloat(v)>0);
   if(!repeat&&!explicit)why='grid-template-columns '+spec;
   else if(!/^[\d.]+px$/.test(s.gridAutoRows)&&el.computedStyleMap().get('grid-auto-rows')?.toString()!=='auto')why='grid-auto-rows '+s.gridAutoRows+' (use px or auto)';
   else if(s.gridAutoFlow!=='row'||el.computedStyleMap().get('grid-template-rows')?.toString()!=='none')why='grid-auto-flow '+s.gridAutoFlow+' or explicit rows';
  }
  if(!why)for(const c of el.children){
   const cs=getComputedStyle(c);
   if(!['static','relative','absolute','sticky'].includes(cs.position)){why=c.localName+' is position:'+cs.position;break}
   if(c.getAnimations().length){why=c.localName+' is animated';break}
   if(grid&&cs.position!=='absolute'&&[cs.marginLeft,cs.marginRight,cs.marginTop,cs.marginBottom].some(v=>parseFloat(v))){why=c.localName+' has margins in the grid';break}
   if(grid&&cs.position!=='absolute'&&(!['auto','normal','stretch'].includes(cs.alignSelf)||!['auto','normal','stretch'].includes(cs.justifySelf))&&placedGrid(el)){why=c.localName+' is aligned inside its grid area (align-self/justify-self)';break}
  }
  if(why){result.static.push({id:el.id,why});el.setAttribute('data-vice-static',why);continue}
  el.setAttribute('data-layout','');el.setAttribute('data-vice-layout','');result.layouts.push(el.id);
  const clips=s.overflow==='hidden'||s.overflow==='clip'&&s.overflowClipMargin==='0px'&&['Top','Right','Bottom','Left'].every(k=>!parseFloat(s['border'+k+'Width']));
  if(clips&&!el.hasAttribute('data-bleed')){el.setAttribute('data-clip','');el.setAttribute('data-vice-clip','');result.clips.push(el.id)}
 }
 // A live container that scrolls (overflow auto or scroll) becomes a scroll view: its items are laid out in a
 // content box that moves under a mask, as tall or wide as Chrome's scroll area (data-vice-scroll = y, x or both).
 for(const el of main.querySelectorAll('[data-vice-layout],[data-vice-block]')){
  const s=getComputedStyle(el);
  // overflow-y:auto turns a visible overflow-x into auto as well: an axis scrolls when the author asks for scroll, or
  // for auto when its content overflows now; a box that scrolls on neither axis yet scrolls vertically.
  const ox=s.overflowX,oy=s.overflowY;
  if(!/auto|scroll/.test(ox+oy))continue;
  const x=ox==='scroll'||ox==='auto'&&el.scrollWidth>el.clientWidth+1;
  const y=oy==='scroll'||oy==='auto'&&(el.scrollHeight>el.clientHeight+1||!x);
  el.setAttribute('data-vice-scroll',x&&y?'both':x?'x':'y');el.removeAttribute('data-clip');el.removeAttribute('data-vice-clip');
  result.clips=result.clips.filter(id=>id!==el.id);result.scrolls.push(el.id);
 }
 // Clipping and scrolling that nothing above turned into data-clip or data-scroll would draw the overflow in Unity.
 for(const el of main.querySelectorAll('*')){
  if(el.hasAttribute('data-clip')||el.hasAttribute('data-scroll')||el.hasAttribute('data-vice-scroll')||el.closest('[data-static]')||result.unclipped.some(u=>u.id===el.id))continue;
  const s=getComputedStyle(el);
  // clip-path cuts the contents too: Unity clips them to the box (RectMask2D) and to the shape (ViceShape stencil).
  if(s.clipPath!=='none'&&el.children.length&&!el.matches('input,select,textarea,button,img')){el.setAttribute('data-clip','');el.setAttribute('data-vice-clip','');result.clips.push(el.id);continue}
  if(s.overflowX==='visible'&&s.overflowY==='visible')continue;
  if(el.matches('input,select,textarea,button,img'))continue;
  const clips=s.overflow==='hidden'||s.overflow==='clip'&&s.overflowClipMargin==='0px'&&['Top','Right','Bottom','Left'].every(k=>!parseFloat(s['border'+k+'Width']));
  if(clips&&!el.hasAttribute('data-bleed')&&el.children.length){el.setAttribute('data-clip','');el.setAttribute('data-vice-clip','');result.clips.push(el.id);continue}
  if(el.scrollWidth>el.clientWidth+1||el.scrollHeight>el.clientHeight+1)
   result.unclipped.push({id:el.id,why:'overflow '+s.overflowX+' '+s.overflowY+' with content beyond the box; Unity clips boxes with overflow:hidden (data-clip) and scrolls live containers (block, flex or grid)'});
 }
 return result;
}

// List markers. Chrome draws ::marker outside the element tree, so nothing would carry it to Unity. Each visible
// marker becomes a real span with the same text, font and colour: the first inline part of the line for
// list-style-position:inside, an absolutely placed box just left of the item (right:100%) for outside. The item's
// own text then sits beside it (see autoIds, which wraps loose text). Runs before autoIds; an item whose marker
// style cannot be written as text gets data-vice-nomarker with the style, an item bound to game data
// (data-field, data-loc) keeps its text as it is and gets no outside marker.
export function autoMarkers(){
 const main=document.querySelector('main');
 if(!main)return;
 // An inline <svg> is a picture: Chrome paints it and the atlas keeps it (data-static, marked data-vice-svg).
 for(const svg of main.querySelectorAll('svg')){
  if(svg.closest('[data-static]')||svg.parentElement.closest('svg')||svg.querySelector('[data-field],[data-loc],[id][data-row]'))continue;
  svg.setAttribute('data-static','');svg.setAttribute('data-vice-svg','');
 }
 // display:contents makes no box: its children belong to its parent's layout. The element is taken out of the tree
 // (its children move up, keeping the inherited text styles they had), so every later step sees the boxes Chrome
 // laid out. A child whose box moves by that is marked data-vice-contents (VUI070: a selector depended on the parent).
 for(const el of [...main.querySelectorAll('*')].filter(e=>getComputedStyle(e).display==='contents').reverse()){
  if(el.matches('button,input,select,textarea,[data-list],[data-row],[data-field],[data-loc],[data-states]'))continue;
  const INHERITED=['color','font-family','font-size','font-style','font-weight','font-stretch','line-height','letter-spacing','word-spacing','text-align','text-transform','white-space','visibility','direction','-webkit-text-fill-color'];
  const kids=[...el.childNodes].map(n=>{
   if(n.nodeType===3&&n.textContent.trim()){const span=document.createElement('span');n.replaceWith(span);span.append(n);return span}
   return n;
  });
  const before=new Map(),styles=new Map();
  for(const k of kids)if(k.nodeType===1){before.set(k,k.getBoundingClientRect());const cs=getComputedStyle(k);styles.set(k,INHERITED.map(p=>[p,cs.getPropertyValue(p)]))}
  el.replaceWith(...kids);
  for(const [k,list] of styles)for(const [p,v] of list)if(getComputedStyle(k).getPropertyValue(p)!==v)k.style.setProperty(p,v);
  for(const [k,r] of before){const q=k.getBoundingClientRect();if(Math.abs(q.left-r.left)+Math.abs(q.top-r.top)+Math.abs(q.width-r.width)+Math.abs(q.height-r.height)>.5)k.setAttribute('data-vice-contents',el.id||el.localName)}
 }
 const roman=(n,upper)=>{const t=[[1000,'m'],[900,'cm'],[500,'d'],[400,'cd'],[100,'c'],[90,'xc'],[50,'l'],[40,'xl'],[10,'x'],[9,'ix'],[5,'v'],[4,'iv'],[1,'i']];let r='';for(const [v,c] of t)while(n>=v){r+=c;n-=v}return upper?r.toUpperCase():r};
 const alpha=(n,upper)=>{let r='';while(n>0){n--;r=String.fromCharCode(97+n%26)+r;n=Math.floor(n/26)}return upper?r.toUpperCase():r};
 const format=(type,n)=>{
  if(/^["']/.test(type))return type.slice(1,-1);
  switch(type){
   case 'disc':return '\u2022 ';case 'circle':return '\u25E6 ';case 'square':return '\u25AA ';
   case 'decimal':return n+'. ';case 'decimal-leading-zero':return (n<10&&n>=0?'0':'')+n+'. ';
   case 'lower-alpha':case 'lower-latin':return n>0?alpha(n,false)+'. ':null;
   case 'upper-alpha':case 'upper-latin':return n>0?alpha(n,true)+'. ':null;
   case 'lower-roman':return n>0&&n<4000?roman(n,false)+'. ':null;case 'upper-roman':return n>0&&n<4000?roman(n,true)+'. ':null;
   default:return null;
  }
 };
 const counters=new Map(),made=[];
 for(const li of main.querySelectorAll('li')){
  const s=getComputedStyle(li);
  if(s.display!=='list-item'||li.closest('[data-static]'))continue;
  const list=li.parentElement;
  if(!counters.has(list)){
   const reversed=list.tagName==='OL'&&list.reversed;
   const items=[...list.children].filter(c=>c.tagName==='LI');
   counters.set(list,{n:list.tagName==='OL'&&list.hasAttribute('start')?list.start:reversed?items.length:1,step:reversed?-1:1});
  }
  const c=counters.get(list);
  if(li.hasAttribute('value'))c.n=li.value;
  const n=c.n;c.n+=c.step;
  if(s.listStyleType==='none'||s.listStyleImage!=='none'&&s.listStyleImage)continue;
  const text=format(s.listStyleType,n);
  if(text===null){li.setAttribute('data-vice-nomarker',s.listStyleType);continue}
  const outside=s.listStylePosition!=='inside';
  if(outside&&(li.hasAttribute('data-field')||li.hasAttribute('data-loc'))){li.setAttribute('data-vice-nomarker','bound');continue}
  // An outside marker is brought into the item's box (Unity keeps children inside their parent): the box grows to
  // the left by the marker width and its padding grows as much, so text and marker stay where Chrome drew them.
  // A visible box would show the growth, so a decorated item keeps no outside marker.
  const decorated=parseFloat(s.borderLeftWidth)||parseFloat(s.borderTopWidth)||!/rgba\(0, 0, 0, 0\)|transparent/.test(s.backgroundColor)||
   s.backgroundImage!=='none'||s.boxShadow!=='none'||s.outlineStyle!=='none';
  if(outside&&decorated){li.setAttribute('data-vice-nomarker','decorated');continue}
  // Chrome's marker box is measured, not guessed: a zero-width probe at the start of the item moves by the marker
  // width when the marker is inside the line. Outside, the box ends where the content starts.
  const probe=document.createElement('span');
  probe.style.cssText='all:unset!important;display:inline-block!important;width:0!important;height:0!important';
  li.insertBefore(probe,li.firstChild);
  const lines=Math.round(li.getBoundingClientRect().height/(parseFloat(s.lineHeight)||parseFloat(s.fontSize)*1.2));
  const before=li.style.listStylePosition,type=li.style.listStyleType;
  li.style.listStyleType='none';
  const start=probe.getBoundingClientRect().left;
  li.style.listStyleType=type;li.style.listStylePosition='inside';
  const width=probe.getBoundingClientRect().left-start;
  li.style.listStylePosition=before;
  probe.remove();
  if(!(width>0)){li.setAttribute('data-vice-nomarker','unmeasured');continue}
  // An inside marker on an item of several lines indents the first line only; it stays a part of the text there.
  const box=outside||lines<=1;
  const m=getComputedStyle(li,'::marker');
  const span=document.createElement('span');
  span.setAttribute('data-vice-marker','');
  span.textContent=box?text.replace(/ +$/,''):text;
  span.style.cssText='white-space:pre;font:'+m.font+';color:'+m.color+';letter-spacing:normal;'+
   (box?'position:absolute;width:'+width+'px;left:'+s.paddingLeft+';top:'+s.paddingTop+';line-height:'+s.lineHeight:'');
  made.push([li,span,outside,box,width,s.position,parseFloat(s.marginLeft),parseFloat(s.paddingLeft)]);
 }
 // Insert after reading every style, so the counters and computed styles above saw the original list.
 for(const [li,span,outside,box,width,position,margin,padding] of made){
  li.style.listStyleType='none';
  li.insertBefore(span,li.firstChild);
  if(box){
   if(position==='static')li.style.position='relative';
   if(outside)li.style.marginLeft=(margin-width)+'px';
   li.style.paddingLeft=(padding+width)+'px';
  }
 }
}

// Serialized into the same browser document as extract(), after component expansion.
export function audit(){
 const issues=[], main=document.querySelector('main');
 function issue(el,code,severity,property,message){
  const instance=el?.closest('[data-vice-component]');
  issues.push({code,severity,id:el?.id||null,tag:el?.localName||null,property,message,
   component:instance?.dataset.viceComponent||null,instance:instance?.id||null,value:el?.getAttribute(property)??null});
 }
 if(document.documentElement.dataset.viceError||main?.querySelector('vice-use,template[data-repeat]'))return issues;
 if(document.querySelectorAll('main').length!==1){
  const mains=document.querySelectorAll('main').length;
  const roots=[...document.body.children].filter(c=>!['SCRIPT','TEMPLATE','STYLE','LINK','META','NOSCRIPT'].includes(c.tagName));
  issue(mains?document.querySelectorAll('main')[1]:roots[0],'VUI001','error','main',mains>1?
   'Provide exactly one main element: the document has '+mains+'. The exported screen is the one <main>; other parts belong inside it or in another document':
   roots.length===1?'Provide exactly one main element: the screen root here is <'+roots[0].localName+(roots[0].id?' id="'+roots[0].id+'"':'')+(roots[0].className?' class="'+roots[0].className+'"':'')+'>. Change that tag to <main> (selectors by class and id keep working; a selector by the old tag name must name main) — only <main> is exported, so a page whose root is another element is not picked up silently':
   'Provide exactly one main element: wrap the screen in <main>; the body has '+roots.length+' top-level elements and only what is inside <main> is exported');
  return issues;
 }
 // Inspect source before CSSOM drops invalid declarations.
 function declarations(text,el,source){
  let quote='',depth=0,start=0;
  const scopes=[[]];
  function flush(){
   const entries=scopes.at(-1);
   for(const [name,value,raw,line] of entries){
    if(name.startsWith('--')||CSS.supports(name,value))continue;
    if(entries.fontFace){
     const sheet=new CSSStyleSheet();
     sheet.replaceSync('@font-face{'+raw+'}');
     if(sheet.cssRules[0]?.style.getPropertyValue(name))continue;
    }
    const fallback=entries.some(([other,v])=>other===name&&CSS.supports(name,v));
    const message='Chrome discarded '+name+': '+value+(fallback?'. A fallback declaration exists.':'. Correct the CSS property or value.');
    issues.push({code:fallback?'VUI091':'VUI090',severity:'warning',id:el?.id||null,property:name,value,message,
      source,line,expected:raw,actual:fallback?'fallback':'ignored',fix:'Correct the declaration or isolate the alternative with @supports.',raw});
   }
  }
  for(let i=0;i<=text.length;i++){
   const ch=text[i]||';';
   if(ch==='\\'){i++;continue}
   if(quote){if(ch===quote)quote='';continue}
   if(ch==='"'||ch==="'"){quote=ch;continue}
   if(ch==='/'&&text[i+1]==='*'){const end=text.indexOf('*/',i+2);if(end<0)break;i=end+1;continue}
   if(ch==='('||ch==='[')depth++;
   if(ch===')'||ch===']')depth--;
   if(depth)continue;
   if(ch==='{'){
    const entries=[];
    entries.fontFace=/@font-face\s*$/i.test(text.slice(start,i));
    scopes.push(entries);start=i+1;continue
   }
   if(ch!==';'&&ch!=='}')continue;
   const raw=text.slice(start,i).trim(),m=raw.replace(/\/\*[\s\S]*?\*\//g,'').trim().match(/^([a-z-]+)\s*:\s*(.+)$/is);
   if(m&&!['src','font-display','unicode-range','syntax','inherits','initial-value'].includes(m[1]))
    scopes.at(-1).push([m[1],m[2].replace(/\s*!important\s*$/i,'').trim(),raw,source?text.slice(0,text.indexOf(raw,start)).split('\n').length:undefined]);
   start=i+1;
   if(ch==='}'&&scopes.length>1){flush();scopes.pop()}
  }
  flush();
 }
 for(const style of document.querySelectorAll('style')) declarations(style.textContent,null);
 // CSSOM has already removed invalid properties. Inspect only local stylesheets loaded by Chrome.
 const visited=new Set();
 function inspectSheet(sheet){
  if(!sheet||visited.has(sheet))return;
  visited.add(sheet);
  if(sheet.href){
   const url=new URL(sheet.href);
   if(url.protocol!=='file:'||url.host||!url.pathname.toLowerCase().endsWith('.css'))return;
   const request=new XMLHttpRequest();
   try{
    request.open('GET',url.href,false);
    request.send();
   }catch{
    issues.push({code:'VUI092',severity:'warning',source:url.href,property:'stylesheet',message:'Cannot read local stylesheet. Check the CSS path.'});
    return;
   }
   declarations(request.responseText,null,url.href);
  }
  for(const rule of sheet.cssRules)if(rule instanceof CSSImportRule)inspectSheet(rule.styleSheet);
 }
 for(const sheet of document.styleSheets)inspectSheet(sheet);
 for(const el of [main,...main.querySelectorAll('[style]')])if(el.hasAttribute('style'))declarations(el.getAttribute('style'),el);
 // Size container queries on a fixed canvas are applied as they are at export (adaptive screens switch them at
 // runtime, see the compiler).
 (function scan(list){
  for(const rule of list){
   if(rule instanceof CSSContainerRule){
    const hits=[...rule.cssRules].flatMap(r=>{try{return r.selectorText?[...main.querySelectorAll(r.selectorText)]:[]}catch{return []}});
    if(hits.length&&main.dataset.fit!=='adaptive'){
     let container=null;
     for(let e=hits[0].parentElement;e&&!container&&e!==document.body;e=e.parentElement){
      const cs=getComputedStyle(e);
      if(cs.containerType&&cs.containerType!=='normal'&&(!rule.containerName||cs.containerName.split(/\s+/).includes(rule.containerName)))container=e;
     }
     issue(container||hits[0],'VUI068','warning','@container','"@container '+rule.conditionText+'" is applied as at export'+(container?' for '+(container.id||container.localName)+' ('+Math.round(container.getBoundingClientRect().width)+' px wide)':'')+
      '; Unity does not switch these rules when the container\'s width changes at runtime. For changes with the window use @media; for a layout that adapts by itself use a grid with auto-fill or a wrapping flex row');
    }
   }
   if(rule.cssRules)scan(rule.cssRules);
  }
 })([...document.styleSheets].flatMap(sheet=>{try{return [...sheet.cssRules]}catch{return []}}));
 const known='validate vice-component context tooltip interaction close open bleed clip composite dir drag field fit flow fx hidden lang langs layer layout list loc match match-mode max-scale min-scale next-theme range reference repeat replay row safe-area scroll shrink slice src states static theme themes timeline toggle toggle-filters type upper vice-auto vice-block vice-clip vice-scroll vice-contents vice-svg vice-static vice-invisible vice-revealed vice-table vice-fit vice-layout vice-marker vice-nomarker vice-scroll vice-states vice-text auto widths'.split(' ').map(k=>'data-'+k);
 // Adaptive screens may hide elements per @media profile; the compiler checks the profiles.
 const adaptive=main.dataset.fit==='adaptive';
 const ids=new Set();
 function visit(el){
  const error=(code,key,msg)=>issue(el,code,'error',key,msg);
  const warn=(code,key,msg)=>issue(el,code,'warning',key,msg);
  if(!el.hasAttribute('data-vice-auto')&&!/^[-\w]+$/.test(el.id))error('VUI002','id','Give this element a unique id using letters A-Z, digits, _ or -');
  else if(ids.has(el.id))error('VUI003','id','Duplicate id. Rename this instance and update references');
  ids.add(el.id);
  for(const key of el.getAttributeNames()){
   if(key.startsWith('data-')&&!known.includes(key)&&!key.startsWith('data-prop-')){
    const near=known.find(k=>k.length===key.length&&[...k].filter((c,i)=>c!==key[i]).length<=2);
    warn('VUI010',key,'Unknown Vice UI attribute'+(near?' — check '+near:''));
   }
   if(key.startsWith('on'))warn('VUI011',key,'Browser event handlers are not exported. Bind the action in Unity');
  }
  const css=getComputedStyle(el);
  if(css.display==='none'&&!adaptive)error('VUI020','display','Use data-hidden on a measurable node instead of display:none');
  if(el.hasAttribute('data-vice-contents'))warn('VUI070','display','Its box moved when '+el.dataset.viceContents+' (display:contents) was taken out of the tree: a selector depends on that parent (for example parent > child). Write the rule for this element directly');
  if(el.hasAttribute('data-vice-revealed'))warn('VUI021','visibility','visibility:visible inside a box with visibility:hidden: Unity hides the whole group (CanvasGroup), so this box stays hidden. Hide the siblings instead of the parent');
  else if(css.visibility!=='visible'&&!el.closest('[data-hidden]')&&!el.closest('[data-vice-invisible]'))warn('VUI021','visibility','Unity does not inherit CSS visibility. Use data-hidden');

  // Sticky is carried inside a scroll view (data-vice-scroll) for a top offset; elsewhere only its place is.
  const stickyOk=css.position==='sticky'&&el.parentElement?.closest('[data-vice-scroll]')&&css.top!=='auto'&&css.bottom==='auto';
  if(css.position==='sticky'&&!stickyOk||(css.position==='fixed'&&!adaptive))warn('VUI022','position','Only the initial rectangle is exported. Use a separate anchored group');
  if(el.matches('[role=tab]')&&!document.getElementById(el.getAttribute('aria-controls')))error('VUI083','aria-controls','Tab needs a panel id');
  if(el.matches('input,textarea,select')&&css.appearance!=='none')
   warn('VUI080','appearance','Native uGUI control parts replace browser chrome. Set appearance:none and specify background, color and accent-color. Range handles and dropdown rows use the native template.');
  if(el.matches('a[href]:not([href^="#"])'))warn('VUI081','href','External navigation requires an explicit game action. Subscribe to ViceControl.Action.');
  if(el.matches('label[for]')&&!el.control)error('VUI082','for','Unknown label target '+el.htmlFor);
  if(el.matches('button,input,select,textarea')&&css.pointerEvents==='none')warn('VUI023','pointer-events','Use disabled to block control input in Unity');
  if(el instanceof HTMLUnknownElement)warn('VUI092',el.localName,'Unknown HTML tag. Use a semantic container or expand a declared component.');
  if(el.matches('[data-static]') && el.querySelector('[data-field],[data-loc],[data-list]'))error('VUI093','data-static','Binding inside baked decoration. Move dynamic children outside data-static.');
  if(el.matches('iframe,video,canvas,[contenteditable="true"]'))warn('VUI024',el.localName,'No native behaviour for this element. Use button, input or select');
  if(el.matches('[data-static],input,select,textarea'))return;
  if([...el.childNodes].some(n=>n.nodeType===3&&n.textContent.trim())){
   if(css.writingMode!=='horizontal-tb')warn('VUI025','writing-mode','Use horizontal text or bake decorative lettering with data-static');
   if(css.textAlign==='justify')warn('VUI026','text-align','Use left, center or right for native text');
  }
  if(el.hasAttribute('data-type')||el.children.length&&[...el.children].every(c=>c.tagName==='BR'))return;
  // Inline formatting (span, strong, em, br…) is one text block; its parts need no ids.
  const INLINE=['SPAN','STRONG','B','EM','I','U','S','SMALL','SUB','SUP','BR','MARK','CODE','DEL','INS','Q','ABBR','DFN','KBD','SAMP','VAR','CITE','TIME','DATA','A','BDI','BDO','WBR'];
  const all=[...el.querySelectorAll('*')];
  if(all.length&&all.every(c=>INLINE.includes(c.tagName)&&!c.id&&getComputedStyle(c).display.startsWith('inline'))&&all.some(c=>c.tagName!=='BR')&&!/flex|grid/.test(css.display)&&el.textContent.trim())return;
  for(const child of el.children){
   if(el.hasAttribute('data-composite')&&child.hasAttribute('data-layer'))continue;
   visit(child);
  }
 }
 visit(main);
 return issues;
}
