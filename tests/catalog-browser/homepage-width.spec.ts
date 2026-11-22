import {test,expect} from '@playwright/test';
import {readFileSync} from 'node:fs';

test('homepage merchandising uses matching full-width portrait grids at every breakpoint',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));await page.goto('/',{waitUntil:'networkidle'});await expect(page.locator('#best-sellers')).toHaveCount(0);
 for(const width of [1920,1440,1024,768,390]){
  await page.setViewportSize({width,height:1000});const gutter=width<768?4:16;
  for(const selector of ['#new-arrivals .product-grid','#categories .category-grid','#featured-collections .collection-grid','#more-to-explore .product-grid']){
   const grid=page.locator(selector);await grid.scrollIntoViewIfNeeded();const expected=selector.includes('category-grid')?(width>=1200?await grid.locator('rip-category-card').count():width>=768?3:2):(width>=1200?4:width>=1024?3:2);
   await expect.poll(()=>grid.evaluate(el=>getComputedStyle(el).gridTemplateColumns.split(' ').length)).toBe(expected);
   const geometry=await grid.evaluate(el=>{const r=el.getBoundingClientRect();return {x:r.x,width:r.width,gap:parseFloat(getComputedStyle(el).columnGap),frames:Array.from(el.querySelectorAll('rip-image-frame,.category-type')).map(frame=>{const r=frame.getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height};})};});
   expect(geometry.x).toBe(selector.includes('category-grid')?0:gutter);expect(geometry.width).toBe(selector.includes('category-grid')?width:width-2*gutter);expect(geometry.gap).toBe(selector.includes('category-grid')?(width<768?4:8):(width<768?4:20));expect(geometry.frames.length).toBeGreaterThan(0);
   if(selector.includes('more-to-explore'))await expect(grid.locator('.product-info').first()).toHaveCSS('padding-top',width<768?'9px':'12px');
   for(const frame of geometry.frames)expect(frame.height/frame.width).toBeCloseTo(selector.includes('category-grid')?5/4:width<768&&!selector.includes('collection-grid')?1.5:4/3,2);
   const firstRow=geometry.frames.filter(f=>Math.abs(f.y-geometry.frames[0].y)<1);expect(Math.max(...firstRow.map(f=>f.height))-Math.min(...firstRow.map(f=>f.height))).toBeLessThan(.5);
  }
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 expect(errors).toEqual([]);
});

test('four available categories use four desktop columns and accessible homepage markup',async({page,request})=>{
 const home=await(await request.get('/api/v1/catalog/home')).json();
 await page.route('**/api/v1/catalog/collections?**',route=>route.fulfill({json:{items:[],page:1,pageSize:100,totalItems:0,totalPages:0}}));
 await page.route('**/api/v1/catalog/home',route=>route.fulfill({json:{...home,featuredCollections:[],categories:Array.from({length:4},(_,i)=>({...home.categories[0],id:`layout-category-${i}`,name:`TEST layout category ${i}`}))}}));
 await page.goto('/products',{waitUntil:'networkidle'});await page.locator('header a[href="/"]').first().click();await page.setViewportSize({width:1440,height:1000});
 await expect(page.locator('#categories')).toHaveClass(/editorial-categories/);await expect(async()=>{await page.locator('#categories .category-grid').scrollIntoViewIfNeeded();await expect(page.locator('#categories rip-category-card')).toHaveCount(4);}).toPass();await expect.poll(()=>page.locator('#categories .category-grid').evaluate(el=>getComputedStyle(el).gridTemplateColumns.split(' ').length)).toBe(4);
 await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},readFileSync('node_modules/axe-core/axe.min.js','utf8'));
 const violations=await page.evaluate(async()=>{const axe=(window as unknown as {axe:{run:(root:Document,options:unknown)=>Promise<{violations:unknown[]}>}}).axe;return(await axe.run(document,{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}})).violations;});expect(violations).toEqual([]);
});

test('taxonomy fallback and collection links use actual existing records',async({page})=>{
 await page.goto('/');const category=page.locator('#categories rip-category-card').filter({has:page.locator('a[href="/categories/test-parent"]')});await category.scrollIntoViewIfNeeded();await expect(category.locator('.category-type')).toBeVisible();await expect(category.locator('img')).toHaveCount(0);
 await category.getByRole('link').click();await expect(page).toHaveURL(/\/categories\/test-parent/);await expect(page.getByRole('heading',{level:1})).toHaveText('Test parent');
 await page.goto('/');const collection=page.locator('#featured-collections rip-collection-card').first();await collection.scrollIntoViewIfNeeded();await collection.getByRole('link').click();await expect(page).toHaveURL(/\/collections\/test-collection/);
});

for(const scenario of [{supported:false,products:true,visible:false},{supported:true,products:false,visible:false},{supported:true,products:true,visible:true}]){
 test(`Best Sellers visibility requires API support and results: ${JSON.stringify(scenario)}`,async({page,request})=>{
  const home=await(await request.get('/api/v1/catalog/home')).json();let reads=0;
  await page.route('**/api/v1/catalog/home',route=>{reads++;return route.fulfill({json:{...home,popularitySupported:scenario.supported,bestSellers:scenario.products?[home.newArrivals[0]]:[]}});});
  // UI-contract fixture only: no order is created and production rankings are untouched.
  await page.goto('/products',{waitUntil:'networkidle'});await page.locator('header a[href="/"]').first().click();await expect.poll(()=>reads).toBeGreaterThan(0);
  if(scenario.visible){await expect(page.locator('#best-sellers')).toBeVisible();await expect(page.locator('#best-sellers rip-product-card')).toHaveCount(1);}else await expect(page.locator('#best-sellers')).toHaveCount(0);
 });
}

test('Best Sellers links remain useful when the homepage section is absent',async({page})=>{
 await page.goto('/');await expect(page.locator('#best-sellers')).toHaveCount(0);const link=page.locator('footer').getByRole('link',{name:'Best sellers',exact:true});await link.scrollIntoViewIfNeeded();await expect(link).not.toHaveAttribute('jsaction',/click/);await link.click();await expect(page).toHaveURL(/\/products\?sort=best-selling/);await expect(page.locator('rip-product-card')).toHaveCount(0);
});

test('More to Explore preserves wishlist and quick view behavior',async({page})=>{
 await page.goto('/');const card=page.locator('#more-to-explore rip-product-card').first();await card.scrollIntoViewIfNeeded();await card.hover();await card.getByRole('button',{name:/^Save .* to wishlist$/}).click();await expect(card.getByRole('button',{name:/^Remove .* from wishlist$/})).toHaveAttribute('aria-pressed','true');
 await page.setViewportSize({width:1280,height:1000});const quick=card.getByRole('button',{name:/^Quick view /});await quick.click();await expect(page.getByRole('dialog',{name:'Quick view',exact:true})).toBeVisible();await page.keyboard.press('Escape');await expect(quick).toBeFocused();
});
