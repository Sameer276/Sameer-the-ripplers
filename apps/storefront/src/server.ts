import { AngularNodeAppEngine, createNodeRequestHandler, isMainModule, writeResponseToNodeResponse } from '@angular/ssr/node';
import express from 'express';
import compression from 'compression';
import {randomBytes,timingSafeEqual} from 'node:crypto';
import {readFileSync,readdirSync,existsSync} from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const browserDistFolder = resolve(dirname(fileURLToPath(import.meta.url)), '../browser');
// Resolve only this build's named public page entries. modulepreload lets the
// browser fetch their static imports before bootstrap discovers the lazy route.
// No hashes, bundler internals, private routes or unrelated pages are preloaded.
// Angular's build-time route extractor imports the server before disk assets exist.
const browserFiles=existsSync(browserDistFolder)?readdirSync(browserDistFolder):[];
const publicPageEntries=new Map(['home','listing','product'].map(name=>{
  const matches=browserFiles.filter(file=>new RegExp(`^${name}-[A-Z0-9]{8}\\.js$`).test(file));
  return [name,matches.length===1?matches[0]:null] as const;
}));
function pageModuleHint(path:string):string {
  const name=path==='/'?'home':/^\/(?:products|search)\/?$/.test(path)||/^\/(?:categories|collections)\/[^/]+\/?$/.test(path)?'listing':/^\/products\/[^/]+\/?$/.test(path)?'product':null;
  const entry=name?publicPageEntries.get(name):null;
  return entry?`<link rel="modulepreload" href="/${entry}" data-ripplers-page-preload>`:'';
}
if(process.env['SHOPPING_PROXY_KEY_FILE'])process.env['SHOPPING_PROXY_KEY']=readFileSync(process.env['SHOPPING_PROXY_KEY_FILE'],'utf8').trimEnd();
const app = express();
app.disable('x-powered-by');
app.use((req,_res,next)=>{const expected=process.env['SHOPPING_PROXY_KEY'],actual=req.headers['x-ripplers-proxy-key'];if(!expected||typeof actual!=='string'||Buffer.byteLength(actual)!==Buffer.byteLength(expected)||!timingSafeEqual(Buffer.from(actual),Buffer.from(expected)))delete req.headers['x-ripplers-render-origin'];delete req.headers['x-ripplers-proxy-key'];next();});
// Explicit hosts keep Angular's SSR request validation enabled. Deployment hosts
// must be configured by the operator; never accept arbitrary Host headers.
const allowedHosts = ['localhost', '127.0.0.1', '[::1]', ...(process.env['STOREFRONT_ALLOWED_HOSTS'] ?? '').split(',').map(host => host.trim()).filter(Boolean)];
const imageOrigins=(process.env['STOREFRONT_IMAGE_ORIGINS']??'').split(',').map(v=>v.trim()).filter(Boolean).map(value=>{
  const url=new URL(value);const local=['localhost','127.0.0.1','[::1]'].includes(url.hostname);
  if(url.username||url.password||url.pathname!=='/'||url.search||url.hash||(url.protocol!=='https:'&&!(url.protocol==='http:'&&local&&process.env['NODE_ENV']!=='production')))throw new Error('Image origins must be explicit approved HTTPS origins.');
  return url.origin;
});
const angularApp = new AngularNodeAppEngine({ allowedHosts, trustProxyHeaders: false });
const trustedProxies=(process.env['STOREFRONT_TRUSTED_PROXY_IPS']??'').split(',').map(v=>v.trim()).filter(Boolean);
if(trustedProxies.length)app.set('trust proxy',trustedProxies);
app.use((req,res,next)=>{res.setHeader('X-Content-Type-Options','nosniff');res.setHeader('Referrer-Policy','strict-origin-when-cross-origin');if(!allowedHosts.includes(req.hostname)){res.status(400).send('Unrecognized host.');return;}next();});
app.get('/health/live',(_req,res)=>{res.setHeader('Cache-Control','no-store');res.json({status:'Healthy'});});
// Private shopping forwarding is separate from public SSR reads. It never forwards
// administrator cookies, arbitrary auth headers, or customer data to another host.
const shoppingCookie=/^(?:ripplers-cart-dev|__Host-ripplers-cart|__Host-ripplers-customer)=/;
app.use('/api/v1/shopping',express.json({limit:'16kb'}));
app.all('/api/v1/shopping/{*path}',async(req,res)=>{
  res.setHeader('Cache-Control','no-store');
  try{
    if(!allowedHosts.includes(req.hostname)||!['GET','POST','PUT','DELETE'].includes(req.method)||!/^\/api\/v1\/shopping\/(session|cart(?:\/(summary|items\/[a-fA-F0-9-]{36}))?|checkout\/(options|quote|orders|attempts\/[a-fA-F0-9-]{36})|orders\/RP-[0-9]{12,20}(?:\/tracking)?)$/.test(req.path)){res.sendStatus(404);return;}
    const apiOrigin=process.env['API_ORIGIN']??'http://127.0.0.1:5080';const target=new URL(req.originalUrl,apiOrigin);
    if(target.origin!==new URL(apiOrigin).origin){res.sendStatus(404);return;}
    const headers:Record<string,string>={Accept:'application/json'};
    for(const name of ['origin','x-ripplers-client','x-cart-csrf','if-match','idempotency-key'])if(typeof req.headers[name]==='string')headers[name]=req.headers[name] as string;
    const cookies=(req.headers.cookie??'').split(';').map(v=>v.trim()).filter(v=>shoppingCookie.test(v)).join('; ');if(cookies)headers['Cookie']=cookies;
    const key=process.env['SHOPPING_PROXY_KEY'];if(key){headers['X-Ripplers-Proxy-Key']=key;headers['X-Ripplers-Client-IP']=req.ip??req.socket.remoteAddress??'';}
    const unsafe=!['GET','HEAD'].includes(req.method);if(unsafe)headers['Content-Type']='application/json';
    const upstream=await fetch(target,{method:req.method,headers,...(unsafe?{body:JSON.stringify(req.body??{})}:{}),signal:AbortSignal.timeout(20000),redirect:'error'});
    const setCookies=upstream.headers.getSetCookie().filter(value=>/^(?:ripplers-cart-dev|__Host-ripplers-cart)=/.test(value));if(setCookies.length)res.setHeader('Set-Cookie',setCookies);
    res.status(upstream.status).type('application/json').send(await upstream.text());
  }catch{res.status(503).json({status:503,title:'Shopping is temporarily unavailable. Retry the same pending order; do not submit a new order.'});}
});
app.use('/api/v1/shopping',((_error:unknown,_req:express.Request,res:express.Response,_next:express.NextFunction)=>{res.status(400).setHeader('Cache-Control','no-store');res.json({status:400,title:'The shopping request is invalid or too large.'});}) as express.ErrorRequestHandler);

