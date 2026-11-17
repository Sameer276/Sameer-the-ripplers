import {expect,test} from '@playwright/test';
import {mkdirSync,writeFileSync} from 'node:fs';

const large=process.env['RIPPLERS_LARGE_CATALOG_BROWSER']==='1';
test('requested viewport widths retain fitting columns and proportional images',async({page})=>{
 await page.goto('/products?sort=price-asc');const measurements=[];
 for(const [width,columns] of [[375,2],[768,2],[1024,3],[1440,4],[1920,4],[2560,4]]){await page.setViewportSize({width,height:1000});await expect(page.locator('rip-catalog-grid')).toHaveAttribute('data-columns',String(columns));const geometry=await page.locator('rip-product-card').first().evaluate(card=>{const r=card.querySelector('rip-image-frame')!.getBoundingClientRect();return {width:r.width,height:r.height,overflow:document.documentElement.scrollWidth>innerWidth};});expect(geometry.height/geometry.width).toBeCloseTo(width<768?4/3:1.5,2);expect(geometry.overflow).toBe(false);measurements.push({viewport:width,columns,...geometry});}
 mkdirSync('docs/phase-14-infinite/fixture',{recursive:true});writeFileSync(`docs/phase-14-infinite/fixture/geometry-${large?'500':'16'}.json`,JSON.stringify(measurements,null,2));
});
test('SSR batches, automatic append, deduplication and end-of-results use real pagination',async({page,request},info)=>{
 const errors:string[]=[],reads:{page:number;size:number}[]=[];page.on('pageerror',e=>errors.push(e.message));
 page.on('request',r=>{const u=new URL(r.url());if(u.pathname==='/api/v1/catalog/products')reads.push({page:Number(u.searchParams.get('page')||1),size:Number(u.searchParams.get('pageSize')||12)});});
 const html=await(await request.get('/products?sort=price-asc')).text();expect((html.match(/<rip-product-card /g)||[]).length).toBe(12);expect(html).toContain('aria-label="Next page"');
 await page.goto('/products?sort=price-asc',{waitUntil:'networkidle'});await expect(page.locator('rip-product-card')).toHaveCount(12);expect(reads).toEqual([]);await expect(page.getByRole('navigation',{name:'Catalog pagination'})).toBeHidden();
 await page.locator('rip-load-more').scrollIntoViewIfNeeded();await expect(page.locator('rip-product-card')).toHaveCount(large?24:16);
 expect(reads).toEqual([{page:2,size:12}]);
 if(!large)await expect(page.locator('rip-load-more')).toContainText('All products in this selection are shown.');
 const ids=await page.locator('rip-product-card h3 a').evaluateAll(links=>links.map(a=>a.getAttribute('href')));expect(new Set(ids).size).toBe(ids.length);
 if(!info.project.name.includes('mobile'))await page.getByRole('button',{name:'2 columns',exact:true}).click();await expect(page.locator('rip-product-card')).toHaveCount(large?24:16);expect(reads).toEqual([{page:2,size:12}]);
 mkdirSync('docs/phase-14-infinite/fixture',{recursive:true});await page.locator('rip-product-card').nth(12).scrollIntoViewIfNeeded();await page.screenshot({path:`docs/phase-14-infinite/fixture/append-${large?'500':'16'}-${info.project.name}.png`});
 writeFileSync(`docs/phase-14-infinite/fixture/requests-${large?'500':'16'}-${info.project.name}.json`,JSON.stringify({initialSSR:12,requests:reads,loaded:ids.length,unique:new Set(ids).size,errors},null,2));expect(errors).toEqual([]);
});

test('Back restores loaded cards and scroll without reloading first batches',async({page})=>{
 await page.goto('/products?sort=price-asc');const target=large?48:16;
 while(await page.locator('rip-product-card').count()<target){const count=await page.locator('rip-product-card').count();await page.locator('rip-load-more').scrollIntoViewIfNeeded();await expect.poll(()=>page.locator('rip-product-card').count()).toBeGreaterThan(count);}
 await page.locator('rip-product-card').nth(large?16:4).scrollIntoViewIfNeeded();await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));if(large)await expect(page.getByRole('button',{name:'Load more products'})).toBeEnabled();
 const count=await page.locator('rip-product-card').count(),link=page.locator('rip-product-card h3 a').nth(Math.max(0,count-8));await link.scrollIntoViewIfNeeded();const y=await page.evaluate(()=>scrollY);await link.click();await expect(page.locator('rip-product-selection')).toBeVisible();
 const reads:string[]=[];page.on('request',r=>{if(new URL(r.url()).pathname==='/api/v1/catalog/products')reads.push(r.url());});
 await page.goBack();await expect.poll(()=>page.locator('rip-product-card').count()).toBeGreaterThanOrEqual(count);await expect.poll(async()=>Math.abs(await page.evaluate(()=>scrollY)-y)).toBeLessThan(160);expect(reads.every(url=>Number(new URL(url).searchParams.get('page'))>Math.ceil(count/12))).toBe(true);await expect(page.getByRole('navigation',{name:'Catalog pagination'})).toBeHidden();
});

