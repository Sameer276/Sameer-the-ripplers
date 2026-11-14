import {performance} from 'node:perf_hooks';
import os from 'node:os';
import {mkdir,writeFile} from 'node:fs/promises';
import {randomUUID} from 'node:crypto';
import {readFileSync} from 'node:fs';
import https from 'node:https';
const origin='https://localhost:7443';
const agent=new https.Agent({keepAlive:true,maxSockets:16,ca:readFileSync(process.env.RIPPLERS_TEST_TLS_CERTIFICATE_FILE),rejectUnauthorized:true});
function verifiedRequest(url,options){return new Promise((resolve,reject)=>{
 const request=https.request(url,{agent,method:options.method,headers:options.headers,signal:options.signal},response=>{
  const chunks=[];response.on('data',chunk=>chunks.push(chunk));response.on('error',reject);response.on('end',()=>{
   const headers=new Headers();for(const[key,value]of Object.entries(response.headers))for(const item of Array.isArray(value)?value:[value])if(item!==undefined)headers.append(key,item);
   resolve(new Response(response.statusCode===204||response.statusCode===304?null:Buffer.concat(chunks),{status:response.statusCode,headers}));
  });
 });request.on('error',reject);if(options.body)request.write(options.body);request.end();
});}
// Fixed local fixture origins and fixed volumes: never target a real store.
class Client{
 cookies=new Map();csrf='';
 async request(path,method='GET',data,extra={}){
  const response=await verifiedRequest(origin+path,{method,signal:AbortSignal.timeout(20000),headers:{'Content-Type':'application/json',Origin:origin,'X-Ripplers-Client':'storefront',Cookie:[...this.cookies].map(([k,v])=>k+'='+v).join('; '),...(this.csrf?{'X-Cart-CSRF':this.csrf}:{}),...extra},...(data===undefined?{}:{body:JSON.stringify(data)})});
  for(const cookie of response.headers.getSetCookie()){const pair=cookie.split(';')[0],split=pair.indexOf('=');this.cookies.set(pair.slice(0,split),pair.slice(split+1));}
  return response;
 }
 async json(path,method='GET',data,extra){const r=await this.request(path,method,data,extra);if(!r.ok)throw new Error(`Fixture request failed: ${method} ${path} status ${r.status}`);return r.json();}
 async start(){this.csrf=(await this.json('/api/v1/shopping/session','POST',{})).csrfToken;}
}
const result={testOnly:true,measuredAt:new Date().toISOString(),hardware:{platform:os.platform(),cpu:os.cpus()[0].model,logicalCpus:os.cpus().length,node:process.version},methodology:'Bounded loopback HTTPS Kestrel and production Angular SSR, disposable PostgreSQL with 5000 additional synthetic products. Warm process and query compilation; no external load generator, CDN, WAN, multi-host or field-performance claim. Nearest-rank latency percentiles; small sample p99 is approximate.',phases:[]};
const percentile=(values,p)=>values[Math.max(0,Math.ceil(values.length*p)-1)];
async function measure(name,count,concurrency,request){
 await (await request()).arrayBuffer();let cursor=0;const times=[],statuses={};let bytes=0;const began=performance.now();
 await Promise.all(Array.from({length:concurrency},async()=>{while(cursor++<count){const t=performance.now();const r=await request();const body=await r.arrayBuffer();bytes+=body.byteLength;times.push(performance.now()-t);statuses[r.status]=(statuses[r.status]??0)+1;}}));
 times.sort((a,b)=>a-b);const errors=Object.entries(statuses).filter(([s])=>Number(s)>=400).reduce((sum,[,n])=>sum+n,0);
 const phase={name,requests:count,concurrency,p50Ms:percentile(times,.50),p95Ms:percentile(times,.95),p99Ms:percentile(times,.99),durationMs:performance.now()-began,errorRate:errors/count,statuses,averageResponseBytes:Math.round(bytes/count)};result.phases.push(phase);console.log(JSON.stringify(phase));if(errors)throw new Error('Unexpected errors in bounded load phase '+name);
}
const guest=new Client();await guest.start();const product=await guest.json('/api/v1/catalog/products/test-checkout-shirt');const variant=product.variants.find(v=>v.price===1000);if(!variant)throw new Error('Isolated checkout variant missing.');
await guest.json('/api/v1/shopping/cart/items/'+variant.id,'PUT',{quantity:1},{'If-Match':`"${(await guest.json('/api/v1/shopping/cart')).version}"`});
const geography=await guest.json('/api/v1/shopping/checkout/options');const delivery=i=>({fullName:'TEST ONLY Load Customer',phone:'03000000'+String(i).padStart(3,'0'),email:null,provinceId:geography.provinces[0].id,cityId:geography.cities[0].id,locality:'TEST ONLY Load Area',address:'TEST ONLY load address. Do not deliver.',postalCode:null,instructions:'TEST ONLY'});
await measure('homepage',20,2,()=>guest.request('/'));
await measure('listing',60,4,()=>guest.request('/api/v1/catalog/products?page=1&pageSize=24'));
await measure('search',60,4,()=>guest.request('/api/v1/catalog/products?q=checkout&pageSize=24'));
await measure('product',60,4,()=>guest.request('/api/v1/catalog/products/test-checkout-shirt'));
await measure('cart',60,4,()=>guest.request('/api/v1/shopping/cart'));
await measure('checkout-quote',24,2,()=>guest.request('/api/v1/shopping/checkout/quote','POST',{delivery:delivery(1),discountCode:null}));
const shoppers=[];for(let i=0;i<8;i++){const c=new Client();await c.start();await c.json('/api/v1/shopping/cart/items/'+variant.id,'PUT',{quantity:1},{'If-Match':`"${(await c.json('/api/v1/shopping/cart')).version}"`});const d=delivery(i+20);const quote=await c.json('/api/v1/shopping/checkout/quote','POST',{delivery:d,discountCode:null});shoppers.push({c,key:randomUUID(),body:{quoteId:quote.id,delivery:d,discountCode:null,website:''}});}
const placements=await Promise.all(shoppers.flatMap(s=>[0,1].map(async()=>{const t=performance.now();const r=await s.c.request('/api/v1/shopping/checkout/orders','POST',s.body,{'Idempotency-Key':s.key});const data=await r.json();return{status:r.status,ms:performance.now()-t,number:r.ok?data.number:null};})));
const numbers=new Set(placements.filter(p=>p.status===200).map(p=>p.number));if(numbers.size!==6||placements.some(p=>![200,409].includes(p.status)))throw new Error('Concurrent order safety failed.');
const staff=new Client();const csrf=(await staff.json('/api/v1/auth/admin/csrf')).token;await staff.json('/api/v1/auth/admin/login','POST',{email:process.env.RIPPLERS_TEST_EMAIL,password:process.env.RIPPLERS_TEST_PASSWORD},{'X-CSRF-TOKEN':csrf});
const inventory=await staff.json('/api/v1/admin/inventory/variants/'+variant.id);const onHand=inventory.balances.reduce((s,b)=>s+b.onHand,0),reserved=inventory.balances.reduce((s,b)=>s+b.reserved,0);const orders=await staff.json('/api/v1/admin/orders');
if(onHand!==6||reserved!==6||orders.totalItems!==6)throw new Error('Post-load stock or order invariant failed.');
const times=placements.map(p=>p.ms).sort((a,b)=>a-b);result.concurrentOrders={requests:16,concurrentClients:8,initialStock:6,uniqueOrders:6,reserved,onHand,duplicateOrders:0,oversoldUnits:0,expectedStockConflicts:placements.filter(p=>p.status===409).length,p50Ms:percentile(times,.5),p95Ms:percentile(times,.95),p99Ms:percentile(times,.99)};
await mkdir('docs/verification',{recursive:true});await writeFile('docs/verification/phase-10-load.json',JSON.stringify(result,null,2)+'\n');console.log('Bounded isolated load verification completed; no production data used.');
agent.destroy();
