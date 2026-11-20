import {test,expect} from '@playwright/test';

test('mixed image ratios and product information align within each recommendation row',async({page,request})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));
 const product=await(await request.get('/api/v1/catalog/products/test-cotton-study')).json();
 const catalog=await(await request.get('/api/v1/catalog/products?pageSize=12')).json();
 // Transport fixtures only: no product, image or inventory records are written.
 const dimensions=[[640,640],[600,900],[900,600],[640,640],[600,800],[800,1200]];
 const names=['TEST square baseball cap','TEST portrait polo with a deliberately long product title that wraps across several lines on narrow screens','TEST landscape T-shirt','TEST square product','TEST model photograph','TEST portrait shirt'];
 const cards=dimensions.map(([width,height],index)=>({...catalog.items.find((p:{id:string})=>p.id!==product.id),id:`layout-${index}`,title:names[index],compareAtPrice:index%2?null:4000,colors:index%3===0?[]:[{label:'Black',hex:'#101010'},{label:'Actual fixture color label with several words',hex:null}],image:{id:`layout-image-${index}`,url:`http://127.0.0.1:4300/__layout/${index}.svg`,alt:names[index],width,height,sources:[{url:`http://127.0.0.1:4300/__layout/${index}.svg`,width,height}]}}));
 await page.route('**/__layout/*.svg',route=>{const index=Number(new URL(route.request().url()).pathname.split('/').pop()!.split('.')[0]),[width,height]=dimensions[index];return route.fulfill({contentType:'image/svg+xml',body:`<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}"><rect width="100%" height="100%" fill="#ddd"/><rect x="20" y="20" width="${width-40}" height="${height-40}" fill="#69736d"/></svg>`});});
 await page.goto('/products?sort=price-asc');await page.route('**/api/v1/catalog/products/test-cotton-study',route=>route.fulfill({json:{...product,related:cards}}));
 await page.locator('rip-product-card h3 a').filter({hasText:'Test cotton study'}).click();await expect(page.locator('.related-grid rip-product-card')).toHaveCount(6);await expect(page.locator('.related-grid img').first()).toHaveAttribute('sizes',/26\.6667vw/);await expect(page.locator('.related-grid img').first()).toHaveAttribute('loading','lazy');await expect(page.locator('.related-grid img').first()).toHaveAttribute('srcset',/640w/);
 for(const [width,columns] of [[1920,5],[1440,5],[1024,4],[768,3],[390,2]]){
  await page.setViewportSize({width,height:1000});await page.locator('.related-grid').scrollIntoViewIfNeeded();
  await page.locator('.related-grid .product-image>a').first().hover({position:{x:2,y:2}});await expect(page.locator('.related-grid rip-image-frame').first()).toHaveCSS('transform','none');
  const measured=await page.locator('.related-grid rip-product-card').evaluateAll(cards=>cards.map(card=>{const box=(selector:string)=>{const r=card.querySelector(selector)!.getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height};};const img=card.querySelector('img')!;return {frame:box('rip-image-frame'),image:box('img'),title:box('h3'),price:box('.product-info>p'),availability:box('.availability'),fit:getComputedStyle(img).objectFit,position:getComputedStyle(img).objectPosition};}));
  const rows=new Map<number,typeof measured>();for(const card of measured){const key=Math.round(card.frame.y);rows.set(key,[...(rows.get(key)||[]),card]);if(card.fit)expect(card.fit).toBe(width<768?'cover':'cover');expect(card.position).toBe('50% 50%');expect(card.frame.height/card.frame.width).toBeCloseTo(width<768?1.5:4/3,2);expect(Math.abs(card.image.height-card.frame.height)).toBeLessThan(.5);expect(Math.abs(card.image.width-card.frame.width)).toBeLessThan(.5);expect(card.title.y-card.frame.y-card.frame.height).toBeLessThan(13);}
  expect([...rows.values()][0]).toHaveLength(columns);for(const row of rows.values()){for(const values of [row.map(c=>c.frame.height),row.map(c=>c.title.y),row.map(c=>c.price.y),row.map(c=>c.availability.y)])expect(Math.max(...values)-Math.min(...values)).toBeLessThan(.5);}
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 expect(errors).toEqual([]);
});

test('New Arrivals retains its existing portrait cover geometry',async({page})=>{
 await page.goto('/');for(const width of [1920,1440,1024,768,390]){await page.setViewportSize({width,height:1000});const cards=await page.locator('#new-arrivals rip-product-card').evaluateAll(cards=>cards.map(card=>{const frame=card.querySelector('rip-image-frame')!.getBoundingClientRect(),image=card.querySelector('img');return {width:frame.width,height:frame.height,fit:image?getComputedStyle(image).objectFit:null};}));expect(cards.length).toBeGreaterThan(0);for(const card of cards){expect(card.height/card.width).toBeCloseTo(width<768?1.5:4/3,2);if(card.fit)expect(card.fit).toBe(width<768?'cover':'cover');}}
});

test('recommendation overlays and wishlist keep their existing behavior',async({page})=>{
 await page.goto('/products/test-cotton-study');const card=page.locator('.related-grid rip-product-card').first();await card.hover();
 await page.setViewportSize({width:1280,height:1000});const trigger=card.getByRole('button',{name:/^Quick view /});const height=await card.evaluate(c=>c.getBoundingClientRect().height);await trigger.click();
 const dialog=page.getByRole('dialog',{name:'Quick view',exact:true});await expect(dialog).toContainText('Test wool study');await page.keyboard.press('Escape');await expect(trigger).toBeFocused();
 expect(await card.evaluate(c=>c.getBoundingClientRect().height)).toBeCloseTo(height,1);
 await card.getByRole('button',{name:/^Save .* to wishlist$/}).click();await expect(card.getByRole('button',{name:/^Remove .* from wishlist$/})).toHaveAttribute('aria-pressed','true');
});
