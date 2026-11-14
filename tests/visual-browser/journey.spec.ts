import {test,expect,Page} from '@playwright/test';
import {mkdir,readFile,writeFile} from 'node:fs/promises';
import {resolve} from 'node:path';
const stage=process.env['VISUAL_QA_STAGE']||'after';
test('visual review of authenticated administration and isolated COD journey',async({page,context},info)=>{
 const output=process.env['VISUAL_QA_OUTPUT']||`docs/visual-qa/${stage}`;await mkdir(output,{recursive:true});const checks:any[]=[],errors:string[]=[];
 page.on('pageerror',e=>errors.push(e.message));page.on('console',m=>{if(m.type()==='error')errors.push(m.text());});
 const axe=await readFile('node_modules/axe-core/axe.min.js','utf8');
 async function capture(name:string){
  await page.waitForLoadState('networkidle');await page.evaluate(async()=>{for(let y=0;y<document.documentElement.scrollHeight;y+=700){scrollTo(0,y);await new Promise(r=>setTimeout(r,15));}await Promise.all([...document.images].map(i=>i.decode().catch(()=>{})));scrollTo(0,0);});
  await page.screenshot({path:`${output}/${name}-${info.project.name}.png`,fullPage:true});
  await page.screenshot({path:`${output}/${name}-${info.project.name}-viewport.png`});
  await page.evaluate(axe);const result=await page.evaluate(async()=>await(window as any).axe.run(document,{runOnly:{type:'tag',values:['wcag2a','wcag2aa','wcag21aa','best-practice']}}));
  const layout=await page.evaluate(()=>({overflow:document.documentElement.scrollWidth>innerWidth,brokenImages:[...document.images].filter(i=>i.getClientRects().length&&i.complete&&!i.naturalWidth).map(i=>i.alt),smallControls:[...document.querySelectorAll<HTMLElement>('button,a,input,select')].filter(e=>{const r=e.getBoundingClientRect();return r.width>0&&r.height>0&&(r.width<24||r.height<24);}).map(e=>({text:(e.getAttribute('aria-label')||e.textContent||'').trim().slice(0,70),width:Math.round(e.getBoundingClientRect().width),height:Math.round(e.getBoundingClientRect().height)}))}));
  checks.push({name,width:info.project.use.viewport?.width,...layout,violations:result.violations.map((v:any)=>({id:v.id,impact:v.impact,description:v.description,nodes:v.nodes.map((n:any)=>({target:n.target,summary:n.failureSummary}))})),incomplete:result.incomplete.map((v:any)=>({id:v.id,nodes:v.nodes.length}))});
 }
 try{
 await page.goto('/admin/login');await page.getByLabel('Email',{exact:true}).fill(process.env['RIPPLERS_TEST_EMAIL']!);await page.getByLabel('Password',{exact:true}).fill(process.env['RIPPLERS_TEST_PASSWORD']!);await page.getByRole('button',{name:'Sign in securely'}).click();await expect(page.getByRole('heading',{name:'Products',exact:true})).toBeVisible();
 const product=await page.evaluate(async()=>await(await fetch('/api/v1/catalog/products/test-checkout-shirt')).json());
 await page.goto('/admin/products/'+product.id);await expect(page.getByRole('heading',{name:'Edit product',exact:true})).toBeVisible();
 if(!product.media.length){await page.locator('input[type=file]').setInputFiles(resolve('apps/storefront/public/images/material-study-1024.webp'));await expect(page.getByText('Images processed and uploaded.',{exact:false})).toBeVisible();await page.getByLabel('Alt text',{exact:true}).fill('TEST ONLY original textile study, not product photography');await page.getByRole('button',{name:'Save changes',exact:true}).click();await expect(page.getByText('Product saved.',{exact:true})).toBeVisible();}
 await capture('admin-product-edit');
 await page.goto('/admin/');await capture('admin-dashboard');
 await page.goto('/admin/products/new');await expect(page.getByRole('heading',{name:'Add product',exact:true})).toBeVisible();await capture('admin-product-editor');
 // Empty submission must be rejected without writing a product.
 await page.getByRole('button',{name:'Save draft',exact:true}).click();await expect(page).toHaveURL(/\/products\/new$/);
 for(const [name,path]of[['admin-products','products'],['admin-inventory','inventory'],['admin-orders-empty','orders'],['admin-shipping','shipping'],['admin-cod','cod'],['admin-customers','customers'],['admin-discounts','discounts'],['admin-cms','content/pages'],['admin-banners','content/banners'],['admin-navigation','content/site'],['admin-business','settings/business'],['admin-newsletter','newsletter'],['admin-notifications','notifications']]){await page.goto('/admin/'+path);await capture(name);}
 // Navigation remains reachable without moving the main document on narrow screens.
 if((info.project.use.viewport?.width||1440)<600){const toggle=page.getByRole('button',{name:'Toggle navigation',exact:true});await toggle.click();await capture('admin-navigation-open');if(stage==='after'){const dialog=page.getByRole('dialog',{name:'Administration menu'});await expect(dialog).toBeInViewport();for(let i=0;i<20;i++){await page.keyboard.press('Tab');expect(await dialog.evaluate(e=>e.contains(document.activeElement))).toBeTruthy();}await page.keyboard.press('Escape');await expect(toggle).toBeFocused();await toggle.click();}await page.getByRole('navigation',{name:'Administration'}).getByRole('link',{name:'Products',exact:true}).click();await expect(page.getByRole('heading',{name:'Products',exact:true})).toBeVisible();}
 await page.goto('/');await capture('home');
 await page.getByRole('button',{name:'Search products',exact:true}).filter({visible:true}).first().click();await page.getByRole('dialog').getByLabel('Search products',{exact:true}).fill('TEST ONLY');await page.getByRole('button',{name:'Submit product search'}).click();await expect(page).toHaveURL(/\/search\?q=/);await capture('search');
 await page.goto('/products');await capture('product-listing');
 if((info.project.use.viewport?.width||1440)<=760){await page.getByRole('button',{name:/Filters/}).click();await capture('filters-open');}
 await page.goto('/products/test-checkout-shirt');await expect(page.getByRole('heading',{name:'TEST ONLY Checkout T-Shirt',exact:true})).toBeVisible();await capture('product-details');
 await page.getByRole('button',{name:'M',exact:true}).click();await expect(page.getByText('Out of stock for this selection.',{exact:true})).toBeVisible();await expect(page.getByRole('button',{name:'Add to bag',exact:true})).toBeDisabled();
 await page.getByRole('button',{name:'S',exact:true}).click();await expect(page.getByRole('button',{name:'Add to bag',exact:true})).toBeEnabled();
 await page.getByRole('button',{name:'Add to bag',exact:true}).click();await expect(page.getByRole('dialog')).toBeVisible();await capture('cart-drawer');await page.keyboard.press('Escape');
 await page.goto('/cart');await capture('cart');
 const quantity=page.getByRole('spinbutton',{name:/Quantity for/});await quantity.fill('2');await quantity.blur();await expect(page.locator('.line-total')).toHaveText('PKR 2,000');await quantity.fill('1');await quantity.blur();await expect(page.locator('.line-total')).toHaveText('PKR 1,000');
 await page.goto('/checkout');await expect(page.getByLabel('Full name *',{exact:true})).toBeVisible();await capture('checkout');
 await page.getByRole('button',{name:'Calculate delivery & review',exact:true}).click();await expect(page.getByRole('button',{name:'Place Cash on Delivery order',exact:true})).toHaveCount(0);
 if(stage==='after'){await expect(page.getByLabel('Full name *',{exact:true})).toBeFocused();await expect(page.getByLabel('Pakistani mobile number *',{exact:true})).toHaveAttribute('aria-describedby','checkout-phone-error');await capture('checkout-validation');}
 await page.getByLabel('Full name *',{exact:true}).fill('TEST ONLY Visual Customer');await page.getByLabel('Pakistani mobile number *',{exact:true}).fill('0300000000'+['desktop','tablet','mobile','narrow'].indexOf(info.project.name));await page.getByLabel('Province',{exact:true}).selectOption({label:'TEST ONLY Province'});await page.getByLabel('City',{exact:true}).selectOption({label:'TEST ONLY City'});await page.getByLabel('Area / locality *',{exact:true}).fill('TEST ONLY Locality');await page.getByLabel('Complete delivery address *',{exact:true}).fill('TEST ONLY Address. Do not fulfill or deliver.');
 await page.getByRole('button',{name:'Calculate delivery & review',exact:true}).click();await expect(page.getByRole('button',{name:'Place Cash on Delivery order',exact:true})).toBeVisible();await expect(page.getByText('PKR 1,300',{exact:true})).toBeVisible();await capture('checkout-review');
 if(stage==='after'&&(info.project.use.viewport?.width||1440)<=760){const summary=await page.getByRole('complementary',{name:'Order summary'}).boundingBox();const place=await page.getByRole('button',{name:'Place Cash on Delivery order',exact:true}).boundingBox();expect(summary!.y+summary!.height).toBeLessThan(place!.y);}
 await page.getByRole('button',{name:'Place Cash on Delivery order',exact:true}).click();await expect(page.getByRole('heading',{name:'Your order has been received',exact:true})).toBeVisible();await capture('order-confirmation');
 await page.goto('/admin/orders');await capture('admin-orders');
 for(const path of ['account/login','account/register','account/forgot','track','newsletter','categories','collections']){await page.goto('/'+path);await capture(path.replaceAll('/','-'));}
 }finally{await writeFile(`${output}/checks-${info.project.name}.json`,JSON.stringify({stage,project:info.project.name,checks,errors},null,2));}
 expect(errors).toEqual([]);expect(checks.filter(c=>c.overflow||c.brokenImages.length)).toEqual([]);
 if(stage==='after')expect(checks.flatMap(c=>c.violations.map((v:any)=>({page:c.name,...v})))).toEqual([]);
});
