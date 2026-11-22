import {test,expect,type Page,type APIRequestContext} from '@playwright/test';
import {mkdirSync} from 'node:fs';

async function openCategoryRow(page:Page,request:APIRequestContext){
 const home=await(await request.get('/api/v1/catalog/home')).json();
 const category=await(await request.get('/api/v1/catalog/categories/test-child')).json();
 // Use a real imaged fixture product for the thumbnail presentation contract.
 // The newest fixture product intentionally has no photo; no product or stock values are fabricated.
 const thumbnail=await(await request.get('/api/v1/catalog/products?category=test-child&pageSize=1&sort=price-asc')).json();expect(thumbnail.items[0].image).toBeTruthy();
 await page.route('**/api/v1/catalog/products?**',route=>{const query=new URL(route.request().url()).searchParams;return query.get('category')==='test-child'&&query.get('pageSize')==='1'?route.fulfill({json:thumbnail}):route.continue();});

 // Presentation fixture only: repeat a real disposable category to exercise siblings.
 await page.route('**/api/v1/catalog/collections?**',route=>route.fulfill({json:{items:[],page:1,pageSize:100,totalItems:0,totalPages:0}}));
 let reads=0;await page.route('**/api/v1/catalog/home',route=>{reads++;return route.fulfill({json:{...home,featuredCollections:[],categories:Array.from({length:3},(_,i)=>({...category,id:`focus-${i}`,name:`TEST focus category ${i+1}`}))}});});
 await page.goto('/products',{waitUntil:'networkidle'});await page.locator('header a[href="/"]').first().click();await expect.poll(()=>reads).toBeGreaterThan(0);
 const grid=page.locator('#categories .category-grid');
 await expect(async()=>{await grid.scrollIntoViewIfNeeded();await expect(grid.locator('rip-category-card')).toHaveCount(3);}).toPass();
 await expect(grid.locator('rip-image-frame img')).toHaveCount(3);await expect.poll(()=>grid.locator('img').evaluateAll(images=>images.every(img=>(img as HTMLImageElement).complete&&(img as HTMLImageElement).naturalWidth>0))).toBe(true);
 return grid;
}

test('category hover and keyboard focus soften only sibling images and restore on exit',async({page,request},info)=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));const grid=await openCategoryRow(page,request),cards=grid.locator('rip-category-card'),images=grid.locator('rip-image-frame');
 await page.mouse.move(0,0);for(const image of await images.all())await expect(image).toHaveCSS('filter','none');
 const before=await images.evaluateAll(nodes=>nodes.map(node=>{const r=node.getBoundingClientRect();return{width:r.width,height:r.height};}));
 mkdirSync('docs/category-focus',{recursive:true});await grid.screenshot({path:`docs/category-focus/normal-${info.project.name}.png`});
 await cards.first().hover();const finePointer=await page.evaluate(()=>matchMedia('(hover:hover) and (pointer:fine)').matches);
 await expect(images.first()).toHaveCSS('filter','none');
 if(finePointer){
  await expect(images.nth(1)).toHaveCSS('filter','blur(1.5px) opacity(0.45)');await expect(images.nth(2)).toHaveCSS('filter','blur(1.5px) opacity(0.45)');
  await expect(cards.nth(1).locator('.caption')).toHaveCSS('filter','none');await grid.screenshot({path:`docs/category-focus/hover-${info.project.name}.png`});
  await cards.last().getByRole('link').focus();await expect(images.last()).toHaveCSS('filter','none');await expect(images.first()).toHaveCSS('filter','blur(1.5px) opacity(0.45)');
  await cards.last().getByRole('link').blur();
 }else{for(const image of await images.all())await expect(image).toHaveCSS('filter','none');}
 await page.mouse.move(0,0);for(const image of await images.all())await expect(image).toHaveCSS('filter','none');
 expect(await images.evaluateAll(nodes=>nodes.map(node=>{const r=node.getBoundingClientRect();return{width:r.width,height:r.height};}))).toEqual(before);
 await expect(page.locator('#new-arrivals rip-image-frame').first()).toHaveCSS('filter','none');expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 await cards.first().getByRole('link').focus();await page.keyboard.press('Enter');await expect(page).toHaveURL(/\/categories\/test-child$/);expect(errors).toEqual([]);
});

test('category focus respects reduced-motion preferences',async({page,request})=>{
 await page.emulateMedia({reducedMotion:'reduce'});const grid=await openCategoryRow(page,request);for(const image of await grid.locator('rip-image-frame').all())await expect(image).toHaveCSS('transition-duration','0s');
});
