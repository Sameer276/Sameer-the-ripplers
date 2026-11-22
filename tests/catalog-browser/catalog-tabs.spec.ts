import {test,expect} from '@playwright/test';

test('Catalog category rail hides its scrollbar and provides accessible overflow arrows',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));
 await page.emulateMedia({reducedMotion:'reduce'});
 await page.goto('/products',{waitUntil:'networkidle'});
 const rail=page.getByRole('navigation',{name:'Catalog departments'});
 const previous=page.getByRole('button',{name:'Previous categories and collections',exact:true});
 const next=page.getByRole('button',{name:'Next categories and collections',exact:true});
 for(const width of [320,390,768,1440]){
  await page.setViewportSize({width,height:900});
  await expect(rail).toHaveCSS('scrollbar-width','none');await expect(rail).toHaveCSS('overflow-x','auto');
  await rail.evaluate(el=>el.scrollTo({left:0,behavior:'instant'}));
  const overflow=await rail.evaluate(el=>el.scrollWidth>el.clientWidth+2);
  if(overflow){
   await expect(next).toBeVisible();await expect(previous).toBeDisabled();await expect(next).toBeEnabled();
   await next.focus();await page.keyboard.press('Enter');await expect.poll(()=>rail.evaluate(el=>el.scrollLeft)).toBeGreaterThan(0);await expect(previous).toBeEnabled();
   await rail.evaluate(el=>el.scrollTo({left:el.scrollWidth,behavior:'instant'}));await expect(next).toBeDisabled();
   const before=await rail.evaluate(el=>el.scrollLeft);await previous.click();await expect.poll(()=>rail.evaluate(el=>el.scrollLeft)).toBeLessThan(before);
  }else{await expect(next).toHaveCount(0);await expect(previous).toHaveCount(0);}
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 await rail.getByRole('link',{name:'All',exact:true}).focus();await page.keyboard.press('Enter');await expect(page).toHaveURL(/\/products$/);expect(errors).toEqual([]);
});
