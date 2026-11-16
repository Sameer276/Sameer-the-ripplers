import {defineConfig} from '@playwright/test';
export default defineConfig({testDir:'tests/migration-browser',outputDir:'test-results/migration',workers:1,retries:0,timeout:180000,expect:{timeout:10000},use:{baseURL:'https://localhost:7443',channel:'msedge',trace:'off',screenshot:'off',video:'off',ignoreHTTPSErrors:false},reporter:'list'});
