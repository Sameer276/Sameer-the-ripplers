import { spawn } from 'node:child_process';
import { existsSync, rmSync } from 'node:fs';
import { resolve } from 'node:path';

// Test data lives only in a guarded ripplers_test_<uuid> PostgreSQL database.
const preview = process.argv.includes('--preview');
const largeCatalog=process.argv.includes('--large-catalog');
const foundation = process.argv.includes('--foundation');
const stopFile = resolve('.local/catalog-preview.stop');
if (preview) rmSync(stopFile, { force: true });
const dotnet = process.platform === 'win32' && existsSync('.tools/dotnet/dotnet.exe') ? resolve('.tools/dotnet/dotnet.exe') : 'dotnet';
const environment = { ...process.env, ...(largeCatalog?{RIPPLERS_LARGE_CATALOG_BROWSER:"1"}:{}), STOREFRONT_IMAGE_ORIGINS: 'http://127.0.0.1:5085', DOTNET_CLI_HOME: resolve('.tools/dotnet-home'), NUGET_PACKAGES: resolve('.tools/nuget'), DOTNET_CLI_TELEMETRY_OPTOUT: '1', ...(foundation ? {RIPPLERS_EMPTY_BROWSER:'1',RIPPLERS_FOUNDATION_STORE_ORIGIN:'http://127.0.0.1:4300'} : {}) };
let finishPreview, runner;
const previewDone = new Promise(resolve => { finishPreview = resolve; });
const interrupt = () => { runner?.kill(); finishPreview(); };
process.on('SIGINT', interrupt); process.on('SIGTERM', interrupt);
if (preview) process.stdin.on('data', data => { if (String(data).trim() === 'stop') finishPreview(); });
const exitOf = child => new Promise(resolve => child.once('exit', (code, signal) => resolve({ code, signal })));
const spawnNode = (file, args, env) => spawn(process.execPath, [file, ...args], { env, stdio: ['ignore', 'pipe', 'pipe'] });
async function waitFor(url, child) {
  const deadline = Date.now() + 60000;
  while (Date.now() < deadline) {
    if (child.exitCode !== null) throw new Error(`Preview process exited before ${url} became ready.`);
    try { const response = await fetch(url, { signal: AbortSignal.timeout(1500) }); if (response.ok) return; } catch { /* Wait for owned local process. */ }
    await new Promise(resolve => setTimeout(resolve, 200));
  }
  throw new Error(`Timed out waiting for ${url}.`);
}
for (const port of [5085, 4300]) {
  try { await fetch(`http://127.0.0.1:${port}/`, { signal: AbortSignal.timeout(400) }); throw new Error(`Port ${port} is already in use. Stop the earlier fixture preview first.`); }
  catch (error) { if (error.message.startsWith('Port ')) throw error; }
}
let api, server;
try {
  if (!existsSync('dist/storefront/server/server.mjs')) throw new Error('Build the production storefront first.');
  api = spawn(dotnet, ['tests/CatalogBrowserHost/bin/Release/net10.0/CatalogBrowserHost.dll'], { env: environment, stdio: ['pipe', 'pipe', 'pipe'] });
  api.stderr.on('data', data => process.stderr.write(data));
  await new Promise((resolve, reject) => {
    const deadline = setTimeout(() => reject(new Error('Disposable catalog API did not start.')), 60000);
    api.stdout.on('data', data => { const text = String(data); if (text.includes('DISPOSABLE_CATALOG_READY')) { clearTimeout(deadline); resolve(); } });
    api.once('exit', code => { clearTimeout(deadline); reject(new Error(`Disposable catalog API exited (${code}).`)); });
  });
  server = spawnNode('dist/storefront/server/server.mjs', [], { ...environment, PORT: '4300', API_ORIGIN: 'http://127.0.0.1:5085', SITE_ORIGIN: 'http://localhost:4300' });
  server.stderr.on('data', data => process.stderr.write(data));
  await waitFor('http://127.0.0.1:4300/products', server);
  console.log(foundation ? 'Disposable empty storefront: http://localhost:4300/' : 'Disposable TEST catalog: http://localhost:4300/products');
  if (!foundation) console.log('TEST product: http://localhost:4300/products/test-cotton-study');
  if (preview) {
    console.log('This is isolated test inventory, not the development store. Type stop or press Ctrl+C to clean up.');
    console.log('From another terminal: Set-Content -LiteralPath .local/catalog-preview.stop -Value stop');
    const watcher = setInterval(() => { if (existsSync(stopFile)) finishPreview(); }, 250);
    await previewDone;
    clearInterval(watcher); rmSync(stopFile, { force: true });
  } else {
    runner = spawnNode('node_modules/@playwright/test/cli.js', ['test', foundation ? '--config=playwright.config.ts' : '--config=playwright.catalog.config.ts', ...process.argv.slice(2).filter(arg=>!['--foundation','--large-catalog'].includes(arg))], environment);
    runner.stdout.pipe(process.stdout); runner.stderr.pipe(process.stderr);
    const result = await exitOf(runner); process.exitCode = result.code ?? 1;
  }
} finally {
  if (server && server.exitCode === null) { const ended = exitOf(server); server.kill(); await ended; }
  if (api && api.exitCode === null) {
    const ended = exitOf(api); api.stdin.end('stop\n');
    const timeout = setTimeout(() => api.kill(), 10000); const result = await ended; clearTimeout(timeout);
    if (result.code === 0) console.log('Disposable catalog host stopped; its guarded test database was cleaned up.');
    else { console.error('Fixture host did not exit cleanly; database cleanup needs verification.'); process.exitCode = 1; }
  }
}
