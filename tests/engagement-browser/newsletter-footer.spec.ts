import {test,expect} from '@playwright/test';
import {randomUUID} from 'node:crypto';
import {mkdirSync} from 'node:fs';

// The runner owns a disposable PostgreSQL database and Local notification adapter.
test('homepage signup uses real consent and confirmation API without subscribing silently',async({page,context},info)=>{
 test.setTimeout(90000);
 await page.goto('/admin/login');await page.getByLabel('Email',{exact:true}).fill(process.env['RIPPLERS_TEST_EMAIL']!);await page.getByLabel('Password',{exact:true}).fill(process.env['RIPPLERS_TEST_PASSWORD']!);await page.getByRole('button',{name:'Sign in securely'}).click();await expect(page.getByRole('heading',{name:'Products',exact:true})).toBeVisible();
 const csrf=(await(await context.request.get('/api/v1/auth/admin/csrf')).json()).token;
 async function publish(kind:string,slug:string,newsletterEnabled=false){
  const list=await(await context.request.get(`/api/v1/admin/content/?kind=${kind}&q=${slug}`)).json();const found=list.items.find((d:{slug:string})=>d.slug===slug);const id=found?.id||randomUUID();let version=0;if(found)version=(await(await context.request.get('/api/v1/admin/content/'+id)).json()).version;
  const saved=await context.request.put('/api/v1/admin/content/'+id,{headers:{'X-CSRF-TOKEN':csrf,'If-Match':`"${version}"`},data:{kind:kind==='Site'?2:0,slug,content:{title:'TEST ONLY newsletter configuration',body:'TEST ONLY isolated policy text; not real business terms.',newsletterEnabled}}});expect(saved.ok(),await saved.text()).toBe(true);version=(await saved.json()).version;
  const published=await context.request.post(`/api/v1/admin/content/${id}/publish`,{headers:{'X-CSRF-TOKEN':csrf,'If-Match':`"${version}"`},data:{approved:true}});expect(published.ok(),await published.text()).toBe(true);
 }
 await publish('Site','main',false);await page.goto('/');await expect(page.locator('#newsletter input[type=email]')).toHaveCount(0);
 await publish('Page','privacy-policy');await publish('Site','main',true);
 await page.goto('/',{waitUntil:'networkidle'});const signup=page.locator('#newsletter rip-newsletter-signup');await signup.scrollIntoViewIfNeeded();const button=signup.getByRole('button',{name:'Subscribe',exact:true});
 await expect(button).toBeDisabled();await signup.getByLabel('Email address',{exact:true}).fill('invalid');await signup.getByRole('checkbox').check();await expect(button).toBeDisabled();
 const email=`test-only-footer-${info.project.name}-${randomUUID()}@example.invalid`;await signup.getByLabel('Email address',{exact:true}).fill(email);await signup.getByRole('checkbox').uncheck();await expect(button).toBeDisabled();await signup.getByRole('checkbox').check();
 mkdirSync('docs/footer-polish/fixture',{recursive:true});await page.locator('#newsletter').screenshot({path:`docs/footer-polish/fixture/newsletter-enabled-${info.project.name}.png`});
 const response=page.waitForResponse(r=>r.url().endsWith('/newsletter/subscribe')&&r.request().method()==='POST');await button.click();const result=await response;expect(result.status()).toBe(202);expect(result.request().postDataJSON()).toEqual({email,consent:true});expect(result.request().headers()['x-csrf-token']).toBeTruthy();await expect(signup.getByRole('status')).toBeVisible();await expect(signup.getByLabel('Email address',{exact:true})).toHaveValue('');await expect(signup.getByRole('checkbox')).not.toBeChecked();
 const subscribers=await(await context.request.get('/api/v1/admin/marketing/newsletter/',{params:{q:email}})).json();expect(subscribers.totalItems).toBe(1);expect(subscribers.items[0].status).toBe('Pending');
 expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 // Explicit transport failure checks feedback; no second subscription is created.
 await page.route('**/api/v1/customer/newsletter/subscribe',route=>route.fulfill({status:503,json:{title:'TEST ONLY newsletter service unavailable.'}}));await signup.getByLabel('Email address',{exact:true}).fill(email);await signup.getByRole('checkbox').check();await button.click();await expect(signup.getByRole('alert')).toHaveText('TEST ONLY newsletter service unavailable.');await expect(signup.getByRole('status')).toHaveCount(0);
 await page.unroute('**/api/v1/customer/newsletter/subscribe');await page.goto('/newsletter');await expect(page.locator('rip-newsletter-signup input[type=email]')).toBeVisible();
 await publish('Site','main',false);
});
