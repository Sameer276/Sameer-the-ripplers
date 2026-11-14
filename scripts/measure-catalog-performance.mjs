import { spawn } from 'node:child_process';
import { existsSync } from 'node:fs';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import os from 'node:os';
import { resolve } from 'node:path';
import https from 'node:https';

const phase = process.env.PERFORMANCE_PHASE ?? '4';
const output = `.local/phase${phase}-preview`;
const metricsPath = `docs/verification/phase-${phase}-metrics.json`;
const cli = resolve('.local/performance-tools/node_modules/lighthouse/cli/index.js');
if (!existsSync(cli)) throw new Error('Install lighthouse@13.6.0 under .local/performance-tools first; see docs/phase-4-results.md.');
const environment = { ...process.env };
if (!environment.CHROME_PATH && process.platform === 'win32') environment.CHROME_PATH = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const allTargets = [
  ['home', `${process.env.STOREFRONT_URL ?? 'http://127.0.0.1:4200'}/`],
  ['listing', `${process.env.CATALOG_PREVIEW_URL ?? 'http://127.0.0.1:4300'}/products?sort=price-asc`],
  ['product', `${process.env.CATALOG_PREVIEW_URL ?? 'http://127.0.0.1:4300'}/products/${process.env.CATALOG_PRODUCT_SLUG ?? 'test-cotton-study'}`]
];
const selected = process.argv.find(argument => argument.startsWith('--page='))?.slice(7);
const targets = selected ? allTargets.filter(([name]) => name === selected) : allTargets;
if (!targets.length) throw new Error('Use --page=home, --page=listing or --page=product.');
const pick = report => ({ measuredAt: report.fetchTime, performance: report.categories.performance.score * 100, accessibility: report.categories.accessibility.score * 100,
  bestPractices: report.categories['best-practices'].score * 100, lcpMs: report.audits['largest-contentful-paint'].numericValue,
  cls: report.audits['cumulative-layout-shift'].numericValue, tbtMs: report.audits['total-blocking-time'].numericValue, fcpMs: report.audits['first-contentful-paint'].numericValue });
await mkdir(output, { recursive: true });
const pages = []; let sample;
for (const [name, url] of targets) {
  // Warm server-side EF/query compilation, while each audit still has a fresh
  // browser/cold cache. No builds or tests should run during these measurements.
  if(url.startsWith('https://')&&['localhost','127.0.0.1'].includes(new URL(url).hostname)&&process.env.NODE_EXTRA_CA_CERTS){
    const ca=await readFile(process.env.NODE_EXTRA_CA_CERTS);await new Promise((done,reject)=>{const request=https.get(url,{ca,rejectUnauthorized:true},response=>{response.resume();response.on('end',()=>response.statusCode>=200&&response.statusCode<300?done():reject(new Error(`${url} returned ${response.statusCode}.`)));});request.setTimeout(10000,()=>request.destroy(new Error('HTTPS warmup timed out.')));request.on('error',reject);});
  }else{const response = await fetch(url); if (!response.ok) throw new Error(`${url} returned ${response.status}.`); await response.arrayBuffer();}
  const mobile = []; let desktop;
  for (const mode of ['mobile-1', 'mobile-2', 'mobile-3', 'desktop']) {
    const path = `${output}/lighthouse-${name}-${mode}.json`;
    const args = [cli, url, '--chrome-flags=--headless=new --disable-backgrounding-occluded-windows --disable-renderer-backgrounding', '--only-categories=performance,accessibility,best-practices', '--output=json', `--output-path=${path}`, '--quiet'];
    if (mode === 'desktop') args.push('--preset=desktop');
    await new Promise((resolveRun, reject) => { const child = spawn(process.execPath, args, { env: environment, stdio: ['ignore', 'ignore', 'pipe'] }); let error = ''; child.stderr.on('data', data => { error += data; }); child.on('error', reject); child.on('exit', code => code === 0 ? resolveRun() : reject(new Error(error.slice(0, 1500) || `Lighthouse exited ${code}`))); });
    const report = JSON.parse(await readFile(path, 'utf8')); sample ??= report;
    if (report.runtimeError) throw new Error(report.runtimeError.message);
    const result = pick(report); if (mode === 'desktop') desktop = result; else mobile.push(result);
    console.log(JSON.stringify({ page: name, mode, ...result }));
  }
  const median = key => mobile.map(item => item[key]).sort((a, b) => a - b)[1];
  pages.push({ name, url, mobile, mobileMedian: Object.fromEntries(['performance','accessibility','bestPractices','lcpMs','cls','tbtMs','fcpMs'].map(key => [key, median(key)])), desktop });
}
const report = { measuredAt: new Date().toISOString(), tool: `Lighthouse ${sample.lighthouseVersion}`, platform: os.platform(), cpu: os.cpus()[0].model, node: process.version,
  browser: sample.environment.hostUserAgent, methodology: 'Three fresh-browser cold-cache mobile trials per page, warm SSR/API processes, default simulated mobile network/CPU. Desktop preset once per page. Populated pages use explicitly isolated test records and conceptual image fixtures, not real inventory. No field INP claim.',
  mobileSettings: { throttlingMethod: sample.configSettings.throttlingMethod, throttling: sample.configSettings.throttling, screenEmulation: sample.configSettings.screenEmulation }, pages, rawReports: output };
if (selected) {
  try { const previous = JSON.parse(await readFile(metricsPath, 'utf8')); report.pages = allTargets.map(([name]) => pages.find(page => page.name === name) ?? previous.pages.find(page => page.name === name)).filter(Boolean); }
  catch { /* A first single-page measurement has no prior pages to merge. */ }
}
try { report.browserChecks = JSON.parse(await readFile(`${output}/browser-checks.json`, 'utf8')); } catch { /* Run the separate visual/interaction check to add this evidence. */ }
await mkdir('docs/verification', { recursive: true });
await writeFile(metricsPath, JSON.stringify(report, null, 2) + '\n');
console.log(`Saved ${metricsPath}`);
