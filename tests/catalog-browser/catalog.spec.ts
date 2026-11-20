import { expect, test, type Page } from '@playwright/test';
import { readFileSync } from 'node:fs';

async function openFilters(page: Page, _mobile: boolean): Promise<void> {
  if (!await page.getByRole('dialog',{name:'Filters',exact:true}).isVisible()) await page.getByRole('button', { name: /^Filters/ }).click();
  await expect(page.getByRole('dialog',{name:'Filters',exact:true})).toBeVisible();
}

test('grid density persists and only offers layouts that fit the viewport',async({page,isMobile})=>{
 await page.goto('/products');
 const controls=page.getByRole('group',{name:'Product grid layout'});
 if(isMobile){await expect(controls).toBeHidden();await expect(page.locator('rip-catalog-grid')).toHaveAttribute('data-columns','2');return;}
 const two=controls.getByRole('button',{name:'2 columns',exact:true});await expect(two).toBeEnabled();await two.click();
 await expect(page.locator('rip-catalog-grid')).toHaveAttribute('data-columns','2');
 await page.reload();await expect(two).toHaveAttribute('aria-pressed','true');
 await expect(page.locator('rip-catalog-grid')).toHaveAttribute('data-columns','2');
 if(isMobile){await expect(controls.getByRole('button',{name:'3 columns'})).toBeHidden();await expect(controls.getByRole('button',{name:'4 columns'})).toBeHidden();}
 else{await controls.getByRole('button',{name:'4 columns'}).click();await expect(page.locator('rip-catalog-grid')).toHaveAttribute('data-columns','4');await page.setViewportSize({width:820,height:1000});await expect(page.locator('rip-catalog-grid')).toHaveAttribute('data-columns','3');}
 expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
});

test('filter drawer traps focus, closes with Escape, and removes individual URL filters',async({page,isMobile})=>{
 await page.goto('/products?size=S&size=M&color=Black');await openFilters(page,isMobile);
 const dialog=page.getByRole('dialog',{name:'Filters',exact:true});
 await dialog.getByRole('button',{name:'Close filters'}).focus();await page.keyboard.press('Shift+Tab');
 expect(await dialog.evaluate(d=>d.contains(document.activeElement))).toBeTruthy();
 await page.keyboard.press('Escape');await expect(dialog).not.toBeVisible();
 await expect(page.getByRole('button',{name:/^Filters/})).toBeFocused();
 await page.getByRole('link',{name:'Remove Size: S',exact:true}).click();await expect(page).not.toHaveURL(/size=S/);await expect(page).toHaveURL(/size=M/);await expect(page).toHaveURL(/color=Black/);
 expect(await page.evaluate(()=>document.body.style.overflow)).not.toBe('hidden');
});

test('SSR filter form works without JavaScript and ignores empty optional controls',async({browser})=>{
 const context=await browser.newContext({javaScriptEnabled:false});try{const page=await context.newPage();await page.goto('http://localhost:4300/products');await page.getByRole('button',{name:/^Filters/}).click();await page.locator('#catalog-filters').getByRole('checkbox',{name:'M',exact:true}).check();await page.getByRole('button',{name:'Apply filters'}).click();await expect(page).toHaveURL(/size=M/);await expect(page.locator('rip-product-card')).toHaveCount(1);await expect(page.locator('rip-product-card')).toContainText('Test cotton study');}finally{await context.close();}
});

test('catalog and filter drawer pass automated WCAG accessibility checks',async({page,isMobile})=>{
 await page.goto('/products',{waitUntil:'networkidle'});
 await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},readFileSync('node_modules/axe-core/axe.min.js','utf8'));
 const audit=()=>page.evaluate(async()=>{const axe=(window as unknown as {axe:{run:(root:Document,options:unknown)=>Promise<{violations:unknown[]}>}}).axe;return(await axe.run(document,{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}})).violations;});
 expect(await audit()).toEqual([]);await openFilters(page,isMobile);await page.getByRole('dialog',{name:'Filters',exact:true}).evaluate(async dialog=>{await Promise.all(dialog.getAnimations().map(animation=>animation.finished.catch(()=>{})));});expect(await audit()).toEqual([]);
});

