import {test,expect} from '@playwright/test';

test('homepage newsletter and dark footer remain responsive without the store strip',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));await page.goto('/',{waitUntil:'networkidle'});
 await expect(page.locator('.service-strip')).toHaveCount(0);
 for(const width of [1920,1440,1024,768,390]){
  await page.setViewportSize({width,height:1000});await page.locator('#newsletter').scrollIntoViewIfNeeded();
  await expect(page.locator('#newsletter')).toHaveCSS('background-color','rgb(247, 247, 247)');await expect(page.locator('footer')).toHaveCSS('background-color','rgb(17, 17, 17)');
  await expect(page.locator('#newsletter h2')).toHaveText('Stay in the loop.');await expect(page.locator('#newsletter input[type=email]')).toHaveCount(0);
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 const footer=page.locator('footer');await expect(footer).toContainText('Pakistan / PKR / Cash on Delivery.');
 for(const [label,href]of [['Shipping information','/pages/shipping-policy'],['Returns & exchanges','/pages/returns-exchanges'],['Privacy','/pages/privacy-policy'],['Terms & conditions','/pages/terms-and-conditions'],['Contact','/pages/contact']])await expect(footer.getByRole('link',{name:label,exact:true})).toHaveAttribute('href',href);
 const service=footer.locator('details').filter({has:page.locator('summary',{hasText:'Customer service'})});await service.locator('summary').click();await service.locator('summary').click();await expect(service.getByRole('link',{name:'Contact',exact:true})).toBeVisible();
 await page.locator('#newsletter').getByRole('link',{name:'Newsletter preferences',exact:true}).click();await expect(page.getByRole('heading',{name:'Newsletter preferences',exact:true})).toBeVisible();expect(errors).toEqual([]);
});
