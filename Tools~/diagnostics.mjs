// Serialized into the same browser document as extract(), after component expansion.
export function audit(){
 const issues=[], main=document.querySelector('main');
 function issue(el,code,severity,property,message){
  issues.push({code,severity,id:el?.id||null,tag:el?.localName||null,property,message});
 }
 if(document.documentElement.dataset.viceError||main?.querySelector('vice-use,template[data-repeat]'))return issues;
 if(document.querySelectorAll('main').length!==1){
  issue(main,'VUI001','error','main','Provide exactly one main element');
  return issues;
 }
 const known='bleed clip composite dir drag field fit flow fx hidden lang langs layer layout list loc max-scale min-scale next-theme range reference repeat replay row safe-area scroll shrink slice src states static theme themes timeline toggle toggle-filters type upper widths'.split(' ').map(k=>'data-'+k);
 // Adaptive screens may hide elements per @media profile; the compiler checks the profiles.
 const adaptive=main.dataset.fit==='adaptive';
 const ids=new Set();
 function visit(el){
  const error=(code,key,msg)=>issue(el,code,'error',key,msg);
  const warn=(code,key,msg)=>issue(el,code,'warning',key,msg);
  if(!/^[-\w]+$/.test(el.id))error('VUI002','id','Give this element a unique id using letters A-Z, digits, _ or -');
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
