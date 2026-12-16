// Text and fonts. pageText() is serialized into the compiler's page like extract(): it reads
// @font-face rules, applies the CSS font matching algorithm and measures line boxes.
// The Node half reads font files (cmap, names, metrics) to check glyph coverage.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

export function pageText(){
 const GENERIC=['serif','sans-serif','monospace','cursive','fantasy','system-ui','ui-serif','ui-sans-serif','ui-monospace','ui-rounded','math','emoji','fangsong'];
 const unquote=v=>v.trim().replace(/^(["'])(.*)\1$/,'$2').replace(/\\(.)/g,'$1');
 // CSS font-family lists may quote names and escape commas.
 function families(list){
  const out=[];let cur='',quote='';
  for(let i=0;i<list.length;i++){
   const c=list[i];
   if(quote){if(c===quote)quote='';else if(c==='\\')cur+=list[++i];else cur+=c;continue}
   if(c==='"'||c==="'"){quote=c;continue}
   if(c===','){if(cur.trim())out.push(cur.trim().replace(/\s+/g,' '));cur='';continue}
   cur+=c;
  }
  if(cur.trim())out.push(cur.trim().replace(/\s+/g,' '));
  return out;
 }
 const weightOf=v=>v==='bold'?700:v==='normal'||!v?400:v==='bolder'?700:v==='lighter'?100:+v;
 function weightRange(v){
  const p=(v||'normal').trim().split(/\s+/).map(weightOf);
  return [Math.min(...p),Math.max(...p)];
 }
 const slope=v=>!v||v==='normal'?'normal':v.startsWith('oblique')?'oblique':v;
 function ranges(v){
  if(!v)return null;
  return v.split(',').map(r=>{
   const m=r.trim().replace(/^u\+/i,'');
   if(m.includes('?')){const lo=parseInt(m.replace(/\?/g,'0'),16),hi=parseInt(m.replace(/\?/g,'F'),16);return [lo,hi]}
   const [a,b]=m.split('-');return [parseInt(a,16),parseInt(b||a,16)];
  });
 }
 const faces=[];
 function collect(list,sheet){
  for(const rule of list){
   if(rule.constructor.name==='CSSFontFaceRule'){
    const st=rule.style,src=st.getPropertyValue('src');
    const urls=[...src.matchAll(/url\(\s*(["']?)([^"')]+)\1\s*\)\s*(?:format\(\s*["']?([^"')]+)["']?\s*\))?/g)].map(m=>({url:m[2],format:(m[3]||'').toLowerCase()}));
    const pick=urls.find(u=>/truetype|opentype/.test(u.format)||/\.(ttf|otf)(\?|#|$)/i.test(u.url))||urls[0];
    const base=sheet.href||document.baseURI;
    faces.push({family:unquote(st.getPropertyValue('font-family')),weight:weightRange(st.getPropertyValue('font-weight')),
     style:slope(st.getPropertyValue('font-style')),src:pick?new URL(pick.url,base).href:'',local:!pick&&/local\(/.test(src),
     ranges:ranges(st.getPropertyValue('unicode-range')),order:faces.length,
     descriptor:[st.getPropertyValue('font-weight'),st.getPropertyValue('font-style'),st.getPropertyValue('unicode-range')].join('|')});
   }else if(rule.cssRules)collect(rule.cssRules,sheet);
  }
 }
 for(const sheet of document.styleSheets){try{collect(sheet.cssRules,sheet)}catch{}}

 // Loads every declared face before measuring, so per-character fallbacks are final too.
 async function load(){
  const errors=[];
  for(const f of document.fonts){
   await f.load().catch(()=>{});
   if(f.status==='error'){
    const family=unquote(f.family);
    const face=faces.find(x=>x.family.toLowerCase()===family.toLowerCase()&&x.descriptor.split('|')[1]===(f.style==='normal'?'':f.style)&&(x.weight.join(' ')===weightRange(f.weight).join(' ')));
    errors.push({family,weight:f.weight,style:f.style,src:face?.src||''});
   }
  }
  await document.fonts.ready;
  return errors;
 }

 // CSS Fonts 4, 5.2: style first, then weight; ranges are inclusive.
 function match(list,weight,style){
  const order=style==='italic'?['italic','oblique','normal']:style==='oblique'?['oblique','italic','normal']:['normal','oblique','italic'];
  let pool=[];
  for(const st of order){pool=list.filter(f=>f.style===st);if(pool.length)break}
  if(!pool.length)pool=list;
  const inside=pool.filter(f=>weight>=f.weight[0]&&weight<=f.weight[1]);
  if(inside.length)return inside.at(-1);
  const up=pool.filter(f=>f.weight[0]>weight).sort((a,b)=>a.weight[0]-b.weight[0]||b.order-a.order);
  const down=pool.filter(f=>f.weight[1]<weight).sort((a,b)=>b.weight[1]-a.weight[1]||b.order-a.order);
  if(weight>=400&&weight<=500){
   const near=up.filter(f=>f.weight[0]<=500);
   return near[0]||down[0]||up[0];
  }
  return weight<400?down[0]||up[0]:up[0]||down[0];
 }
 function fontOf(s){
  const weight=+s.fontWeight||400,style=slope(s.fontStyle);
  const synthBold=s.fontSynthesisWeight!=='none',synthItalic=s.fontSynthesisStyle!=='none';
  const chain=families(s.fontFamily).map(name=>{
   const own=faces.filter(f=>f.family.toLowerCase()===name.toLowerCase());
   if(!own.length)return {family:name,system:true,generic:GENERIC.includes(name.toLowerCase())};
   const best=match(own,weight,style);
   // Faces with the same descriptors but different unicode-range form one segmented face.
   const segments=own.filter(f=>f.style===best.style&&f.weight.join()===best.weight.join());
   const face=segments.at(-1);
   return {family:name,src:face.src,local:face.local||undefined,weight:face.weight,style:face.style,
    ranges:segments.length>1||face.ranges?segments.map(f=>({src:f.src,ranges:f.ranges})):undefined,
    // Blink synthesizes bold when the face stops below 600 and the request is 600 or more.
    synthBold:synthBold&&weight>=600&&face.weight[1]<600||undefined,
    synthItalic:synthItalic&&style!=='normal'&&face.style==='normal'||undefined};
  });
  return {families:chain.map(c=>c.family),weight,style,stretch:s.fontStretch,faces:chain,
   kerning:s.fontKerning,ligatures:s.fontVariantLigatures,features:s.fontFeatureSettings,variant:s.fontVariantCaps,
   optical:s.fontOpticalSizing,sizeAdjust:s.fontSizeAdjust};
 }

 // Whether the element's box follows its text, as a shrink-to-fit width or an auto height:
 // the text is swapped for a one-letter and a very long probe and the box measured each time.
 // Returns the widest box (the available width), the edges that move and whether the height
 // follows; null for a box of fixed size. The element's nodes are put back unchanged.
 function fit(el,box){
  const keep=document.createDocumentFragment();
  while(el.firstChild)keep.appendChild(el.firstChild);
  const probe=document.createElement('span');
  probe.style.cssText='all:unset!important';
  probe.textContent='ш';
  el.appendChild(probe);
  const small=el.getBoundingClientRect();
  probe.textContent='ш'.repeat(8)+' ш'.repeat(400);
  const large=el.getBoundingClientRect();
  probe.remove();
  el.appendChild(keep);
  const side=(a,b,start,end)=>Math.abs(a[start]-b[start])<.5?'end':Math.abs(a[end]-b[end])<.5?'start':'both';
  const out={};
  if(large.width-small.width>.5){
   out.width=Math.round(large.width*1000)/1000;
   out.growX={start:'left',end:'right',both:'both'}[side(small,large,'left','right')];
  }
  if(large.height-small.height>.5)out.growY={start:'up',end:'down',both:'both'}[side(small,large,'top','bottom')];
  return out.width||out.growY?out:null;
 }

 // Line boxes of rendered text, relative to the element's border box. Each line keeps its
 // characters (DOM text, before text-transform), its horizontal extent and the top of its
 // first glyph box. The first baseline comes from a zero-size inline-block.
 function measure(el,box){
  const lines=[],range=document.createRange();
  let cur=null;
  const walker=document.createTreeWalker(el,NodeFilter.SHOW_TEXT);
  for(let n;(n=walker.nextNode());){
   const str=n.data;
   for(let i=0;i<str.length;){
    const len=str.codePointAt(i)>0xffff?2:1;
    range.setStart(n,i);range.setEnd(n,i+len);
    const rects=[...range.getClientRects()].filter(q=>q.height>0);
    if(rects.length){
     const q=rects[0];
     if(!cur||q.top>=cur.bottom-.01&&q.left<=cur.right+.5&&q.top-cur.top>.5*Math.min(q.height,cur.bottom-cur.top)){
      cur={chars:'',left:q.left,right:q.right,top:q.top,bottom:q.bottom};lines.push(cur);
     }
     cur.chars+=str.slice(i,i+len);
     // Extents cover glyphs only: collapsible spaces at a line end hang or vanish.
     if(!/\s/.test(str[i])){
      if(!cur.inked){cur.left=q.left;cur.right=q.right;cur.inked=true}
      cur.left=Math.min(cur.left,q.left);cur.right=Math.max(cur.right,q.right);
     }
     cur.bottom=Math.max(cur.bottom,q.bottom);
    }
    i+=len;
   }
  }
  const marker=document.createElement('span');
  // all:unset keeps the inherited font and drops what page rules give every element (main *{position:absolute}).
  marker.style.cssText='all:unset!important;display:inline-block!important;width:0!important;height:0!important;vertical-align:baseline!important';
  // In a flex or grid container the text is an anonymous item; a span takes its place.
  let host=el,wrap=null;
  if(/flex|grid/.test(getComputedStyle(el).display)){
   wrap=document.createElement('span');
   wrap.style.cssText='all:unset!important';
   while(el.firstChild)wrap.appendChild(el.firstChild);
   el.appendChild(wrap);host=wrap;
  }
  host.insertBefore(marker,host.firstChild);
  const baseline=marker.getBoundingClientRect().bottom-box.top;
  marker.remove();
  if(wrap){while(wrap.firstChild)el.insertBefore(wrap.firstChild,wrap);wrap.remove()}
  const r=v=>Math.round(v*1000)/1000;
  // Collapsible white space only: a no-break space stays in the line text.
  return {baseline:r(baseline),lines:lines.map(l=>({text:l.chars.replace(/[ \t\r\n]+/g,' ').replace(/^ | $/g,''),
   x:r(l.left-box.left),w:r(l.right-l.left),top:r(l.top-box.top),h:r(l.bottom-l.top)}))};
 }
 // Inline formatting inside one text block: span, strong, b, em, i, u, s, small, sub, sup and
 // br. The block becomes one TMP label; each styled stretch is a run.
 const INLINE=['SPAN','STRONG','B','EM','I','U','S','SMALL','SUB','SUP','BR','MARK','CODE','DEL','INS','Q','ABBR','DFN','KBD','SAMP','VAR','CITE','TIME','DATA','A','BDI','BDO','WBR'];
 function rich(el){
  // Parts with an id are separate nodes, and children of flex or grid containers are items.
  const all=[...el.querySelectorAll('*')];
  return all.length>0&&all.every(c=>INLINE.includes(c.tagName)&&!c.id&&getComputedStyle(c).display.startsWith('inline'))&&
   all.some(c=>c.tagName!=='BR')&&!/flex|grid/.test(getComputedStyle(el).display)&&!!el.textContent.trim();
 }
 // Text after CSS white-space processing across element boundaries, with the element that
 // owns each character. A collapsed space keeps the style of the first space of its sequence.
 function runs(el){
  const cs=getComputedStyle(el),space=cs.whiteSpace;
  const keep=space==='pre'||space==='pre-wrap'||space==='break-spaces',preLine=space==='pre-line';
  const chars=[];let pending=null,lineStart=true;
  const emit=(c,owner)=>{chars.push({c,owner});lineStart=c==='\n'};
  (function rec(node){
   for(const n of node.childNodes){
    if(n.nodeType===3){
     const owner=n.parentElement;
     // JSON ranges feed String.slice and C# Substring: both index UTF-16 code units.
     const value=n.data;
     for(let i=0;i<value.length;i++){
      const c=value[i];
      if(keep){emit(c,owner);continue}
      if(c==='\n'&&preLine){pending=null;emit('\n',owner);continue}
      if(c===' '||c==='\t'||c==='\n'||c==='\r'){if(!lineStart&&!pending)pending=owner;continue}
      if(pending){emit(' ',pending);pending=null}
      emit(c,owner);
     }
    }else if(n.tagName==='BR'){pending=null;emit('\n',n.parentElement)}
    else if(n.nodeType===1)rec(n);
   }
  })(el);
  const text=chars.map(x=>x.c).join('');
  const out=[];
  for(let i=0;i<chars.length;i++){
   const owner=chars[i].owner;
   // A bound multiline span must remain one replaceable field, including its breaks.
   if(owner===el||(chars[i].c==='\n'&&!owner.dataset.field&&!owner.dataset.loc))continue;
   const last=out.at(-1);
   if(last&&last.el===owner&&last.end===i){last.end=i+1;continue}
   out.push({el:owner,start:i,end:i+1});
  }
  return {text,runs:out.map(r=>{
   const s=getComputedStyle(r.el);
   // Decorations propagate from ancestors instead of being inherited.
   const lines=new Set();let shift=0,key={};
   for(let e=r.el;e&&e!==el;e=e.parentElement){
    const st=getComputedStyle(e);
    for(const d of st.textDecorationLine.split(' '))if(d!=='none')lines.add(d);
    const parent=parseFloat(getComputedStyle(e.parentElement).fontSize);
    const va=st.verticalAlign;
    if(va==='sub')shift-=Math.floor(parent/5+1);
    else if(va==='super')shift+=Math.floor(parent/3+1);
    else if(/px$/.test(va))shift+=parseFloat(va);
    else if(/%$/.test(va))shift+=parseFloat(va)/100*(parseFloat(st.lineHeight)||parseFloat(st.fontSize)*1.2);
    else if(va!=='baseline')shift+=0;
    if(!key.field&&e.dataset.field)key.field=e.dataset.field;
    if(!key.loc&&e.dataset.loc)key.loc=e.dataset.loc;
   }
   for(const d of cs.textDecorationLine.split(' '))if(d!=='none')lines.delete(d);
   return {start:r.start,end:r.end,tag:r.el.localName,font:fontOf(s),size:parseFloat(s.fontSize),color:s.color,
    spacing:parseFloat(s.letterSpacing)||0,decoration:[...lines].join(' '),transform:s.textTransform,shift,
    field:key.field||'',loc:key.loc||''};
  })};
 }
 return {faces,load,fontOf,measure,fit,families,rich,runs,INLINE};
}

// ---------------------------------------------------------------- Node side: font files

const cache=new Map();
// Minimal sfnt reader: table directory, cmap (formats 4 and 12), name, OS/2 and hhea.
export function readFont(file){
 if(cache.has(file))return cache.get(file);
 const buf=fs.readFileSync(file);
 const tag=buf.toString('latin1',0,4);
 if(tag==='wOFF'||tag==='wOF2')throw Object.assign(Error('WOFF'),{code:'format'});
 if(tag==='ttcf')throw Object.assign(Error('TTC'),{code:'format'});
 const tables={};
 const n=buf.readUInt16BE(4);
 for(let i=0;i<n;i++){const o=12+i*16;tables[buf.toString('latin1',o,o+4)]={off:buf.readUInt32BE(o+8),len:buf.readUInt32BE(o+12)}}
 const cmap=new Set();
 const c=tables.cmap;
 if(c){
  const subs=buf.readUInt16BE(c.off+2);
  let best=null;
  for(let i=0;i<subs;i++){
   const p=buf.readUInt16BE(c.off+4+i*8),e=buf.readUInt16BE(c.off+6+i*8),off=c.off+buf.readUInt32BE(c.off+8+i*8);
   const fmt=buf.readUInt16BE(off);
   const score=(fmt===12?2:fmt===4?1:0)+((p===3&&(e===1||e===10))||p===0?1:0);
   if((fmt===4||fmt===12)&&(!best||score>best.score))best={off,fmt,score};
  }
  if(best?.fmt===4){
   const off=best.off,seg=buf.readUInt16BE(off+6)/2;
   const ends=off+14,starts=ends+seg*2+2,deltas=starts+seg*2,ranges=deltas+seg*2;
   for(let s=0;s<seg;s++){
    const end=buf.readUInt16BE(ends+s*2),start=buf.readUInt16BE(starts+s*2),delta=buf.readInt16BE(deltas+s*2),ro=buf.readUInt16BE(ranges+s*2);
    for(let ch=start;ch<=end&&ch!==0xffff;ch++){
     let g;
     if(ro===0)g=(ch+delta)&0xffff;
     else{const gi=ranges+s*2+ro+(ch-start)*2;g=buf.readUInt16BE(gi);if(g)g=(g+delta)&0xffff}
     if(g)cmap.add(ch);
    }
   }
  }else if(best?.fmt===12){
   const off=best.off,groups=buf.readUInt32BE(off+12);
   for(let g=0;g<groups;g++){
    const s=buf.readUInt32BE(off+16+g*12),e=buf.readUInt32BE(off+20+g*12),gid=buf.readUInt32BE(off+24+g*12);
    for(let ch=s;ch<=e;ch++)if(gid+ch-s)cmap.add(ch);
   }
  }
 }
 const names={};
 const nm=tables.name;
 if(nm){
  const count=buf.readUInt16BE(nm.off+2),strings=nm.off+buf.readUInt16BE(nm.off+4);
  for(let i=0;i<count;i++){
   const r=nm.off+6+i*12,p=buf.readUInt16BE(r),id=buf.readUInt16BE(r+6),len=buf.readUInt16BE(r+8),o=buf.readUInt16BE(r+10);
   if(![1,2,4,6,16,17].includes(id)||names[id]&&p!==3)continue;
   const raw=buf.subarray(strings+o,strings+o+len);
   names[id]=p===3||p===0?Buffer.from(raw).swap16().toString('utf16le'):raw.toString('latin1');
  }
 }
 const os2=tables['OS/2'],hhea=tables.hhea,head=tables.head;
 const info={file,cmap,family:names[16]||names[1]||'',subfamily:names[17]||names[2]||'',full:names[4]||'',postScript:names[6]||'',
  upm:head?buf.readUInt16BE(head.off+18):1000,weight:os2?buf.readUInt16BE(os2.off+4):400,
  italic:os2?!!(buf.readUInt16BE(os2.off+62)&1):false,
  hhea:hhea?[buf.readInt16BE(hhea.off+4),buf.readInt16BE(hhea.off+6),buf.readInt16BE(hhea.off+8)]:null,
  typo:os2?[buf.readInt16BE(os2.off+68),buf.readInt16BE(os2.off+70),buf.readInt16BE(os2.off+72)]:null,
  win:os2?[buf.readUInt16BE(os2.off+74),buf.readUInt16BE(os2.off+76)]:null,
  useTypo:os2?!!(buf.readUInt16BE(os2.off+62)&128):false};
 cache.set(file,info);
 return info;
}

// The Unity path of a file inside a project (Assets/ or Packages/), found by the folder
// that has ProjectSettings next to Assets.
// UPM copies an imported Samples~ directory into the consuming project's Assets/Samples.
function bundledSampleFont(file){
 const sample=path.dirname(path.resolve(file));
 const manifest=path.resolve(sample,'../../package.json');
 if(path.basename(path.dirname(sample))!=='Samples~'||!fs.existsSync(manifest))return false;
 try{return JSON.parse(fs.readFileSync(manifest,'utf8')).samples?.some(entry=>
  path.resolve(path.dirname(manifest),entry.path)===sample)??false}catch{return false}
}
export function unityPath(file){
 const parts=path.resolve(file).split(path.sep);
 for(let i=parts.length-2;i>0;i--){
  if(parts[i]!=='Assets'&&parts[i]!=='Packages')continue;
  const root=parts.slice(0,i).join(path.sep)||path.sep;
  if(fs.existsSync(path.join(root,'ProjectSettings')))return parts.slice(i).join('/');
 }
 return null;
}

const inRanges=(cp,ranges)=>!ranges||ranges.some(([a,b])=>cp>=a&&cp<=b);

// Resolves the face files of a node's font chain and finds which face draws each character.
// Returns {faces, glyphs, missing, system} and reports problems through issue().
export function resolveFonts(font,text,issue){
 const faces=font.faces.map(f=>{
  if(f.system)return {...f};
  const out={...f};
  const segs=(f.ranges||[{src:f.src,ranges:null}]).map(seg=>{
   if(!seg.src.startsWith('file:'))return {ranges:seg.ranges,error:'not a local file: '+seg.src};
   const file=fileURLToPath(seg.src);
   if(!fs.existsSync(file))return {ranges:seg.ranges,file,error:'missing file'};
   try{return {ranges:seg.ranges,file,info:readFont(file)}}
   catch(e){return {ranges:seg.ranges,file,error:e.code==='format'?'format':e.message}}
  });
  const main=segs.at(-1);
  if(main.file){
   out.file=path.basename(main.file);
   out.asset=unityPath(main.file);
   out.path=main.file;
  }
  if(main.info){
   out.postScript=main.info.postScript;out.familyName=main.info.family;out.styleName=main.info.subfamily;
   out.upm=main.info.upm;out.metrics=(main.info.useTypo?main.info.typo:main.info.hhea)||main.info.hhea;
  }
  out.segments=segs;
  delete out.ranges;delete out.src;
  return out;
 });
 for(const f of faces)for(const s of f.segments||[]){
  if(s.error==='format')issue('VUI042','error',f.family,(s.file?path.basename(s.file):'font')+' is WOFF/WOFF2 or a collection. Unity imports TTF and OTF: point @font-face at a .ttf or .otf file');
  else if(s.error)issue('VUI040','error',f.family,'@font-face file '+(s.file||'')+': '+s.error);
  else if(!unityPath(s.file)&&!bundledSampleFont(s.file))issue('VUI045','warning',f.family,path.basename(s.file)+' is outside a Unity project. Copy it under Assets; the importer finds it by file name');
 }
 const glyphs=new Map(),missing=new Set(),system=new Map(),used=new Set();
 for(const ch of text){
  const cp=ch.codePointAt(0);
  if(cp===10||cp===13||cp===9)continue;
  let found=-1;
  for(let i=0;i<faces.length&&found<0;i++){
   const f=faces[i];
   if(f.system){found=i;system.set(f.family,(system.get(f.family)||'')+ch);break}
   for(const s of f.segments)if(s.info&&inRanges(cp,s.ranges)&&s.info.cmap.has(cp)){found=i;break}
  }
  if(found>=0)used.add(found);
  if(found<0)missing.add(ch);
  else if(found>0&&!faces[found].system)glyphs.set(found,(glyphs.get(found)||'')+ch);
 }
 for(const f of faces)delete f.segments;
 const uniq=s=>[...new Set(s)].join('');
 return {faces,used,glyphs:[...glyphs].map(([face,chars])=>({face,chars:uniq(chars)})),
  missing:[...missing].join(''),system:[...system].map(([family,chars])=>({family,chars:uniq(chars)}))};
}
