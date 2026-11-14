import { createServer } from 'node:http';
import { spawn } from 'node:child_process';
import { existsSync } from 'node:fs';
// Authentication stays on the API HTTPS origin; no cookie or credential proxy.
if (!existsSync('dist/admin/browser/index.html')) {
  const build = spawn(process.execPath, ['node_modules/@angular/cli/bin/ng.js','build','admin'], {stdio:'inherit'});
  if (await new Promise(resolve=>build.once('exit',resolve)) !== 0) process.exit(1);
}
createServer((_req,res)=>{res.writeHead(302,{Location:'https://localhost:7080/admin/','Cache-Control':'no-store'});res.end();}).listen(4201,'127.0.0.1',()=>console.log('Secure admin: https://localhost:7080/admin/ (localhost:4201 redirects here). Rebuild admin after source changes.'));
