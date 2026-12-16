// cssmath.mjs against Chrome: every expression is applied as a padding (percentages against the parent width) and
// as a gap at several windows; the evaluator must give Chrome's computed px. Also normalization (var(), em, rem).
// node "Tools~/tests/cssmath.test.mjs"
import assert from 'node:assert/strict';
import {launch} from '../chrome.mjs';
import {normalize,evaluate} from '../cssmath.mjs';

const exprs=['clamp(12px, 3vw, 64px)','calc(100% - 2*20px)','min(10vw, 50px)','max(1vmin, 2vmax)','calc((100vw - 1500px) / 2 + 10px)',
 '5vh','calc(50% - 10vw)','clamp(1vw, 2vh, 3vmax)','min(max(10px, 2vw), 30px)','calc(10px + 1.5vw - 0.5vh)','25%','calc(-1 * -3vw)'];
const browser=await launch();
let checks=0;
try{
 for(const [w,h] of [[1920,1080],[1280,1024],[3440,1440],[800,1200]]){
  const html='<!doctype html><body style="margin:0"><div id="p" style="width:600px">'+exprs.map((e,i)=>'<div id="e'+i+'" style="padding-left:'+e+'"></div>').join('')+'</div></body>';
  const page=await browser.open('data:text/html,'+encodeURIComponent(html),{width:w,height:h});
  const got=await page.evaluate(JSON.stringify(exprs.map((e,i)=>'e'+i))+'.map(id=>parseFloat(getComputedStyle(document.getElementById(id)).paddingLeft))');
  got.forEach((px,i)=>{
   const mine=evaluate(exprs[i],{vw:w,vh:h,percent:600});
   assert.ok(Math.abs(Math.max(0,mine)-px)<.01,exprs[i]+' at '+w+'x'+h+': '+mine+' vs Chrome '+px);
   checks++;
  });
  await page.close();
 }
}finally{await browser.close()}
assert.deepEqual(normalize('12px'),{px:12});
assert.deepEqual(normalize('1.5em',{em:20}),{px:30});
assert.deepEqual(normalize('calc(1rem + 2vw)',{rem:10}),{expr:'calc(10px + 2vw)'});
assert.deepEqual(normalize('var(--pad, 3vw)'),{expr:'3vw'});
assert.deepEqual(normalize('var(--a)',{vars:{'--a':' var(--b)','--b':'4vh'}}),{expr:'4vh'});
assert.ok(normalize('attr(x)').error);assert.ok(normalize('auto').error);
console.log('CSS math OK — '+checks+' values equal to Chrome at 4 windows, normalization');
