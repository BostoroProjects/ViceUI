// Fonts and text layout in the compiler: font chains, per-character fallback, CSS line boxes,
// inline formatting, languages and the diagnostics for broken fonts.
//   node Tools~/tests/text.test.mjs [output directory]
import {spawnSync} from 'node:child_process';
import {launch} from '../chrome.mjs';
import {pageText} from '../text.mjs';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';

const here=path.dirname(fileURLToPath(import.meta.url));
const compiler=path.join(here,'..','viceui.mjs');
const fixtures=path.join(here,'fixtures');
const out=process.argv[2]||fs.mkdtempSync(path.join(os.tmpdir(),'viceui-text-'));
const run=(name,mode='build')=>{
 const args=[compiler,path.join(fixtures,name+'.html'),out,mode];
 if(mode==='validate')args.push('--json');
 return spawnSync(process.execPath,args,{encoding:'utf8'});
};

const built=run('Fonts');
assert.equal(built.status,0,built.stderr);
const json=JSON.parse(fs.readFileSync(path.join(out,'Fonts.json'),'utf8'));
assert.equal(json.format,3);
const nodes=new Map();
(function index(n){nodes.set(n.id,n);for(const c of n.children||[])index(c)})(json);
const files=id=>nodes.get(id).font.faces.map(f=>f.file||f.family);
let checks=0;
const check=(ok,message)=>{assert.ok(ok,message);checks++};

// Font matching: weight and style pick the face, the family list is the fallback chain.
check(files('play').join()==='Play-Regular.ttf','play: '+files('play'));
check(files('playBold').join()==='Play-Bold.ttf','playBold: '+files('playBold'));
check(files('chakraMedium').join()==='ChakraPetch-Medium.ttf,Play-Regular.ttf','chakraMedium: '+files('chakraMedium'));
check(files('chakraSemi').join()==='ChakraPetch-SemiBold.ttf,Play-Bold.ttf','chakraSemi: '+files('chakraSemi'));
check(files('origBold').join()==='ChakraPetch-Bold.ttf,Play-Regular.ttf','origBold: '+files('origBold'));
const italic=nodes.get('chakraItalic').font.faces;
check(italic[0].file==='ChakraPetch-Italic.ttf'&&!italic[0].synthItalic&&italic[1].synthItalic,'italic faces');
// Per-character fallback: Chakra Petch has no Cyrillic, Play no arrows.
check(JSON.stringify(nodes.get('mix').font.glyphs)==='[{"face":1,"chars":"ЧИП"}]','mix glyphs '+JSON.stringify(nodes.get('mix').font.glyphs));
check(nodes.get('arrows').font.glyphs[0].chars==='→←↑↓','arrows glyphs');
check(!nodes.get('symbols').font.glyphs&&!nodes.get('symbols').font.missing,'Play has every symbol of #symbols');
// Line boxes: Blink rounds ascent and descent and floors half the leading.
check(nodes.get('play').textLayout.baseline===19,'Play 18/26 baseline');
check(nodes.get('normalLine').textLayout.baseline===17,'line-height normal baseline');
check(nodes.get('button').textLayout.baseline===35,'flex-centred button baseline');
check(nodes.get('padded').textLayout.baseline===28,'padding and border before the baseline');
check(nodes.get('para').textLayout.lines.length===3,'paragraph lines');
check(nodes.get('breaks').text.split('\n').length===3,'br becomes a line break');
check(nodes.get('nbsp').textLayout.lines[1].text.startsWith('7 300'),'no break at nbsp');
check(nodes.get('upper').text==='Straße und Größe'&&nodes.get('upper').typeStyle.transform==='uppercase','text-transform is exported, not applied');
check(nodes.get('pre').text==='a   b    c'&&nodes.get('preLine').text==='Первая строка\nвторая строка','white-space processing');
check(nodes.get('button').typeStyle.valign==='center'&&nodes.get('button').typeStyle.align==='center','flex placement');
// Inline formatting becomes runs of one text.
const rich=nodes.get('rich');
check(rich.text.includes('\n')&&rich.runs.length===7,'rich runs '+rich.runs?.length);
const sub=rich.runs.find(r=>r.tag==='sub'),sup=rich.runs.find(r=>r.tag==='sup');
check(sub.shift<0&&sup.shift>0&&sub.size<rich.size,'sub and sup');
check(rich.runs.find(r=>r.tag==='strong').font.faces[0].file==='Play-Bold.ttf','strong uses the bold face');
check(rich.runs.find(r=>r.tag==='u').decoration==='underline','underline run');
const bound=nodes.get('bound');
check(bound.runs.some(r=>r.field==='count')&&bound.runs.some(r=>r.loc==='ui.total'),'bound runs');
// Match String.slice and Unity Substring after supplementary characters. Exercise Chrome's
// real DOM without requiring an emoji glyph in the fixture fonts.
const browser=await launch();
try{
 const page=await browser.open('data:text/html,<!doctype html><body><div><b></b><span></span></div></body>',{width:800,height:600});
 const probe=await page.evaluate('('+function(viceText){
  const el=document.querySelector('div'),[item,unit]=el.children;
  el.style.whiteSpace='pre-line';
  el.prepend(document.createTextNode('\u{1f680}'));
  item.dataset.field='item';item.textContent='1\n2';
  unit.dataset.loc='unit';unit.textContent='kg';
  const {text,runs}=viceText.runs(el);
  return {browser:el.innerText,text,parts:runs.map(r=>[r.field||r.loc,r.start,r.end,text.slice(r.start,r.end)])};
 }+')((('+pageText.toString()+')()))');
 await page.close();
 check(probe.browser===probe.text,'rich text with supplementary characters');
 assert.deepEqual(probe.parts,[['item',2,5,'1\n2'],['unit',5,7,'kg']]);checks++;
}finally{await browser.close()}
// Languages: :lang() rules give other faces.
const lang=nodes.get('lang');
check(json.languages.join()==='en,de'&&lang.langs.length===2&&lang.langs[0].font.faces[0].file==='ChakraPetch-SemiBold.ttf','language fonts');

