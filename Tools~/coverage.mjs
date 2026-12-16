import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';

const pkg=fileURLToPath(new URL('../',import.meta.url));
const [resultDir,htmlDir]=process.argv.slice(2);
if(!resultDir||!htmlDir)throw Error('node Tools~/coverage.mjs <directory of phaseN-results.json> <screen folder>');
const rows=[],seen=new Set();
function record(feature,example,phase,test,scope,limit=''){
 const evidence='phase'+phase+'-results.json';
 const result=JSON.parse(fs.readFileSync(path.join(resultDir,evidence)));
 const cases=result.passed||result.checks.filter(c=>c.ok).map(c=>c.name);
 const found=cases.find(c=>c.includes(test));
 assert(result.ok && found,'No passing evidence for '+feature+' / '+test);
 rows.push({feature,example,build:'Chrome → JSON → uGUI',runtime:scope,limit,status:limit?'🟡':'✅',phase,test:found,evidence});
 seen.add(feature);
}
record('data-match','<main data-fit="adaptive" data-match="0.5">',1,'data-match .5','three viewport sizes');
record(':disabled','button:disabled{opacity:.5}',8,'disabled CSS opacity','fixed interactive screen');
record('border-width','border:2px solid',8,'inset CSS border','input box');
record('appearance','appearance:none',8,'appearance none range','hide slider fill');
record('appearance','appearance:none',8,'appearance none select','hide dropdown arrow');
record('animation-iteration-count','1.25 alternate both',9,'alternate fractional fill','synthetic track, final opacity');
record('animation-delay','animation-delay:-.5s',9,'fractional duration','synthetic track, initial opacity');
record('rotate','rotate(360deg)',9,'rotation t50','half turn');
record('rotate','rotate(360deg)',9,'rotation t75','three-quarter turn');
record('@media','@media(max-width:1600px)',5,'window width','resize and return');
record('main','<main><header>…</header></main>',5,'generated names','initial layout');
record('strong','<strong data-field="price">120</strong>',5,'price from C#','change formatted price');
record(':hover','button:hover{transform:translateY(-2px)}',5,'hover and press','button');
record('font-family','font-family:Play',3,'every text uses','initial font');
record('margin-left','margin-left:auto',4,'longer texts','text changes');
for(const [prop,example,check,scope] of [
 ['display','display:block','Block.json as built','initial layout'],
 ['clamp','padding:clamp(12px,3vw,64px)','padding clamp','resize'],
 ['grid-auto-flow','grid-auto-flow:dense','tiles hidden','visibility changes'],
 ['@container','container-type:inline-size','Container-2560','resize'],
 ['position','position:sticky','scrolled 150','scroll'],
 ['z-index','z-index:5','13 probes','raycasts'],
 ['overflow','overflow:auto','wheel over','wheel'],
 ['opacity','opacity:.5','badge covers','group blending']])record(prop,example,6,check,scope);
record('border-radius','border-radius:50%',7,'Decor #ellipse','initial and enlarged','Baked corners, sampled sizes in Decor only');
record('clip-path','clip-path:circle(45%)',7,'shapes cut hits','masked hits');
for(const [feature,example,check,scope] of [
 ['input cursor','<input maxlength=16>','cursor and selection','TMP string offsets'],
 ['Cyrillic paste','<input>','replacement via paste','TMP Append, no system clipboard'],
 ['input padding','input{padding:12px 18px}','CSS input padding','initial text viewport'],
 ['range thumb','--vice-thumb-size:30px','CSS thumb width','initial width'],
 ['gamepad navigation','role=dialog','gamepad move right','EventSystem move, simulated'],
 ['row drop','data-drag','drop once','single callback'],
 ['row reuse','data-drag','cancel before reuse','original key'],
 ['row resize','data-drag','resize cancels','cancel on viewport change'],
 ['edge scroll','data-drag','stationary edge scroll','vertical scroll'],
 ['password','<input type=password>','password','initial mode'],
 ['textarea','<textarea>','multiline Cyrillic','text assignment'],
 ['readonly','<input readonly>','readonly','initial mode'],
 ['select','<select multiple>','change selections','value mask'],
 ['radio','<input type=radio name=pick>','radio','submit'],
 ['checkbox','<input type=checkbox>','checkbox pointer','pointer'],
 ['required','<input required>','required','validation'],
 ['minlength','minlength="2"','silent bind','silent update'],
 ['range','type=range step=.05','range fractional','step'],
 ['number','type=number step=.25','invalid step','validation'],
 [':invalid','input:invalid{border-color:red}','CSS invalid','border changes'],
 ['dialog','role=dialog','cancel and restore','cancel and focus'],
 ['tabindex','tabindex=1','reverse wrap','Tab method'],
 ['data-open','data-open="confirm"','exactly once','reopen']]) record(feature,example,8,check,scope);
for(const [feature,example,check,scope] of [
 ['transition','transition:transform .2s linear,color .4s ease-in .1s','independent linear','sample channel timing'],
 ['animation','animation:fade .5s linear .125s both,turn 1s linear both','independent opacity duration','separate transform and opacity timing'],
 ['animation-delay','animation-delay:.125s,0s','opacity delayed','backwards fill'],
 ['theme layout','[data-theme=ice] #cards{gap:36px}','theme survives resize','grid gap after resize'],
 ['theme type','[data-theme=ice] h1{font:50px Play}','theme font and size','fixed text box'],
 ['theme animation','animation-duration:.5s,2s','theme retimes','keep playhead'],
 ['theme restore','data-themes="neon ice"','theme restores metrics','switch back'],
 ['rotate','rotate(360deg)','full turn','sample motion'],
 ['data-themes','data-themes="neon ice"','input theme','input colour'],
 ['data-loc','data-loc="title"','restore theme','language and theme'],
 ['data-list','data-list="products"','keyed sort','sort by key'],
 ['data-row','data-row="a"','insert and grow','insert'],
 ['data-field','data-field="price"','live price','update']])record(feature,example,9,check,scope);
