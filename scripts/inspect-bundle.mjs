import {readFileSync,writeFileSync} from 'node:fs';
const project=process.env.BUNDLE_PROJECT||'storefront';
const stats=JSON.parse(readFileSync(process.env.BUNDLE_STATS_PATH||`dist/${project}/stats.json`,'utf8')),seen=new Set(),inputs=new Map();
function walk(name){if(seen.has(name))return;const value=stats.outputs[name];if(!value||!name.endsWith('.js'))return;seen.add(name);for(const [path,contribution]of Object.entries(value.inputs))inputs.set(path,(inputs.get(path)||0)+contribution.bytesInOutput);for(const child of value.imports)if(child.kind!=='dynamic-import')walk(child.path);}
walk(Object.keys(stats.outputs).find(n=>n.startsWith('main-')&&n.endsWith('.js')));
const chunks=[...seen].map(name=>({name,bytes:stats.outputs[name].bytes})),total=chunks.reduce((s,c)=>s+c.bytes,0);
const packages={};for(const [path,bytes]of inputs){const name=path.startsWith('node_modules/')?path.split('/').slice(1,path.split('/')[1].startsWith('@')?3:2).join('/'):'application';packages[name]=(packages[name]||0)+bytes;}
const report={measuredAt:new Date().toISOString(),method:'Angular production esbuild stats; static browser import graph from main, excluding lazy imports, CSS and server outputs.',initialJavaScriptBytes:total,chunks,contributions:Object.entries(packages).sort((a,b)=>b[1]-a[1]).map(([name,bytes])=>({name,bytes})),applicationInputs:[...inputs].filter(([n])=>!n.startsWith('node_modules/')).map(([path,bytes])=>({path,bytes}))};
writeFileSync(process.env.BUNDLE_OUTPUT||'docs/verification/phase-11-bundle.json',JSON.stringify(report,null,2)+'\n');console.log(JSON.stringify(report,null,2));
