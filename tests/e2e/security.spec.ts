import {test,expect} from '@playwright/test';
const origin=process.env['RIPPLERS_FOUNDATION_STORE_ORIGIN']??'http://127.0.0.1:4200';
test('SSR CSP has a fresh nonce and blocks unapproved inline scripts',async({page,request})=>{
 const first=await request.get(origin+'/');const second=await request.get(origin+'/');
 const policy=first.headers()['content-security-policy'];const nonce=/script-src[^;]*'nonce-([^']+)'/.exec(policy)?.[1];
 expect(nonce).toBeTruthy();expect(second.headers()['content-security-policy']).not.toBe(policy);expect(policy.split(';').find(p=>p.includes('script-src'))).not.toContain('unsafe-inline');expect(first.headers()['cache-control']).toContain('no-store');
 const html=await first.text();expect(html).toContain('ngcspnonce="'+nonce+'"');expect(html).not.toContain('__RIPPLERS_CSP_NONCE__');
 await page.goto(origin+'/');await expect(page.locator('h1')).toBeVisible();
 await page.evaluate(()=>{const script=document.createElement('script');script.textContent='window.ripplersUnapprovedInline=true';document.body.appendChild(script);});
 expect(await page.evaluate(()=>(window as unknown as{ripplersUnapprovedInline?:boolean}).ripplersUnapprovedInline)).toBeUndefined();
});
