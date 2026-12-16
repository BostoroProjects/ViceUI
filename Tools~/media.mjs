// CSS media query parsing, evaluation and region sampling. The same expression tree is
// exported to JSON and evaluated by ViceMedia.cs in Unity, so both sides use one definition.
//
// Supported at runtime: width, height, aspect-ratio, orientation (and device-* aliases), with
// min-/max- prefixes, level 4 ranges, and, or, not, comma lists, media types all/screen/print.
// Every other feature is evaluated once by Chrome at build time and stored as a constant.

const LENGTH={px:1,em:16,rem:16,in:96,cm:96/2.54,mm:96/25.4,q:96/101.6,pt:4/3,pc:16};
const RUNTIME=new Set(['width','height','aspect-ratio','orientation','device-width','device-height','device-aspect-ratio']);

function tokenize(text){
 const tokens=[];
 const re=/\s*(<=|>=|<|>|=|\(|\)|,|:|\/|-?\d*\.?\d+(?:e[+-]?\d+)?[a-z%]*|[a-z][-a-z0-9_]*)/giy;
 let m,pos=0;
 while(pos<text.length){
  re.lastIndex=pos;
  m=re.exec(text);
  if(!m){if(/^\s*$/.test(text.slice(pos)))break;throw Error('Cannot parse media query near "'+text.slice(pos,pos+20)+'"')}
  tokens.push(m[1].toLowerCase());
  pos=re.lastIndex;
 }
 return tokens;
}

function length(token){
 const m=/^(-?\d*\.?\d+(?:e[+-]?\d+)?)([a-z]*)$/.exec(token);
 if(!m)return null;
 const unit=m[2]||'px';
 if(!(unit in LENGTH))return null;
 return parseFloat(m[1])*LENGTH[unit];
}

