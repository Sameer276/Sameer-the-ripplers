// Prepared executor. Never run against the real catalog before explicit owner approval.
import {readFile,writeFile,appendFile,mkdir} from 'node:fs/promises';
import {resolve} from 'node:path';
import {payload} from './shopify-migration-payload.mjs';
import {digest} from './preview-shopify-migration.mjs';
const optionKey=options=>JSON.stringify(Object.entries(options).sort(([a],[b])=>a.localeCompare(b)));
const args=process.argv.slice(2),file=args.find(a=>a.startsWith('--plan='))?.slice(7);
async function main(){
 if(!file)throw Error('Supply --plan=<reviewed preview JSON>');
 const plan=JSON.parse(await readFile(file,'utf8'));
 const selected=plan.products.filter(p=>p.approved);if(!selected.length)throw Error('No individually approved products');
 const drafts=selected.map(p=>({source:p,data:payload(p)}));
 if(!args.includes('--apply')){console.log(JSON.stringify({dryRun:true,drafts:drafts.map(d=>({sourceId:d.source.sourceId,payload:d.data}))},null,2));return;}
 if(plan.importApproved!==true||plan.assetsApproved!==true)throw Error('Explicit import and source-asset approval required in reviewed plan');
 const base=process.env.RIPPLERS_MIGRATION_TARGET||'https://localhost:7080';const rehearsal=process.env.RIPPLERS_MIGRATION_REHEARSAL==='1'&&base==='https://localhost:7443';if(base!=='https://localhost:7080'&&!rehearsal)throw Error('Executor is restricted to the reviewed local development target or the owned rehearsal fixture');
 const cookie=process.env.RIPPLERS_MIGRATION_SESSION;if(!cookie)throw Error('An authorized short-lived admin session is required; do not pass it on the command line');
 let csrf='';async function request(path,method='GET',body,version){const headers={Cookie:cookie};if(method!=='GET')headers['X-CSRF-TOKEN']=csrf;if(version!==undefined)headers['If-Match']='"'+version+'"';if(body&&!(body instanceof FormData))headers['Content-Type']='application/json';const r=await fetch(base+path,{method,redirect:'error',headers,body:body instanceof FormData?body:body?JSON.stringify(body):undefined,signal:AbortSignal.timeout(60000)});if(!r.ok)throw Error('API '+method+' '+path+' returned '+r.status);return r.json();}
 csrf=(await request('/api/v1/auth/admin/csrf')).token;
 const root='/api/v1/admin/catalog',existing=[];for(let page=1;page<=1000;page++){const r=await request(root+'/products?pageSize=48&page='+page);for(const row of r.items)existing.push(await request(root+'/products/'+row.id));if(page>=r.totalPages)break;if(page===1000)throw Error('Catalog enumeration limit');}
 const report=[];
 await mkdir('.local/shopify-migration',{recursive:true});
 const journal=event=>appendFile('.local/shopify-migration/import-journal.jsonl',JSON.stringify({at:new Date().toISOString(),...event})+'\n');
 // No updates to pre-existing products, even ones bearing a previous migration tag.
 for(const {source:p,data} of drafts){
  const marker='migration-shopify-'+p.sourceId;
  const matches=existing.filter(e=>e.data.tags.includes(marker)||e.data.slug.toLowerCase()===p.slug.toLowerCase()||(!p.allowDuplicateTitles&&e.data.title.trim().toLowerCase()===p.title.trim().toLowerCase())||e.data.variants.some(v=>v.sku&&data.variants.some(n=>n.sku&&n.sku.toLowerCase()===v.sku.toLowerCase())));
  if(matches.length){const owned=matches.filter(e=>e.data.tags.includes(marker));const status=owned.length!==1||matches.length!==1?'blocked-existing-conflict':owned[0].media.length!==p.images.length||owned[0].data.variants.length!==p.variants.length?'blocked-existing-incomplete':'skipped-existing-review-completeness';report.push({sourceId:p.sourceId,status,targetIds:matches.map(e=>e.id)});continue;}
  let view;try{
   const files=[];for(const image of p.images){const d=plan.downloads.find(d=>d.url===image.url&&d.sha256);if(!d)throw Error('Image not downloaded/approved');const path=resolve(d.file);if(!path.startsWith(resolve('.local/shopify-migration/images')+'/')&&!path.startsWith(resolve('.local/shopify-migration/images')+'\\'))throw Error('Image cache path rejected');const bytes=await readFile(path);if(digest(bytes)!==d.sha256)throw Error('Image cache checksum mismatch');files.push({image,bytes});}
   view=await request(root+'/products','POST',data);existing.push(view);await journal({event:'draft-created',sourceId:p.sourceId,sourceUrl:p.sourceUrl,sourceFingerprint:p.sourceFingerprint,targetId:view.id,variants:p.variants.map(s=>{const target=view.data.variants.find(v=>optionKey(v.options)===optionKey(s.options));return {sourceId:s.sourceId,targetId:target?.id,sourceSku:s.sku,targetSku:target?.sku,options:s.options};})});
   const media=new Map();for(const {image,bytes}of files){const before=new Set(view.media.map(m=>m.id));const form=new FormData();form.append('file',new Blob([bytes]),'migration-image');view=await request(root+'/products/'+view.id+'/media','POST',form,view.version);const added=view.media.filter(m=>!before.has(m.id));if(added.length!==1)throw Error('Unexpected upload response');media.set(image.sourceId,added[0].id);}
   const saved={...view.data,status:0,media:p.images.map((i,index)=>({id:media.get(i.sourceId),altText:i.alt||'',sortOrder:index})),variants:view.data.variants.map(v=>({...v,stock:[],mediaId:media.get(p.variants.find(s=>optionKey(s.options)===optionKey(v.options))?.sourceImageId)||null}))};
   view=await request(root+'/products/'+view.id,'PUT',saved,view.version);await journal({event:'draft-complete',sourceId:p.sourceId,targetId:view.id,images:p.images.map(i=>({sourceId:i.sourceId,targetId:media.get(i.sourceId)}))});report.push({sourceId:p.sourceId,targetId:view.id,status:'draft-created'});
  }catch(e){report.push({sourceId:p.sourceId,targetId:view?.id??null,status:'failed-partial-draft-retained',error:e.message});}
  await writeFile('.local/shopify-migration/import-results.json',JSON.stringify(report,null,2));
 }
 await writeFile('.local/shopify-migration/import-results.json',JSON.stringify(report,null,2));console.log(JSON.stringify(report));if(report.some(r=>r.status.startsWith('failed')||r.status.startsWith('blocked')))process.exitCode=1;
}
main().catch(e=>{console.error(e.message);process.exitCode=1;});
