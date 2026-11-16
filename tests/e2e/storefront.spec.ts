const storefrontOrigin = process.env['RIPPLERS_FOUNDATION_STORE_ORIGIN'] ?? 'http://127.0.0.1:4200';
import { expect, test, type Page } from '@playwright/test';
const bootstrap = { brandName: 'The Ripplers', currency: 'PKR', countryCode: 'PK', paymentMethods: ['CashOnDelivery'], catalogPublished: false, logoUrl: null };
async function connect(page: Page): Promise<void> { await page.route('**/api/v1/store', route => route.fulfill({ json: bootstrap })); }

test('all homepage sections render as an honest preview without invented prices', async ({ page }) => {
  await connect(page);
  const errors: string[] = []; page.on('pageerror', error => errors.push(error.message));
  await page.goto(storefrontOrigin);
  for (const name of ['Shop by category', 'New arrivals', 'Featured collections', 'Best sellers'])
    await expect(page.getByRole('heading', { name, exact: true })).toBeVisible();
  await expect(page.getByText('No published products are available yet.', { exact: false })).toBeVisible();
  await expect(page.locator('rip-product-card')).toHaveCount(0);
  const hero = page.locator('.hero img');
  await expect(hero).toHaveJSProperty('complete', true);
  expect(await hero.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(0);
  await expect(hero).toHaveAttribute('fetchpriority', 'high');
  await page.locator('rip-store-footer').scrollIntoViewIfNeeded();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBeTruthy();
  expect(errors).toEqual([]);
});

test('desktop mega menu and mobile drawer provide accessible navigation', async ({ page, isMobile }) => {
  await connect(page); await page.goto(storefrontOrigin);
  if (isMobile) {
    const trigger = page.getByRole('button', { name: 'Open menu', exact: true });
    await trigger.click(); await expect(page.getByRole('dialog', { name: 'Menu', exact: true })).toBeVisible();
    await expect(page.getByRole('navigation', { name: 'Mobile navigation' })).toBeVisible();
    await page.keyboard.press('Escape'); await expect(trigger).toBeFocused();
    await trigger.click();
    await page.getByRole('navigation', { name: 'Mobile navigation' }).getByRole('link', { name: 'Collections', exact: true }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(page.getByRole('heading', { name: 'Collections', exact: true })).toBeVisible();
  } else {
    const trigger = page.getByRole('button', { name: 'Shop the catalog', exact: true });
    await trigger.focus(); await page.keyboard.press('Enter'); await expect(trigger).toHaveAttribute('aria-expanded', 'true');
    await expect(page.locator('#shop-mega')).toBeVisible();
    await page.keyboard.press('Escape'); await expect(trigger).toHaveAttribute('aria-expanded', 'false'); await expect(trigger).toBeFocused();
    await trigger.hover(); await expect(page.locator('#shop-mega')).toBeVisible();
    await page.locator('#shop-mega').getByRole('link', { name: 'View all collections' }).click();
    await expect(page.getByRole('heading', { name: 'Collections', exact: true })).toBeVisible();
  }
});

test('search supports keyboard input, focus trapping, escape and restoration', async ({ page }) => {
  await connect(page); await page.goto(storefrontOrigin);
  const trigger = page.getByRole('button', { name: 'Search products', exact: true }).filter({ visible: true });
  await trigger.click();
  const dialog = page.getByRole('dialog'); await expect(dialog).toBeVisible();
  const input = dialog.getByRole('searchbox'); await expect(input).toBeFocused();
  await input.fill('linen');
  for (let index = 0; index < 5; index++) { await page.keyboard.press('Tab'); expect(await dialog.evaluate(node => node.contains(document.activeElement))).toBeTruthy(); }
  await page.keyboard.press('Escape'); await expect(dialog).toHaveCount(0); await expect(trigger).toBeFocused();
  expect(await page.evaluate(() => document.body.style.overflow)).not.toBe('hidden');
  await trigger.click(); await page.getByRole('dialog').getByRole('searchbox').fill('linen');
  await page.getByRole('dialog').getByRole('searchbox').press('Enter');
  await expect(page).toHaveURL(/\/search\?q=linen/);
  await expect(page.getByRole('heading', { name: 'No products in this selection.' })).toBeVisible();
});

test('touchscreen catalog menu opens with one tap and closes with the next',async({browser,isMobile})=>{
 const context=await browser.newContext({viewport:{width:isMobile?820:1024,height:1180},hasTouch:true});
 try{
  const page=await context.newPage();await page.goto(storefrontOrigin);
  const trigger=page.getByRole('button',{name:'Shop the catalog',exact:true});
  await trigger.tap();await expect(trigger).toHaveAttribute('aria-expanded','true');await expect(page.locator('#shop-mega')).toBeVisible();
  await trigger.tap();await expect(trigger).toHaveAttribute('aria-expanded','false');
 }finally{await context.close();}
});

test('wishlist and bag keep empty states while accounts offer a secure entry point', async ({ page, isMobile }) => {
  await connect(page); await page.goto(storefrontOrigin);
  const quick = page.getByRole('navigation', { name: 'Quick navigation' });
  await (isMobile ? quick.getByRole('button', { name: 'Wishlist' }) : page.getByRole('button', { name: 'Open wishlist' })).click();
  await expect(page.getByRole('dialog')).toContainText('Your wishlist is empty'); await page.keyboard.press('Escape');
  await (isMobile ? quick.getByRole('button', { name: 'Account' }) : page.getByRole('button', { name: 'Open account' })).click();
  await expect(page.getByRole('dialog').getByRole('link',{name:'Open secure account'})).toHaveAttribute('href',/^https:/); await expect(page.getByRole('dialog').locator('input')).toHaveCount(0); await page.keyboard.press('Escape');
  await page.getByRole('button', { name: 'Open shopping bag, 0 items' }).click();
  await expect(page.getByRole('dialog')).toContainText('Your bag is empty'); await expect(page.getByRole('dialog').getByText('Checkout', { exact: true })).toHaveCount(0);
  await page.keyboard.press('Escape');
});

test('newsletter and policy controls are explicit about missing business content', async ({ page }) => {
  await connect(page); await page.goto(storefrontOrigin, { waitUntil: 'networkidle' });
  await page.getByRole('button', { name: 'Newsletter preferences' }).click();
  await expect(page.getByRole('heading',{name:'Newsletter preferences',exact:true})).toBeVisible();
  await expect(page.getByRole('link',{name:'Open secure newsletter preferences',exact:true})).toHaveAttribute('href',/^https:/);
  expect(await page.locator('input[type=email]').count()).toBe(0);
  await page.goto(storefrontOrigin,{waitUntil:'networkidle'});
  await page.getByRole('link',{name:'Returns & exchanges',exact:true}).click();
  await expect(page.getByRole('heading',{name:'Content awaiting publication',exact:true})).toBeVisible();
  await expect(page.getByText('No policy is being presented as final.',{exact:false})).toBeVisible();
});

test('policy navigation works without JavaScript before footer hydration',async({browser,isMobile})=>{
 const page=await browser.newPage({javaScriptEnabled:false,viewport:isMobile?{width:390,height:844}:{width:1280,height:900},isMobile,hasTouch:isMobile});
 try{
  for(const [label,slug]of [['Returns & exchanges','returns-exchanges'],['Privacy','privacy-policy'],['Terms & conditions','terms-and-conditions']]){
   await page.goto(storefrontOrigin);const link=page.getByRole('link',{name:label,exact:true});await expect(link).toHaveAttribute('href','/pages/'+slug);await link.click();await expect(page).toHaveURL(new RegExp('/pages/'+slug+'$'));await expect(page.getByRole('heading',{name:'Content awaiting publication',exact:true})).toBeVisible();await expect(page.getByText('No policy is being presented as final.',{exact:false})).toBeVisible();
  }
 }finally{await page.close();}
});

test('an unpublished product returns a useful SSR 404 and hydrates without errors', async ({ page }) => {
  const errors: string[] = []; page.on('pageerror', error => errors.push(error.message));
  const response = await page.goto(storefrontOrigin + '/products/not-published');
  expect(response?.status()).toBe(404);
  await expect(page.getByRole('heading', { name: 'Product not available.' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Explore the catalog', exact: true })).toBeVisible();
  expect(errors).toEqual([]);
});
