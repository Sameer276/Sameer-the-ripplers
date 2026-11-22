import {test,expect,type Page} from '@playwright/test';
import {readFileSync} from 'node:fs';

// Isolated presentation fixtures only; production reads the official Meta API.
const photo='/media/ripplers-poster-mobile-720-v1.webp',video='/media/ripplers-campaign-mobile-v1.mp4';
const posts=Array.from({length:8},(_,index)=>({id:String(index+1),type:'VIDEO',productType:index%2===0?'REELS':'FEED',caption:'TEST ONLY Instagram video fixture '+(index+1),timestamp:'2026-11-20T12:00:00Z',permalink:'https://www.instagram.com/reel/TEST_ONLY_'+index+'/',assets:[{id:String(100+index),type:'VIDEO',url:video,thumbnailUrl:photo}]}));
const feed={username:'theripplersclothing',profileUrl:'https://www.instagram.com/theripplersclothing/',status:'available',updatedAt:'2026-11-21T12:00:00Z',posts:[...posts,{...posts[0],id:'90',type:'IMAGE',assets:[{id:'90',type:'IMAGE',url:photo,thumbnailUrl:null}]},{...posts[0],id:'91',type:'CAROUSEL_ALBUM'},{...posts[0],id:'92',assets:[{id:'92',type:'VIDEO',url:null,thumbnailUrl:photo}]}]};
async function open(page:Page,body:unknown=feed){
 await page.route('**/api/v1/instagram/feed',route=>route.fulfill({json:body}));await page.goto('/',{waitUntil:'networkidle'});
 await page.getByRole('heading',{name:'THE RIPPLERS, IN MOTION.',exact:true}).scrollIntoViewIfNeeded();const section=page.locator('#instagram');await expect(section).toBeVisible();await expect(section.locator('.social-description')).toHaveText('Real people. Real style. The Ripplers lifestyle.');await expect(section.locator('.heading a')).toHaveCount(0);return section;
}
const viewer=(page:Page)=>page.getByRole('dialog',{name:'Instagram video viewer'});
async function axe(page:Page,selector:string){
 await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector<HTMLScriptElement>('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},readFileSync('node_modules/axe-core/axe.min.js','utf8'));
 return page.evaluate(async selector=>{const axe=(window as unknown as {axe:{run:(context:unknown,options:unknown)=>Promise<{violations:unknown[]}>}}).axe;return(await axe.run(document.querySelector(selector),{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}})).violations;},selector);
}

test('Only playable videos appear with responsive scrolling and no play overlays or initial video downloads',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));const section=await open(page);await expect(section.locator('.post')).toHaveCount(8);await expect(section).not.toContainText('Hover to preview. Tap or click to open a video.');
 expect(await page.locator('rip-instagram-feed').evaluate(node=>node.previousElementSibling?.id)).toBe('more-to-explore');await expect(section.locator('.preview-label')).toHaveCount(0);
 for(const player of await section.locator('video').all()){await expect(player).not.toHaveAttribute('src');await expect(player).toHaveAttribute('preload','none');}
 const width=page.viewportSize()!.width,first=await section.locator('.post').first().boundingBox(),rail=await section.locator('.rail').boundingBox();const visible=rail!.width/first!.width;
 if(width<768)expect(visible).toBeCloseTo(2,1);else{expect(visible).toBeGreaterThan(4);expect(visible).toBeLessThan(5);}
 await section.getByRole('button',{name:'Next Instagram posts',exact:true}).click();await expect.poll(()=>section.locator('.rail').evaluate(n=>n.scrollLeft)).toBeGreaterThan(rail!.width*.5);
 await section.locator('.rail').focus();await page.keyboard.press('ArrowLeft');await expect.poll(()=>section.locator('.rail').evaluate(n=>n.scrollLeft)).toBeLessThan(10);
 expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);expect(errors).toEqual([]);
});

test('Desktop hover previews remain inline and desktop click or mobile tap opens a portrait overlay',async({page},info)=>{
 const section=await open(page),button=section.locator('.media').first(),inline=section.locator('video').first();
 if(info.project.name==='desktop'){await button.hover();await expect(inline).toHaveJSProperty('paused',false);await expect(inline).toHaveJSProperty('muted',true);await page.mouse.move(0,0);await expect(inline).toHaveJSProperty('paused',true);await button.click();}else await button.tap();
 const dialog=viewer(page),player=dialog.locator('video');await expect(dialog).toBeVisible();await expect(player).toHaveJSProperty('paused',false);await expect(player).toHaveJSProperty('muted',false);await expect(inline).toHaveJSProperty('paused',true);
 await expect(dialog).toHaveCSS('background-color','rgba(0, 0, 0, 0)');await expect(player).toHaveCSS('object-fit','contain');await expect(page.locator('body')).toHaveCSS('overflow','hidden');
 const box=await dialog.boundingBox();expect(box!.height).toBe(page.viewportSize()!.height);expect(box!.width).toBe(page.viewportSize()!.width);
 await page.keyboard.press('Escape');await expect(dialog).toHaveCount(0);await expect(button).toBeFocused();await expect(page.locator('body')).not.toHaveCSS('overflow','hidden');
});