// Same-origin public API forwarding for SSR deployment. Never forwards arbitrary hosts.
app.get(['/api/v1/store', '/api/v1/catalog/{*path}','/api/v1/content/{*path}'], async (req, res) => {
  try {
    const apiOrigin = process.env['API_ORIGIN'] ?? 'http://127.0.0.1:5080';
    const target = new URL(req.originalUrl, apiOrigin);
    if (target.origin !== new URL(apiOrigin).origin || !/^\/api\/v1\/(content\/(site|pages\/[a-z0-9-]+|assets\/[a-fA-F0-9-]{36}\/[0-9]+)|store|catalog\/(home|products(?:\/[^/]+(?:\/(variants|media|availability))?)?|categories(?:\/[^/]+)?|collections(?:\/[^/]+)?))$/.test(target.pathname)) { res.sendStatus(404); return; }
    const upstream = await fetch(target, { signal: AbortSignal.timeout(8000), redirect:'error', headers: { Accept: 'application/json' } });
    res.status(upstream.status).type(upstream.headers.get('content-type') ?? 'application/json');
    res.setHeader('Cache-Control', upstream.headers.get('cache-control') ?? 'no-store');
    if((upstream.headers.get('content-type')??'').startsWith('image/'))res.send(Buffer.from(await upstream.arrayBuffer()));else res.send(await upstream.text());
  } catch { res.status(503).json({ title: 'API unavailable', status: 503 }); }
});
app.get(['/robots.txt','/sitemap.xml','/sitemaps/{*path}'],async(req,res)=>{try{const upstream=await fetch(new URL(req.originalUrl,process.env['API_ORIGIN']??'http://127.0.0.1:5080'),{signal:AbortSignal.timeout(8000),redirect:'error'});res.status(upstream.status).type(upstream.headers.get('content-type')??'text/plain').send(await upstream.text());}catch{res.sendStatus(503);}});
app.use(compression());
app.use(express.static(browserDistFolder, {
  maxAge: '1d', index: false, redirect: false,
  setHeaders: (res, path) => {
    if (/-[A-Z0-9]{8}\.(js|css)$/.test(path)) res.setHeader('Cache-Control', 'public,max-age=31536000,immutable');
  }
}));
app.use((req, res, next) => {
  // Nonces are fresh per response, including SSR event replay and critical CSS.
  // Shared intermediaries must never cache this nonce-bearing HTML.
  res.setHeader('Cache-Control', 'no-store');
  angularApp.handle(req).then(async response => {
    if(!response){next();return;}
    if(!(response.headers.get('content-type')??'').includes('text/html')){await writeResponseToNodeResponse(response,res);return;}
    const nonce=randomBytes(24).toString('base64');
    const html=(await response.text()).replace('</head>',pageModuleHint(req.path)+'</head>').replaceAll('__RIPPLERS_CSP_NONCE__',nonce)
      .replace(/<(script|style)\b(?![^>]*\bnonce=)/gi,`<$1 nonce="${nonce}"`);
    const headers=new Headers(response.headers);headers.delete('content-length');headers.set('Cache-Control','no-store');
    headers.set('Content-Security-Policy',`default-src 'self'; script-src 'self' 'nonce-${nonce}'; style-src 'self' 'nonce-${nonce}'; style-src-attr 'unsafe-inline'; img-src 'self' data: blob: ${imageOrigins.join(' ')}; connect-src 'self'; font-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`);
    await writeResponseToNodeResponse(new Response(html,{status:response.status,statusText:response.statusText,headers}),res);
  }).catch(next);
});
app.use(((_error:unknown,_req:express.Request,res:express.Response,_next:express.NextFunction)=>{console.error('Storefront rendering failed.');if(!res.headersSent)res.status(503).setHeader('Cache-Control','no-store');if(!res.writableEnded)res.end('The storefront is temporarily unavailable.');}) as express.ErrorRequestHandler);
if (isMainModule(import.meta.url)) {
  const port = Number(process.env['PORT'] ?? 4000);
  app.listen(port, '0.0.0.0', (error?: Error) => {
    if (error) { console.error(`The Ripplers storefront could not start: ${error.message}`); process.exitCode = 1; return; }
    console.log(`The Ripplers storefront listening on http://localhost:${port}`);
  });
}
export const reqHandler = createNodeRequestHandler(app);
