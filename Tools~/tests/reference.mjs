// Chrome's layout of a page at a CSS viewport, as a tree of boxes relative to their parent box, with the ids the
// compiler gives (generated ids included): the reference a Unity test compares a prefab with after a resize.
//   node "Tools~/tests/reference.mjs" <page.html> <WxH> <out.json> [id=scrollTop | focus=id]...
// Scroll containers (overflow auto or scroll) also record their scroll area (sw, sh); id=N scrolls one first,
// focus=id focuses an element (Chrome scrolls it into view).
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
  JSON.stringify(scrolls.map(v=>v.split('=')))+'.forEach(([id,top])=>{if(id==="focus")document.getElementById(top).focus();else document.getElementById(id).scrollTop=+top});0');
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
