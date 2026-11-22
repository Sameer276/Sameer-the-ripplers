import {chromium} from '@playwright/test';
import {mkdirSync,writeFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
const origin='https://theripplers.store';
const targets=[['/pages/private-policy','privacy-policy'],['/pages/shipping-details','shipping-policy'],['/pages/return-and-exchange-policy','returns-exchanges'],['/pages/about-us','about-us'],['/pages/contact','contact'],['/policies/privacy-policy',null],['/policies/terms-of-service',null],['/policies/shipping-policy',null],['/policies/refund-policy',null],['/policies/contact-information',null],['/pages/cash-on-delivery',null],['/pages/cancellation-policy',null],['/pages/faq',null],['/pages/track-your-order',null],['/pages/find-your-colours',null]];
const out='docs/customer-service-migration';mkdirSync(out,{recursive:true});mkdirSync('.local/customer-service-source',{recursive:true});
const browser=await chromium.launch({channel:'msedge',headless:true});const page=await browser.newPage();
async function retrieve(path){try{const response=await fetch(origin+path,{redirect:'follow',signal:AbortSignal.timeout(20000)});const html=await response.text();return{status:response.status,url:response.url,html};}catch{return{status:0,url:origin+path,html:''};}}
try{
 const home=await retrieve('/');const footer=await page.evaluate(html=>{const doc=new DOMParser().parseFromString(html,'text/html');return Array.from(doc.querySelectorAll('footer a')).map(a=>({label:a.textContent.trim(),href:a.getAttribute('href')}));},home.html);
 const sitemap=await retrieve('/sitemap.xml');const children=[...sitemap.html.matchAll(/<loc>([^<]*sitemap_pages[^<]*)<\/loc>/g)].map(match=>match[1].replaceAll('&amp;','&'));const sitemapPages=[];
 for(const url of children){if(new URL(url).origin!==origin)continue;const response=await fetch(url,{signal:AbortSignal.timeout(20000)});if(response.ok){const xml=await response.text();sitemapPages.push(...[...xml.matchAll(/<loc>([^<]+)<\/loc>/g)].map(m=>m[1]));}}
 for(const url of sitemapPages){const path=new URL(url).pathname;if(!targets.some(t=>t[0]===path)&&/about|privacy|polic|ship|return|exchange|cancel|contact|faq|track|term/i.test(path))targets.push([path,null]);}
 const rows=[];
 for(const[path,targetSlug]of targets){
  const source=await retrieve(path);if(source.html)writeFileSync('.local/customer-service-source/'+path.slice(1).replaceAll('/','-')+'.html',source.html);
  const extracted=await page.evaluate(({html,path})=>{
   const doc=new DOMParser().parseFromString(html,'text/html'),main=doc.querySelector('main');
   const root=doc.querySelector('.shopify-policy__body')||main?.querySelector('.rte')||null;
   const title=doc.querySelector('.shopify-policy__title h1')?.textContent?.trim()||main?.querySelector('h1')?.textContent?.trim()||doc.title;
   const normalize=s=>s.replace(/\s+/g,' ').trim();
   const inline=node=>node.nodeType===3?node.textContent:node.tagName==='BR'?'\n':node.tagName==='A'?`[${normalize(node.textContent)}](${node.getAttribute('href')||''})`:Array.from(node.childNodes).map(inline).join('');
   const walk=node=>{if(node.nodeType===3)return node.textContent;const tag=node.tagName;if(/^(SCRIPT|STYLE|FORM|BUTTON|SVG|IMG)$/.test(tag||''))return '';if(/^H[1-6]$/.test(tag))return '\n\n## '+normalize(node.textContent)+'\n\n';if(tag==='HR')return '\n\n';if(tag==='BR')return '\n';if(tag==='P')return '\n\n'+inline(node).trim()+'\n\n';if(tag==='LI')return '\n- '+Array.from(node.childNodes).map(walk).join('').trim()+'\n';return Array.from(node.childNodes).map(walk).join('');};
   const body=root?walk(root).replace(/\n[ \t]+/g,'\n').replace(/\n{3,}/g,'\n\n').trim():'';
   const sourceCopy=root?.cloneNode(true);for(const br of sourceCopy?.querySelectorAll('br')||[])br.replaceWith(doc.createTextNode('\n'));const sourceText=sourceCopy?normalize(sourceCopy.textContent):'';const roundtrip=normalize(body.replace(/^## /gm,'').replace(/^- /gm,'').replace(/\[([^\]]*)\]\([^)]*\)/g,'$1'));
   return{title,body,sourceText,sourceTextVerified:sourceText===roundtrip,hasContactForm:!!main?.querySelector('form[action*="contact"]'),mainText:normalize(main?.textContent||'').slice(0,1500),links:Array.from((root||main||doc).querySelectorAll('a[href]')).map(a=>({label:normalize(a.textContent),href:a.getAttribute('href')}))};
  },{html:source.html,path});
  const row={sourceUrl:origin+path,resolvedUrl:source.url,httpStatus:source.status,targetSlug,...extracted,sha256:createHash('sha256').update(extracted.body).digest('hex')};rows.push(row);
  console.log(JSON.stringify({path,status:row.httpStatus,title:row.title,targetSlug,characters:row.body.length,sourceTextVerified:row.sourceTextVerified,hasContactForm:row.hasContactForm}));
 }
 const manifest={sourceOrigin:origin,retrievedAt:new Date().toISOString(),footer,sitemapPages,pages:rows};writeFileSync(out+'/discovery.json',JSON.stringify(manifest,null,2)+'\n');
 for(const row of rows.filter(p=>p.httpStatus===200&&p.body))writeFileSync(out+'/'+new URL(row.sourceUrl).pathname.slice(1).replaceAll('/','-')+'.md',row.body+'\n');
 console.log('Discovery saved. This script never writes to the application database or publishes content.');
}finally{await browser.close();}
