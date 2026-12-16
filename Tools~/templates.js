// Expand repeated keys and reusable components before Chrome measures the page.
(()=>{
 try{
  const defs=new Map(Object.entries(window.ViceComponents||{}));
  for(const t of document.querySelectorAll('template[data-component]')){
   const key=t.dataset.component;
   if(!key||defs.has(key))throw Error('Duplicate or empty component '+key);
   defs.set(key,t.innerHTML);
   t.remove();
  }
  function substitute(block,fields){
   const format=value=>value.replace(/\{\{([\w-]+)\}\}/g,(_,key)=>{
    if(!Object.hasOwn(fields,key))throw Error('Missing field '+key+' in '+fields.id);
    return String(fields[key]);
   });
   for(const node of block.querySelectorAll('*')){
    for(const attr of [...node.attributes]){
     if(attr.name==='data-src'){node.setAttribute('src',format(attr.value));node.removeAttribute(attr.name)}
     else if(attr.name==='id'||attr.name.startsWith('data-prop-'))node.setAttribute(attr.name,format(attr.value));
    }
    for(const child of node.childNodes)if(child.nodeType===3)child.nodeValue=format(child.nodeValue);
   }
  }
  function expand(scope,stack=[]){
   for(const use of scope.querySelectorAll('vice-use')){
    if(!scope.contains(use))continue;
    const key=use.dataset.component;
    if(!defs.has(key))throw Error('Unknown component '+key);
    if(stack.includes(key)||stack.length>=16)throw Error('Recursive component '+[...stack,key].join(' > '));
    if(!/^[-\w]+$/.test(use.id))throw Error('Component '+key+' needs a unique id');
    const t=document.createElement('template');
    t.innerHTML=defs.get(key);
    const block=t.content,root=block.firstElementChild;
    if(block.childElementCount!==1)throw Error('One root required for '+key);
    const props=Object.create(null);
    for(const attr of [...use.attributes]){
     if(attr.name.startsWith('data-prop-'))props[attr.name.slice(10)]=attr.value;
     else if(attr.name==='class')root.classList.add(...use.classList);
     else if(attr.name!=='id'&&attr.name!=='data-component')root.setAttribute(attr.name,attr.value);
    }
    props.id=use.id;
    substitute(block,props);
    if(!root.id)root.id=use.id;
    root.dataset.viceComponent=key;
    const slots=new Map();
    for(const slot of block.querySelectorAll('slot')){
     const name=slot.name||'';
     if(slots.has(name))throw Error('Duplicate slot '+name+' in '+key);
     slots.set(name,slot);
    }
    const assigned=new Map();
    for(const child of [...use.childNodes]){
     if(child.nodeType!==1 && (child.nodeType!==3||!child.textContent.trim()))continue;
     const name=child.getAttribute?.('slot')||'';
     if(!slots.has(name))throw Error('Unknown slot '+name+' in '+key);
     child.removeAttribute?.('slot');
     if(!assigned.has(name))assigned.set(name,[]);
     assigned.get(name).push(child);
    }
    for(const [name,slot] of slots)slot.replaceWith(...(assigned.get(name)||slot.childNodes));
    expand(block,[...stack,key]);
    use.replaceWith(block);
   }
  }
  function repeat(template){
   const source=document.getElementById(template.dataset.repeat);
   if(!source)throw Error('Missing repeat source '+template.dataset.repeat);
   const keys=new Set();
   for(const item of JSON.parse(source.textContent)){
    if(!/^[\w-]+$/.test(item.id)||!item.id||keys.has(item.id))throw Error('Invalid row key: '+item.id);
    keys.add(item.id);
    const block=template.content.cloneNode(true);
    if(block.childElementCount!==1)throw Error('One root required per row');
    block.firstElementChild.dataset.row=item.id;
    substitute(block,item);
    expand(block);
    template.before(block);
   }
   template.remove();
  }
  expand(document);
  for(const t of document.querySelectorAll('template[data-repeat]'))repeat(t);
  const page=document.querySelector('main[data-themes]');
  if(page){
   const names=page.dataset.themes.trim().split(/\s+/);
   page.dataset.theme=names[0];
   for(const b of page.querySelectorAll('[data-next-theme]'))b.onclick=()=>page.dataset.theme=names[(names.indexOf(page.dataset.theme)+1)%names.length];
   for(const b of page.querySelectorAll('[data-toggle]'))b.onclick=()=>b.setAttribute('aria-pressed',String(b.getAttribute('aria-pressed')!=='true'));
  }
 }catch(error){document.documentElement.dataset.viceError=error.message;throw error}
})();
