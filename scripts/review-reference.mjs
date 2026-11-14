import { chromium } from '@playwright/test';
import { mkdir, writeFile } from 'node:fs/promises';
const output='.local/phase11-reference';await mkdir(output,{recursive:true});
const browser=await chromium.launch({channel:process.env.PW_BROWSER_CHANNEL||'msedge'});
const results=[];
try{for(const width of [1440,768,390]){
 if(process.argv.includes('--details-only')){if(width===768)continue;const page=await browser.newPage({viewport:{width,height:1000},isMobile:width<600,hasTouch:width<600});for(const [name,path]of [['listing','/collections/new-in'],['product','/products/kotn-legacy-faux-leather-jacket']]){try{const response=await page.goto('https://www.kottonfruit.com'+path,{waitUntil:'domcontentloaded',timeout:45000});await page.waitForTimeout(3000);await page.screenshot({path:`${output}/reference-${name}-${width}.png`,fullPage:true});results.push({name,width,status:response.status(),title:await page.title()});}catch(e){results.push({name,width,error:e.message.split('\n')[0]});}}await page.close();continue;}
 const page=await browser.newPage({viewport:{width,height:1000},isMobile:width<600,hasTouch:width<600});
 const response=await page.goto('https://www.kottonfruit.com/',{waitUntil:'domcontentloaded',timeout:60000});await page.waitForTimeout(5000);
 await page.screenshot({path:`${output}/reference-${width}.png`,fullPage:true});
 results.push({width,status:response.status(),title:await page.title(),layout:await page.evaluate(()=>({font:getComputedStyle(document.body).fontFamily,headings:[...document.querySelectorAll('h1,h2,h3')].slice(0,8).map(e=>({text:e.textContent?.trim().slice(0,80),font:getComputedStyle(e).fontSize})),header:[...document.querySelectorAll('header')].map(e=>({height:e.getBoundingClientRect().height,position:getComputedStyle(e).position})),images:[...document.images].slice(0,8).map(e=>({alt:e.alt,width:e.clientWidth,height:e.clientHeight,loaded:e.complete&&e.naturalWidth>0}))}))});
 await page.close();
 if(width===1440||width===390){const detail=await browser.newPage({viewport:{width,height:1000},isMobile:width<600,hasTouch:width<600});await detail.goto('https://www.kottonfruit.com/',{waitUntil:'domcontentloaded'});const productPath=await detail.locator('a[href*="/products/"]').first().getAttribute('href');for(const [name,path]of [['listing','/collections/all'],['product',productPath]]){if(!path)continue;const r=await detail.goto(new URL(path,'https://www.kottonfruit.com/').href,{waitUntil:'domcontentloaded',timeout:60000});await detail.waitForTimeout(3000);await detail.screenshot({path:`${output}/reference-${name}-${width}.png`,fullPage:true});results.push({width,page:name,status:r.status(),title:await detail.title()});}await detail.close();}
}}finally{await browser.close();}
await writeFile(`${output}/${process.argv.includes('--details-only')?'details-review':'review'}.json`,JSON.stringify(results,null,2));console.log(JSON.stringify(results,null,2));
