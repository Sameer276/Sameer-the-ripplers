import {spawnSync} from 'node:child_process';
import {readFileSync,mkdirSync,writeFileSync} from 'node:fs';
import {resolve} from 'node:path';
// Run after scripts/load-api-environment.ps1; credentials stay in the inherited process environment.
const apply=process.argv.includes('--apply'),publish=process.argv.includes('--publish-approved'),contact=process.argv.includes('--publish-contact');
const result=spawnSync(resolve('.tools/dotnet/dotnet.exe'),[resolve('services/api/bin/Release/net10.0/TheRipplers.Api.dll'),'--contentRoot',resolve('services/api'),contact?'--publish-contact-source':publish?'--publish-service-content':'--import-service-content',...(apply?['--apply-service-content']:[])],{
 env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',DOTNET_CLI_HOME:resolve('.tools/dotnet-home'),NUGET_PACKAGES:resolve('.tools/nuget')},
 input:readFileSync('docs/customer-service-migration/discovery.json'),encoding:'utf8',maxBuffer:8*1024*1024
});
mkdirSync('.local/customer-service-source',{recursive:true});writeFileSync('.local/customer-service-source/'+(contact?'contact-publication':publish?'publication':apply?'import':'dry-run')+'.log',(result.stdout||'')+(result.stderr||''));
const summary=result.stdout?.split(/\r?\n/).find(line=>line.startsWith('{"apply":')||line.startsWith('{"ownerApproved":')||line.startsWith('{"contactPublished":'));
if(summary)console.log(summary);else console.error('Import did not complete. Inspect the local migration log; no credentials are printed here.');
process.exitCode=result.status??1;
