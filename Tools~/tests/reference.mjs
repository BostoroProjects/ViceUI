// Chrome's layout of a page at a CSS viewport, as a tree of boxes relative to their parent box, with the ids the
// compiler gives (generated ids included): the reference a Unity test compares a prefab with after a resize.
//   node "Tools~/tests/reference.mjs" <page.html> <WxH> <out.json> [id=scrollTop | focus=id | set=id:text | remove=id | clone=id:newId]...
// Scroll containers (overflow auto or scroll) also record their scroll area (sw, sh); id=N scrolls one first,
// focus=id focuses an element (Chrome scrolls it into view); set, remove and clone change the page first, in order
// (a clone gets the new id, its descendants none).
import fs from 'node:fs';
import {pathToFileURL} from 'node:url';
import {launch} from '../chrome.mjs';
import {autoIds,autoMarkers,autoBehaviour} from '../diagnostics.mjs';

const [file,size,out,...scrolls]=process.argv.slice(2);
const [w,h]=size.split('x').map(Number);
const browser=await launch();
try{
 const page=await browser.open(pathToFileURL(file).href,{width:w,height:h});
 await page.evaluate('('+autoMarkers+')();('+autoIds+')();('+autoBehaviour+')();for(const a of document.getAnimations()){const t=a.effect.getComputedTiming();if(isFinite(t.endTime)){a.pause();a.currentTime=t.endTime}}'+
  '('+function(ops){
   for(const [k,v] of ops){
    const [id,arg]=v.split(/:(.*)/s);
    if(k==='focus')document.getElementById(v).focus();
    else if(k==='set')document.getElementById(id).textContent=arg;
    else if(k==='remove')document.getElementById(v).remove();
    else if(k==='clone'){const c=document.getElementById(id).cloneNode(true);c.id=arg;for(const d of c.querySelectorAll('[id]'))d.removeAttribute('id');document.getElementById(id).parentElement.append(c)}
    else document.getElementById(k).scrollTop=+v;
   }
  }+')('+JSON.stringify(scrolls.map(v=>{const i=v.indexOf('=');return [v.slice(0,i),v.slice(i+1)]}))+');0');
 const tree=await page.evaluate(`(()=>{
  const main=document.querySelector('main');
  function box(el,parent){
   const r=el.getBoundingClientRect(),p=parent?parent.getBoundingClientRect():{left:0,top:0};
   const kids=[];
   (function scan(n){for(const c of n.children){if(c.id&&getComputedStyle(c).display!=='none')kids.push(box(c,el));else if(!c.id)scan(c)}})(el);
   const s=getComputedStyle(el),scrolls=/auto|scroll/.test(s.overflowX+s.overflowY);
   return {id:el.id,x:r.left-p.left,y:r.top-p.top,w:r.width,h:r.height,...(scrolls?{sw:el.scrollWidth,sh:el.scrollHeight,st:el.scrollTop,sl:el.scrollLeft}:{}),children:kids};
  }
  return box(main,null);
 })()`);
 fs.writeFileSync(out,JSON.stringify(tree,null,1));
 await page.close();
}finally{await browser.close()}
