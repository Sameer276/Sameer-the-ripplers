import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import type { Cart,CartLine } from './shopping.models';
import type { CartState } from './cart.state';
import { shoppingError } from './shopping.error';
export class CartClient {
 private csrf='';private starting?:Promise<void>;
 constructor(private readonly http:HttpClient,private readonly state:CartState){}
 async session():Promise<void>{if(this.csrf)return;return this.starting??=firstValueFrom(this.http.post<{csrfToken:string;cartReset:boolean}>('/api/v1/shopping/session',{}, {headers:{'X-Ripplers-Client':'storefront'},transferCache:false})).then(v=>{this.csrf=v.csrfToken;if(v.cartReset)this.state.message.set('Your previous cart expired or is unavailable in this session. A new empty bag has been started.');}).finally(()=>this.starting=undefined);}
 async call<T>(method:string,path:string,body?:unknown,extra:Record<string,string>={}):Promise<T>{await this.session();const send=()=>firstValueFrom(this.http.request<T>(method,'/api/v1/shopping'+path,{body,headers:{'X-Ripplers-Client':'storefront','X-Cart-CSRF':this.csrf,...extra},transferCache:false}));try{return await send();}catch(e){const error=e as{status?:number;error?:{title?:string}};if(error.status===400&&error.error?.title?.startsWith('A valid cart CSRF token')){this.csrf='';await this.session();return send();}throw e;}}
 async cart():Promise<Cart>{try{return await this.call<Cart>('GET','/cart');}catch(e){if((e as {status?:number}).status===410){this.csrf='';await this.session();return this.call<Cart>('GET','/cart');}throw e;}}
 summary():Promise<{itemCount:number}>{return firstValueFrom(this.http.get<{itemCount:number}>('/api/v1/shopping/cart/summary',{transferCache:false}));}
 async refresh():Promise<void>{const s=this.state;if(s.busy())return;s.busy.set(true);s.error.set('');try{s.accept(await this.cart());}catch(e){s.error.set(shoppingError(e));}finally{s.busy.set(false);}}
 async add(id:string,quantity:number):Promise<boolean>{const s=this.state;if(s.busy())return false;s.busy.set(true);s.error.set('');s.message.set('');try{const cart=await this.cart();const next=(cart.items.find(i=>i.variantId===id)?.quantity??0)+quantity;s.accept(await this.call<Cart>('PUT','/cart/items/'+id,{quantity:next},{'If-Match':`"${cart.version}"`}));s.message.set('Added to your bag.');return true;}catch(e){s.error.set(shoppingError(e));return false;}finally{s.busy.set(false);}}
 async update(item:CartLine,quantity:number):Promise<boolean>{const s=this.state;if(s.busy())return false;if(!Number.isInteger(quantity)||quantity<0||quantity>99){s.error.set('Use a whole quantity from 1 to 99.');return false;}s.busy.set(true);s.error.set('');try{s.accept(await this.call<Cart>(quantity===0?'DELETE':'PUT','/cart/items/'+item.variantId,quantity===0?undefined:{quantity},{'If-Match':`"${s.cart()!.version}"`}));return true;}catch(e){s.error.set(shoppingError(e));return false;}finally{s.busy.set(false);}}
}
