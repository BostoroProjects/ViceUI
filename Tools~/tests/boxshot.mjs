// Chrome's painting of single boxes at given sizes, for comparisons with Unity (box area only, no text).
//   node boxshot.mjs <page.html> <out-dir> <id>:<W>x<H>[:background|:text][:pads=t,r,b,l][:src=<path>][:set=<text, URI-encoded>] ...
// The box and its descendants (text made transparent) are drawn alone at the top-left of a transparent W×H page (shifted by the pads, which enlarge the page);
// ":background" leaves out its borders, shadows,
// outline and pseudo-elements (what ViceBackground paints). Writes <out-dir>/<id>-<W>x<H>[-background].png.
import {launch} from '../chrome.mjs';
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
const [page,out,...jobs]=process.argv.slice(2);
if(!page||!out||!jobs.length){console.error('node boxshot.mjs <page.html> <out-dir> <id>:<W>x<H>[:background] ...');process.exit(2)}
fs.mkdirSync(out,{recursive:true});
const src=fs.readFileSync(page,'utf8');
const tmp=path.join(path.dirname(page),'.boxshot.html');
const browser=await launch();
try{
 for(const job of jobs){
  const [id,size,...opts]=job.split(':'),[W,H]=size.split('x').map(Number);
  const opt=k=>opts.find(o=>o===k||o.startsWith(k+'='))?.split('=').slice(1).join('=')??(opts.includes(k)?'':undefined);
  const mode=opts.includes('background')?'background':opts.includes('text')?'text':'';
  const [pt,pr,pb,pl]=opt('pads')?opt('pads').split(',').map(Number):[0,0,0,0];
  // src=<path>: the <img> shows another picture; set=<text>: the box shows another text (what the game assigns).
  const swap=opt('src')!==undefined?'src='+opt('src'):null,label=opt('set');
  const only=mode==='background'?`box-shadow:none!important;border-color:transparent!important;outline:none!important;`:'';
  const ink=mode==='text'?'':'color:transparent!important;text-shadow:none!important;';
  const inner=mode==='text'?'':`#${id} *{color:transparent!important;text-shadow:none!important}`;
  const pseudo=mode==='background'?`#${id}::before,#${id}::after{display:none!important}`:'';
  let html=src;
  if(label!==undefined)html=html.replace(new RegExp('(<[^>]*id="'+id+'"[^>]*>)[^<]*'),(m,a)=>a+decodeURIComponent(label));
  if(swap)html=html.replace(new RegExp('(<img[^>]*id="'+id+'"[^>]*src=")[^"]*"|(<img[^>]*src=")[^"]*("[^>]*id="'+id+'")'),(m,a,b,c)=>a?a+swap.slice(4)+'"':b+swap.slice(4)+c);
  fs.writeFileSync(tmp,html.replace('</head>',`<style>*,*::before,*::after{visibility:hidden!important;transition:none!important;animation:none!important}html,body,main{background:none!important}
#${id},#${id} *${mode==='background'?'':`,#${id}::before,#${id}::after,#${id} *::before,#${id} *::after`}{visibility:visible!important}${inner}#${id}{position:fixed!important;left:${pl}px!important;top:${pt}px!important;margin:0!important;width:${W}px!important;height:${H}px!important;${only}${ink}}${pseudo}</style></head>`));
  const p=await browser.open(pathToFileURL(tmp).href,{width:W+pl+pr,height:H+pt+pb});
  fs.writeFileSync(path.join(out,`${id}-${W}x${H}${mode?'-'+mode:''}${swap?'-'+path.basename(swap.slice(4)).replace(/\W/g,'_'):''}${label!==undefined?'-set':''}.png`),await p.screenshot());
  await p.close();
 }
}finally{fs.rmSync(tmp,{force:true});await browser.close()}
process.exit(0);
