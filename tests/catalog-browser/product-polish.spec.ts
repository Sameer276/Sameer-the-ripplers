import {test,expect} from '@playwright/test';
import {readFileSync,mkdirSync} from 'node:fs';

test('compact swatches and sizes preserve real variants and unavailable inventory',async({page},info)=>{
 await page.goto('/products/test-cotton-study');const selection=page.locator('rip-product-selection');const black=selection.getByRole('button',{name:'Black',exact:true}),blue=selection.getByRole('button',{name:'Blue',exact:true});
 await expect(black).toHaveAttribute('aria-pressed','true');const swatch=black.locator('.swatch-mark');expect(await swatch.evaluate(e=>e.getBoundingClientRect().width)).toBe(22);await expect(swatch).toHaveCSS('background-color','rgb(16, 16, 16)');await expect(selection.locator('.color-option legend')).toHaveText('Black');expect(await black.evaluate(el=>getComputedStyle(el,'::before').backgroundColor)).toBe('rgb(17, 17, 17)');mkdirSync('docs/phase-15/fixture',{recursive:true});await page.screenshot({path:`docs/phase-15/fixture/purchasable-product-${info.project.name}.png`,fullPage:true});
 await expect(selection.getByRole('button',{name:'M',exact:true})).toBeDisabled();await expect(selection.getByRole('button',{name:'Add to basket',exact:true})).toBeEnabled();
 await blue.focus();await page.keyboard.press('Enter');await expect(blue).toHaveAttribute('aria-pressed','true');await expect(selection.locator('.price')).toContainText('PKR 1,500');await expect(selection.getByRole('button',{name:'Out of stock',exact:true})).toBeDisabled();
 await black.click();await expect(selection.getByRole('button',{name:'Add to basket',exact:true})).toBeEnabled();await selection.getByRole('button',{name:'Size guide',exact:true}).click();await expect(page.getByRole('dialog',{name:'Size guide',exact:true})).toContainText('Test measurements');await page.keyboard.press('Escape');await expect(selection.getByRole('button',{name:'Size guide',exact:true})).toBeFocused();
});

test('recommendations span the viewport at 5 4 3 2 columns without invented products',async({page})=>{
 await page.goto('/products/test-cotton-study');await expect(page.getByRole('heading',{name:'You may also like',exact:true})).toBeVisible();
 const grid=page.locator('.related-grid');await expect(grid.locator('rip-product-card')).toHaveCount(1);await expect(grid.locator('h3')).toContainText('Test wool study');
 for(const [width,columns] of [[1760,5],[1440,5],[1200,4],[820,3],[390,2]]){await page.setViewportSize({width,height:1000});const size=await grid.evaluate(el=>{const r=el.getBoundingClientRect(),styles=getComputedStyle(el);return {x:r.x,width:r.width,columns:styles.gridTemplateColumns.split(' ').length,gap:parseFloat(styles.columnGap),overflow:document.documentElement.scrollWidth>innerWidth};});expect(size.x).toBe(0);expect(size.width).toBe(width);expect(size.columns).toBe(columns);expect(size.gap).toBeLessThanOrEqual(width<768?8:6);expect(size.overflow).toBe(false);const image=grid.locator('rip-image-frame').first();expect(await image.evaluate(e=>{const r=e.getBoundingClientRect();return r.height/r.width;})).toBeCloseTo(width<768?1.5:4/3,2);}
 await grid.locator('h3 a').click();await expect(page).toHaveURL(/test-wool-study/);
});

test('product page passes WCAG checks and preserves touch swipe and zoom',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));await page.goto('/products/test-cotton-study',{waitUntil:'networkidle'});
 await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},readFileSync('node_modules/axe-core/axe.min.js','utf8'));
 const violations=await page.evaluate(async()=>{const axe=(window as unknown as {axe:{run:(root:Document,options:unknown)=>Promise<{violations:unknown[]}>}}).axe;return(await axe.run(document,{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}})).violations;});expect(violations).toEqual([]);
 const gallery=page.getByRole('button',{name:'View larger product image'});await gallery.dispatchEvent('pointerdown',{pointerType:'touch',isPrimary:true,pointerId:1,clientX:300,clientY:200});await gallery.dispatchEvent('pointerup',{pointerType:'touch',isPrimary:true,pointerId:1,clientX:100,clientY:200});await expect(gallery.locator('img')).toHaveAttribute('alt','Second test image fixture');
 // Preserve the existing 250ms post-swipe accidental-zoom guard.
 await page.waitForTimeout(275);await page.getByRole('button',{name:'View product image 1',exact:true}).click();await gallery.click();await expect(page.getByRole('dialog',{name:'Product image zoom'})).toBeVisible();await page.keyboard.press('Escape');await expect(gallery).toBeFocused();expect(errors).toEqual([]);
});

test('a single named color renders a real square and underline without letter abbreviations',async({page,request},info)=>{
 const response=await(await request.get('/api/v1/catalog/products/test-cotton-study')).json();const variant=response.variants[0];const data={...response,variants:[{...variant,options:variant.options.map((o:{name:string;value:string;color:string|null})=>/^(color|colour)$/i.test(o.name)?{...o,value:'White',color:null}:o)}]};
 // Presentation-only response override on isolated fixture data; no stock is invented or purchased.
 await page.route('**/api/v1/catalog/products/test-cotton-study',route=>route.fulfill({json:data}));await page.goto('/products?sort=price-asc',{waitUntil:'networkidle'});await page.getByRole('link',{name:'Test cotton study',exact:true}).last().click();
 const selection=page.locator('rip-product-selection'),white=selection.getByRole('button',{name:'White',exact:true}),mark=white.locator('.swatch-mark');await expect(selection.locator('.color-option legend')).toHaveText('White');await expect(mark).toHaveCSS('background-color','rgb(255, 255, 255)');await expect(mark).toHaveText('');await expect(white).toHaveAttribute('aria-pressed','true');expect(await white.evaluate(el=>getComputedStyle(el,'::before').width)).toBe('22px');mkdirSync('docs/color-swatches',{recursive:true});await page.screenshot({path:`docs/color-swatches/white-${info.project.name}.png`});
});