// Page rules for every element (main *{position:absolute}, main span{…}) do not reach the probes
// that measure the first baseline: Play 24px/34px → 22 + floor((34 − 22 − 5) / 2) = 25.
const abs=run('FontsAbsolute');
assert.equal(abs.status,0,abs.stderr);
const absNodes=new Map();
(function index(n){absNodes.set(n.id,n);for(const c of n.children||[])index(c)})(JSON.parse(fs.readFileSync(path.join(out,'FontsAbsolute.json'),'utf8')));
check(absNodes.get('plain').textLayout.baseline===25,'baseline under main *{position:absolute}: '+absNodes.get('plain').textLayout.baseline);
// Flex item 40px line centred in 60px: top 10, Play 30px → 28 + floor((40 − 28 − 7) / 2) = 30, so 40.
check(absNodes.get('flex').textLayout.baseline===40,'flex baseline under page rules: '+absNodes.get('flex').textLayout.baseline);

// Broken fonts are named.
const codes=name=>{
 const r=run(name,'validate');
 const report=JSON.parse(r.stdout);
 return {ok:report.ok,codes:new Set(report.issues.map(i=>i.code+':'+i.severity))};
};
const invalid=codes('FontsInvalid');
check(!invalid.ok,'FontsInvalid must fail');
for(const c of ['VUI041:warning','VUI042:error','VUI043:error','VUI044:warning','VUI047:warning'])check(invalid.codes.has(c),'FontsInvalid lacks '+c);
const missing=codes('FontsMissing');
check(!missing.ok&&missing.codes.has('VUI040:error'),'FontsMissing must report VUI040');

console.log('Text OK —',checks,'checks;',json.children.length,'nodes in Fonts.json');