test('incremental menu keeps SSR catalog links when late catalog reads are unavailable',async({page,isMobile})=>{
 await page.goto('/',{waitUntil:'networkidle'});
 await page.route('**/api/v1/catalog/categories*',route=>route.abort());
 await page.route('**/api/v1/catalog/collections*',route=>route.abort());
 await page.route('**/api/v1/catalog/home',route=>route.abort());
 if(isMobile){await page.getByRole('button',{name:'Open menu',exact:true}).click();await page.getByRole('dialog').getByText('Explore the catalog',{exact:true}).click();await expect(page.getByRole('dialog')).toContainText('Test parent');await expect(page.getByRole('dialog')).toContainText('Test collection');}
 else{await page.getByRole('button',{name:'Shop the catalog',exact:true}).hover();await expect(page.locator('#shop-mega')).toContainText('Test parent');await expect(page.locator('#shop-mega')).toContainText('Test collection');}
});

test('product purchasing waits for hydration and preserves entered quantity',async({page})=>{
 let release!:()=>void;const gate=new Promise<void>(resolve=>release=resolve);
 let releaseBootstrap!:()=>void;const bootstrapGate=new Promise<void>(resolve=>releaseBootstrap=resolve);
 let started!:()=>void;const bootstrapStarted=new Promise<void>(resolve=>started=resolve);
 await page.route('**/main-*.js',async route=>{await gate;await route.continue();});
 await page.route('**/api/v1/store',async route=>{started();await bootstrapGate;await route.continue();});
 try{
  await page.goto('/products/test-cotton-study',{waitUntil:'commit'});
  await expect(page.getByRole('heading',{name:'Test cotton study',exact:true})).toBeVisible();
  const product=page.locator('rip-product-selection');
  await expect(product.getByRole('button',{name:'S',exact:true})).toBeDisabled();
  await expect(product.getByRole('spinbutton',{name:'Quantity',exact:true})).toBeDisabled();
  await expect(product.getByRole('button',{name: /^(Add to basket|Out of stock)$/,exact:true})).toBeDisabled();
  release();await bootstrapStarted;
  await page.evaluate(()=>new Promise<void>(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve()))));
  await expect(product.getByRole('button',{name:'S',exact:true})).toBeDisabled();
  await expect(product.getByRole('spinbutton',{name:'Quantity',exact:true})).toBeDisabled();
  releaseBootstrap();await expect(product.getByRole('button',{name:'S',exact:true})).toBeEnabled();await product.getByRole('button',{name:'S',exact:true}).click();await expect(product.getByRole('button',{name: /^(Add to basket|Out of stock)$/,exact:true})).toBeEnabled();
  const quantity=product.getByRole('spinbutton',{name:'Quantity',exact:true});await quantity.fill('2');await quantity.press('Tab');await expect(quantity).toHaveValue('2');
  await product.getByRole('button',{name:'Refresh availability',exact:true}).click();await expect(product.getByRole('button',{name: /^(Add to basket|Out of stock)$/,exact:true})).toBeEnabled();await expect(quantity).toHaveValue('2');
 }finally{release();releaseBootstrap();}
});

