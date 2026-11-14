import { chromium } from '@playwright/test';
import { mkdir, writeFile } from 'node:fs/promises';

const origin = process.env.CATALOG_PREVIEW_URL ?? 'http://127.0.0.1:4200';
const output = process.env.CATALOG_PREVIEW_OUTPUT ?? '.local/phase4-preview';
await mkdir(output, { recursive: true });
const response = await fetch(`${origin}/api/v1/catalog/products?sort=price-asc`);
if (!response.ok) throw new Error(`Catalog returned ${response.status}. Start the API and SSR storefront first.`);
const first = (await response.json()).items[0];
const browser = await chromium.launch({ channel: process.env.PW_BROWSER_CHANNEL || undefined, headless: true });
const results = [];

async function capture(page, path) {
  await page.evaluate(async () => {
    for (let y = 0; y < document.documentElement.scrollHeight; y += 650) { scrollTo(0, y); await new Promise(resolve => setTimeout(resolve, 30)); }
    await Promise.all([...document.images].map(image => image.decode().catch(() => {})));
    scrollTo(0, 0);
  });
  await page.screenshot({ path, fullPage: true });
}
async function metrics(page) {
  await page.waitForTimeout(200);
  return page.evaluate(() => {
    const values = window.catalogMetrics;
    const grouped = new Map();
    for (const item of values.events) grouped.set(item.id, Math.max(grouped.get(item.id) ?? 0, item.duration));
    const durations = [...grouped.values()];
    let maximum = 0, session = 0, first = 0, previous = 0;
    for (const item of values.shifts) {
      if (item.time - previous > 1000 || item.time - first > 5000) { session = 0; first = item.time; }
      session += item.value; maximum = Math.max(maximum, session); previous = item.time;
    }
    return { observedInteractionsAtLeast16ms: durations.length, slowestObservedInteractionMs: durations.length ? Math.max(...durations) : '<16', cls: maximum };
  });
}
try {
  for (const width of [360, 390, 768, 1440]) {
    const mobile = width < 760;
    const page = await browser.newPage({ viewport: { width, height: mobile ? 844 : 1000 }, isMobile: mobile, hasTouch: mobile });
    const errors = [], initialReads = [];
    page.on('pageerror', error => errors.push(error.message));
    page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
    page.on('request', request => { if (request.url().includes('/api/v1/catalog/')) initialReads.push(request.url()); });
    await (await page.context().newCDPSession(page)).send('Emulation.setCPUThrottlingRate', { rate: 4 });
    await page.addInitScript(() => {
      window.catalogMetrics = { events: [], shifts: [] };
      new PerformanceObserver(list => { for (const item of list.getEntries()) if (item.interactionId) window.catalogMetrics.events.push({ id: item.interactionId, duration: item.duration }); }).observe({ type: 'event', buffered: true, durationThreshold: 16 });
      new PerformanceObserver(list => { for (const item of list.getEntries()) if (!item.hadRecentInput) window.catalogMetrics.shifts.push({ time: item.startTime, value: item.value }); }).observe({ type: 'layout-shift', buffered: true });
    });
    await page.goto(`${origin}/products?sort=price-asc`, { waitUntil: 'networkidle' });
    const hydrationReads = [...initialReads];
    await capture(page, `${output}/listing-${width}.png`);
    if (first) {
      const card = page.locator('rip-product-card').first(); await card.hover();
      await card.getByRole('button', { name: `Quick view ${first.title}`, exact: true }).click();
      await page.getByRole('dialog').getByRole('heading', { name: first.title, exact: true }).waitFor();
      await page.screenshot({ path: `${output}/quick-view-${width}.png` });
      await page.keyboard.press('Escape');
    }
    const listing = await metrics(page);
    let detail = null;
    if (first) {
      await page.goto(`${origin}/products/${first.slug}`, { waitUntil: 'networkidle' });
      await capture(page, `${output}/detail-${width}.png`);
      const choice = page.locator('rip-product-selection .choices button[aria-pressed="false"]').first();
      if (await choice.count()) { await choice.click(); await page.waitForLoadState('networkidle'); }
      await page.getByRole('button', { name: 'View larger product image', exact: true }).click();
      await page.getByRole('dialog', { name: 'Product image zoom' }).waitFor();
      await page.getByRole('button', { name: 'Zoom in', exact: true }).click();
      await page.screenshot({ path: `${output}/zoom-${width}.png` });
      await page.keyboard.press('Escape');
      const save = page.getByRole('button', { name: 'Save to wishlist', exact: true });
      if (await save.count()) await save.click();
      detail = await metrics(page);
    }
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > innerWidth);
    await page.goto(origin, { waitUntil: 'networkidle' });
    await capture(page, `${output}/home-${width}.png`);
    results.push({ width, errors: [...errors], overflow, initialCatalogReadsAfterSsr: hydrationReads, listing, detail });
    await page.close();
  }
} finally { await browser.close(); }
const report = { measuredAt: new Date().toISOString(), origin, browser: browser.version(), firstProductSlug: first?.slug ?? null,
  methodology: 'Native Event Timing and CLS session windows, 4x CPU throttling; quick view, variants, zoom and wishlist. Scripted lab sample, not field INP.', results };
await writeFile(`${output}/browser-checks.json`, JSON.stringify(report, null, 2));
console.log(JSON.stringify(report, null, 2));
if (results.some(result => result.errors.length || result.overflow || result.initialCatalogReadsAfterSsr.length)) process.exitCode = 1;
