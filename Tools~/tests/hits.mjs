// What Chrome paints on top and which control takes a click at given points of a page, for Unity tests of painting
// order and click areas.
//   node "Tools~/tests/hits.mjs" <page.html> <WxH> <out.json> x,y [x,y]...
// paint: the topmost element with an id that draws something there (a background, an image, a control), pointer-events
// ignored; hit: the control (button, input, select, textarea) a click there reaches, or "" when something else takes it.
import fs from 'node:fs';
import {pathToFileURL} from 'node:url';
import {launch} from '../chrome.mjs';
import {autoIds,autoMarkers,autoBehaviour} from '../diagnostics.mjs';

const [file,size,out,...points]=process.argv.slice(2);
const [w,h]=size.split('x').map(Number);
const browser=await launch();
try{
 const page=await browser.open(pathToFileURL(file).href,{width:w,height:h});
 const probes=await page.evaluate('('+autoMarkers+')();('+autoIds+')();('+autoBehaviour+')();('+function(points){
  const control='button,input,select,textarea';
  const draws=el=>el.matches(control+',img')||getComputedStyle(el).backgroundColor.replace(/\s/g,'')!=='rgba(0,0,0,0)';
  const named=el=>{while(el&&!el.id)el=el.parentElement;return el};
  return points.map(([x,y])=>{
   const hit=document.elementFromPoint(x,y)?.closest(control);
   const style=document.createElement('style');
   style.textContent='*{pointer-events:auto!important}';
   document.head.append(style);
   const paint=document.elementsFromPoint(x,y).find(el=>el.closest('main')&&draws(el));
   style.remove();
   return {x,y,hit:hit?.id||'',paint:named(paint)?.id||''};
  });
 }+')('+JSON.stringify(points.map(p=>p.split(',').map(Number)))+')');
 fs.writeFileSync(out,JSON.stringify({probes},null,1));
 await page.close();
}finally{await browser.close()}
