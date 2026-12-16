// Compares the ViceUI media evaluator with Chrome's matchMedia at every boundary sample.
// node "Tools~/tests/media.test.mjs"
import assert from 'node:assert/strict';
import {launch} from '../chrome.mjs';
import {parseMedia,evaluate,samples,constants,regions,flatten,viewportFor} from '../media.mjs';

for(const [match,scale] of [[null,1],[0,2],[.5,Math.SQRT2],[1,1]]){
 const result=viewportFor([3840,1080],[1920,1080],0,0,match);
 assert(Math.abs(result.scale-scale)<1e-8);
}
assert.equal(viewportFor([3840,1080],[1920,1080],0,0,.5,true).scale,1.5);
assert.equal(viewportFor([5120,1440],[1920,1080],0,0,.5,true).scale,2);
const queries=[
 '(max-width: 1500px)','(min-width: 2300px)','(min-aspect-ratio: 2/1)','(max-aspect-ratio: 3/2)',
 '(min-height: 900px) and (max-aspect-ratio: 3/2)','(orientation: portrait)','(orientation: landscape)',
 'screen and (max-width: 700px)','not all and (min-width: 700px)','print','only screen and (min-height: 600px)',
 '(width >= 1280px)','(width < 1366px)','(1000px <= width < 1600px)','(400px < height) and (height <= 1100px)',
 '(width > 900px) or (height < 700px)','not (width < 1200px)','(aspect-ratio: 16/9)','(min-aspect-ratio: 21/9)',
 '(max-width: 40em)','(min-width: 60rem) and (orientation: landscape)','(min-width: 800px), (max-height: 500px)',
 '(device-width >= 1500px)','(width)','(height >= 1080.5px)','(max-width: 1919.5px)'
];
const trees=queries.map(parseMedia);
for(const [i,t] of trees.entries())assert.equal(constants(t).length,0,'unexpected constant in '+queries[i]);
// Constant features stay constant and keep their text for build-time evaluation.
const pref=parseMedia('(prefers-reduced-motion: reduce) and (min-width: 700px)');
assert.deepEqual(constants(pref).map(c=>c.text),['(prefers-reduced-motion: reduce)']);
// The flattened form keeps the root first.
assert.equal(flatten(trees[4])[0].op,'and');
// Formula examples from the documentation.
assert.deepEqual(viewportFor([2560,1080],[1920,1080],2/3,0),{scale:1,viewport:[2560,1080]});
const v1280=viewportFor([1280,1024],[1920,1080],2/3,0);
assert.ok(Math.abs(v1280.scale-2/3)<1e-9&&Math.abs(v1280.viewport[0]-1920)<1e-6&&Math.abs(v1280.viewport[1]-1536)<1e-6);
// data-min-scale="0": no lower limit, the viewport never gets smaller than the reference.
for(const [W,H] of [[900,1200],[640,360],[1024,768],[3840,1080]]){
 const v=viewportFor([W,H],[1920,1080],0,0);
 assert.ok(v.viewport[0]>=1920-1e-6&&v.viewport[1]>=1080-1e-6&&Math.abs(v.scale-Math.min(W/1920,H/1080))<1e-12,W+'x'+H);
}

const {points}=samples(trees,[[320,240],[4096,2304]]);
const browser=await launch();
const page=await browser.open('data:text/html,<!doctype html><body></body>',{width:800,height:600});
let checked=0,mismatches=[];
for(const [w,h] of points){
 await page.resize(w,h,1);
 const chrome=await page.evaluate('('+JSON.stringify(queries)+').map(q=>matchMedia(q).matches).concat([innerWidth,innerHeight])');
 assert.equal(chrome.at(-2),w);assert.equal(chrome.at(-1),h);
 trees.forEach((t,i)=>{checked++;if(evaluate(t,w,h)!==chrome[i])mismatches.push(queries[i]+' at '+w+'x'+h+': chrome '+chrome[i])});
}
await page.close();
await browser.close();
assert.deepEqual(mismatches,[]);
const r=regions(trees.slice(0,5),[[960,540],[3840,2160]],[1920,1080]);
assert.deepEqual(r.profiles[0].viewport,[1920,1080]);
console.log('Media OK —',queries.length,'queries,',points.length,'viewports,',checked,'comparisons with Chrome;',r.profiles.length,'profiles for the first 5 rules');
