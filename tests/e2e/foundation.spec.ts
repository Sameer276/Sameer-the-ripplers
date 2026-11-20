const storefrontOrigin = process.env['RIPPLERS_FOUNDATION_STORE_ORIGIN'] ?? 'http://127.0.0.1:4200';
import { expect, test } from '@playwright/test';

test('storefront serves meaningful HTML before JavaScript', async ({ request }) => {
  const response = await request.get(storefrontOrigin);
  expect(response.ok()).toBeTruthy();
  const html = await response.text();
  expect(html).toContain('id="hero-heading"');
  expect(html).toContain('fetchpriority="high"');
  expect(html).toContain('The Ripplers Winter Collection');
  expect(html).toContain('/media/ripplers-poster-');expect(html).toContain('preload="none"');
});

test('storefront navigation and empty catalog work at every viewport', async ({ page, isMobile }) => {
  const errors: string[] = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.goto(storefrontOrigin);
  await expect(page.getByRole('heading', { level: 1 })).toContainText('The Ripplers');
  if (isMobile) {
    await page.getByRole('button', { name: 'Open menu', exact: true }).click();
    await page.getByRole('navigation', { name: 'Mobile navigation' }).getByRole('link', { name: 'Collections', exact: true }).click();
  } else {
    await page.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: 'Collections', exact: true }).click();
  }
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Collections');
  await expect(page.getByText('Approved collections and products will appear here.')).toBeVisible();
  const width = await page.evaluate(() => ({ content: document.documentElement.scrollWidth, viewport: innerWidth }));
  expect(width.content).toBeLessThanOrEqual(width.viewport);
  expect(errors).toEqual([]);
});

test('admin requires sign-in before showing private workspace', async ({ page }) => {
  await page.goto('https://localhost:7080/admin/products');
  await expect(page.getByRole('heading', { name:'Welcome back' })).toBeVisible();
  await expect(page.getByRole('textbox', {name:'Email',exact:true})).toBeVisible();
  await expect(page.getByRole('button', {name:'Sign in securely'})).toBeEnabled();
  await expect(page.getByRole('navigation', {name:'Administration'})).toHaveCount(0);
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
});

test('API failures produce a recoverable storefront message', async ({ page }) => {
  // Fault injection applies to browser fetches. Wait for client bootstrap so a
  // native pre-hydration form submission cannot bypass the browser route mock.
  await page.goto(storefrontOrigin + '/products', { waitUntil: 'networkidle' });
  await page.route('**/api/v1/catalog/products?*', route => route.fulfill({ status: 503, json: { status: 503 } }));
  await page.getByRole('button', { name: /^Filters/ }).click();
  await page.locator('#catalog-filters').getByLabel('Search', { exact: true }).fill('unavailable');
  const failure = page.waitForResponse(r => r.url().includes('/api/v1/catalog/products?') && r.status() === 503);
  await page.getByRole('button', { name: 'Apply filters' }).click();
  await failure;
  await expect(page.getByText('The catalog service is unavailable. Please try again.', { exact: true })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Try again', exact: true })).toBeEnabled();
});