test('LCP images are discovered by SSR without duplicate hero requests or eager below-fold cards', async ({ page }) => {
  const response=await page.request.get('/');
  const html=await response.text();
  const hint=html.indexOf('data-ripplers-hero-preload');
  expect(hint).toBeGreaterThan(0);expect(hint).toBeLessThan(html.indexOf('</head>'));
  expect(hint).toBeGreaterThan(html.indexOf('name="viewport"'));
  expect(html.match(/<link[^>]*data-ripplers-hero-preload[^>]*>/)?.[0]).toContain('as="image"');
  await page.goto('/',{waitUntil:'networkidle'});
  const hero=page.locator('.hero img'),preload=page.locator('link[data-ripplers-hero-preload]');
  await expect(preload).toHaveCount(2);
  await expect(preload.first()).toHaveAttribute('as','image');
  const mobile=(page.viewportSize()?.width||1440)<768;const selectedPreload=preload.locator(mobile?'xpath=self::*[@media="(max-width:767px)"]':'xpath=self::*[@media="(min-width:768px)"]');await expect(selectedPreload).toHaveAttribute('imagesrcset',await (mobile?page.locator('.hero picture source'):hero).getAttribute('srcset')??'');
  await expect(hero).toHaveAttribute('loading','eager');
  expect(await hero.evaluate((img:HTMLImageElement)=>performance.getEntriesByName(img.currentSrc).filter(e=>(e as PerformanceResourceTiming).transferSize>0).length)).toBe(1);
  await expect(page.locator('#featured-products rip-product-card img').first()).toHaveAttribute('loading','lazy');
  const featured=page.locator('#featured-products rip-product-card').first();
  const wishlist=featured.getByRole('button',{name:/^Save .* to wishlist$/});
  await wishlist.click();
  await expect(featured.getByRole('button',{name:/^Remove .* from wishlist$/})).toHaveAttribute('aria-pressed','true');
  await page.setViewportSize({width:1280,height:1000});await featured.getByRole('button',{name:/^Quick view /}).click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await page.keyboard.press('Escape');await expect(page.getByRole('dialog')).toHaveCount(0);
  await page.locator('#new-arrivals').getByRole('link',{name:'View all arrivals'}).click();
  await expect(preload).toHaveCount(0);
  await page.goto('/products?sort=price-asc');
  await expect(page.locator('rip-product-card')).toHaveCount(12);
  await expect(page.locator('rip-product-card img').first()).toHaveAttribute('loading','eager');
  await expect(page.locator('rip-product-card img').first()).toHaveAttribute('fetchpriority','high');
  // Direct SSR navigation has the same early-discovery contract as client navigation.
  await page.reload({waitUntil:'networkidle'});
  await expect(page.locator('rip-product-card img').first()).toHaveAttribute('loading','eager');
  // The same imaged product is fourth on the second descending-price page.
  await page.goto('/products?sort=price-desc&page=2');
  await expect(page.locator('rip-product-card').nth(3).locator('img')).toHaveAttribute('loading','lazy');
  await expect(page.locator('rip-product-card').nth(3).locator('img')).toHaveAttribute('fetchpriority','low');
});

