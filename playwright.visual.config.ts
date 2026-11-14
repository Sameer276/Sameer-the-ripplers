import {defineConfig} from '@playwright/test';
export default defineConfig({testDir:'tests/visual-browser',outputDir:'test-results/visual',workers:1,retries:0,timeout:240000,expect:{timeout:10000},reporter:[['list']],
 use:{baseURL:'https://localhost:7443',actionTimeout:15000,ignoreHTTPSErrors:process.env['CI']==='true',trace:'off',screenshot:'off',video:'off',channel:process.env['PW_BROWSER_CHANNEL']||(process.platform==='win32'?'msedge':undefined)},
 projects:[{name:'desktop',use:{viewport:{width:1440,height:1000}}},{name:'tablet',use:{viewport:{width:768,height:1024},hasTouch:true}},{name:'mobile',use:{viewport:{width:390,height:844},hasTouch:true,isMobile:true}},{name:'narrow',use:{viewport:{width:320,height:740},hasTouch:true,isMobile:true}}]});
