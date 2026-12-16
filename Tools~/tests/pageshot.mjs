// A screenshot of a page after a script ran (a hovered look forced by CSS, a theme, a new text), for comparisons
// with Unity after the same change.
//   node pageshot.mjs <page.html> <out.png> <W>x<H> [css] [script]
import {launch} from '../chrome.mjs';
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
const [page,out,size,css='',script='']=process.argv.slice(2);
const [W,H]=size.split('x').map(Number);
const tmp=path.join(path.dirname(page),'.pageshot.html');
fs.writeFileSync(tmp,fs.readFileSync(page,'utf8').replace('</body>',()=>`<style>${css}</style><script>${script}</script></body>`));
const browser=await launch();
try{
 const p=await browser.open(pathToFileURL(tmp).href,{width:W,height:H});
 await p.evaluate('document.fonts.ready.then(()=>1)');
 fs.writeFileSync(out,await p.screenshot());
 await p.close();
}finally{fs.rmSync(tmp,{force:true});await browser.close()}
process.exit(0);
