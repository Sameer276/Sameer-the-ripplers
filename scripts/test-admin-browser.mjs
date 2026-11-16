import { spawn } from 'node:child_process';
import { randomBytes, randomUUID } from 'node:crypto';
import { existsSync,rmSync,mkdirSync,readFileSync } from 'node:fs';
import { resolve } from 'node:path';
const email = `${randomUUID()}@example.invalid`, password = `Aa9!${randomBytes(24).toString('hex')}`;
const migration=process.argv.includes('--migration');const visual=process.argv.includes('--visual');const load=process.argv.includes('--load');const engagement=process.argv.includes('--engagement')||load||visual;const orders=process.argv.includes('--orders');const shopping=process.argv.includes('--shopping')||orders||engagement;const fixtureKey=randomBytes(32).toString('hex');
const environment = {...process.env,DOTNET_CLI_HOME:resolve('.tools/dotnet-home'),NUGET_PACKAGES:resolve('.tools/nuget'),DOTNET_CLI_TELEMETRY_OPTOUT:'1',RIPPLERS_ADMIN_BROWSER:'1',...(load?{RIPPLERS_LOAD_FIXTURE:'1'}:{}),...(engagement?{RIPPLERS_ENGAGEMENT_BROWSER:'1',RIPPLERS_TEST_OPS:fixtureKey,SHOPPING_PROXY_KEY:fixtureKey,Shopping__ProxyKey:fixtureKey}:{}),...(orders?{RIPPLERS_ORDERS_BROWSER:'1'}:{}),...(shopping?{RIPPLERS_SHOPPING_BROWSER:'1'}:{})};
const dotnet=process.platform==='win32'?resolve('.tools/dotnet/dotnet.exe'):'dotnet';
const fixtureCertificate=load||migration?resolve('.local/phase10/fixture-public-'+randomUUID()+'.pem'):undefined;
if(fixtureCertificate){environment.RIPPLERS_TEST_TLS_CERTIFICATE_FILE=fixtureCertificate;environment.NODE_EXTRA_CA_CERTS=fixtureCertificate;}
const ended=child=>new Promise(resolve=>child.once('exit',code=>resolve(code)));
let api,store,runner;
for(const port of [5085,4300]){try{await fetch(`http://localhost:${port}/health/live`,{signal:AbortSignal.timeout(500)});throw new Error(`Port ${port} is occupied; stop the isolated preview first.`);}catch(e){if(e.message.startsWith('Port '))throw e;}}
try{
 if(!existsSync('dist/admin/browser/index.html')||!existsSync('dist/storefront/server/server.mjs'))throw new Error('Build both Angular apps and the Release backend first.');
 if(fixtureCertificate){
  mkdirSync(resolve('.local/phase10'),{recursive:true});
  const exporter=spawn(dotnet,['dev-certs','https','--export-path',fixtureCertificate,'--format','Pem'],{env:environment,stdio:'ignore'});
  if(await ended(exporter)!==0)throw new Error('Exporting the existing public localhost certificate failed.');
  if(readFileSync(fixtureCertificate,'utf8').includes('PRIVATE KEY'))throw new Error('Unexpected private key export.');
 }
 api=spawn(dotnet,['tests/CatalogBrowserHost/bin/Release/net10.0/CatalogBrowserHost.dll'],{env:environment,stdio:['pipe','pipe','pipe']});
 api.stderr.on('data',d=>process.stderr.write(d));
 api.stdin.write(JSON.stringify({Email:email,Password:password})+'\n');
 await new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error('Fixture API startup timed out.')),60000);api.stdout.on('data',d=>{if(String(d).includes('DISPOSABLE_CATALOG_READY')){clearTimeout(timer);resolve();}});api.once('exit',()=>{clearTimeout(timer);reject(new Error('Fixture API failed to start.'));});});
 store=spawn(process.execPath,['dist/storefront/server/server.mjs'],{env:{...environment,PORT:'4300',API_ORIGIN:'http://127.0.0.1:5085',SITE_ORIGIN:'http://localhost:4300',STOREFRONT_IMAGE_ORIGINS:'http://127.0.0.1:5085'},stdio:['ignore','ignore','pipe']});store.stderr.pipe(process.stderr);
 let ready=false;for(let attempt=0;attempt<100;attempt++){try{if((await fetch('http://localhost:4300/products',{signal:AbortSignal.timeout(1500)})).ok){ready=true;break;}}catch{}await new Promise(resolve=>setTimeout(resolve,200));}if(!ready)throw new Error('Fixture storefront startup timed out.');
 runner=spawn(process.execPath,load?['--use-system-ca','tests/load/catalog-load.mjs']:['node_modules/@playwright/test/cli.js','test',migration?'--config=playwright.migration.config.ts':visual?'--config=playwright.visual.config.ts':engagement?'--config=playwright.engagement.config.ts':orders?'--config=playwright.orders.config.ts':shopping?'--config=playwright.shopping.config.ts':'--config=playwright.admin.config.ts',...process.argv.slice(2).filter(arg=>!['--migration','--shopping','--orders','--engagement','--visual'].includes(arg))],{env:{...environment,RIPPLERS_TEST_EMAIL:email,RIPPLERS_TEST_PASSWORD:password},stdio:'inherit'});process.exitCode=await ended(runner)??1;
}finally{
 if(store&&store.exitCode===null){const done=ended(store);store.kill();await done;}
 if(api&&api.exitCode===null){const done=ended(api);api.stdin.end('stop\n');const timeout=setTimeout(()=>api.kill(),20000);const code=await done;clearTimeout(timeout);if(code!==0){console.error('Fixture cleanup requires investigation.');process.exitCode=1;}else console.log('Isolated PostgreSQL database and owned Garage objects removed.');}
 if(fixtureCertificate)rmSync(fixtureCertificate,{force:true});
}
