// node "Tools~/tests/chrome.test.mjs"
import assert from 'node:assert/strict';
import {launch,pngSize} from '../chrome.mjs';
import {decode} from '../png.mjs';

const html='<!doctype html><meta charset=utf-8><style>'+
 'body{margin:0;background:#1c1023}main{position:absolute;top:29px;left:43px;width:217px;height:86px;'+
 'background:linear-gradient(112deg,#370728,#e64288);color:white;filter:drop-shadow(0 0 8px rgba(198,33,112,.6));'+
 'font:bold 21px sans-serif;border-radius:11px;padding:15px;box-sizing:border-box}'+
 '</style><main>\u041a\u0430\u0440\u043c\u0430\u043d\u044b: 2</main>';
const url='data:text/html;charset=utf-8,'+encodeURIComponent(html);
const previous=process.env.VICEUI_CHROME_SOFTWARE;
process.env.VICEUI_CHROME_SOFTWARE='1';
const browser=await launch();
try{
 assert.equal(browser.softwareRendering,true);
 const info=await browser.send('SystemInfo.getInfo');
 assert.match(info.gpu.featureStatus.gpu_compositing,/disabled|unavailable|software/i);
 let reference;
 for(let i=0;i<3;i++){
  const page=await browser.open(url,{width:320,height:180,scale:1,transparent:false});
  try{
   assert.deepEqual(await page.evaluate('(()=>{const r=document.querySelector("main").getBoundingClientRect();return [r.x,r.y,r.width,r.height]})()'),[43,29,217,86]);
   const png=await page.screenshot(), image=decode(png);
   assert.deepEqual(pngSize(png),[320,180]);
   const pixel=(x,y)=>Array.from(image.data.subarray((y*320+x)*4,(y*320+x)*4+4));
   assert.notDeepEqual(pixel(130,90),pixel(0,0),'fixture must be visibly painted');
   if(reference)assert.deepEqual(image.data,reference,'fresh software-rendered Chromium contexts should repeat pixel-for-pixel on this fixture');
   else reference=image.data;
  }finally{await page.close();}
 }
}finally{
 await browser.close();
 if(previous===undefined)delete process.env.VICEUI_CHROME_SOFTWARE;
 else process.env.VICEUI_CHROME_SOFTWARE=previous;
}
console.log('Chrome reference: software compositor, 3/3 independent contexts identical');
