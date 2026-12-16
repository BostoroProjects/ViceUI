// CSS lengths that follow the window or the parent: calc(), min(), max(), clamp() over px, %, vw, vh, vmin and
// vmax. The compiler normalizes an authored value to this subset (var() substituted, em and rem turned into px),
// checks it against Chrome's computed value and stores the text; Runtime/ViceCss.cs evaluates the same text in
// Unity with the screen's CSS viewport and the percentage base of the property.
//
//   normalize(text, {em, rem, vars}) → expression text or null (unsupported), number when it is a plain length
//   evaluate(text, {vw, vh, percent}) → px

const UNITS=['px','%','vw','vh','vmin','vmax'];

function tokenize(text){
 const out=[];
 const re=/\s*(?:(-?(?:\d+\.?\d*|\.\d+)(?:e[+-]?\d+)?)(px|%|vw|vh|vmin|vmax|em|rem)?|([a-z-]+)\(|([()+*/,-]))/giy;
 let m;re.lastIndex=0;
 while(re.lastIndex<text.length){
  const at=re.lastIndex;
  if(/^\s*$/.test(text.slice(at)))break;
  if(!(m=re.exec(text)))throw Error('unexpected "'+text.slice(at,at+12)+'"');
  if(m[1]!==undefined)out.push({n:Number(m[1]),u:(m[2]||'').toLowerCase()});
  else if(m[3])out.push({f:m[3].toLowerCase()});
  else out.push({o:m[4]});
 }
 return out;
}

// Recursive descent: sum := product (('+'|'-') product)*, product := unit (('*'|'/') unit)*, unit := number | fn(args) | (sum)
function parse(text){
 const t=tokenize(text);let i=0;
 const peek=()=>t[i],next=()=>t[i++];
 function sum(){
  let a=product();
  while(peek()?.o==='+'||peek()?.o==='-'){const op=next().o;a={op,a,b:product()}}
  return a;
 }
 function product(){
  let a=unit();
  while(peek()?.o==='*'||peek()?.o==='/'){const op=next().o;a={op,a,b:unit()}}
  return a;
 }
 function unit(){
  const k=next();
  if(!k)throw Error('unexpected end');
  if(k.n!==undefined)return {n:k.n,u:k.u};
  if(k.o==='-'){const v=unit();return {op:'*',a:{n:-1,u:''},b:v}}
  if(k.o==='('){const v=sum();if(next()?.o!==')')throw Error('missing )');return v}
  if(k.f){
   if(!['calc','min','max','clamp'].includes(k.f))throw Error(k.f+'() is not supported');
   const args=[sum()];
   while(peek()?.o===','){next();args.push(sum())}
   if(next()?.o!==')')throw Error('missing ) after '+k.f);
   if(k.f==='calc'&&args.length!==1||k.f==='clamp'&&args.length!==3)throw Error(k.f+'() takes '+(k.f==='calc'?1:3)+' argument(s)');
   return k.f==='calc'?args[0]:{f:k.f,args};
  }
  throw Error('unexpected '+JSON.stringify(k));
 }
 const tree=sum();
 if(i<t.length)throw Error('unexpected '+JSON.stringify(t[i]));
 return tree;
}

export function evaluate(text,{vw=0,vh=0,percent=0}={}){
 return (function ev(n){
  if(n.n!==undefined){
   switch(n.u){
    case '':case 'px':return n.n;
    case '%':return n.n*percent/100;
    case 'vw':return n.n*vw/100;case 'vh':return n.n*vh/100;
    case 'vmin':return n.n*Math.min(vw,vh)/100;case 'vmax':return n.n*Math.max(vw,vh)/100;
    default:throw Error('unit '+n.u);
   }
  }
  if(n.op){const a=ev(n.a),b=ev(n.b);return n.op==='+'?a+b:n.op==='-'?a-b:n.op==='*'?a*b:a/b}
  const v=n.args.map(ev);
  return n.f==='min'?Math.min(...v):n.f==='max'?Math.max(...v):Math.max(v[0],Math.min(v[1],v[2]));
 })(parse(text));
}

// var() first (custom properties as Chrome computes them, which keeps their tokens), then em and rem in px.
// Returns {expr} for a value that depends on the window or a percentage, {px} for a fixed length, {error} otherwise.
export function normalize(text,{em=16,rem=16,vars={}}={}){
 let value=String(text).trim();
 for(let guard=0;/var\(/.test(value)&&guard<20;guard++){
  value=value.replace(/var\(\s*(--[\w-]+)\s*(?:,\s*((?:[^()]|\([^()]*\))*))?\)/g,(m,name,fallback)=>{
   const v=vars[name];
   return v!==undefined&&v!==''?v.trim():fallback!==undefined?fallback.trim():'0px';
  });
 }
 if(/var\(/.test(value))return {error:'var() nested too deep'};
 if(value==='auto'||value==='normal')return {error:value};
 let tree;
 try{
  value=value.replace(/(-?(?:\d+\.?\d*|\.\d+)(?:e[+-]?\d+)?)(rem|em)\b/gi,(m,n,u)=>String(Number(n)*(u.toLowerCase()==='rem'?rem:em))+'px');
  tree=parse(value);
 }catch(e){return {error:e.message}}
 const dynamic=JSON.stringify(tree).match(/"u":"(%|vw|vh|vmin|vmax)"/);
 if(!dynamic)return {px:evaluate(value)};
 return {expr:value.replace(/\s+/g,' ')};
}

export {UNITS};
