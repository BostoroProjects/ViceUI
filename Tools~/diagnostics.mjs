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
 const made=[];
 const SKIP=['SCRIPT','TEMPLATE','STYLE','LINK','META','NOSCRIPT'];
 const INLINE=['SPAN','STRONG','B','EM','I','U','S','SMALL','SUB','SUP','BR','MARK','CODE','DEL','INS','Q','ABBR','DFN','KBD','SAMP','VAR','CITE','TIME','DATA'];
 const name=(el,id)=>{el.id=id;el.setAttribute('data-vice-auto','');made.push(id)};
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

// Serialized into the same browser document as extract(), after component expansion.
export function audit(){
 const issues=[], main=document.querySelector('main');
 function issue(el,code,severity,property,message){
  issues.push({code,severity,id:el?.id||null,tag:el?.localName||null,property,message});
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
 const known='bleed clip composite dir drag field fit flow fx hidden lang langs layer layout list loc max-scale min-scale next-theme range reference repeat replay row safe-area scroll shrink slice src states static theme themes timeline toggle toggle-filters type upper vice-auto vice-fit widths'.split(' ').map(k=>'data-'+k);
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
  if(css.visibility!=='visible'&&!el.closest('[data-hidden]'))warn('VUI021','visibility','Unity does not inherit CSS visibility. Use data-hidden');
  if(css.position==='sticky'||(css.position==='fixed'&&!(adaptive&&el.parentElement===main)))warn('VUI022','position','Only the initial rectangle is exported. Use a separate anchored group');
  if(el.matches('button,input,select')&&css.pointerEvents==='none')warn('VUI023','pointer-events','Use disabled to block control input in Unity');
  if(el.matches('a[href],textarea,iframe,video,canvas,[contenteditable="true"]'))warn('VUI024',el.localName,'No native behaviour for this element. Use button, input or select');
  if(el.matches('[data-static],input,select'))return;
  if([...el.childNodes].some(n=>n.nodeType===3&&n.textContent.trim())){
   if(css.writingMode!=='horizontal-tb')warn('VUI025','writing-mode','Use horizontal text or bake decorative lettering with data-static');
   if(css.textAlign==='justify')warn('VUI026','text-align','Use left, center or right for native text');
  }
  if(el.hasAttribute('data-type')||el.children.length&&[...el.children].every(c=>c.tagName==='BR'))return;
  // Inline formatting (span, strong, em, br…) is one text block; its parts need no ids.
  const INLINE=['SPAN','STRONG','B','EM','I','U','S','SMALL','SUB','SUP','BR','MARK','CODE','DEL','INS','Q','ABBR','DFN','KBD','SAMP','VAR','CITE','TIME','DATA'];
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
