import {test,expect} from '@playwright/test';

test('Saved hearts fill red on product pages and cards, persist, and respect reduced motion',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto('/products/test-cotton-study',{waitUntil:'networkidle'});
 const selection=page.locator('rip-product-selection');const button=selection.getByRole('button',{name:'Save to wishlist',exact:true});
 await expect(button.locator('svg')).toHaveAttribute('fill','none');await button.click();
 const saved=selection.getByRole('button',{name:'Saved to wishlist',exact:true});
 await expect(saved).toHaveAttribute('aria-pressed','true');await expect(saved).toHaveCSS('color','rgb(198, 40, 66)');await expect(saved.locator('svg')).toHaveAttribute('fill','currentColor');await expect(saved.locator('rip-icon')).toHaveCSS('animation-name',/rip-wishlist-pop$/);
 await page.reload({waitUntil:'networkidle'});await expect(saved).toHaveCSS('color','rgb(198, 40, 66)');
 await page.goto('/products?q=cotton',{waitUntil:'networkidle'});
 const card=page.locator('rip-product-card').filter({has:page.locator('h3 a[href="/products/test-cotton-study"]')});
 const heart=card.locator('.wish');await expect(heart).toHaveAttribute('aria-pressed','true');await expect(heart).toHaveCSS('color','rgb(198, 40, 66)');await expect(heart.locator('svg')).toHaveAttribute('fill','currentColor');
 await heart.click();await expect(heart).toHaveAttribute('aria-pressed','false');await expect(heart.locator('svg')).toHaveAttribute('fill','none');
 await page.emulateMedia({reducedMotion:'reduce'});await heart.click();await expect(heart).toHaveAttribute('aria-pressed','true');await expect(heart.locator('rip-icon')).toHaveCSS('animation-name','none');await expect(heart).toHaveCSS('color','rgb(198, 40, 66)');
 expect(errors).toEqual([]);
});
