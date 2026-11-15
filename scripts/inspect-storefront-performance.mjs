// Read-only diagnostics against the existing disposable catalog preview. No credentials.
import {chromium} from '@playwright/test';
import {mkdir,writeFile} from 'node:fs/promises';
const origin=process.env.CATALOG_PREVIEW_URL??'http://127.0.0.1:4300';
const output=process.env.PERFORMANCE_DIAGNOSTICS_OUTPUT??'.local/performance-correction-before';
await mkdir(output,{recursive:true});
const browser=await chromium.launch({channel:process.env.PW_BROWSER_CHANNEL??'msedge'});
const report={measuredAt:new Date().toISOString(),methodology:'Fresh context per page, 412x823 CSS pixels / DPR 1.75, unthrottled browser timing. Hydration observations are SSR ngh-attribute removal proxies, not Angular internal duration. Warm reload in the same context measures HTTP cache reuse. Lighthouse simulated metrics are reported separately.',pages:[]};
try {
 for(const [name,path]of [['home','/'],['listing','/products?sort=price-asc'],['product','/products/test-cotton-study']]) {
  const context=await browser.newContext({viewport:{width:412,height:823},deviceScaleFactor:1.75,isMobile:true,hasTouch:true});
  const page=await context.newPage();const responses=[];
  page.on('response',async response=>{const request=response.request();if(['document','script','stylesheet','image','font','fetch','xhr'].includes(request.resourceType())){const headers=await response.allHeaders();responses.push({url:response.url(),type:request.resourceType(),status:response.status(),headers:Object.fromEntries(['cache-control','content-type','content-length','content-encoding','etag','last-modified','timing-allow-origin'].filter(name=>headers[name]).map(name=>[name,headers[name]]))});}});
  await page.addInitScript(()=>{
   const samples={lcp:[],longTasks:[],hydration:{}};window.__ripplersPerformance=samples;
   new PerformanceObserver(list=>{for(const e of list.getEntries())samples.lcp.push({startTime:e.startTime,renderTime:e.renderTime,loadTime:e.loadTime,size:e.size,url:e.url,element:e.element?.outerHTML.slice(0,1000)});}).observe({type:'largest-contentful-paint',buffered:true});
   new PerformanceObserver(list=>{for(const e of list.getEntries())samples.longTasks.push({startTime:e.startTime,duration:e.duration});}).observe({type:'longtask',buffered:true});
   const observer=new MutationObserver(records=>{for(const record of records)if(record.type==='attributes'&&record.attributeName==='ngh'&&record.oldValue!==null){const el=record.target;if(['RIP-ROOT','RIP-HOME','RIP-CATALOG-LISTING','RIP-PRODUCT-DETAIL'].includes(el.tagName))samples.hydration[el.tagName]=performance.now();}});
   observer.observe(document,{subtree:true,attributes:true,attributeOldValue:true,attributeFilter:['ngh']});
  });
  const htmlResponse=await page.goto(origin+path,{waitUntil:'networkidle'});
  await page.waitForTimeout(400);
  const cold=await page.evaluate(()=>({navigation:performance.getEntriesByType('navigation')[0].toJSON(),...window.__ripplersPerformance,resources:performance.getEntriesByType('resource').map(e=>e.toJSON()),fonts:{status:document.fonts.status,count:document.fonts.size},images:[...document.images].map(img=>({src:img.currentSrc,width:img.naturalWidth,height:img.naturalHeight,loading:img.loading,priority:img.fetchPriority,sizes:img.sizes,rect:img.getBoundingClientRect().toJSON()})),styles:{inlineBytes:[...document.querySelectorAll('style')].reduce((n,e)=>n+e.textContent.length,0),external:[...document.querySelectorAll('link[rel=stylesheet]')].map(e=>e.href)}}));
  const html=await htmlResponse.text();await writeFile(`${output}/${name}.html`,html);
  await page.reload({waitUntil:'networkidle'});
  const warm=await page.evaluate(()=>({navigation:performance.getEntriesByType('navigation')[0].toJSON(),resources:performance.getEntriesByType('resource').map(e=>e.toJSON())}));
  report.pages.push({name,path,cold,warm,responses});await context.close();
 }
 const reads=[];
 for(const path of ['/api/v1/catalog/home','/api/v1/catalog/products?sort=price-asc','/api/v1/catalog/products/test-cotton-study']) {
  const durations=[];for(let i=0;i<5;i++){const start=performance.now();const response=await fetch(origin+path);if(!response.ok)throw Error(`Public read failed: ${path}`);await response.arrayBuffer();durations.push(performance.now()-start);}
  reads.push({path,durationsMs:durations,medianMs:durations.toSorted((a,b)=>a-b)[2]});
 }
 report.publicApiReads=reads;await writeFile(`${output}/runtime.json`,JSON.stringify(report,null,2)+'\n');
 console.log(JSON.stringify(report.pages.map(p=>({page:p.name,lcp:p.cold.lcp.at(-1)?.startTime,ttfb:p.cold.navigation.responseStart,hydration:p.cold.hydration,longTasks:p.cold.longTasks.length,fonts:p.cold.fonts}))));
}finally{await browser.close();}
