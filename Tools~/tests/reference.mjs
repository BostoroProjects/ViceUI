// Chrome's layout of a page at a CSS viewport, as a tree of boxes relative to their parent box, with the ids the
// compiler gives (generated ids included): the reference a Unity test compares a prefab with after a resize.
//   node "Tools~/tests/reference.mjs" <page.html> <WxH> <out.json>
import fs from 'node:fs';
import {pathToFileURL} from 'node:url';
import {launch} from '../chrome.mjs';
import {autoIds,autoMarkers,autoBehaviour} from '../diagnostics.mjs';

const [file,size,out]=process.argv.slice(2);
const [w,h]=size.split('x').map(Number);
const browser=await launch();
try{
 const page=await browser.open(pathToFileURL(file).href,{width:w,height:h});
 await page.evaluate('('+autoMarkers+')();('+autoIds+')();('+autoBehaviour+')();for(const a of document.getAnimations()){const t=a.effect.getComputedTiming();if(isFinite(t.endTime)){a.pause();a.currentTime=t.endTime}}0');
 const tree=await page.evaluate(`(()=>{
  const main=document.querySelector('main');
  function box(el,parent){
   const r=el.getBoundingClientRect(),p=parent?parent.getBoundingClientRect():{left:0,top:0};
   const kids=[];
   (function scan(n){for(const c of n.children){if(c.id&&getComputedStyle(c).display!=='none')kids.push(box(c,el));else if(!c.id)scan(c)}})(el);
   return {id:el.id,x:r.left-p.left,y:r.top-p.top,w:r.width,h:r.height,children:kids};
  }
  return box(main,null);
 })()`);
 fs.writeFileSync(out,JSON.stringify(tree,null,1));
 await page.close();
}finally{await browser.close()}