test('Instagram cards have curved corners, taller desktop media and complete mobile pairs at every phone width',async({page},info)=>{
 await page.emulateMedia({reducedMotion:'reduce'});const section=await open(page),rail=section.locator('.rail'),media=section.locator('.media');
 if(info.project.name==='desktop'){
  const frame=await media.first().boundingBox();expect(frame!.height/frame!.width).toBeCloseTo(16/9,2);await expect(media.first()).toHaveCSS('border-radius','10px');return;
 }
 for(const width of [320,360,375,390,430,440]){
  await page.setViewportSize({width,height:900});await rail.scrollIntoViewIfNeeded();await rail.evaluate(element=>element.scrollTo({left:0,behavior:'instant'}));
  const bounds=await rail.boundingBox(),first=await media.first().boundingBox(),second=await media.nth(1).boundingBox();
  expect(Math.abs(first!.height-(width-16)*.88)).toBeLessThan(1);expect(Math.abs(first!.width*2+6-bounds!.width)).toBeLessThan(1);
  expect(Math.abs(first!.y-second!.y)).toBeLessThan(1);expect(second!.x+second!.width).toBeLessThanOrEqual(bounds!.x+bounds!.width+1);await expect(media.first()).toHaveCSS('border-radius','10px');
  await section.getByRole('button',{name:'Next Instagram posts',exact:true}).click();await expect.poll(()=>media.nth(2).boundingBox().then(box=>Math.abs(box!.x-bounds!.x))).toBeLessThan(1);
  await section.getByRole('button',{name:'Next Instagram posts',exact:true}).click();await expect.poll(()=>media.nth(4).boundingBox().then(box=>Math.abs(box!.x-bounds!.x))).toBeLessThan(1);
  await section.getByRole('button',{name:'Previous Instagram posts',exact:true}).click();await expect.poll(()=>media.nth(2).boundingBox().then(box=>Math.abs(box!.x-bounds!.x))).toBeLessThan(1);
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 // A real touch gesture snaps past two complete cards and does not open the viewer.
 await rail.evaluate(element=>element.scrollTo({left:0,behavior:'instant'}));await rail.scrollIntoViewIfNeeded();const box=(await rail.boundingBox())!;
 const session=await page.context().newCDPSession(page),start=box.x+box.width-24,y=box.y+Math.min(130,box.height/2);
 await session.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x:start,y}]});
 for(let step=1;step<=10;step++){await session.send('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[{x:start-step*(box.width*.75/10),y}]});await page.waitForTimeout(20);}
 await session.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});await session.detach();
 await expect.poll(()=>media.nth(2).boundingBox().then(bounds=>Math.abs(bounds!.x-box.x))).toBeLessThan(1);await expect(viewer(page)).toHaveCount(0);
});

test('Video viewer playback, sound and previous/next controls work without background playback',async({page})=>{
 const section=await open(page);await section.locator('.media').first().click();const dialog=viewer(page),player=dialog.locator('video');await expect(player).toHaveJSProperty('paused',false);
 await dialog.getByRole('button',{name:'Pause video',exact:true}).click();await expect(player).toHaveJSProperty('paused',true);await dialog.getByRole('button',{name:'Play video',exact:true}).click();await expect(player).toHaveJSProperty('paused',false);
 await expect(player).toHaveJSProperty('muted',false);await dialog.getByRole('button',{name:'Mute video',exact:true}).click();await expect(player).toHaveJSProperty('muted',true);await dialog.getByRole('button',{name:'Unmute video',exact:true}).click();await expect(player).toHaveJSProperty('muted',false);
 await expect(dialog.getByRole('button',{name:'Previous video',exact:true})).toBeDisabled();await dialog.getByRole('button',{name:'Next video',exact:true}).click();await expect(dialog.locator('.viewer-count')).toHaveText('2 / 8');await expect(player).toHaveJSProperty('paused',false);
 await expect(dialog.getByRole('link')).toHaveAttribute('href',posts[1].permalink);await dialog.getByRole('button',{name:'Previous video',exact:true}).click();await expect(dialog.locator('.viewer-count')).toHaveText('1 / 8');
 expect(await section.locator('video').evaluateAll(clips=>clips.every(clip=>(clip as HTMLVideoElement).paused))).toBe(true);
 await page.evaluate(()=>{Object.defineProperty(document,'hidden',{configurable:true,get:()=>true});document.dispatchEvent(new Event('visibilitychange'));});await expect(player).toHaveJSProperty('paused',true);
 await dialog.getByRole('button',{name:'Close Instagram video viewer'}).click();await expect(dialog).toHaveCount(0);
});

test('Missing configuration and image-only feeds retain honest empty states',async({page})=>{
 const section=await open(page,{...feed,status:'not_configured',posts:[]});await expect(section).toContainText('temporarily unavailable');await expect(section.locator('.post')).toHaveCount(0);
 await page.unroute('**/api/v1/instagram/feed');await page.route('**/api/v1/instagram/feed',route=>route.fulfill({json:{...feed,posts:feed.posts.filter(p=>p.type==='IMAGE')}}));await page.reload({waitUntil:'networkidle'});await page.getByRole('heading',{name:'THE RIPPLERS, IN MOTION.',exact:true}).scrollIntoViewIfNeeded();await expect(section).toContainText('Our latest videos will appear here.');
});

test('Reduced motion, keyboard activation, focus trapping and accessibility are preserved',async({page})=>{
 await page.emulateMedia({reducedMotion:'reduce'});const section=await open(page),button=section.locator('.media').first();await button.hover();await expect(section.locator('video').first()).not.toHaveAttribute('src');expect(await axe(page,'#instagram')).toEqual([]);
 await button.focus();await page.keyboard.press('Enter');const dialog=viewer(page);await expect(dialog).toBeVisible();await expect(dialog.locator('video')).toHaveJSProperty('paused',false);expect(await axe(page,'dialog')).toEqual([]);
 await dialog.getByRole('button',{name:'Next video',exact:true}).focus();await page.keyboard.press('ArrowDown');await expect(dialog.locator('.viewer-count')).toHaveText('2 / 8');
 for(let index=0;index<10;index++){await page.keyboard.press('Tab');expect(await dialog.evaluate(element=>element.contains(document.activeElement))).toBe(true);}
 await page.keyboard.press('Escape');await expect(button).toBeFocused();
});
