// Private requests never participate in Angular's SSR transfer cache.
let csrf='';let pending:Promise<string>|undefined;
export async function customerCall<T=unknown>(method:string,path:string,body?:unknown,headers:Record<string,string>={}):Promise<T>{
 if(location.protocol!=='https:')throw Error('Open the secure customer account link to continue.');
 if(method!=='GET'&&!csrf)csrf=await(pending??=fetch('/api/v1/auth/customer/csrf',{credentials:'same-origin',cache:'no-store'}).then(async r=>{if(!r.ok)throw Error('Secure session unavailable.');return(await r.json()).token;}).finally(()=>pending=undefined));
 const response=await fetch(path.startsWith('/api/')?path:'/api/v1/customer'+path,{method,credentials:'same-origin',cache:'no-store',headers:{...(body===undefined?{}:{'Content-Type':'application/json'}),...(method==='GET'?{}:{'X-CSRF-TOKEN':csrf}),...headers},...(body===undefined?{}:{body:JSON.stringify(body)})});
 if(!response.ok){let title='The request could not be completed.';try{const e=await response.json();title=e.errors?Object.values(e.errors).flat().join(' '):e.title||title;}catch{}throw Object.assign(Error(title),{status:response.status});}
 if(response.status===204)return undefined as T;return response.json();
}
export function clearCustomerCsrf(){csrf='';}
