import { defineConfig, devices } from '@playwright/test';
export default defineConfig({testDir:'./tests/shopping-browser',outputDir:'test-results/shopping',workers:1,retries:0,expect:{timeout:10000},reporter:[['list'],['html',{outputFolder:'playwright-report/shopping',open:'never'}]],
 use:{baseURL:'http://localhost:4300',ignoreHTTPSErrors:true,actionTimeout:15000,trace:'off',screenshot:'off',video:'off'},
 projects:[{name:'desktop',use:{...devices['Desktop Chrome'],channel:process.env['PW_BROWSER_CHANNEL']}},{name:'mobile',use:{...devices['Pixel 7'],channel:process.env['PW_BROWSER_CHANNEL']}}]});
