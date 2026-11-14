import { defineConfig, devices } from '@playwright/test';
export default defineConfig({
  testDir: './tests/catalog-browser', fullyParallel: true, workers: 4,
  outputDir: 'test-results/catalog',
  forbidOnly: !!process.env['CI'], retries: process.env['CI'] ? 1 : 0,
  reporter: [['list'], ['html', { outputFolder: 'playwright-report/catalog', open: 'never' }]],
  use: { baseURL: 'http://127.0.0.1:4300', trace: 'retain-on-failure', screenshot: 'only-on-failure' },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'], channel: process.env['PW_BROWSER_CHANNEL'] } },
    { name: 'mobile', use: { ...devices['Pixel 7'], defaultBrowserType: 'chromium', channel: process.env['PW_BROWSER_CHANNEL'] } }
  ]
});
