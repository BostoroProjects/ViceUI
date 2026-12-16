import fs from 'node:fs';
import {spawnSync} from 'node:child_process';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

const [directory,...args]=process.argv.slice(2);
const dir=directory&&path.resolve(directory);
const compiler=fileURLToPath(new URL('viceui.mjs',import.meta.url));
const targets=args.filter(a=>!['--json','--strict'].includes(a));
if(!dir||targets.length!==1||!/^([a-zA-Z]\w*|--all)$/.test(targets[0])){
 console.error('node doctor.mjs ScreenDirectory Screen|--all [--json] [--strict]');
 process.exit(2);
}
const names=targets[0]==='--all'?fs.readdirSync(dir).filter(f=>/^[a-zA-Z]\w*\.html$/.test(f)).sort().map(f=>f.slice(0,-5)):targets;
const screens=names.map(name=>{
 const result=spawnSync(process.execPath,[compiler,path.join(dir,name+'.html'),dir,'validate','--json'],{encoding:'utf8',windowsHide:true,maxBuffer:8000000});
 try{
  const screen=JSON.parse(result.stdout);
  if((result.status===0)===screen.ok)return screen;
 }catch{}
 return {screen:name,ok:false,profiles:[],issues:[{code:'VUI101',severity:'error',message:result.error?.message||result.stderr||'Compiler failed'}]};
});
const issues=screens.flatMap(s=>s.issues);
const warnings=issues.filter(i=>i.severity==='warning').length;
const errors=issues.length-warnings;
const strict=args.includes('--strict');
const ok=screens.length>0&&screens.every(s=>s.ok)&&(!strict||!warnings);
if(args.includes('--json'))console.log(JSON.stringify({ok,strict,errors,warnings,screens},null,2));
else{
 for(const s of screens){
  console.log(s.screen,s.ok?'OK':'FAILED',s.profiles.length,'profiles',s.buttons??'-','buttons');
  for(const i of s.issues)console.log(' ',i.severity,i.code,i.source&&i.source!==s.source?i.source:"",i.line?'L'+i.line:'',i.width||'',i.theme||'',i.id||i.tag||'',i.property||'',i.message);
 }
 console.log(ok?'PASS':'FAIL',errors,'errors',warnings,'warnings');
}
if(!ok)process.exitCode=1;