test('published listing hydrates without repeating catalog reads or browser errors', async ({ page }) => {
  const errors: string[] = [], reads: string[] = [];
  page.on('pageerror', error => errors.push(error.message));
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
  page.on('request', request => { if (request.url().includes('/api/v1/catalog/')) reads.push(request.url()); });
  await page.goto('/products?sort=price-asc', { waitUntil: 'networkidle' });
  await expect(page.locator('rip-product-card')).toHaveCount(12);
  await expect(page.locator('rip-product-card').first()).toContainText('Test cotton study');
  await expect(page.locator('rip-product-card').first()).toContainText('PKR 800');
  await expect(page.locator('rip-product-card').first().locator('s')).toHaveText('PKR 1,000');
  await expect(page.locator('rip-product-card').first()).toContainText('−20%');
  await expect(page.locator('rip-product-card').first().getByRole('img', { name: 'Black', exact: true })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBeTruthy();
  expect(reads).toEqual([]); expect(errors).toEqual([]);
});

test('size color price and stock filters run through the backend and survive reload', async ({ page, isMobile }) => {
  await page.goto('/products'); await openFilters(page, isMobile);
  const form = page.locator('#catalog-filters');
  await form.getByRole('checkbox', { name: 'M', exact: true }).check();
  await form.getByRole('checkbox', { name: 'Blue', exact: true }).check();
  await form.getByLabel('From', { exact: true }).fill('1400');
  await form.getByLabel('To', { exact: true }).fill('1600');
  await form.getByRole('combobox', { name: 'Availability', exact: true }).selectOption('out-of-stock');
  await form.getByRole('button', { name: 'Apply filters' }).click();
  await expect(page).toHaveURL(/size=M/); await expect(page).toHaveURL(/color=Blue/);
  await expect(page.locator('rip-product-card')).toHaveCount(1);
  await expect(page.locator('rip-product-card')).toContainText('PKR 1,500');
  await expect(page.locator('rip-product-card')).toContainText('Out of stock');
  await page.reload(); await expect(page.locator('rip-product-card')).toHaveCount(1);
  await openFilters(page, isMobile); await expect(form.getByRole('checkbox', { name: 'M', exact: true })).toBeChecked();
  await expect(form.getByRole('combobox', { name: 'Availability', exact: true })).toHaveValue('out-of-stock');
  await form.getByRole('link', { name: 'Clear filters', exact: true }).click();
  await expect(page.locator('rip-product-card')).toHaveCount(12);
  await openFilters(page,isMobile);
  await expect(form.getByRole('checkbox', { name: 'M', exact: true })).not.toBeChecked();
  await expect(form.getByRole('combobox', { name: 'Availability', exact: true })).toHaveValue('');
});

test('native filter edits made before hydration are preserved', async ({ page }) => {
  // A desktop-sized native form can be edited while the application module is delayed.
  await page.setViewportSize({ width: 1280, height: 900 });
  let release!: () => void;
  const gate = new Promise<void>(resolve => { release = resolve; });
  await page.route('**/main-*.js', async route => { await gate; await route.continue(); });
  try {
    await page.goto('/products?sort=price-asc', { waitUntil: 'commit' });
    await page.getByRole('button',{name:/^Filters/}).click();
    const form = page.locator('#catalog-filters');
    await form.getByRole('checkbox', { name: 'M', exact: true }).check();
    await form.getByLabel('Search', { exact: true }).fill('cotton');
    await form.getByRole('combobox', { name: 'Availability', exact: true }).selectOption('out-of-stock');
    release(); await page.waitForLoadState('networkidle');
    await expect(form.getByRole('checkbox', { name: 'M', exact: true })).toBeChecked();
    await expect(form.getByLabel('Search', { exact: true })).toHaveValue('cotton');
    await expect(form.getByRole('combobox', { name: 'Availability', exact: true })).toHaveValue('out-of-stock');
    await form.getByRole('button', { name: 'Apply filters' }).click();
    await expect(page.locator('rip-product-card')).toHaveCount(1);
    await expect(page.locator('rip-product-card')).toContainText('PKR 1,500');
  } finally { release(); }
});

test('cross-variant combinations do not falsely match, and empty results can be reset', async ({ page }) => {
  await page.goto('/products?size=S&color=Blue');
  await expect(page.getByRole('heading', { name: 'No products in this selection.' })).toBeVisible();
  await expect(page.locator('rip-product-card')).toHaveCount(0);
  await page.getByRole('link', { name: 'Clear this selection' }).click();
  await expect(page.locator('rip-product-card')).toHaveCount(12);
});

test('pagination and price sorting are URL backed', async ({ page, isMobile }) => {
  await page.goto('/products?sort=price-asc');
  await expect(page.locator('rip-product-card h3').first()).toHaveText('Test cotton study');
  await page.locator('rip-load-more').scrollIntoViewIfNeeded();
  await expect(page.locator('rip-product-card')).toHaveCount(16); await expect(page).not.toHaveURL(/page=2/);
  await page.goto('/products'); await openFilters(page, isMobile);
  await page.locator('#catalog-filters').getByRole('combobox', { name: 'Sort by', exact: true }).selectOption('price-desc');
  await page.getByRole('button', { name: 'Apply filters' }).click();
  await expect(page.locator('rip-product-card h3').first()).toHaveText('Test pagination record 14');
});

test('category hierarchy and published collection navigation reach real products', async ({ page }) => {
  await page.goto('/categories'); await page.getByRole('link', { name: /^Category Test parent Explore published/ }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Test parent');
  await expect(page.locator('rip-product-card')).toHaveCount(2);
  await page.getByRole('navigation', { name: 'Subcategories' }).getByRole('link', { name: /Test child/ }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Test child');
  await page.goto('/collections'); await expect(page.getByText('Private test collection')).toHaveCount(0);
  await page.getByRole('link', { name: /Test collection.*Explore published/ }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Test collection');
  await expect(page.locator('rip-product-card')).toHaveCount(1);
});

test('search interface navigates to real PostgreSQL search results', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: 'Search products', exact: true }).filter({ visible: true }).click();
  await page.getByRole('dialog').getByRole('searchbox').fill('cotton');
  await page.getByRole('button', { name: 'Submit product search' }).click();
  await expect(page).toHaveURL(/\/search\?q=cotton/);
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await expect(page.locator('rip-product-card')).toHaveCount(1);
  await expect(page.locator('rip-product-card h3')).toHaveText('Test cotton study');
});

test('product options update price stock and bounded quantity for the persisted cart', async ({ page }) => {
  await page.goto('/products/test-cotton-study'); const selection = page.locator('rip-product-selection');
  await expect(selection.locator('.price')).toContainText('PKR 800'); await expect(selection.locator('.discount')).toHaveText('−20%');
  await expect(selection.getByRole('status').first()).toContainText('2 available');
  await expect(selection.getByRole('button', { name: 'M', exact: true })).toBeDisabled();await selection.getByRole('button',{name:'Blue',exact:true}).click();
  await expect(selection.locator('.price')).toContainText('PKR 1,500');
  await expect(selection.getByRole('button', { name: 'Blue', exact: true })).toHaveAttribute('aria-pressed', 'true');
  await expect(selection.getByRole('status').first()).toContainText('Out of stock');
  await expect(selection.getByRole('spinbutton', { name: 'Quantity' })).toBeDisabled();
  await selection.getByRole('button', { name: 'S', exact: true }).click();
  await expect(selection.getByRole('status').first()).toContainText('2 available');
  const quantity = selection.getByRole('spinbutton', { name: 'Quantity' }); await quantity.fill('999'); await quantity.press('Tab'); await expect(quantity).toHaveValue('2');
  await expect(selection.getByRole('button', { name: /^(Add to basket|Out of stock)$/,exact:true })).toBeEnabled();
  await selection.getByRole('button',{name:'Size guide',exact:true}).click();await expect(page.getByRole('dialog',{name:'Size guide',exact:true})).toContainText('Test measurements only: M 40 cm.');await page.keyboard.press('Escape');
});

test('gallery supports multiple images zoom escape and focus restoration', async ({ page }) => {
  await page.goto('/products/test-cotton-study');
  await page.getByRole('button', { name: 'Next product image' }).click();
  await expect(page.locator('.main-image img')).toHaveAttribute('alt', 'Second test image fixture');
  const zoom = page.getByRole('button', { name: 'View larger product image' }); await zoom.click();
  await expect(page.getByRole('dialog', { name: 'Product image zoom' })).toBeVisible();
  await expect(page.getByRole('dialog').locator('img')).toHaveJSProperty('complete', true);
  await page.getByRole('button', { name: 'Zoom in', exact: true }).click();
  await expect(page.getByRole('dialog').getByRole('status')).toHaveText('150%');
  await expect(page.getByRole('dialog').locator('img')).toHaveAttribute('style', /width: 150%/);
  await page.keyboard.press('Escape'); await expect(page.getByRole('dialog')).toHaveCount(0); await expect(zoom).toBeFocused();
  expect(await page.evaluate(() => document.body.style.overflow)).not.toBe('hidden');
});

test('quick view selects real variants and restores focus', async ({ page }) => {
  await page.goto('/products?sort=price-asc'); const card = page.locator('rip-product-card').first();
  await page.setViewportSize({width:1280,height:1000});await card.hover(); const trigger = card.getByRole('button', { name: 'Quick view Test cotton study' }); await trigger.click();
  const dialog = page.getByRole('dialog', { name: 'Quick view' }); await expect(dialog).toContainText('Test cotton study');
  await expect(dialog.getByRole('button',{name:'M',exact:true})).toBeDisabled();await dialog.getByRole('button',{name:'Blue',exact:true}).click(); await expect(dialog.locator('.price')).toContainText('PKR 1,500');
  await expect(dialog.getByRole('status').first()).toContainText('Out of stock');
  await page.keyboard.press('Escape'); await expect(dialog).toHaveCount(0); await expect(trigger).toBeFocused();
});

test('browser wishlist persists slugs and nested quick view releases every scroll lock', async ({ page, isMobile }) => {
  await page.goto('/products/test-cotton-study');
  await page.getByRole('button', { name: 'Save to wishlist', exact: true }).click(); await page.reload();
  await expect(page.getByRole('button', { name: 'Saved to wishlist' })).toHaveAttribute('aria-pressed', 'true');
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('ripplers-wishlist-v1') ?? '[]'))).toEqual(['test-cotton-study']);
  await (isMobile ? page.getByRole('navigation', { name: 'Quick navigation' }).getByRole('button', { name: 'Wishlist' }) : page.getByRole('button', { name: 'Open wishlist' })).click();
  const wish = page.getByRole('dialog', { name: 'Your wishlist' }); await expect(wish.locator('rip-product-card')).toHaveCount(1);
  await page.setViewportSize({width:1280,height:1000});await wish.locator('rip-product-card').hover(); await wish.getByRole('button', { name: 'Quick view Test cotton study' }).click();
  await expect(page.locator('dialog[open]')).toHaveCount(2); await expect(page.getByRole('dialog', { name: 'Quick view' })).toContainText('PKR 800');
  await page.keyboard.press('Escape'); await expect(page.locator('dialog[open]')).toHaveCount(1);
  await page.keyboard.press('Escape'); await expect(page.locator('dialog[open]')).toHaveCount(0);
  expect(await page.evaluate(() => document.body.style.overflow)).not.toBe('hidden');
});

