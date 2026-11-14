import { defineConfig, devices } from '@playwright/test';
export default defineConfig({
  testDir: './tests/e2e',
  outputDir: 'test-results/foundation',
  fullyParallel: true,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 1 : 0,
  reporter: [['list'], ['html', { outputFolder: 'playwright-report/foundation', open: 'never' }]],
  use: { ignoreHTTPSErrors:true, trace: 'retain-on-failure', screenshot: 'only-on-failure' },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'], channel: process.env['PW_BROWSER_CHANNEL'] } },
    { name: 'mobile', use: { ...devices['Pixel 7'], defaultBrowserType: 'chromium', channel: process.env['PW_BROWSER_CHANNEL'] } }
  ],
  webServer: [
    ...(process.env['CI'] ? [{ command: 'dotnet run --project services/api -c Release --no-build --no-launch-profile -- --urls "http://127.0.0.1:5080;https://localhost:7080"', url: 'http://127.0.0.1:5080/health/live', timeout: 120000 }] : []),
    ...(!process.env['RIPPLERS_FOUNDATION_STORE_ORIGIN'] ? [{ command: 'npm run start:storefront', url: 'http://127.0.0.1:4200', reuseExistingServer: !process.env['CI'], timeout: 120000 }] : []),
    { command: 'npm run start:admin', url: 'http://127.0.0.1:4201', ignoreHTTPSErrors:true, reuseExistingServer: !process.env['CI'], timeout: 120000 }
  ]
});
