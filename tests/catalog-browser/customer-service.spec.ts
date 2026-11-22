import {test,expect} from '@playwright/test';
import {readFileSync,mkdirSync} from 'node:fs';

test('Customer service hides unavailable links and published text has safe headings and lists',async({page},info)=>{
 const errors:string[]=[];page.on('pageerror',error=>errors.push(error.message));
 await page.route('**/api/v1/content/pages/about-us',route=>route.fulfill({json:{id:'test-only-content',slug:'about-us',publishedAt:'2026-11-22T00:00:00Z',image:null,canonical:'http://127.0.0.1:4300/pages/about-us',content:{title:'TEST ONLY About The Ripplers',body:'TEST ONLY approved presentation fixture.\n\n## Our approach\n\n- First original condition\n\n- Second original condition\n\n[Shipping information](/pages/shipping-policy)\n\n<script>window.policyInjected=true</script>\n\n[Unsafe link](javascript:alert(1))\n\n## ',seoTitle:null,seoDescription:null}}}));
 await page.goto('/',{waitUntil:'networkidle'});const footer=page.locator('#footer');await footer.scrollIntoViewIfNeeded();
 const service=footer.locator('details').filter({has:page.locator('summary',{hasText:'Customer service'})});
 const published=await page.evaluate(async()=>(await(await fetch('/api/v1/content/site')).json()).pages as string[]);for(const[label,href]of [['Privacy Policy','/pages/privacy-policy'],['Terms and Conditions','/pages/terms-and-conditions'],['About The Ripplers','/pages/about-us'],['Shipping information','/pages/shipping-policy'],['Returns & exchanges','/pages/returns-exchanges']]){const link=service.getByRole('link',{name:label,exact:true});if(published.includes(href.split('/').at(-1)!))await expect(link).toHaveAttribute('href',href);else await expect(link).toHaveCount(0);}await expect(footer).not.toContainText('Awaiting approval');await expect(footer).not.toContainText('Customer support contact details await publication.');
 await expect(footer).toHaveCSS('background-color','rgb(17, 17, 17)');const navigation:string[]=[];page.on('request',r=>{if(r.isNavigationRequest()&&r.frame()===page.mainFrame())navigation.push(r.url());});
 await page.evaluate(()=>{history.pushState({},'','/pages/about-us');dispatchEvent(new PopStateEvent('popstate'));});await expect(page).toHaveURL(/\/pages\/about-us$/);await expect(page.getByRole('heading',{level:1,name:'TEST ONLY About The Ripplers'})).toBeVisible();
 const body=page.locator('rip-content-body');await expect(body.getByRole('heading',{name:'Our approach',exact:true})).toBeVisible();await expect(body.getByRole('listitem')).toHaveCount(2);await expect(body.getByRole('link',{name:'Shipping information',exact:true})).toHaveAttribute('href','/pages/shipping-policy');await expect(body.locator('script')).toHaveCount(0);await expect(body.locator('a[href^="javascript:"]')).toHaveCount(0);expect(await page.evaluate(()=>(window as unknown as {policyInjected?:boolean}).policyInjected)).toBeUndefined();expect(navigation).toEqual([]);
 for(const width of [1440,768,375]){await page.setViewportSize({width,height:1000});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);}
 await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector<HTMLScriptElement>('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},readFileSync('node_modules/axe-core/axe.min.js','utf8'));
 const violations=await page.evaluate(async()=>{const axe=(window as unknown as {axe:{run:(element:unknown,options:unknown)=>Promise<{violations:unknown[]}>}}).axe;return(await axe.run(document.querySelector('.content-page'),{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}})).violations;});expect(violations).toEqual([]);
 await page.setViewportSize({width:info.project.name==='desktop'?1440:375,height:1000});mkdirSync('docs/customer-service-migration/screenshots',{recursive:true});await page.locator('.content-page').screenshot({path:`docs/customer-service-migration/screenshots/formatted-page-${info.project.name}.png`});expect(errors).toEqual([]);
});

test('Unpublished policy routes remain honest approval states',async({page})=>{
 await page.goto('/',{waitUntil:'networkidle'});const footer=page.locator('#footer');await footer.scrollIntoViewIfNeeded();await expect(footer.getByRole('link',{name:'Terms and Conditions',exact:true})).toHaveCount(0);await page.goto('/pages/terms-and-conditions');await expect(page.getByRole('heading',{name:'Content awaiting publication',exact:true})).toBeVisible();await expect(page.locator('meta[name=robots]')).toHaveAttribute('content','noindex,follow');await expect(page.getByText('This page has no approved published content yet. No policy is being presented as final.',{exact:true})).toBeVisible();
});

test('Information pages preserve safe contact actions across responsive widths',async({page})=>{
 const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));
 await page.route('**/api/v1/content/pages/*',route=>{const slug=new URL(route.request().url()).pathname.split('/').at(-1)!;return route.fulfill({json:{id:'test-information-'+slug,slug,image:null,publishedAt:'2026-11-22T00:00:00Z',content:{title:slug==='contact'?'Contact Us':'TEST ONLY Information',body:slug==='contact'?'TEST ONLY contact details\nEmail: [support@example.invalid](mailto:support@example.invalid)\nWhatsApp: [TEST contact](https://wa.me/920000000000)':'TEST ONLY original content.\n\n## Information\n\n- Preserved first condition\n- Preserved second condition',seoTitle:null,seoDescription:null}}});});
 await page.goto('/',{waitUntil:'networkidle'});
 await page.evaluate(()=>{history.pushState({},'','/pages/about-us');dispatchEvent(new PopStateEvent('popstate'));});
 await expect(page.getByRole('heading',{name:'TEST ONLY Information',exact:true})).toBeVisible();
 const nav=page.getByRole('navigation',{name:'Store information'});
 await expect(nav).toBeVisible();
 await expect(nav.getByRole('link',{name:'Terms & conditions',exact:true})).toHaveCount(0);
 await page.evaluate(()=>{history.pushState({},'','/pages/contact');dispatchEvent(new PopStateEvent('popstate'));});
 await expect(page.getByRole('heading',{level:1,name:'Contact Us'})).toBeVisible();
 await expect(page.locator('.body a[href="mailto:support@example.invalid"]')).toBeVisible();
 await expect(page.locator('.body a[href^="https://wa.me/"]')).toHaveAttribute('rel','noopener noreferrer');
 for(const width of [1440,768,390,320]){await page.setViewportSize({width,height:1000});expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);await expect(page.locator('.body')).toBeVisible();}
 await page.evaluate(source=>{const script=document.createElement('script');script.nonce=document.querySelector<HTMLScriptElement>('script[nonce]')?.nonce||'';script.textContent=source;document.head.append(script);},readFileSync('node_modules/axe-core/axe.min.js','utf8'));
 const violations=await page.evaluate(async()=>{const axe=(window as unknown as {axe:{run:(element:unknown,options:unknown)=>Promise<{violations:unknown[]}>}}).axe;return(await axe.run(document.querySelector('.content-page'),{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa']}})).violations;});expect(violations).toEqual([]);expect(errors).toEqual([]);
});
