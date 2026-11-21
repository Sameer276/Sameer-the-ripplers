import{test,expect}from'@playwright/test';
import{readFileSync}from'node:fs';

test('one sharp campaign video autoplays on desktop and mobile without playback buttons',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));await page.goto('/',{waitUntil:'networkidle'});const video=page.locator('rip-video-hero video');
 const position=await page.evaluate(()=>({header:document.querySelector('.store-header')!.getBoundingClientRect().top,hero:document.querySelector('.campaign')!.getBoundingClientRect().top}));expect(Math.abs(position.header-position.hero)).toBeLessThan(1);
 await expect.poll(()=>video.evaluate((v:HTMLVideoElement)=>!v.paused&&v.currentTime>0)).toBe(true);for(const prop of['muted','loop','playsInline','autoplay'])await expect(video).toHaveJSProperty(prop,true);await expect(video).toHaveJSProperty('controls',false);await expect(video).toHaveAttribute('preload','none');
 await expect(page.locator('rip-video-hero video')).toHaveCount(1);await expect(page.locator('rip-video-hero button')).toHaveCount(0);
 await expect(video).toHaveAttribute('src',(page.viewportSize()?.width||0)>=768?'/media/ripplers-campaign-desktop-portrait-v3.mp4':'/media/ripplers-campaign-mobile-v1.mp4');
 await video.evaluate((v:HTMLVideoElement)=>{v.currentTime=v.duration-.1;});await expect.poll(()=>video.evaluate((v:HTMLVideoElement)=>v.currentTime<1&&!v.paused)).toBe(true);
 await page.getByRole('link',{name:/^Shop now/}).click();await expect(page).toHaveURL(/\/products$/);await expect(page.getByRole('heading',{level:1})).toHaveText('All products');expect(errors).toEqual([]);
});

test('reduced motion uses a responsive poster without requesting video until the preference changes',async({page})=>{
 await page.emulateMedia({reducedMotion:'reduce'});const videos:string[]=[];page.on('request',r=>{if(r.url().endsWith('.mp4'))videos.push(r.url());});await page.goto('/',{waitUntil:'networkidle'});await page.waitForTimeout(700);
 const video=page.locator('rip-video-hero video');await expect(video).not.toHaveAttribute('src',/.+/);expect(videos).toEqual([]);await expect(page.locator('rip-video-hero .poster img')).toBeVisible();
 await page.emulateMedia({reducedMotion:'no-preference'});await expect.poll(()=>video.evaluate((v:HTMLVideoElement)=>!v.paused&&v.currentTime>0)).toBe(true);expect(videos.length).toBeGreaterThan(0);await page.emulateMedia({reducedMotion:'reduce'});await expect(video).toHaveJSProperty('paused',true);
});

test('data saver retains the poster without requesting video',async({page})=>{
 await page.addInitScript(()=>Object.defineProperty(navigator,'connection',{configurable:true,value:{saveData:true}}));await page.goto('/',{waitUntil:'networkidle'});await page.waitForTimeout(500);await expect(page.locator('rip-video-hero video')).not.toHaveAttribute('src',/.+/);await expect(page.locator('rip-video-hero .poster img')).toBeVisible();await expect(page.locator('rip-video-hero button')).toHaveCount(0);
});

test('media failure retains poster and real catalog navigation',async({page})=>{
 await page.route('**/media/*.mp4',route=>route.fulfill({status:200,contentType:'video/mp4',body:'TEST ONLY invalid media'}));await page.goto('/',{waitUntil:'networkidle'});await expect(page.locator('rip-video-hero [role=status]')).toContainText('Video unavailable');await expect(page.locator('rip-video-hero .campaign')).not.toHaveClass(/has-played/);await expect(page.locator('rip-video-hero .poster img')).toBeVisible();await expect(page.getByRole('link',{name:/^Shop now/})).toHaveAttribute('href','/products');
});

test('hero reserves responsive dimensions and keeps the shop link accessible at all requested widths',async({page})=>{
 await page.emulateMedia({reducedMotion:'reduce'});await page.goto('/',{waitUntil:'networkidle'});
 for(const width of[1920,1440,1366,768,430,390,375,360]){
  await page.setViewportSize({width,height:1000});const box=await page.locator('.campaign-media').boundingBox();expect(box!.width).toBe(width);expect(box!.height).toBeCloseTo(1000-(width<768?52:32),0);expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
  const poster=page.locator('rip-video-hero .poster img');await expect.poll(()=>poster.evaluate((img:HTMLImageElement)=>img.complete&&img.naturalWidth>0)).toBe(true);expect(await poster.evaluate((img:HTMLImageElement)=>img.currentSrc.includes('poster-mobile'))).toBe(width<768);
 }
 await page.getByRole('link',{name:/^Shop now/}).focus();await expect(page.getByRole('link',{name:/^Shop now/})).toBeFocused();await expect(page.locator('rip-video-hero button')).toHaveCount(0);
 await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},readFileSync('node_modules/axe-core/axe.min.js','utf8'));
 const violations=await page.evaluate(async()=>(await(window as any).axe.run(document,{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}})).violations);expect(violations).toEqual([]);
});

