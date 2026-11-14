import { test, expect } from '@playwright/test';
import { resolve } from 'node:path';

test('secure admin creates, uploads, publishes and edits a real database product',async({page,context},testInfo)=>{
 test.setTimeout(180000);let captureConsole=false;const errors:string[]=[];page.on('console',m=>{if(captureConsole&&m.type()==='error')errors.push(m.text());});page.on('pageerror',e=>errors.push(e.message));page.on('response',async r=>{if(captureConsole&&r.status()>=400){let title='';try{title=(await r.json()).title??'';}catch{}errors.push(`${r.status()} ${new URL(r.url()).pathname} ${title}`);}});
 await page.goto('products');await expect(page.getByRole('heading',{name:'Welcome back'})).toBeVisible();
 await page.getByLabel('Email',{exact:true}).fill(process.env['RIPPLERS_TEST_EMAIL']!);await page.getByLabel('Password',{exact:true}).fill(process.env['RIPPLERS_TEST_PASSWORD']!);
 await page.getByRole('button',{name:'Sign in securely'}).click();await expect(page.getByRole('heading',{name:'Products',exact:true})).toBeVisible();
 await page.reload();await expect(page.getByRole('heading',{name:'Products',exact:true})).toBeVisible();captureConsole=true;
 const suffix=testInfo.project.name+(testInfo.repeatEachIndex?'-repeat'+testInfo.repeatEachIndex:'');const category=await context.request.post('https://localhost:7443/api/v1/admin/catalog/categories',{headers:{'X-CSRF-TOKEN':(await(await context.request.get('https://localhost:7443/api/v1/auth/admin/csrf')).json()).token},data:{name:`Browser ${suffix}`,slug:`browser-${suffix}`,parentId:null}});expect(category.ok()).toBeTruthy();const categoryId=(await category.json()).id;
 const collection=await context.request.post('https://localhost:7443/api/v1/admin/catalog/collections',{headers:{'X-CSRF-TOKEN':(await(await context.request.get('https://localhost:7443/api/v1/auth/admin/csrf')).json()).token},data:{name:`Browser collection ${suffix}`,slug:`browser-collection-${suffix}`,parentId:null,status:1}});expect(collection.ok()).toBeTruthy();const collectionId=(await collection.json()).id;
 await page.getByRole('link',{name:'Add product',exact:true}).click();await expect(page.getByRole('heading',{name:'Add product',exact:true})).toBeVisible();
 const title=`Isolated browser garment ${suffix}`;await page.getByLabel('Title',{exact:true}).fill(title);await page.getByRole('textbox',{name:'Product description'}).fill('Original test description with approved product details.');
 await page.getByLabel('Selling price (PKR)',{exact:true}).fill('2500');await page.getByLabel('Compare-at price (PKR)',{exact:true}).fill('3000');
 await page.getByLabel('Category & subcategory',{exact:true}).selectOption({label:`Browser ${suffix}`});await page.getByLabel('Collections',{exact:true}).selectOption({label:`Browser collection ${suffix}`});
 await page.getByRole('button',{name:'Save draft',exact:true}).click();await expect(page.getByText('Product saved.',{exact:true})).toBeVisible();
 const id=page.url().split('/').pop()!;const draft=await context.request.get(`https://localhost:7443/api/v1/admin/catalog/products/${id}`);expect(draft.ok()).toBeTruthy();const slug=(await draft.json()).data.slug;
 expect((await context.request.get(`http://localhost:5085/api/v1/catalog/products/${slug}`)).status()).toBe(404);
 await page.locator('input[type=file]').setInputFiles(resolve('apps/storefront/public/images/material-study-1024.webp'));await expect(page.getByText('Images processed and uploaded.',{exact:false})).toBeVisible();
 await page.getByLabel('Alt text',{exact:true}).fill('Isolated textile image for automated testing');await page.getByRole('button',{name:'Save changes',exact:true}).click();await expect(page.getByText('Product saved.',{exact:true})).toBeVisible();
 await page.getByLabel('Sizes',{exact:true}).fill('S, M, L, XL');await page.getByLabel('Colors',{exact:true}).fill('Black, White, Grey');await page.getByRole('button',{name:'Generate combinations',exact:true}).click();await expect(page.locator('.variant-card')).toHaveCount(12);
 const first=page.locator('.variant-card').first();await first.getByLabel('Selling price (PKR)',{exact:true}).fill('2700');await first.locator('summary').click();await first.getByLabel('SKU',{exact:true}).fill(`BROWSER-${suffix}-S-BLACK`);
 if(await page.getByText('No inventory locations are configured.',{exact:true}).count()){const createdLocation=page.waitForResponse(r=>r.request().method()==='POST'&&r.url().endsWith('/locations'));page.once('dialog',d=>d.accept('Isolated browser studio'));await first.getByRole('button',{name:'Add stock location',exact:true}).click();expect((await createdLocation).ok()).toBeTruthy();}
 const locations=await context.request.get('https://localhost:7443/api/v1/admin/catalog/locations');const locationId=(await locations.json())[0].id;await first.getByLabel('Stock location',{exact:true}).selectOption(locationId);await first.getByLabel(/Available$/).fill('7');
 // Distinct quantities must survive serialization for individual generated variants,
 // including a deliberately unavailable color, on both desktop and mobile.
 for(const [index,quantity] of [[1,0],[2,3],[3,1]]){
  const card=page.locator('.variant-card').nth(index);await card.locator('summary').click();
  await card.getByLabel('Stock location',{exact:true}).selectOption(locationId);await card.getByLabel(/Available$/).fill(String(quantity));
 }
 await page.getByRole('button',{name:'Save changes',exact:true}).click();await expect(page.getByText('Product saved.',{exact:true})).toBeVisible();
 await page.getByRole('button',{name:'Publish',exact:true}).click();await expect(page.getByText('Product published.',{exact:false})).toBeVisible();
 const publicPage=await context.newPage();publicPage.on('console',m=>{if(m.type()==='error')errors.push(m.text());});publicPage.on('pageerror',e=>errors.push(e.message));publicPage.on('response',r=>{if(r.status()>=400)errors.push(`${r.status()} ${new URL(r.url()).pathname}`);});await publicPage.goto(`http://localhost:4300/products/${slug}`);await expect(publicPage.getByRole('heading',{name:title,exact:true})).toBeVisible();
 await publicPage.getByRole('button',{name:'S',exact:true}).click();await publicPage.getByRole('button',{name:'Black',exact:true}).click();await expect(publicPage.locator('.price strong')).toHaveText('PKR 2,700');await expect(publicPage.getByText('7 available',{exact:false})).toBeVisible();
 const productImage=publicPage.getByRole('button',{name:'View larger product image'}).locator('img');await expect(productImage).toBeVisible();expect(await productImage.evaluate(img=>(img as HTMLImageElement).naturalWidth>0)).toBeTruthy();
 const published=await(await context.request.get(`http://localhost:5085/api/v1/catalog/products/${slug}`)).json();
 for(const [size,color,quantity] of [['S','Black',7],['S','White',0],['S','Grey',3],['M','Black',1]] as const){
  const variant=published.variants.find((v:{options:{name:string,value:string}[]})=>v.options.some(o=>o.name==='Size'&&o.value===size)&&v.options.some(o=>o.name==='Color'&&o.value===color));expect(variant.availableQuantity).toBe(quantity);expect(variant.available).toBe(quantity>0);
 }
 await publicPage.getByRole('button',{name:'White',exact:true}).click();await expect(publicPage.locator('.availability')).toContainText('Out of stock');
 const smallBlack=page.locator('.variant-card').filter({has:page.getByRole('heading',{name:'S / Black',exact:true})});
 await page.getByLabel('Title',{exact:true}).fill(title+' updated');await smallBlack.getByLabel('Selling price (PKR)',{exact:true}).fill('2750');await smallBlack.locator('details').evaluate(el=>(el as HTMLDetailsElement).open=true);await smallBlack.getByLabel(/Available$/).fill('5');
 const changed=page.waitForResponse(r=>r.request().method()==='PUT'&&r.url().endsWith('/products/'+id));await page.getByRole('button',{name:'Save changes',exact:true}).click();expect((await changed).ok()).toBeTruthy();await expect(page.getByText('Product saved.',{exact:true})).toBeVisible();await publicPage.reload();await expect(publicPage.getByRole('heading',{name:title+' updated',exact:true})).toBeVisible();
 await publicPage.getByRole('button',{name:'S',exact:true}).click();await publicPage.getByRole('button',{name:'Black',exact:true}).click();await expect(publicPage.locator('.price strong')).toHaveText('PKR 2,750');await expect(publicPage.locator('.availability')).toContainText('5 available');
 await page.evaluate(()=>window.scrollTo(0,0));await publicPage.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:`.local/phase5-preview/editor-${suffix}.png`,fullPage:false});await publicPage.screenshot({path:`.local/phase5-preview/product-${suffix}.png`,fullPage:false});
 expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();expect(await publicPage.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
 await page.goto('https://localhost:7443/admin/products');const row=page.getByRole('row').filter({has:page.getByRole('link',{name:title+' updated',exact:true})});
 await row.getByRole('button',{name:'Archive',exact:true}).click();await expect(row.getByText('Archived',{exact:true})).toBeVisible();
 expect((await context.request.get(`http://localhost:5085/api/v1/catalog/products/${slug}`)).status()).toBe(404);
 expect((await context.request.get(published.media[0].url)).status()).toBe(404);
 // These are expected missing-resource responses following a successful archive.
 publicPage.removeAllListeners('response');publicPage.removeAllListeners('console');
 expect((await publicPage.reload())?.status()).toBe(404);await expect(publicPage.getByRole('heading',{name:'Product not available.',exact:true})).toBeVisible();
 captureConsole=false;await page.getByRole('button',{name:'Sign out',exact:true}).click();await expect(page.getByRole('heading',{name:'Welcome back'})).toBeVisible();await page.goto('products');await expect(page.getByRole('heading',{name:'Welcome back'})).toBeVisible();expect(errors).toEqual([]);
});
