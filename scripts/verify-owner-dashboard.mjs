// Owner-assisted verification against the existing development database.
// Never reads login fields, exports cookies, or records screenshots/traces/video.
import { chromium, expect } from '@playwright/test';
import { writeFileSync, mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

process.chdir(fileURLToPath(new URL('../', import.meta.url)));
mkdirSync('.local', { recursive: true });
const admin = 'https://localhost:7080';
const store = 'http://localhost:4200';
const api = 'http://localhost:5080';
const root = '/api/v1/admin/catalog';
const run = Date.now().toString(36);
const title = 'TEST ONLY - Admin E2E Verification T-Shirt';
const slug = `test-admin-e2e-${run}`;
const cleanupOnly = process.argv.includes('--cleanup-only');
const result = { status: 'waiting-for-owner', stage: 'private-browser-sign-in', checks: {}, archived: [] };
const cleanupIds = new Set();
const publicImages = new Map();
let csrf = '', authenticated = false, failed = false;
function report() {
  writeFileSync('.local/admin-dashboard-verification.json', JSON.stringify(result, null, 2));
  console.log(`Dashboard verification: ${result.stage} / ${result.status}`);
}
function ensure(condition) { if (!condition) throw new Error('Verification assertion failed.'); }
const labeledTest = p => /^TEST ONLY(?:\s|[-—:])/i.test(p.title) && /^test-/i.test(p.slug);
const browser = await chromium.launch({ channel: 'msedge', headless: false });
const context = await browser.newContext({ ignoreHTTPSErrors: false, viewport: { width: 1400, height: 900 } });
const page = await context.newPage();
const runtimeErrors = [];
page.on('pageerror', () => runtimeErrors.push('admin'));
async function request(method, path, data, version) {
  const headers = method === 'GET' ? {} : { 'X-CSRF-TOKEN': csrf };
  if (version !== undefined) headers['If-Match'] = `"${version}"`;
  const response = await context.request.fetch(admin + path, { method, headers, data, timeout: 30000 });
  if (!response.ok()) throw new Error(`HTTP ${response.status()}`);
  return response.status() === 204 ? null : response.json();
}
async function allProducts() {
  const products = [];
  for (let number = 1; ; number++) {
    const data = await request('GET', `${root}/products?page=${number}&pageSize=48`);
    products.push(...data.items);
    if (number >= data.totalPages) return products;
  }
}
async function saveButton(name) {
  const response = page.waitForResponse(r => ['POST', 'PUT'].includes(r.request().method()) && /\/api\/v1\/admin\/catalog\/products(?:\/[^/]+)?$/.test(new URL(r.url()).pathname));
  await page.getByRole('button', { name, exact: true }).click();
  ensure((await response).ok());
  await expect(page.getByText('Product saved.', { exact: true })).toBeVisible();
}
async function publicDetail() {
  const response = await fetch(`${api}/api/v1/catalog/products/${slug}`);
  ensure(response.status === 200);
  return response.json();
}
try {
  report();
  await page.goto(admin + '/admin/login');
  console.log('Sign in directly in Edge. This helper does not read login fields.');
  await page.waitForURL(url => url.pathname === '/admin/products', { timeout: 900000 });
  const me = await request('GET', '/api/v1/auth/admin/me');
  ensure(me.accountKind === 'Staff' && me.roles.includes('Admin'));
  authenticated = true;
  csrf = (await request('GET', '/api/v1/auth/admin/csrf')).token;
  result.status = 'running'; result.stage = 'authenticated-dashboard'; report();
  await expect(page.getByRole('heading', { name: 'Products', exact: true })).toBeVisible();
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Products', exact: true })).toBeVisible();
  result.checks.authenticatedDashboard = true;
  for (const p of await allProducts()) if (labeledTest(p)) cleanupIds.add(p.id);
  if (!cleanupOnly) {
    result.stage = 'create-draft-through-admin'; report();
    const locations = await request('GET', root + '/locations');
    let location = locations.find(l => l.name === 'TEST ONLY - Local verification; do not fulfill');
    if (!location) location = await request('POST', root + '/locations', { name: 'TEST ONLY - Local verification; do not fulfill', address: null });
    await page.getByRole('link', { name: 'Add product', exact: true }).click();
    await page.getByLabel('Title', { exact: true }).fill(title);
    await page.getByLabel('URL slug', { exact: true }).fill(slug);
    await page.getByRole('textbox', { name: 'Product description' }).fill('TEST ONLY. Synthetic verification data. Not for sale. No actual clothing inventory is represented.');
    await page.getByLabel('Tags', { exact: true }).fill('TEST ONLY, LOCAL VERIFICATION');
    await page.getByLabel('Sizes', { exact: true }).fill('S, M');
    await page.getByLabel('Colors', { exact: true }).fill('Black, White');
    await page.getByRole('button', { name: 'Generate combinations', exact: true }).click();
    await expect(page.locator('.variant-card')).toHaveCount(4);
    const specs = [['S', 'Black', 1000, 2], ['S', 'White', 1100, 0], ['M', 'Black', 1200, 3], ['M', 'White', 1300, 1]];
    for (const [size, color, price, quantity] of specs) {
      const card = page.locator('.variant-card').filter({ has: page.getByRole('heading', { name: `${size} / ${color}`, exact: true }) });
      await card.getByLabel('Selling price (PKR)', { exact: true }).fill(String(price));
      await card.getByLabel('Compare-at price (PKR)', { exact: true }).fill('1500');
      await card.locator('summary').click();
      await card.getByLabel('SKU', { exact: true }).fill(`TEST-E2E-${run}-${size}-${color.toUpperCase()}`);
      await card.getByLabel('Stock location', { exact: true }).selectOption(location.id);
      await card.getByLabel(/Available$/).fill(String(quantity));
    }
    await saveButton('Save draft');
    const id = new URL(page.url()).pathname.split('/').pop();
    cleanupIds.add(id); result.productId = id; result.slug = slug; report();
    let product = await request('GET', root + '/products/' + id);
    ensure(product.data.status === 0 && product.data.variants.length === 4);
    for (const [size, color, price, quantity] of specs) {
      const v = product.data.variants.find(v => v.options.Size === size && v.options.Color === color);
      ensure(v && v.price === price && (v.stock.find(s => s.locationId === location.id)?.available ?? 0) === quantity);
    }
    result.checks.creationVariantGenerationAndStock = true;
    result.stage = 'draft-hidden-and-secure-image-upload'; report();
    ensure((await fetch(`${api}/api/v1/catalog/products/${slug}`)).status === 404);
    ensure((await fetch(`${store}/products/${slug}`)).status === 404);
    result.checks.draftHidden = true;
    const rejected = await context.request.post(`${admin}${root}/products/${id}/media`, {
      headers: { 'X-CSRF-TOKEN': csrf, 'If-Match': `"${product.version}"` },
      multipart: { file: { name: 'invalid-test.png', mimeType: 'image/png', buffer: Buffer.from('TEST ONLY: this is not image data') } }
    });
    ensure(rejected.status() === 400);
    await page.locator('input[type=file]').setInputFiles(fileURLToPath(new URL('../apps/storefront/public/images/material-study-1024.webp', import.meta.url)));
    await expect(page.getByText('Images processed and uploaded.', { exact: false })).toBeVisible();
    await page.getByLabel('Alt text', { exact: true }).fill('TEST ONLY - conceptual fabric placeholder; not product photography.');
    await saveButton('Save changes');
    await expect(page.locator('.media-tile img')).toBeVisible();
    await expect.poll(() => page.locator('.media-tile img').evaluate(img => img.naturalWidth)).toBeGreaterThan(0);
    result.checks.uploadAndInvalidBytesRejected = true;
    result.stage = 'publish-and-check-storefront'; report();
    await page.getByRole('button', { name: 'Publish', exact: true }).click();
    await expect(page.getByText('Product published.', { exact: false })).toBeVisible();
    const detail = await publicDetail();
    ensure(detail.media.length === 1 && detail.variants.length === 4);
    publicImages.set(id, detail.media.map(m => m.url));
    const image = await fetch(detail.media[0].url);
    ensure(image.ok() && image.headers.get('content-type')?.startsWith('image/webp'));
    const storefront = await context.newPage();
    storefront.on('pageerror', () => runtimeErrors.push('storefront'));
    await storefront.goto(`${store}/products/${slug}`);
    await expect(storefront.getByRole('heading', { name: title, exact: true })).toBeVisible();
    for (const [size, color, price, quantity] of specs) {
      const v = detail.variants.find(v => v.options.some(o => o.name === 'Size' && o.value === size) && v.options.some(o => o.name === 'Color' && o.value === color));
      ensure(v && v.price === price && v.compareAtPrice === 1500 && v.availableQuantity === quantity && v.available === (quantity > 0));
      await storefront.getByRole('button', { name: size, exact: true }).click();
      await storefront.getByRole('button', { name: color, exact: true }).click();
      await expect(storefront.locator('.price strong')).toHaveText(`PKR ${price.toLocaleString('en-US')}`);
      await expect(storefront.locator('.availability')).toContainText(quantity ? `${quantity} available` : 'Out of stock');
    }
    const productImage = storefront.getByRole('button', { name: 'View larger product image' }).locator('img');
    await expect(productImage).toBeVisible();
    await expect.poll(() => productImage.evaluate(img => img.naturalWidth)).toBeGreaterThan(0);
    result.checks.publishedPricesImagesOptionsAndStock = true;
    result.stage = 'edit-price-stock-and-refresh-storefront'; report();
    await page.getByLabel('Title', { exact: true }).fill(title + ' - Updated');
    const card = page.locator('.variant-card').filter({ has: page.getByRole('heading', { name: 'M / Black', exact: true }) });
    await card.getByLabel('Selling price (PKR)', { exact: true }).fill('1250');
    await card.locator('details').evaluate(element => element.open = true);
    await card.getByLabel(/Available$/).fill('4');
    await saveButton('Save changes');
    await storefront.reload();
    await expect(storefront.getByRole('heading', { name: title + ' - Updated', exact: true })).toBeVisible();
    await storefront.getByRole('button', { name: 'M', exact: true }).click();
    await storefront.getByRole('button', { name: 'Black', exact: true }).click();
    await expect(storefront.locator('.price strong')).toHaveText('PKR 1,250');
    await expect(storefront.locator('.availability')).toContainText('4 available');
    await storefront.setViewportSize({ width: 390, height: 844 });
    ensure(await storefront.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    await page.setViewportSize({ width: 390, height: 844 });
    ensure(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    ensure(runtimeErrors.length === 0);
    result.checks.editsRefreshPublicTitlePriceStock = true;
    result.checks.mobileLayoutAndNoRuntimeErrors = true;
  }
} catch (error) {
  failed = true;
  // Do not serialize browser errors, input values, identity, response bodies or headers.
  result.problem = /^HTTP \d+$/.test(error.message) ? error.message : 'Verification stopped at the recorded stage. No credentials or browser input were recorded.';
  result.failedStage = result.stage;
} finally {
  if (authenticated) {
    result.stage = 'archive-labeled-test-products'; result.status = 'running'; report();
    try {
      // Also catch a successful creation whose following UI assertion failed
      // before its returned ID could be recorded locally.
      for (const p of await allProducts()) if (labeledTest(p)) cleanupIds.add(p.id);
      // Re-read each row with concurrency checks; never modify unlabeled merchandise.
      for (const id of cleanupIds) {
        try {
        const product = await request('GET', root + '/products/' + id);
        ensure(labeledTest(product.data));
        if (!publicImages.has(id)) {
          const response = await fetch(`${api}/api/v1/catalog/products/${product.data.slug}`);
          if (response.ok()) publicImages.set(id, (await response.json()).media.map(m => m.url));
        }
        if (product.data.status !== 2) await request('POST', `${root}/products/${id}/archive`, {}, product.version);
        ensure((await request('GET', root + '/products/' + id)).data.status === 2);
        ensure((await fetch(`${api}/api/v1/catalog/products/${product.data.slug}`)).status === 404);
        ensure((await fetch(`${store}/products/${product.data.slug}`)).status === 404);
        for (const image of publicImages.get(id) ?? []) ensure((await fetch(image)).status === 404);
        result.archived.push({ id, slug: product.data.slug }); report();
        } catch {
          failed = true; result.cleanupProblem = 'A labeled TEST product could not be fully archived/verified. Re-run with --cleanup-only after signing in.';
        }
      }
      ensure((await allProducts()).filter(labeledTest).every(p => p.status === 'Archived'));
      result.checks.allLabeledTestProductsArchivedAndHidden = true;
    } catch {
      failed = true; result.cleanupProblem = 'Cleanup needs attention. Re-run with --cleanup-only after signing in; no account changes are required.';
    }
  }
  result.status = failed ? 'failed' : 'verified'; result.stage = 'complete'; report();
  console.log('Results: .local/admin-dashboard-verification.json. Stock history is preserved; no hard deletion was attempted.');
  // Closing this temporary browser discards its in-memory session without revoking
  // the owner's other signed-in browser sessions.
  await browser.close();
  if (failed) process.exitCode = 1;
}
