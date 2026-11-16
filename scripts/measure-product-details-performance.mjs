// Read-only local lab audit. Does not seed data, change limits, or write orders.
import {spawn} from 'node:child_process';
import {mkdir,readFile,writeFile} from 'node:fs/promises';
import {resolve} from 'node:path';
import os from 'node:os';
const output=process.env['RIPPLERS_PERF_OUTPUT']||'.local/phase15-lighthouse',url='https://localhost:7080/products/premium-white-t-shirt-with-logo';await mkdir(output,{recursive:true});
const reports=[],settings={};
for(const mode of ['mobile-1','mobile-2','mobile-3','desktop']){
 await new Promise(resolve=>setTimeout(resolve,45000));
 const file=`${output}/${mode}.json`,args=[resolve('.local/performance-tools/node_modules/lighthouse/cli/index.js'),url,'--chrome-flags=--headless=new --disable-backgrounding-occluded-windows --disable-renderer-backgrounding','--only-categories=performance,accessibility,best-practices','--output=json','--output-path='+file,'--quiet'];if(mode==='desktop')args.push('--preset=desktop');
 await new Promise((done,reject)=>{const child=spawn(process.execPath,args,{env:{...process.env,CHROME_PATH:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe'},stdio:['ignore','ignore','pipe']});let error='';child.stderr.on('data',d=>error+=d);child.on('error',reject);child.on('exit',code=>code===0?done():reject(Error(error.slice(-1200))));});
 const r=JSON.parse(await readFile(file,'utf8'));if(r.runtimeError||r.audits['network-requests'].details.items.some(i=>i.statusCode===429))throw Error('Invalid or rate-limited Lighthouse run; do not report it as a performance result.');
 const metrics={mode,performance:r.categories.performance.score*100,accessibility:r.categories.accessibility.score*100,lcpMs:r.audits['largest-contentful-paint'].numericValue,cls:r.audits['cumulative-layout-shift'].numericValue,tbtMs:r.audits['total-blocking-time'].numericValue,ttfbMs:r.audits.metrics.details.items[0].timeToFirstByte};reports.push(metrics);settings[mode.startsWith("mobile")?"mobile":"desktop"]=r.configSettings;console.log(JSON.stringify(metrics));
 await writeFile('docs/phase-15/performance.json',JSON.stringify({measuredAt:new Date().toISOString(),url,tool:'Lighthouse '+r.lighthouseVersion,browser:r.environment.hostUserAgent,cpu:os.cpus()[0].model,node:process.version,settings,method:'Local production SSR build, real unchanged development catalog, fresh browser/cold client cache, default simulated mobile throttling and desktop preset, 45-second pacing; no concurrent builds/tests. Three mobile runs and one desktop run. No field p75 LCP/INP data.',reports,rawReports:output},null,2));
}
