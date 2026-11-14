import { defineConfig, devices } from '@playwright/test';
export default defineConfig({testDir:'./tests/admin-browser',outputDir:'test-results/admin',workers:1,retries:0,expect:{timeout:7000},reporter:[['list'],['html',{outputFolder:'playwright-report/admin',open:'never'}]],
 // Credentials and session cookies must never enter retained traces or screenshots.
 use:{baseURL:'https://localhost:7443/admin/',actionTimeout:15000,ignoreHTTPSErrors:true,trace:'off',screenshot:'off',video:'off'},
 projects:[{name:'desktop',use:{...devices['Desktop Chrome'],channel:process.env['PW_BROWSER_CHANNEL']}},{name:'mobile',use:{...devices['Pixel 7'],channel:process.env['PW_BROWSER_CHANNEL']}}]});
