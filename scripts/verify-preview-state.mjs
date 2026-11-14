import {chromium} from '@playwright/test';
import {writeFile} from 'node:fs/promises';
const browser=await chromium.launch({channel:process.env.PW_BROWSER_CHANNEL||(process.platform==='win32'?'msedge':undefined)});
try{const page=await browser.newPage({ignoreHTTPSErrors:false});const response=await page.goto('https://localhost:7080/',{waitUntil:'networkidle'});const state=await page.evaluate(async()=>{
 const ready=await fetch('/health/ready',{cache:'no-store'}),options=await fetch('/api/v1/shopping/checkout/options',{cache:'no-store'}),operations=await fetch('/api/v1/admin/operations',{cache:'no-store'});
 const config=options.ok?await options.json():null;
 return{readyStatus:ready.status,checkoutOptionsStatus:options.status,liveCheckoutEnabled:config?.policy?.enabled??null,currency:config?.currency??null,anonymousOperationsStatus:operations.status};
});const report={measuredAt:new Date().toISOString(),origin:'https://localhost:7080',homepageStatus:response.status(),tlsVerified:true,...state};await writeFile(process.env.PREVIEW_CHECK_OUTPUT||'docs/verification/phase-11-preview.json',JSON.stringify(report,null,2)+'\n');console.log(JSON.stringify(report));if(report.homepageStatus!==200||report.readyStatus!==200||report.liveCheckoutEnabled!==false||report.anonymousOperationsStatus!==401)process.exitCode=1;}
finally{await browser.close();}
