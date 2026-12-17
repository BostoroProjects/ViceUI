// Minimal Chrome DevTools Protocol driver over --remote-debugging-pipe. No npm dependencies.
// Each page gets an exact CSS viewport (width, height) and device scale factor, so the
// compiler never depends on window decorations or the headless default window size.
import {spawn} from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

export function findBrowser(){
 return [process.env.VICEUI_BROWSER,
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
  '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
  '/usr/bin/google-chrome','/usr/bin/chromium','/usr/bin/chromium-browser'].find(p=>p&&fs.existsSync(p));
}

export async function launch(browser=findBrowser(),{software=process.env.VICEUI_CHROME_SOFTWARE==='1'}={}){
 if(!browser)throw Error('Set VICEUI_BROWSER to a Chrome or Edge executable');
 const profile=fs.mkdtempSync(path.join(os.tmpdir(),'viceui-chrome-'));
 const proc=spawn(browser,['--headless',...(software?['--disable-gpu']:[]),'--no-first-run','--no-default-browser-check','--disable-extensions',
  '--disable-component-update','--disable-background-networking','--disable-sync','--disable-default-apps',
  '--hide-scrollbars','--mute-audio','--remote-debugging-pipe','--allow-file-access-from-files','--user-data-dir='+profile,'about:blank'],
  {stdio:['ignore','ignore','pipe','pipe','pipe'],windowsHide:true});
 let stderr='',buffer='',nextId=1,closed=false;
 const pending=new Map(),listeners=new Set();
 proc.stderr.on('data',d=>{stderr=(stderr+d).slice(-4000)});
 proc.stdio[4].on('data',chunk=>{
  buffer+=chunk.toString('utf8');
  let end;
  while((end=buffer.indexOf('\0'))>=0){
   const message=JSON.parse(buffer.slice(0,end));
   buffer=buffer.slice(end+1);
   if(message.id&&pending.has(message.id)){
    const {resolve,reject,method}=pending.get(message.id);
    pending.delete(message.id);
    if(message.error)reject(Error(method+': '+message.error.message));
    else resolve(message.result);
   }else for(const listener of listeners)listener(message);
  }
 });
 const exited=new Promise(resolve=>proc.on('exit',code=>{
  closed=true;
  for(const {reject,method} of pending.values())reject(Error('Chrome exited during '+method+': '+stderr));
  pending.clear();
  resolve(code);
 }));
 proc.on('error',e=>{stderr+=e.message});
 function send(method,params={},sessionId,timeout=60000){
  if(closed)return Promise.reject(Error('Chrome is not running: '+stderr));
  const id=nextId++;
  const message={id,method,params};
  if(sessionId)message.sessionId=sessionId;
  return new Promise((resolve,reject)=>{
   const timer=setTimeout(()=>{pending.delete(id);reject(Error(method+' timed out'))},timeout);
   pending.set(id,{method,resolve:v=>{clearTimeout(timer);resolve(v)},reject:e=>{clearTimeout(timer);reject(e)}});
   proc.stdio[3].write(JSON.stringify(message)+'\0');
  });
 }
 function waitFor(predicate,timeout=60000,what='event'){
  return new Promise((resolve,reject)=>{
   const listener=m=>{if(predicate(m)){listeners.delete(listener);clearTimeout(timer);resolve(m)}};
   const timer=setTimeout(()=>{listeners.delete(listener);reject(Error('Timed out waiting for '+what))},timeout);
   listeners.add(listener);
  });
 }
 const version=await send('Browser.getVersion');

 // Opens a page in a fresh browser context with the exact viewport. Virtual time mirrors the
 // former --virtual-time-budget behaviour: scripts and animations advance by the budget, then stop.
 async function open(url,{width,height,scale=1,budget=3000,transparent=true,background=null}={}){
  const {browserContextId}=await send('Target.createBrowserContext',{disposeOnDetach:true});
  const {targetId}=await send('Target.createTarget',{url:'about:blank',browserContextId});
  const {sessionId}=await send('Target.attachToTarget',{targetId,flatten:true});
  const s=(method,params,timeout)=>send(method,params,sessionId,timeout);
  await s('Page.enable');
  await s('Runtime.enable');
  const page={
   sessionId,send:s,
   async resize(w,h,dpr=scale){
    await s('Emulation.setDeviceMetricsOverride',{width:w,height:h,deviceScaleFactor:dpr,mobile:false,screenWidth:w,screenHeight:h});
    await s('Emulation.setVisibleSize',{width:w,height:h}).catch(()=>{});
   },
   async evaluate(expression,awaitPromise=true){
    const r=await s('Runtime.evaluate',{expression,awaitPromise,returnByValue:true});
    if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);
    return r.result.value;
   },
   // Lets virtual time run for ms so the page draws a new frame (a change made while time stands still is
   // otherwise not on the surface a screenshot reads).
   async advance(ms){
    const expired=waitFor(m=>m.sessionId===sessionId&&m.method==='Emulation.virtualTimeBudgetExpired',60000,'virtual time budget');
    await s('Emulation.setVirtualTimePolicy',{policy:'advance',budget:ms});
    await expired;
   },
   async screenshot(clip){
    const {data}=await s('Page.captureScreenshot',{format:'png',fromSurface:true,captureBeyondViewport:false,...(clip?{clip}:{})});
    return Buffer.from(data,'base64');
   },
   async close(){
    await send('Target.closeTarget',{targetId}).catch(()=>{});
    await send('Target.disposeBrowserContext',{browserContextId}).catch(()=>{});
   }
  };
  await page.resize(width,height,scale);
  // An opaque window colour ({r,g,b,a:1}) is set before navigation: changed on a loaded page while virtual time
  // stands still, it leaves a stale frame on the surface that screenshots read.
  if(background)await s('Emulation.setDefaultBackgroundColorOverride',{color:background});
  else if(transparent)await s('Emulation.setDefaultBackgroundColorOverride',{color:{r:0,g:0,b:0,a:0}});
  // Virtual time starts paused at zero; after navigation it advances by the budget.
  await s('Emulation.setVirtualTimePolicy',{policy:'pause'});
  const {errorText}=await s('Page.navigate',{url});
  if(errorText)throw Error('Cannot open '+url+': '+errorText);
  const expired=waitFor(m=>m.sessionId===sessionId&&m.method==='Emulation.virtualTimeBudgetExpired',120000,'virtual time budget');
  await s('Emulation.setVirtualTimePolicy',{policy:'pauseIfNetworkFetchesPending',budget});
  await expired;
  if(await page.evaluate('document.readyState')!=='complete')
   throw Error('Page did not finish loading within the virtual time budget: '+url);
  return page;
 }
 async function close(){
  if(!closed){
   await send('Browser.close',{},undefined,5000).catch(()=>{});
   const timer=setTimeout(()=>proc.kill(),5000);
   await exited;
   clearTimeout(timer);
  }
  fs.rmSync(profile,{recursive:true,force:true,maxRetries:3});
 }
 return {version:version.product,softwareRendering:software,open,close,send};
}

// Reads the pixel size of a PNG without decoding it.
export function pngSize(bytes){return [bytes.readUInt32BE(16),bytes.readUInt32BE(20)]}