// Expression nodes: {op:'or'|'and'|'not', kids:[...]} | {op:'test', feature, cmp, value, den}
// | {op:'const', value:true|false, text}
export function parseMedia(text){
 const t=tokenize(text);
 let i=0;
 const peek=()=>t[i], next=()=>t[i++];
 const expect=v=>{if(t[i]!==v)throw Error('Expected '+v+' in media query "'+text+'"');i++};
 function ratio(){
  const a=parseFloat(next());
  let b=1;
  if(peek()==='/'){next();b=parseFloat(next())}
  if(!(a>0&&b>0))throw Error('Invalid ratio in "'+text+'"');
  return [a,b];
 }
 function value(feature){
  if(feature==='aspect-ratio')return ratio();
  const v=length(next());
  if(v===null)throw Error('Unsupported length in "'+text+'"');
  return [v,1];
 }
 const flip={'<':'>','>':'<','<=':'>=','>=':'<=','=':'='};
 const isCmp=v=>['<','>','<=','>=','='].includes(v);
 function canonical(name){return name.replace(/^device-/,'')}
 function test(feature,cmp,[value,den]){
  feature=canonical(feature);
  if(feature==='aspect-ratio')return {op:'test',feature:'aspect',cmp,value,den};
  return {op:'test',feature,cmp,value,den:1};
 }
 function feature(start){
  // Inside parentheses: name, name:value, name op value, value op name, value op name op value.
  const first=next();
  if(/^[a-z]/.test(first)&&peek()===')')return plain(first,null,start);
  if(/^[a-z]/.test(first)&&peek()===':'){
   next();
   const parts=[];
   while(peek()!==')'&&i<t.length)parts.push(next());
   return plain(first,parts,start);
  }
  if(/^[a-z]/.test(first)&&isCmp(peek())){
   const cmp=next();
   const name=canonical(first);
   if(!RUNTIME.has(first))return constant(start);
   return test(first,cmp,value(name==='aspect-ratio'?'aspect-ratio':name));
  }
  // value op name [op value]
  i--;
  const lowFeature=()=>{let k=i;while(t[k]&&!/^[a-z]/.test(t[k]))k++;return canonical(t[k]||'')};
  const name=lowFeature();
  if(!RUNTIME.has(name)&&!RUNTIME.has('device-'+name))return constant(start);
  const low=value(name);
  const c1=next();
  const fname=next();
  const kids=[test(fname,flip[c1],low)];
  if(isCmp(peek())){const c2=next();kids.push(test(fname,c2,value(name)))}
  return kids.length===1?kids[0]:{op:'and',kids};
 }
 function plain(name,parts,start){
  if(!RUNTIME.has(name.replace(/^(min|max)-/,'')))return constant(start);
  const prefix=/^(min|max)-/.exec(name)?.[1];
  const base=name.replace(/^(min|max)-/,'');
  if(base==='orientation'){
   if(!parts||parts.length!==1||!['portrait','landscape'].includes(parts[0]))throw Error('Invalid orientation in "'+text+'"');
   return parts[0]==='portrait'?{op:'test',feature:'aspect',cmp:'<=',value:1,den:1}:{op:'test',feature:'aspect',cmp:'>',value:1,den:1};
  }
  if(!parts){
   // Boolean context: width/height/aspect-ratio are true unless zero.
   return {op:'test',feature:canonical(base)==='aspect-ratio'?'aspect':canonical(base),cmp:'>',value:0,den:1};
  }
  let v;
  if(canonical(base)==='aspect-ratio'){
   const a=parseFloat(parts[0]),b=parts[1]==='/'?parseFloat(parts[2]):1;
   if(!(a>0&&b>0)||parts.length!==(parts[1]==='/'?3:1))throw Error('Invalid ratio in "'+text+'"');
   v=[a,b];
  }else{
   const px=parts.length===1?length(parts[0]):null;
   if(px===null)throw Error('Unsupported length in "'+text+'"');
   v=[px,1];
  }
  return test(base,prefix==='min'?'>=':prefix==='max'?'<=':'=',v);
 }
 function constant(start){
  // Skip to the matching parenthesis; Chrome evaluates this feature at build time.
  let depth=1;
  while(i<t.length&&depth){const v=next();if(v==='(')depth++;if(v===')')depth--}
  i--;
  return {op:'const',text:null,start};
 }
 function inParens(){
  expect('(');
  const start=i;
  let node;
  if(peek()==='('||peek()==='not')node=condition();
  else node=feature(start);
  if(node.op==='const'&&node.text===null){
   node.text='('+t.slice(start,i).join(' ').replace(/ ?: ?/g,': ').replace(/ \/ /g,'/')+')';
   delete node.start;
  }
  expect(')');
  return node;
 }
 function condition(){
  if(peek()==='not'){next();return {op:'not',kids:[inParens()]}}
  const kids=[inParens()];
  const join=peek()==='and'||peek()==='or'?peek():null;
  while(join&&peek()===join){next();kids.push(inParens())}
  return kids.length===1?kids[0]:{op:join,kids};
 }
 function query(){
  if(peek()==='(' || (peek()==='not'&&t[i+1]==='('))return condition();
  let negate=false;
  if(peek()==='not'){next();negate=true}
  else if(peek()==='only')next();
  const type=next();
  let node={op:'const',value:['all','screen'].includes(type),text:type};
  if(peek()==='and'){next();node={op:'and',kids:[node,condition()]}}
  return negate?{op:'not',kids:[node]}:node;
 }
 const list=[query()];
 while(peek()===','){next();list.push(query())}
 if(i!==t.length)throw Error('Unexpected "'+t[i]+'" in media query "'+text+'"');
 return list.length===1?list[0]:{op:'or',kids:list};
}

export function constants(node,out=[]){
 if(node.op==='const'&&node.text&&node.value===undefined)out.push(node);
 for(const k of node.kids||[])constants(k,out);
 return out;
}

function compare(a,cmp,b){
 // Exact for integer pixels; a small epsilon keeps 1500 <= 1500.0000001 stable for floats.
 const e=1e-4;
 switch(cmp){
  case '<':return a<b-e;
  case '>':return a>b+e;
  case '<=':return a<=b+e;
  case '>=':return a>=b-e;
  default:return Math.abs(a-b)<=e;
 }
}

export function evaluate(node,w,h){
 switch(node.op){
  case 'or':return node.kids.some(k=>evaluate(k,w,h));
  case 'and':return node.kids.every(k=>evaluate(k,w,h));
  case 'not':return !evaluate(node.kids[0],w,h);
  case 'const':return !!node.value;
  default:
   if(node.feature==='aspect')return compare(w*node.den,node.cmp,h*node.value);
   return compare(node.feature==='width'?w:h,node.cmp,node.value);
 }
}

// Flatten a tree into the array form read by Unity's JsonUtility: root is node 0.
export function flatten(node){
 const nodes=[];
 (function add(n){
  const index=nodes.length;
  const item={op:n.op,kids:[],feature:n.feature||'',cmp:n.cmp||'',value:n.op==='const'?(n.value?1:0):(n.value??0),den:n.den??1};
  nodes.push(item);
  for(const k of n.kids||[])item.kids.push(add(k));
  return index;
 })(node);
 return nodes;
}

