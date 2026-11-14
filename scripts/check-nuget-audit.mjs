import {readFile} from 'node:fs/promises';
const report=JSON.parse((await readFile(process.argv[2],'utf8')).replace(/^\uFEFF/,''));
if(!report.projects?.length||report.error)throw new Error('NuGet vulnerability audit did not complete.');
const findings=[];for(const project of report.projects)for(const framework of project.frameworks??[])for(const pkg of [...framework.topLevelPackages??[],...framework.transitivePackages??[]])if(pkg.vulnerabilities?.length)findings.push({package:pkg.id,vulnerabilities:pkg.vulnerabilities});
console.log(JSON.stringify({projects:report.projects.length,vulnerablePackages:findings.length}));
if(findings.length){console.error(JSON.stringify(findings));process.exitCode=1;}
