import {test,expect} from '@playwright/test';
import {randomUUID} from 'node:crypto';
test('cancellation releases a hold and returned stock requires inspection',async({page,context})=>{
 test.setTimeout(180000);const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto('login');await page.getByLabel('Email',{exact:true}).fill(process.env['RIPPLERS_TEST_EMAIL']!);await page.getByLabel('Password',{exact:true}).fill(process.env['RIPPLERS_TEST_PASSWORD']!);await page.getByRole('button',{name:'Sign in securely'}).click();await expect(page.getByRole('heading',{name:'Products',exact:true})).toBeVisible();
 const origin='https://localhost:7443',root=origin+'/api/v1/shopping';const common={Origin:origin,'X-Ripplers-Client':'storefront'};
 const product=await(await context.request.get(origin+'/api/v1/catalog/products/test-checkout-shirt')).json();const variant=product.variants.find((v:{price:number})=>v.price===1000);const geo=await(await context.request.get(root+'/checkout/options')).json();
 const before=await(await context.request.get(origin+'/api/v1/admin/inventory/variants/'+variant.id)).json();const initial=before.balances.reduce((s:number,b:{onHand:number})=>s+b.onHand,0);
 async function makeOrder(){
  const session=await(await context.request.post(root+'/session',{headers:common,data:{}})).json();const headers={...common,'X-Cart-CSRF':session.csrfToken};const cart=await(await context.request.get(root+'/cart')).json();expect((await context.request.put(root+'/cart/items/'+variant.id,{headers:{...headers,'If-Match':'"'+cart.version+'"'},data:{quantity:1}})).ok()).toBeTruthy();
  const delivery={fullName:'TEST ONLY Lifecycle',phone:'0300'+String(Date.now()).slice(-7),email:null,provinceId:geo.provinces.find((p:{name:string})=>p.name==='TEST ONLY Province').id,cityId:geo.cities.find((p:{name:string})=>p.name==='TEST ONLY City').id,locality:'TEST ONLY',address:'TEST ONLY address. Do not deliver.',postalCode:null,instructions:null};
  const quote=await(await context.request.post(root+'/checkout/quote',{headers,data:{delivery}})).json();const response=await context.request.post(root+'/checkout/orders',{headers:{...headers,'Idempotency-Key':randomUUID()},data:{quoteId:quote.id,delivery}});expect(response.ok()).toBeTruthy();const order=await response.json();
  await page.goto('orders');await page.getByLabel('Search orders',{exact:true}).fill(order.number);await page.getByRole('link',{name:order.number,exact:true}).click();await expect(page).toHaveURL(/\/orders\/[a-f0-9-]{36}$/);await expect(page.getByRole('heading',{name:order.number,exact:true})).toBeVisible();return page.url().split('/').pop()!;
 }
 async function action(value:string){
  await page.getByLabel('Order action',{exact:true}).selectOption(value);await page.getByLabel('Action reason',{exact:true}).fill('TEST ONLY Phase 10 '+value);
  if(value==='ship'){await page.getByLabel('Courier name',{exact:true}).fill('TEST ONLY Courier');await page.getByLabel('Tracking number',{exact:true}).fill('TEST-ONLY-'+randomUUID());const date=new Date(Date.now()-100);await page.getByLabel('Shipment date and time',{exact:true}).fill(new Date(date.getTime()-date.getTimezoneOffset()*60000).toISOString().slice(0,23));}
  if(value==='restock')await page.getByRole('checkbox',{name:'I inspected every returned unit and confirm all are sellable.',exact:true}).check();
  await page.getByRole('button',{name:'Record order action',exact:true}).click();await expect(page.getByText('Order action recorded.',{exact:true})).toBeVisible();await expect(page.getByLabel('Order action',{exact:true})).toHaveValue('');
 }
 const cancelled=await makeOrder();await action('cancel');let detail=await(await context.request.get(origin+'/api/v1/admin/orders/'+cancelled)).json();expect(detail.order.status).toBe('Cancelled');expect(detail.reservation.status).toBe('Released');
 const returned=await makeOrder();for(const value of ['confirm','process','pack','ship','deliver','return'])await action(value);
 const awaiting=await(await context.request.get(origin+'/api/v1/admin/inventory/variants/'+variant.id)).json();expect(awaiting.balances.reduce((s:number,b:{onHand:number})=>s+b.onHand,0)).toBe(initial-1);
 await action('restock');detail=await(await context.request.get(origin+'/api/v1/admin/orders/'+returned)).json();expect(detail.order.status).toBe('Returned');expect(detail.restock).toBeTruthy();
 const after=await(await context.request.get(origin+'/api/v1/admin/inventory/variants/'+variant.id)).json();expect(after.balances.reduce((s:number,b:{onHand:number})=>s+b.onHand,0)).toBe(initial);expect(after.balances.reduce((s:number,b:{reserved:number})=>s+b.reserved,0)).toBe(0);expect(errors).toEqual([]);expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
});