test('SSR provides product metadata canonical structured data and valid missing-product status', async ({ request, page }) => {
  const response = await request.get('/products/test-cotton-study'); const html = await response.text();
  expect(response.status()).toBe(200); expect(html).toContain('id="product-title"'); expect(html).toContain('Cotton fixture SEO');
  await page.goto('/products/test-cotton-study'); await expect(page).toHaveTitle('Cotton fixture SEO | The Ripplers');
  await expect(page.locator('meta[name="description"]')).toHaveAttribute('content', 'Verified fixture metadata');
  await expect(page.locator('link[rel="canonical"]')).toHaveAttribute('href', 'http://localhost:4300/products/test-cotton-study');
  await expect(page.locator('#catalog-media-preconnect')).toHaveAttribute('href', 'http://127.0.0.1:5085');
  const structured = JSON.parse(await page.locator('#catalog-structured-data').textContent() ?? '{}');
  expect(structured['@type']).toBe('Product'); expect(structured.offers.lowPrice).toBe(800); expect(structured.offers.highPrice).toBe(1500); expect(structured.review).toBeUndefined();
  const missing = await request.get('/products/test-secret-draft'); expect(missing.status()).toBe(404); expect(await missing.text()).not.toContain('Secret draft fixture');
});

test('SSR product remains useful with JavaScript disabled', async ({ browser }) => {
  const context = await browser.newContext({ javaScriptEnabled: false });
  try { const page = await context.newPage(); await page.goto('http://127.0.0.1:4300/products/test-cotton-study'); await expect(page.getByRole('heading', { level: 1 })).toHaveText('Test cotton study'); await expect(page.locator('.price')).toContainText('PKR 800'); await expect(page.getByText('Cotton fixture description', { exact: true })).toBeVisible(); }
  finally { await context.close(); }
});

