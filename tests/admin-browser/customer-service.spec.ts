import {test,expect} from '@playwright/test';
import {readFileSync,mkdirSync} from 'node:fs';

test('Migrated policy wording can be saved and previewed in CMS without publication',async({page,context},info)=>{
 const manifest=JSON.parse(readFileSync('docs/customer-service-migration/discovery.json','utf8'));const source=manifest.pages.find((p:{targetSlug:string})=>p.targetSlug==='returns-exchanges');
 await page.goto('login');await page.getByLabel('Email',{exact:true}).fill(process.env['RIPPLERS_TEST_EMAIL']!);await page.getByLabel('Password',{exact:true}).fill(process.env['RIPPLERS_TEST_PASSWORD']!);await page.getByRole('button',{name:'Sign in securely',exact:true}).click();await expect(page.getByRole('heading',{name:'Products',exact:true})).toBeVisible();
 await page.goto('content/pages');await page.getByRole('button',{name:'New page',exact:true}).click();await page.getByLabel('Content title',{exact:true}).fill('TEST ONLY migrated source review');await page.getByLabel('URL key',{exact:true}).fill('test-only-source-'+info.project.name);await page.getByLabel('Content draft (plain text)',{exact:true}).fill('DRAFT — NOT APPROVED FOR PUBLICATION\n\n'+source.body);await page.getByRole('button',{name:'Save content draft',exact:true}).click();await expect(page.getByText('Content draft saved.',{exact:true})).toBeVisible();await page.getByRole('button',{name:'Preview saved draft',exact:true}).click();
 const preview=page.getByRole('article',{name:'Private saved draft preview'});await expect(preview.getByRole('heading',{name:'2. Time Limit',exact:true})).toBeVisible();await expect(preview).toContainText('within 7 days');await expect(preview.getByRole('listitem').first()).toBeVisible();await expect(page.getByRole('button',{name:'Publish approved content',exact:true})).toBeDisabled();
 expect((await context.request.get('https://localhost:7443/api/v1/content/pages/test-only-source-'+info.project.name)).status()).toBe(404);
 await page.getByRole('button',{name:'View modification history',exact:true}).click();await expect(page.getByRole('region',{name:'Content modification events'})).toContainText('Content.DraftSaved');
 mkdirSync('docs/customer-service-migration/screenshots',{recursive:true});await preview.screenshot({path:`docs/customer-service-migration/screenshots/private-preview-${info.project.name}.png`});
});
