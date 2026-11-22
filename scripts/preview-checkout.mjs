// Interactive, isolated TEST preview. No real customer data or admin account.
import { spawn } from 'node:child_process';
import { existsSync,rmSync,writeFileSync,mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium,expect } from '@playwright/test';
process.chdir(fileURLToPath(new URL('../',import.meta.url)));
const emailTest=process.argv.includes('--email-test');
const localOnly=process.argv.includes('--local-only');
const stopFile=resolve('.local/shopping-preview.stop');mkdirSync('.local',{recursive:true});rmSync(stopFile,{force:true});
const env={...process.env,DOTNET_CLI_HOME:resolve('.tools/dotnet-home'),NUGET_PACKAGES:resolve('.tools/nuget'),DOTNET_CLI_TELEMETRY_OPTOUT:'1',RIPPLERS_SHOPPING_BROWSER:'1',RIPPLERS_ADMIN_BROWSER:'0',RIPPLERS_EMPTY_BROWSER:'0',...(emailTest?{RIPPLERS_ORDER_EMAIL_PREVIEW:localOnly?'local':'gmail'}:{})};
const dotnet=process.platform==='win32'?resolve('.tools/dotnet/dotnet.exe'):'dotnet';let api,store,browser,stopping=false;process.on('SIGINT',()=>stopping=true);process.on('SIGTERM',()=>stopping=true);
const ended=child=>new Promise(resolve=>child.once('exit',resolve));
for(const port of [5085,4300]){try{await fetch(`http://127.0.0.1:${port}/health/live`,{signal:AbortSignal.timeout(500)});throw new Error(`Port ${port} is occupied. Stop the earlier isolated preview first.`);}catch(e){if(e.message.startsWith('Port '))throw e;}}
try{
 if(!existsSync('dist/storefront/server/server.mjs'))throw new Error('Build the production storefront and Release solution first.');
 api=spawn(dotnet,['tests/CatalogBrowserHost/bin/Release/net10.0/CatalogBrowserHost.dll'],{env,stdio:['pipe','pipe','pipe']});api.stderr.pipe(process.stderr);
 await new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error('TEST API startup timed out.')),60000);api.stdout.on('data',d=>{if(String(d).includes('DISPOSABLE_CATALOG_READY')){clearTimeout(timer);resolve();}});api.once('exit',()=>{clearTimeout(timer);reject(new Error('TEST API failed to start.'));});});
 store=spawn(process.execPath,['dist/storefront/server/server.mjs'],{env:{...env,PORT:'4300',API_ORIGIN:'http://127.0.0.1:5085',SITE_ORIGIN:'http://localhost:4300'},stdio:['ignore','ignore','pipe']});store.stderr.pipe(process.stderr);
 let ready=false;for(let i=0;i<100;i++){try{if((await fetch('http://localhost:4300/products',{signal:AbortSignal.timeout(1000)})).ok){ready=true;break;}}catch{}await new Promise(r=>setTimeout(r,200));}if(!ready)throw new Error('TEST storefront startup timed out.');
 if(emailTest){
  console.log('ISOLATED ORDER EMAIL CHECKOUT: http://localhost:4300/products/test-checkout-shirt');
  console.log(localOnly?'LOCAL-ONLY: emails are captured, not sent.':'GMAIL: placing a test order sends owner and customer emails. Enter only an inbox you control.');
  console.log('Choose Size S and Color Black, add to basket, and proceed to checkout. Use TEST ONLY Province / TEST ONLY City.');
  console.log('This uses disposable TEST stock and shipping rates, not the real catalog or database.');
  console.log('Keep this terminal open. Press Ctrl+C, or create .local/shopping-preview.stop, to clean up.');
  writeFileSync('.local/shopping-preview.json',JSON.stringify({testOnly:true,orderEmailTest:true,realEmail:!localOnly,storefront:'http://localhost:4300/',checkout:'http://localhost:4300/checkout',stopFile},null,2));
  while(!stopping&&!existsSync(stopFile))await new Promise(r=>setTimeout(r,500));
 }else{
 browser=await chromium.launch({channel:process.env.PW_BROWSER_CHANNEL??'msedge',headless:process.argv.includes('--headless')});const context=await browser.newContext({viewport:{width:1400,height:900}});const page=await context.newPage();
 await page.goto('http://localhost:4300/products/test-checkout-shirt');await page.getByRole('button',{name:'Add to bag',exact:true}).click();await page.getByRole('dialog').getByRole('link',{name:'Proceed to checkout',exact:true}).click();
 await page.getByLabel('Full name *',{exact:true}).fill('TEST ONLY Preview Customer');await page.getByLabel('Pakistani mobile number *',{exact:true}).fill('03000000000');await page.getByLabel('Province',{exact:true}).selectOption({label:'TEST ONLY Province'});await page.getByLabel('City',{exact:true}).selectOption({label:'TEST ONLY City'});await page.getByLabel('Area / locality *',{exact:true}).fill('TEST ONLY Locality');await page.getByLabel('Complete delivery address *',{exact:true}).fill('TEST ONLY Address. Do not fulfill or deliver.');
 await page.getByRole('button',{name:'Calculate delivery & review',exact:true}).click();await page.getByRole('button',{name:'Place Cash on Delivery order',exact:true}).click();await expect(page.getByRole('heading',{name:'Your order has been received',exact:true})).toBeVisible();
 const url=page.url();writeFileSync('.local/shopping-preview.json',JSON.stringify({testOnly:true,url,storefront:'http://localhost:4300/',cart:'http://localhost:4300/cart',checkout:'http://localhost:4300/checkout',scope:'Use the preview browser; order details require its HttpOnly guest cookie.',stopFile},null,2));
 console.log('TEST ONLY confirmation: '+url);console.log('Use this Edge window; other browsers do not own its order. No real customer order was created.');console.log('Close Edge or create .local/shopping-preview.stop to remove the isolated TEST database.');
 while(browser.isConnected()&&!stopping&&!existsSync(stopFile))await new Promise(r=>setTimeout(r,500));
 }
}finally{
 if(browser?.isConnected())await browser.close();
 if(store&&store.exitCode===null){const done=ended(store);store.kill();await done;}
 if(api&&api.exitCode===null){const done=ended(api);api.stdin.end('stop\n');const timeout=setTimeout(()=>api.kill(),20000);const code=await done;clearTimeout(timeout);if(code!==0){process.exitCode=1;console.error('TEST fixture cleanup requires investigation.');}else console.log('Isolated TEST database and owned storage cleaned up.');}
}
