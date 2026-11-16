// Read-only Lighthouse lab measurements of the normal, populated local store.
import {spawn} from 'node:child_process';
import {copyFile,mkdir,readFile,writeFile} from 'node:fs/promises';
import {resolve} from 'node:path';
import os from 'node:os';
import https from 'node:https';
const output='.local/theme-performance',cli=resolve('.local/performance-tools/node_modules/lighthouse/cli/index.js');
await mkdir(output,{recursive:true});const pages=[];let sample;const excludedRuns=[];
const environment={...process.env,CHROME_PATH:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe'};
const pick=r=>({performance:r.categories.performance.score*100,accessibility:r.categories.accessibility.score*100,lcpMs:r.audits['largest-contentful-paint'].numericValue,cls:r.audits['cumulative-layout-shift'].numericValue,tbtMs:r.audits['total-blocking-time'].numericValue,fcpMs:r.audits['first-contentful-paint'].numericValue});
for(const [name,path]of [['home','/'],['listing','/products'],['product','/products/premium-grey-trouser']]){
 const url='https://localhost:7080'+path,ca=await readFile(process.env.NODE_EXTRA_CA_CERTS);
 await new Promise((done,reject)=>https.get(url,{ca},r=>{r.resume();r.on('end',()=>r.statusCode===200?done():reject(Error('Warmup failed')))}).on('error',reject));
 const mobile=[];let desktop;
 for(const mode of ['mobile-1','mobile-2','mobile-3','desktop']){
  const file=`${output}/${name}-${mode}.json`,args=[cli,url,'--chrome-flags=--headless=new --disable-backgrounding-occluded-windows --disable-renderer-backgrounding','--only-categories=performance,accessibility,best-practices','--output=json','--output-path='+file,'--quiet'];if(mode==='desktop')args.push('--preset=desktop');
  let r;try{r=JSON.parse(await readFile(file,'utf8'));}catch{}
  const invalid=report=>report?.runtimeError||report?.audits?.['network-requests']?.details?.items?.some(i=>i.statusCode===429);
  if(r&&invalid(r)){excludedRuns.push({name,mode,reason:'HTTP 429 affected the document or a page resource'});await copyFile(file,file+'.rate-limited');r=undefined;}
  if(!r){
   // Pace the runner; never disable or increase the application's rate limits.
   console.log('Waiting 30 seconds before '+name+' '+mode);await new Promise(done=>setTimeout(done,30000));
   await new Promise((done,reject)=>{const child=spawn(process.execPath,args,{env:environment,stdio:['ignore','ignore','pipe']});let error='';child.stderr.on('data',d=>error+=d);child.on('error',reject);child.on('exit',code=>code===0?done():reject(Error(error.slice(-1500))));});
   r=JSON.parse(await readFile(file,'utf8'));
  }
  if(invalid(r))throw Error('Rate-limited or incomplete Lighthouse run; stop and wait before resuming.');sample??=r;const metrics=pick(r);console.log(JSON.stringify({name,mode,...metrics}));if(mode==='desktop')desktop=metrics;else mobile.push(metrics);
 }
 const median=key=>mobile.map(r=>r[key]).sort((a,b)=>a-b)[1];pages.push({name,url,mobile,mobileMedian:Object.fromEntries(Object.keys(mobile[0]).map(k=>[k,median(k)])),desktop});
}
await writeFile('docs/theme-redesign/performance.json',JSON.stringify({measuredAt:new Date().toISOString(),tool:'Lighthouse '+sample.lighthouseVersion,cpu:os.cpus()[0].model,platform:os.platform(),node:process.version,browser:sample.environment.hostUserAgent,methodology:'Normal local Development storefront with real published products; no order writes. Warm SSR/API, three fresh-browser cold-cache default simulated-mobile runs per route and one desktop-preset run. Builds and regressions finished before measurement. Audits paced with 30-second pauses; valid earlier trials retained, HTTP-429-affected trials excluded and retained separately. No field INP measurement or guarantee.',settings:{throttlingMethod:sample.configSettings.throttlingMethod,throttling:sample.configSettings.throttling,screenEmulation:sample.configSettings.screenEmulation},excludedRuns,pages,rawReports:output},null,2)+'\n');
