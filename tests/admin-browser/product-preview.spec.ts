import {test,expect} from '@playwright/test';

test('saved product preview rejects unsaved edits, escapes text and remains private',async({page,context},info)=>{
 const errors:string[]=[];page.on('pageerror',error=>errors.push(error.message));
 await page.goto('login');await page.getByLabel('Email',{exact:true}).fill(process.env['RIPPLERS_TEST_EMAIL']!);await page.getByLabel('Password',{exact:true}).fill(process.env['RIPPLERS_TEST_PASSWORD']!);await page.getByRole('button',{name:'Sign in securely',exact:true}).click();await expect(page.getByRole('heading',{name:'Products',exact:true})).toBeVisible();
 await page.goto('products/new');await expect(page.getByRole('button',{name:'Preview saved product',exact:true})).toHaveCount(0);
 const title='TEST ONLY private preview '+info.project.name;
 const text='<img src=x onerror="window.previewUnsafe=true">';
 await page.getByLabel('Title',{exact:true}).fill(title);await page.getByRole('textbox',{name:'Product description',exact:true}).fill('TEST ONLY isolated preview record.');await page.getByLabel('Selling price (PKR)',{exact:true}).fill('1200');await page.getByLabel('Approved size and fit information',{exact:true}).fill(text);await page.getByRole('button',{name:'Save draft',exact:true}).click();await expect(page.getByText('Product saved.',{exact:true})).toBeVisible();
 const id=page.url().split('/').pop()!,url='https://localhost:7443/api/v1/admin/catalog/products/'+id;
 const initial=await(await context.request.get(url)).json();
 await page.getByLabel('Title',{exact:true}).fill(title+' unsaved');await page.getByRole('button',{name:'Preview saved product',exact:true}).click();await expect(page.getByRole('alert')).toContainText('Save changes before previewing');await expect(page.getByRole('dialog')).toHaveCount(0);
 const unchanged=await(await context.request.get(url)).json();expect(unchanged.data.title).toBe(title);expect(unchanged.version).toBe(initial.version);
 page.once('dialog',dialog=>dialog.accept());await page.getByRole('button',{name:'Reload',exact:true}).click();await expect(page.getByLabel('Title',{exact:true})).toHaveValue(title);
 const read=page.waitForResponse(response=>response.request().method()==='GET'&&response.url()===url);await page.getByRole('button',{name:'Preview saved product',exact:true}).click();expect((await read).status()).toBe(200);
 const preview=page.getByRole('dialog',{name:'Private saved product preview',exact:true});await expect(preview).toBeVisible();await expect(preview.getByRole('heading',{name:title,exact:true})).toBeVisible();await expect(preview.getByText(text,{exact:true})).toBeVisible();await expect(preview.locator('img')).toHaveCount(0);expect(await page.evaluate(()=>(window as any).previewUnsafe)).toBeUndefined();
 expect((await context.request.get(url,{headers:{Cookie:''}})).status()).toBe(401);
 expect((await context.request.get('https://localhost:7443/api/v1/catalog/products/'+initial.data.slug)).status()).toBe(404);
 await page.keyboard.press('Escape');await expect(preview).toHaveCount(0);await expect(page.getByRole('button',{name:'Preview saved product',exact:true})).toBeFocused();
 await page.getByRole('button',{name:'Preview saved product',exact:true}).click();await expect(preview).toBeVisible();await preview.getByRole('button',{name:'Close preview',exact:true}).click();await expect(preview).toHaveCount(0);
 const final=await(await context.request.get(url)).json();expect(final.version).toBe(initial.version);expect(final.data.status).toBe(0);
 await page.getByRole('button',{name:'Archive product',exact:true}).click();await expect(page.getByText('Product archived. Its history is retained.',{exact:true})).toBeVisible();expect(errors).toEqual([]);
});
