import {test,expect} from '@playwright/test';
import {readFileSync} from 'node:fs';

test('compact mobile shell and shared cards stay image-first at every requested width',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));await page.goto('/products',{waitUntil:'networkidle'});
 for(const width of[320,375,390,430,768,1024,1440]){
  await page.setViewportSize({width,height:900});await page.evaluate(()=>scrollTo(0,0));
  const mobile=width<768;const cards=page.locator('rip-catalog-grid rip-product-card');
  const measurements=await cards.evaluateAll(cards=>cards.map(card=>{const frame=card.querySelector('rip-image-frame')!.getBoundingClientRect(),img=card.querySelector('img')!,name=card.querySelector('h3')!;return{width:frame.width,height:frame.height,top:frame.top,fit:img?getComputedStyle(img).objectFit:null,titleHeight:name.getBoundingClientRect().height,lineHeight:parseFloat(getComputedStyle(name).lineHeight)};}));
  expect(measurements.length).toBeGreaterThan(0);for(const m of measurements){expect(m.height/m.width).toBeCloseTo(1.5,2);if(m.fit)expect(m.fit).toBe(mobile?'cover':'cover');if(mobile)expect(m.titleHeight).toBeLessThanOrEqual(m.lineHeight*2+.5);}
  if(mobile){
   await expect(page.locator('.announcement')).toBeHidden();await expect(page.locator('.store-header')).toHaveCSS('height','57px');await expect(page.getByRole('group',{name:'Product grid layout'})).toBeHidden();await expect(page.locator('rip-catalog-grid')).toHaveCSS('column-gap','4px');await expect(page.locator('.mobile-catalog-title')).toContainText('All products');
   expect(measurements[0].top).toBeLessThan(200);
   for(const card of await cards.all()){await expect(card.locator('.badges')).toBeHidden();await expect(card.locator('.catalog-quick')).toBeHidden();await expect(card.locator('.wish')).toBeVisible();}
   const tabs=page.getByRole('navigation',{name:'Catalog departments'});await expect(tabs).toHaveCSS('flex-wrap','nowrap');expect(await tabs.evaluate(el=>getComputedStyle(el).overflowX)).toBe('auto');
  }else{await expect(page.getByRole('group',{name:'Product grid layout'})).toBeVisible();}
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 expect(errors).toEqual([]);
});

test('mobile wishlist and available or disabled plus actions reuse actual stock flags across grids',async({page})=>{
 await page.setViewportSize({width:390,height:844});await page.goto('/products');
 const cards=page.locator('rip-catalog-grid rip-product-card');const available=cards.filter({has:page.locator('.availability.available')}).first();
 await expect(available.locator('rip-card-quick-add button')).toBeVisible();await expect(available.locator('rip-card-quick-add .button-label')).toBeHidden();await expect(available.locator('rip-card-quick-add .mobile-icon')).toBeVisible();await expect(available.locator('.wish rip-icon')).toHaveCSS('width','14px');expect(await available.locator('.wish').evaluate(el=>getComputedStyle(el,'::before').width)).toBe('24px');expect(await available.locator('rip-card-quick-add button').evaluate(el=>getComputedStyle(el,'::before').width)).toBe('20px');await expect(available.locator('.wish')).toHaveCSS('width','40px');await expect(available.locator('rip-card-quick-add button')).toHaveCSS('width','40px');
 
 const heart=available.locator('.wish');await heart.click();await expect(heart).toHaveAttribute('aria-pressed','true');
 await page.goto('/products?size=M&color=Blue&availability=out-of-stock');const unavailable=page.locator('rip-catalog-grid rip-product-card').first();await expect(unavailable.locator('rip-card-quick-add button')).toBeVisible();await expect(unavailable.locator('rip-card-quick-add button')).toBeDisabled();await expect(unavailable.locator('.availability')).toHaveText('Currently unavailable');
 await page.goto('/');const arrival=page.locator('#new-arrivals rip-product-card').filter({has:page.locator('.availability.available')}).first();await arrival.scrollIntoViewIfNeeded();await expect(arrival.locator('.quick')).toBeHidden();await expect(arrival.locator('.mobile-quick-add button')).toBeVisible();await expect(arrival.locator('.badges')).toBeHidden();
 await page.goto('/products/test-cotton-study');const related=page.locator('.related-grid rip-product-card').first();await related.scrollIntoViewIfNeeded();await expect(related.locator('.badges')).toBeHidden();await expect(related.locator('.catalog-quick')).toBeHidden();
});

test('mobile filter and sort actions remain keyboard accessible and clear the bottom safe area',async({page})=>{
 await page.setViewportSize({width:320,height:700});await page.goto('/products',{waitUntil:'networkidle'});const filters=page.getByRole('button',{name:/^Filters/});await filters.click();const dialog=page.getByRole('dialog',{name:'Filters',exact:true});await expect(dialog).toBeVisible();
 const apply=dialog.getByRole('button',{name:'Apply filters'});const rect=await apply.boundingBox();expect(rect!.y+rect!.height).toBeLessThanOrEqual(700);expect(rect!.y).toBeGreaterThan(0);
 await dialog.getByRole('combobox',{name:'Sort by',exact:true}).selectOption('price-desc');await apply.click();await expect(page).toHaveURL(/sort=price-desc/);await expect(dialog).toBeHidden();await filters.click();await expect(dialog).toBeVisible();await page.keyboard.press('Escape');await expect(filters).toBeFocused();
 await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},readFileSync('node_modules/axe-core/axe.min.js','utf8'));
 const violations=await page.evaluate(async()=>(await (window as any).axe.run(document,{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}})).violations);expect(violations).toEqual([]);
 await page.getByRole('navigation',{name:'Quick navigation'}).getByRole('link',{name:'Home',exact:true}).click();await expect(page.getByRole('navigation',{name:'Quick navigation'}).getByRole('link',{name:'Home',exact:true})).toHaveAttribute('aria-current','page');
});