test('loading skeletons and retry handle actual requests with injected transport failure', async ({ page }) => {
  await page.goto('/products'); let release: (() => void) | undefined;
  await page.route('**/api/v1/catalog/products?*q=slow*', async route => { await new Promise<void>(resolve => { release = resolve; }); await route.continue(); });
  await page.goto('/products');
  await page.evaluate(() => { history.pushState(null, '', '/products?q=slow'); window.dispatchEvent(new PopStateEvent('popstate')); });
  await expect(page.locator('rip-skeleton')).toHaveCount(4); await expect.poll(() => Boolean(release)).toBeTruthy(); release!();
  await expect(page.locator('rip-skeleton')).toHaveCount(0);
  await page.unroute('**/api/v1/catalog/products?*q=slow*');
  let fail = true;
  await page.route('**/api/v1/catalog/products?*q=cotton*', route => fail ? route.fulfill({ status: 503, json: { title: 'Injected outage', status: 503 } }) : route.continue());
  await page.evaluate(() => { history.pushState(null, '', '/products?q=cotton'); window.dispatchEvent(new PopStateEvent('popstate')); });
  await expect(page.getByRole('heading', { name: 'We could not load this selection.' })).toBeVisible();
  fail = false; await page.getByRole('button', { name: 'Try again', exact: true }).click();
  await expect(page.locator('rip-product-card')).toHaveCount(1);
});

test('homepage sections read published catalog data without invented popularity', async ({ page }) => {
  await page.goto('/');
  await expect(page.locator('#featured-products rip-product-card h3')).toHaveText('Test cotton study');
  await expect(page.locator('#featured-collections')).toContainText('Test collection');
  await expect(page.locator('#categories')).toContainText('Test parent');
  await expect(page.locator('#best-sellers rip-product-card')).toHaveCount(0);
  await expect(page.locator('#best-sellers')).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBeTruthy();
});
