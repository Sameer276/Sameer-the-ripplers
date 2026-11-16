import {chromium,expect} from '@playwright/test';
import {readFile,writeFile,mkdir} from 'node:fs/promises';
const origin='https://localhost:7080',plan=JSON.parse(await readFile('docs/all58-import/plan.json','utf8'));
const output='docs/publication';await mkdir(output+'/screenshots',{recursive:true});const browser=await chromium.launch({channel:'msedge'});
const results={verifiedAt:new Date().toISOString(),origin,products:0,variants:0,collections:0,publicImages:0,screens:[],browserErrors:[]};
try{
 const api=await browser.newContext();async function read(path){for(let attempt=0;attempt<4;attempt++){await new Promise(r=>setTimeout(r,1000));const response=await api.request.get(new URL(path,origin).href);if(response.status()!==429)return response;console.log('Rate limit observed; waiting for the existing window.');await new Promise(r=>setTimeout(r,30000));}throw Error('Rate limit persisted; verification stopped');}async function get(path){const r=await read(path);if(!r.ok())throw Error('GET '+path+' '+r.status());return r.json();}
 const listing=[];for(let page=1;;page++){const r=await get('/api/v1/catalog/products?pageSize=48&page='+page);listing.push(...r.items);if(page>=r.totalPages)break;}
 for(const source of plan.products){const p=await get('/api/v1/catalog/products/'+source.slug);if(p.title!==source.title||p.variants.length!==source.variants.length||!listing.some(r=>r.id===p.id))throw Error('Product association mismatch '+source.slug);
  for(const v of source.variants){const variant=p.variants.find(t=>Object.entries(v.options).every(([name,value])=>t.options.some(o=>o.name===name&&o.value===value)));if(!variant||variant.price!==Number(v.price)||variant.available)throw Error('Price/options/availability mismatch '+v.sourceId);}
  if(p.media.length!==source.images.length)throw Error('Image count mismatch');for(const image of p.media){const url=image.sources?.[0]?.url||image.url;const r=await read(url);if(!r.ok()||!(await r.body()).length)throw Error('Public image missing');results.publicImages++;}
  results.products++;results.variants+=p.variants.length;
 }
 const collections=await get('/api/v1/catalog/collections?pageSize=100');for(const source of plan.collections){if(!collections.items.some(c=>c.slug===source.slug))throw Error('Collection missing '+source.slug);await get('/api/v1/catalog/collections/'+source.slug);results.collections++;}
 const category=await get('/api/v1/catalog/products?category=shop-all&pageSize=48');if(category.totalItems!==58)throw Error('Shop all category incomplete');
 const home=await get('/api/v1/catalog/home');if(!home.newArrivals?.length)throw Error('Homepage arrivals missing');
 for(const [name,viewport,isMobile]of [['desktop',{width:1440,height:1000},false],['mobile',{width:390,height:844},true]]){
  // Let the fixed public request window reset before a normal browser page journey.
  await new Promise(r=>setTimeout(r,60000));
  const context=await browser.newContext({viewport,isMobile,hasTouch:isMobile});const page=await context.newPage();page.on('pageerror',e=>results.browserErrors.push({viewport:name,error:e.message}));
  for(const [screen,path]of [['home','/'],['listing','/products'],['category','/categories/shop-all'],['collections','/collections'],['collection','/collections/'+plan.collections[0].slug],['product','/products/'+plan.products[0].slug]]){
   const response=await page.goto(origin+path,{waitUntil:'networkidle'});if(response.status()!==200)throw Error('Page failed '+path);
   if(screen==='product')await expect(page.getByRole('button',{name:'Add to bag',exact:true})).toBeDisabled();
   await page.evaluate(async()=>{for(let y=0;y<document.documentElement.scrollHeight;y+=700){scrollTo(0,y);await new Promise(r=>setTimeout(r,15));}await Promise.all([...document.images].map(i=>i.decode().catch(()=>{})));scrollTo(0,0);});
   const state=await page.evaluate(()=>({overflow:document.documentElement.scrollWidth>innerWidth,broken:[...document.images].filter(i=>i.getClientRects().length&&i.complete&&!i.naturalWidth).map(i=>i.alt)}));if(state.overflow||state.broken.length)throw Error('Layout/image failure '+name+' '+screen);
   await page.screenshot({path:output+'/screenshots/'+name+'-'+screen+'.png',fullPage:true});results.screens.push({viewport:name,page:screen,path,status:response.status(),...state});
  }await context.close();
 }
 const checkout=await get('/api/v1/shopping/checkout/options');if(checkout.policy.enabled!==false)throw Error('Checkout unexpectedly enabled');results.checkoutEnabled=false;
 if(results.browserErrors.length)throw Error('Browser errors');await writeFile(output+'/verification.json',JSON.stringify(results,null,2)+'\n');console.log(JSON.stringify({products:results.products,variants:results.variants,collections:results.collections,images:results.publicImages,screens:results.screens.length}));
}finally{await browser.close();}