test('changing a filter cancels an old append and never mixes queries',async({page,request})=>{
 const response=await request.get('/api/v1/catalog/products?sort=price-asc&page=2&pageSize=12');const old=await response.json();
 let release!:()=>void,started=false;const gate=new Promise<void>(resolve=>release=resolve);
 await page.route('**/api/v1/catalog/products?*',async route=>{if(new URL(route.request().url()).searchParams.get('page')!=='2'){await route.continue();return;}started=true;await gate;try{await route.fulfill({json:old});}catch{ /* The query switch aborted this obsolete request. */ }});
 try{await page.goto('/products?sort=price-asc');await page.locator('rip-load-more').scrollIntoViewIfNeeded();await expect.poll(()=>started).toBeTruthy();await page.getByRole('button',{name:/^Filters/}).click();await page.locator('#catalog-filters').getByLabel('Search',{exact:true}).fill('cotton');await page.getByRole('button',{name:'Apply filters'}).click();await expect(page.locator('rip-product-card')).toHaveCount(1);release();await expect(page.locator('rip-product-card')).toContainText('Test cotton study');await expect(page.locator('rip-load-more')).toContainText('Showing 1 of 1');}finally{release();}
});

test('append failures preserve cards and allow an explicit retry',async({page})=>{
 let fail=true;await page.route('**/api/v1/catalog/products?*',route=>new URL(route.request().url()).searchParams.get('page')==='2'&&fail?route.fulfill({status:503,json:{status:503}}):route.continue());
 await page.goto('/products?sort=price-asc');await page.locator('rip-load-more').scrollIntoViewIfNeeded();await expect(page.locator('rip-load-more').getByRole('alert')).toBeVisible();await expect(page.locator('rip-product-card')).toHaveCount(12);fail=false;await page.getByRole('button',{name:'Retry loading products'}).click();await expect(page.locator('rip-product-card')).toHaveCount(large?24:16);
});

test('empty and malformed append responses pause automatic loading without losing cards',async({page})=>{
 let requests=0;await page.route('**/api/v1/catalog/products?*',route=>{const u=new URL(route.request().url());if(u.searchParams.get('page')!=='2')return route.continue();requests++;return route.fulfill({json:{items:[],page:2,pageSize:12,totalItems:500,totalPages:42,facets:{sizes:[],colors:[],minPrice:null,maxPrice:null}}});});
 await page.goto('/products?sort=price-asc');await page.locator('rip-load-more').scrollIntoViewIfNeeded();await expect(page.locator('rip-load-more').getByRole('alert')).toContainText('No further products');await expect(page.locator('rip-product-card')).toHaveCount(12);expect(requests).toBe(1);
 await page.unroute('**/api/v1/catalog/products?*');await page.route('**/api/v1/catalog/products?*',route=>new URL(route.request().url()).searchParams.get('page')==='2'?route.fulfill({json:{items:[null],page:2,pageSize:12,totalItems:500,totalPages:42}}):route.continue());
 await page.getByRole('button',{name:'Retry loading products'}).click();await expect(page.locator('rip-load-more').getByRole('alert')).toContainText('unexpected');await expect(page.locator('rip-product-card')).toHaveCount(12);
});

test('tall viewports fill from actual geometry and stop at the automatic safety limit',async({page})=>{
 test.skip(!large,'Requires the disposable 500-product fixture.');await page.setViewportSize({width:2560,height:30000});let count=0;page.on('request',r=>{if(new URL(r.url()).pathname==='/api/v1/catalog/products')count++;});
 await page.goto('/products?sort=price-asc');await expect(page.locator('rip-product-card')).toHaveCount(60);expect(count).toBe(4);
 await page.getByRole('button',{name:'Load more products'}).click();await expect(page.locator('rip-product-card')).toHaveCount(120);expect(count).toBe(9);
});

test('all 500 isolated products can be traversed without skipped or repeated pages',async({page})=>{
 test.skip(!large,'Requires the disposable 500-product fixture.');test.setTimeout(180000);await page.setViewportSize({width:1440,height:1000});
 const pages:number[]=[];page.on('request',r=>{const u=new URL(r.url());if(u.pathname==='/api/v1/catalog/products')pages.push(Number(u.searchParams.get('page')));});
 await page.goto('/products?sort=price-asc');
 for(let expected=24;expected<=504;expected+=12){await page.locator('rip-load-more').scrollIntoViewIfNeeded();await expect(page.locator('rip-product-card')).toHaveCount(Math.min(expected,500));}
 const ids=await page.locator('rip-product-card h3 a').evaluateAll(links=>links.map(a=>a.getAttribute('href')));expect(new Set(ids).size).toBe(500);expect(pages).toEqual(Array.from({length:41},(_,i)=>i+2));await expect(page.locator('rip-load-more')).toContainText('All products in this selection are shown.');
});