function thresholds(node,out={w:new Set(),h:new Set(),r:new Set()}){
 if(node.op==='test'){
  if(node.feature==='width')out.w.add(node.value);
  else if(node.feature==='height')out.h.add(node.value);
  else out.r.add(node.value/node.den);
 }
 for(const k of node.kids||[])thresholds(k,out);
 return out;
}

// Viewports covering every combination of rule results within [lo, hi]. Each threshold is
// sampled one pixel before, on, and after the boundary, plus midpoints between boundaries.
export function samples(trees,[[w0,h0],[w1,h1]]){
 const all={w:new Set(),h:new Set(),r:new Set()};
 for(const t of trees){const s=thresholds(t);for(const k of 'whr')for(const v of s[k])all[k].add(v)}
 function axis(values,lo,hi){
  const points=new Set([lo,hi]);
  for(const v of values)for(const p of [Math.floor(v)-1,Math.floor(v),Math.ceil(v),Math.ceil(v)+1])
   if(p>=lo&&p<=hi)points.add(p);
  const sorted=[...points].sort((a,b)=>a-b);
  for(let k=1;k<sorted.length;k++)if(sorted[k]-sorted[k-1]>2)points.add(Math.round((sorted[k]+sorted[k-1])/2));
  return [...points].sort((a,b)=>a-b);
 }
 const W=axis(all.w,w0,w1),H=axis(all.h,h0,h1);
 const points=new Map();
 const put=(w,h)=>{if(w>=w0&&w<=w1&&h>=h0&&h<=h1)points.set(w+'x'+h,[w,h])};
 for(const w of W)for(const h of H)put(w,h);
 for(const r of all.r){
  for(const w of W)for(const h of [Math.floor(w/r)-1,Math.floor(w/r),Math.ceil(w/r),Math.ceil(w/r)+1])put(w,h);
  for(const h of H)for(const w of [Math.floor(h*r)-1,Math.floor(h*r),Math.ceil(h*r),Math.ceil(h*r)+1])put(w,h);
 }
 return {widths:W,heights:H,points:[...points.values()],thresholds:{width:[...all.w].sort((a,b)=>a-b),height:[...all.h].sort((a,b)=>a-b),ratio:[...all.r].sort((a,b)=>a-b)}};
}

export const signature=(trees,w,h)=>trees.map(t=>evaluate(t,w,h)?'1':'0').join('');

// One profile per distinct combination of rule results. The representative viewport is the
// sample closest to the reference size in log space; the reference itself is always profile 0.
export function regions(trees,range,reference){
 const {points,thresholds}=samples(trees,range);
 const groups=new Map();
 const distance=([w,h])=>Math.log(w/reference[0])**2+Math.log(h/reference[1])**2;
 for(const p of points){
  const key=signature(trees,...p);
  const g=groups.get(key);
  if(!g)groups.set(key,{signature:key,viewport:p,count:1});
  else{g.count++;if(distance(p)<distance(g.viewport))g.viewport=p}
 }
 const base=signature(trees,...reference);
 const list=[...groups.values()];
 const first=list.find(g=>g.signature===base)||{signature:base,viewport:reference,count:0};
 first.viewport=reference;
 return {profiles:[first,...list.filter(g=>g!==first).sort((a,b)=>distance(a.viewport)-distance(b.viewport))],points,thresholds};
}

// The single scale formula shared by the compiler, the editor and the game.
//   s = clamp(min(areaW / refW, areaH / refH), minScale, maxScale)   (maxScale 0 = no limit)
//   viewport = area / s   (CSS pixels)
export function fitScale(area,reference,minScale,maxScale,match=null,linearMatch=false){
 const w=area[0]/reference[0],h=area[1]/reference[1];
 let s=match==null?Math.min(w,h):linearMatch?w*(1-match)+h*match:w**(1-match)*h**match;
 if(minScale>0)s=Math.max(s,minScale);
 if(maxScale>0)s=Math.min(s,maxScale);
 return s;
}
export function viewportFor(area,reference,minScale,maxScale,match=null,linearMatch=false){
 const s=fitScale(area,reference,minScale,maxScale,match,linearMatch);
 return {scale:s,viewport:[area[0]/s,area[1]/s]};
}
