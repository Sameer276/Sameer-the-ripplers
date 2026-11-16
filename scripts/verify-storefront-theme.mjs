// Read-only browser/axe review of the normal local storefront. No account login or order writes.
import {chromium,expect} from '@playwright/test';
import {mkdir,readFile,writeFile} from 'node:fs/promises';
import {resolve} from 'node:path';
const origin='https://localhost:7080',folder='docs/theme-redesign/after';
const touch=process.argv.includes('--touch');
const report={verifiedAt:new Date().toISOString(),origin,touch,pages:[],consoleErrors:[],pageErrors:[]};
const browser=await chromium.launch({channel:'msedge'});
try{
 await mkdir(folder,{recursive:true});const context=await browser.newContext(touch?{isMobile:true,hasTouch:true}:{});const page=await context.newPage();
 page.on('pageerror',e=>report.pageErrors.push(e.message));page.on('console',m=>{if(m.type()==='error')report.consoleErrors.push(m.text());});
 for(const [viewport,width,height]of touch?[['mobile',390,844]]:[['desktop',1440,1000],['tablet',820,1180],['mobile',390,844]]){
  await page.setViewportSize({width,height});
  for(const [name,path]of [['home','/'],['listing','/products'],['product','/products/premium-grey-trouser']]){
   const response=await page.goto(origin+path,{waitUntil:'networkidle'});expect(response.status()).toBe(200);
   // Exercise native lazy images and viewport hydration before a full-page capture.
   for(let y=0;y<await page.evaluate(()=>document.documentElement.scrollHeight);y+=650){await page.evaluate(y=>scrollTo(0,y),y);await page.waitForTimeout(80);}
   await page.waitForTimeout(400);await page.evaluate(async()=>{await Promise.all([...document.images].map(i=>i.decode().catch(()=>{})));scrollTo(0,0);});
   const state=await page.evaluate(()=>({overflow:document.documentElement.scrollWidth>innerWidth,broken:[...document.images].filter(i=>i.getClientRects().length&&i.complete&&!i.naturalWidth).map(i=>i.src),background:getComputedStyle(document.body).backgroundColor}));
   expect(state.overflow).toBe(false);expect(state.broken).toEqual([]);expect(state.background).toBe('rgb(255, 255, 255)');
   if(name==='product')await expect(page.getByRole('button',{name:'Add to bag',exact:true})).toBeDisabled();
   // Use this document's existing CSP nonce for the local audit script. Site CSP is unchanged.
   await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},await readFile(resolve('.local/performance-tools/node_modules/axe-core/axe.min.js'),'utf8'));
   const axe=await page.evaluate(async()=>{const r=await window.axe.run(document,{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}});return {violations:r.violations.map(v=>({id:v.id,impact:v.impact,description:v.description,nodes:v.nodes.map(n=>n.target)})),passes:r.passes.length,incomplete:r.incomplete.map(v=>v.id)};});
   await page.screenshot({path:`${folder}/${viewport}-${name}.png`,fullPage:true});report.pages.push({viewport,name,path,...state,accessibility:axe});
  }
  if(viewport!=='mobile'){const tops=page.getByRole('button',{name:'Tops',exact:true});await tops.hover();await expect(page.locator('#shop-mega')).toBeVisible();await page.keyboard.press('Escape');await expect(tops).toBeFocused();}
  else{await page.getByRole('button',{name:'Open menu',exact:true}).click();await expect(page.getByRole('dialog',{name:'Menu',exact:true})).toBeVisible();await page.keyboard.press('Escape');}
  // Respect the unchanged production request window across full-page browser journeys.
  if(viewport!=='mobile')await page.waitForTimeout(60000);
 }
 for(const [name,path]of [['cart','/cart'],['checkout','/checkout'],['account','/account/login'],['collections','/collections'],['search','/search?q=hoodie']]){
  const response=await page.goto(origin+path,{waitUntil:'networkidle'});expect(response.status()).toBe(200);expect(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth)).toBe(false);await page.screenshot({path:`${folder}/mobile-${name}.png`,fullPage:true});report.pages.push({viewport:'mobile',name,path,status:response.status()});
 }
 const options=await context.request.get(origin+'/api/v1/shopping/checkout/options');expect((await options.json()).policy.enabled).toBe(false);
 if(touch){await page.setViewportSize({width:820,height:1180});await page.goto(origin,{waitUntil:'networkidle'});const tops=page.getByRole('button',{name:'Tops',exact:true});await tops.tap();await expect(tops).toHaveAttribute('aria-expanded','true');await expect(page.locator('#shop-mega')).toBeVisible();await page.screenshot({path:folder+'/tablet-touch-menu.png'});await tops.tap();await expect(tops).toHaveAttribute('aria-expanded','false');report.tabletTouchMenu=true;}
 report.checkoutEnabled=false;await writeFile('docs/theme-redesign/'+(touch?'touch-review.json':'browser-review.json'),JSON.stringify(report,null,2)+'\n');
 expect(report.pageErrors).toEqual([]);expect(report.consoleErrors).toEqual([]);expect(report.pages.flatMap(p=>p.accessibility?.violations||[])).toEqual([]);
 console.log(JSON.stringify({pages:report.pages.length,accessibilityViolations:0,pageErrors:0,consoleErrors:0}));
}finally{await browser.close();}
