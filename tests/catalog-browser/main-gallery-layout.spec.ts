import {expect,test} from '@playwright/test';

test('main gallery fills its portrait frame for every image and viewport',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));await page.goto('/products/test-cotton-study');
 for(const width of [1920,1440,1024,768,390]){
  await page.setViewportSize({width,height:1000});
  for(const index of [1,2]){
   await page.getByRole('button',{name:`View product image ${index}`,exact:true}).click();const image=page.locator('.main-image img');await expect.poll(()=>image.evaluate((img:HTMLImageElement)=>img.complete&&img.naturalWidth>0)).toBe(true);await image.evaluate((img:HTMLImageElement)=>img.decode());
   const geometry=await image.evaluate((img:HTMLImageElement)=>{const frame=img.parentElement!.getBoundingClientRect(),r=img.getBoundingClientRect();return {width:frame.width,height:frame.height,imageWidth:r.width,imageHeight:r.height,fit:getComputedStyle(img).objectFit,position:getComputedStyle(img).objectPosition};});
   expect(geometry.fit).toBe('cover');expect(geometry.position).toBe('50% 50%');expect(geometry.height/geometry.width).toBeCloseTo(4/3,2);expect(Math.abs(geometry.imageHeight-geometry.height)).toBeLessThan(.5);expect(Math.abs(geometry.imageWidth-geometry.width)).toBeLessThan(.5);await expect(image).toHaveAttribute('loading','eager');await expect(image).toHaveAttribute('fetchpriority','high');
  }
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 const zoom=page.getByRole('button',{name:'View larger product image'});await zoom.click();await expect(page.getByRole('dialog',{name:'Product image zoom'})).toBeVisible();await page.keyboard.press('Escape');await expect(zoom).toBeFocused();expect(errors).toEqual([]);
});

test('the filled gallery is server rendered without JavaScript',async({browser})=>{
 const context=await browser.newContext({javaScriptEnabled:false});try{const page=await context.newPage();await page.goto('http://127.0.0.1:4300/products/test-cotton-study');await expect(page.locator('.main-image img')).toHaveCSS('object-fit','cover');await expect(page.getByRole('heading',{level:1})).toHaveText('Test cotton study');}finally{await context.close();}
});