test('SSR and no-JavaScript browsers get the poster and shop link without a video download',async({browser})=>{
 const context=await browser.newContext({javaScriptEnabled:false,viewport:{width:390,height:844}});try{const p=await context.newPage();let requests=0;p.on('request',r=>{if(r.url().endsWith('.mp4'))requests++;});await p.goto('http://127.0.0.1:4300/');await expect(p.locator('rip-video-hero .poster img')).toBeVisible();await expect(p.locator('rip-video-hero video')).not.toHaveAttribute('src',/.+/);expect(requests).toBe(0);await p.evaluate(()=>window.scrollTo(0,400));expect(await p.locator('.store-header').evaluate(el=>getComputedStyle(el,'::before').backgroundImage)).toContain('linear-gradient');await p.getByRole('link',{name:/^Shop now/}).click();await expect(p.getByRole('heading',{level:1})).toHaveText('All products');}finally{await context.close();}
});

test('a single unfiltered video fills the opening viewport at every breakpoint',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));await page.goto('/',{waitUntil:'networkidle'});
 for(const width of[1920,1440,1366,768,390,360,1440]){
  await page.setViewportSize({width,height:1200});const video=page.locator('rip-video-hero video');await expect(video).toHaveAttribute('src',width<768?'/media/ripplers-campaign-mobile-v1.mp4':'/media/ripplers-campaign-desktop-portrait-v3.mp4');await expect.poll(()=>video.evaluate((v:HTMLVideoElement)=>v.readyState>=2)).toBe(true);
  await expect(page.locator('rip-video-hero video')).toHaveCount(1);await expect(video).toHaveCSS('filter','none');await expect(video).toHaveCSS('transform','none');await expect(video).toHaveCSS('object-fit','cover');await expect(page.locator('rip-video-hero button')).toHaveCount(0);
  expect(await video.evaluate((v:HTMLVideoElement)=>v.videoWidth/v.videoHeight)).toBeCloseTo(9/16,3);
  for(const time of[.8,4,8,12,15.2])await video.evaluate(async(v:HTMLVideoElement,t:number)=>{v.pause();if(Math.abs(v.currentTime-t)<.01)return;await new Promise<void>(resolve=>{v.addEventListener('seeked',()=>resolve(),{once:true});v.currentTime=t;});},time);
  const media=await page.locator('.campaign-media').boundingBox();const shop=await page.getByRole('link',{name:/^Shop now/}).boundingBox();expect(shop!.y).toBeGreaterThan(media!.y);expect(shop!.y+shop!.height).toBeLessThan(media!.y+media!.height);expect(Math.abs(shop!.x+shop!.width/2-width/2)).toBeLessThan(1);expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 expect(errors).toEqual([]);
});

test('homepage navigation overlays the hero and becomes solid on scroll without affecting other routes',async({page,isMobile})=>{
 await page.goto('/',{waitUntil:'networkidle'});const header=page.locator('.store-header');await page.mouse.move(1,1);await expect(header).toHaveClass(/over-hero/);await expect(header).toHaveCSS('background-color','rgba(0, 0, 0, 0)');
 const positions=await page.evaluate(()=>{const header=document.querySelector('.store-header')!.getBoundingClientRect(),hero=document.querySelector('.campaign-media')!.getBoundingClientRect();return{header:{top:header.top,bottom:header.bottom},hero:{top:hero.top,bottom:hero.bottom}};});expect(positions.header.top).toBe(positions.hero.top);expect(positions.header.bottom).toBeLessThan(positions.hero.bottom);
 await page.evaluate(()=>window.scrollTo(0,220));await expect(header).not.toHaveClass(/over-hero/);await expect(header).toHaveCSS('background-color','rgb(255, 255, 255)');await expect.poll(()=>header.evaluate(el=>el.getBoundingClientRect().top)).toBe(0);
 await page.evaluate(()=>window.scrollTo(0,0));await expect(header).toHaveClass(/over-hero/);await expect(header).toHaveCSS('background-color','rgba(0, 0, 0, 0)');
 if(!isMobile){const menu=page.getByRole('button',{name:'Shop the catalog',exact:true});await menu.hover();await expect(header).toHaveCSS('background-color','rgba(0, 0, 0, 0)');await menu.focus();await expect(header).toHaveCSS('background-color','rgba(0, 0, 0, 0)');await expect(page.locator('#shop-mega')).toBeVisible();await expect(page.locator('#shop-mega rip-icon')).toHaveCount(0);expect(await page.locator('#shop-mega').innerText()).not.toMatch(/[\u2192\u2197]/);await page.keyboard.press('Escape');await page.mouse.move(1,1);await menu.blur();}
 await page.getByRole('link',{name:/^Shop now/}).click();await expect(page).toHaveURL(/\/products$/);await expect(page.locator('.storefront')).not.toHaveClass(/home-hero/);await expect(header).toHaveCSS('background-color','rgb(255, 255, 255)');await expect(header).toHaveCSS('margin-bottom','0px');
});

test('storefront calls to action have no decorative arrow glyphs or icons',async({page})=>{
 await page.goto('/',{waitUntil:'networkidle'});await expect(page.getByRole('link',{name:'Shop now',exact:true})).toHaveText('Shop now');await expect(page.locator('#new-arrivals').getByRole('link',{name:'View all arrivals',exact:true})).toHaveText('View all arrivals');
 expect((await page.locator('a').allTextContents()).join(' ')).not.toMatch(/[\u2192\u2197]/);await expect(page.locator('a rip-icon[name="arrow"],a rip-icon[name="upRight"]')).toHaveCount(0);
 await page.goto('/categories',{waitUntil:'networkidle'});await expect(page.locator('.directory-card rip-icon')).toHaveCount(0);expect((await page.locator('a').allTextContents()).join(' ')).not.toMatch(/[\u2192\u2197]/);
});
