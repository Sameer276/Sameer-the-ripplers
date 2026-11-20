import{test,expect}from'@playwright/test';

test('portrait mobile product frames are identical and fill their frames without letterboxing',async({page})=>{
 await page.goto('/products?sort=price-asc',{waitUntil:'networkidle'});await expect(page.locator('rip-catalog-grid img').first()).toBeVisible();
 for(const width of[320,360,375,390,430]){
  await page.setViewportSize({width,height:900});const grid=page.locator('rip-catalog-grid');await expect(grid).toHaveAttribute('data-columns','2');await expect(grid).toHaveCSS('column-gap','4px');
  const frames=await grid.locator('rip-product-card rip-image-frame').evaluateAll(els=>els.map(el=>{const r=el.getBoundingClientRect(),img=el.querySelector('img');return{width:r.width,height:r.height,top:r.top,fit:img?getComputedStyle(img).objectFit:null,position:img?getComputedStyle(img).objectPosition:null};}));
  for(const frame of frames){expect(frame.width).toBeCloseTo((width-12)/2,1);expect(frame.height).toBeCloseTo((width-12)*.75,1);if(frame.fit){expect(frame.fit).toBe('cover');expect(frame.position).toBe('50% 50%');}}
  const row=frames.filter(f=>Math.abs(f.top-frames[0].top)<1);expect(row).toHaveLength(2);expect(row[0].height).toBe(row[1].height);expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 await page.goto('/');await page.setViewportSize({width:360,height:900});for(const selector of['#new-arrivals','#more-to-explore']){const section=page.locator(selector);await section.scrollIntoViewIfNeeded();const frame=section.locator('rip-product-card rip-image-frame').first();const r=await frame.boundingBox();expect(r!.width).toBe(174);expect(r!.height).toBe(261);for(const img of await section.locator('rip-product-card img').all())await expect(img).toHaveCSS('object-fit','cover');}
});