for(const [key,check] of [['data-validate','invalid submission'],['role=tab','tab and theme'],['reset','settings cancel'],['change language','language action']])record(key,'FormLab.html',8,check,'user action');
for(const [key,check] of [['search','search action'],['stock and sort','stock and price'],['confirm cart','cart confirmation']])record(key,'CatalogLab.html',9,check,'user action');
for(const fit of ['fill','contain','cover','none','scaledown'])for(const w of [220,330])
 record('object-fit','object-fit:'+(fit==='scaledown'?'scale-down':fit),7,'Images #'+fit+' at '+w,w===220?'initial':'resize');
for(const [key,example,check,scope] of [
 ['table','<table>','Table-0.json','initial'],
 ['table','<table>','Table-long.json','longer name'],
 ['tbody','<tbody data-list="entries">','Table-3.json','remove'],
 ['th','position:sticky','Table-60.json','scroll'],
 ['grid-template-areas','display:grid','Grid-0.json','initial'],
 ['fr','grid-template-columns:1fr 2fr','Grid-2560','resize'],
 ['grid-auto-rows','grid-auto-rows:auto','Grid-name.json','data'],
 ['flex-direction','flex-direction:row-reverse','row-reverse','initial'],
 ['scrollbar-width','scrollbar-width:thin','overlay scroll bars','initial'],
 ['drag scroll','overflow:auto','dragging: the list','pointer'],
 ['autoscroll','overflow:auto','focus b8','focus']
])record(key,example,6,check,scope);
record('button:hover span','button:hover span{color:#ffdb81}',8,'nested hover colour','hover');
record('button:hover span','button:hover span{color:#ffdb81}',8,'nested colour restored','exit');
record(':focus-within','section:focus-within>label{color:#ffdb81}',8,'focus-within label','linked label');
record('progress','<progress max=100>',10,'HUD data','change amount');
record('HUD panel','data-open="drawer"',10,'HUD resize 2560','resize');
record('notification','animation:arrive .5s',10,'notice end','final frame');
for(const [feature,example,limit] of [
 ['perspective','perspective:300px','2D transform functions only'],
 ['rotateX','transform:rotateX(45deg)','3D transform is refused'],
 ['runtime script','<script>','Trusted authoring code runs only in Chrome'],
 ['external link','<a href="https://example.org">','Requires an explicit game callback']
])rows.push({feature,example,limit,status:'❌',build:'compiler or Doctor',runtime:'—',test:'inspect compiler',evidence:'Tools~/viceui.mjs'});
for(const tag of ['iframe','video','canvas'])rows.push({feature:tag,example:'<'+tag+'>',build:'VUI024',runtime:'—',status:'❌',limit:'No live browser content',test:'audit()',evidence:'Tools~/diagnostics.mjs'});
const inventory=new Map();
for(const file of fs.readdirSync(htmlDir).filter(f=>/^[a-z]\w*\.html$/i.test(f))){
 const html=fs.readFileSync(path.join(htmlDir,file),'utf8');
 function add(type,key,example){
  if(seen.has(key)||rows.some(r=>r.feature===key))return;
  const id=type+' '+key;
  if(!inventory.has(id))inventory.set(id,{feature:id,example:example.slice(0,100),build:'source scan',runtime:'—',limit:'No dedicated assertion',test:file,evidence:file,status:'⬜'});
 }
 for(const [tag,name] of html.matchAll(/<([a-z][\w-]*)\b[^>]*>/gi)){
  add('tag',name,tag);
  for(const a of tag.matchAll(/\s([\w-]+)\s*=\s*(?:"[^"]*"|'[^']*'|[^\s>]+)/g))add('attr',a[1],a[0].trim());
 }
 for(const [,css] of html.matchAll(/<style[^>]*>([\s\S]*?)<\/style>/gi)){
  for(const m of css.matchAll(/(?:^|[;{])\s*([a-z][\w-]*)\s*:\s*([^;}]+)/gi))add('CSS',m[1],m[1]+':'+m[2]);
  for(const m of css.matchAll(/(?:^|[{}])\s*([^{};]+)\{/g))add('selector',m[1].trim(),m[1].trim());
 }
}
rows.push(...inventory.values());
const header=['status','feature','example','build','runtime','limit','test','evidence'];
const md=['# ViceUI coverage','','Run Tools~/coverage.mjs with the Unity results folder and the HTML directory. Evidence paths use that results folder. Unverified inventory is a lexical scan of HTML and embedded CSS. Each check covers only the stated scenario.','','| '+header.join(' | ')+' |','|'+header.map(()=> '---').join('|')+'|',...rows.map(r=>'| '+header.map(k=>String(r[k]).replaceAll('|','\\|').replace(/\s+/g,' ').replaceAll('<','&lt;')).join(' | ')+' |')].join('\n');
for(const dir of [pkg,resultDir]){
 fs.writeFileSync(path.join(dir,'coverage.json'),JSON.stringify(rows,null,2)+'\n');
 fs.writeFileSync(path.join(dir,'COVERAGE.md'),md+'\n');
}
console.log(rows.length+' rows, '+rows.filter(r=>r.status==='✅').length+' verified');
