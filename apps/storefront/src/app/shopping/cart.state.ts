import { afterNextRender, inject, Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import type { Cart, CartLine } from './shopping.models';
import type { CartClient } from './cart.client';
@Injectable({providedIn:'root'})
export class CartState {
 private readonly http=inject(HttpClient);private client?:Promise<CartClient>;private revision=0;
 readonly count=signal(0);readonly cart=signal<Cart|null>(null);readonly busy=signal(false);readonly error=signal('');readonly message=signal('');
 constructor(){afterNextRender(()=>{const revision=this.revision;const restore=()=>{void this.api().then(c=>c.summary()).then(v=>{if(revision===this.revision)this.count.set(v.itemCount);}).catch(()=>{});};const schedule=()=>{'requestIdleCallback'in window?window.requestIdleCallback(restore,{timeout:2000}):setTimeout(restore,500);};if(document.readyState==='complete')schedule();else window.addEventListener('load',schedule,{once:true});});}
 private api():Promise<CartClient>{return this.client??=import('./cart.client').then(m=>new m.CartClient(this.http,this));}
 accept(cart:Cart):void{this.revision++;this.cart.set(cart);this.count.set(cart.itemCount);}
 clear():void{this.revision++;this.cart.set(null);this.count.set(0);}
 async call<T>(method:string,path:string,body?:unknown,headers:Record<string,string>={}):Promise<T>{return(await this.api()).call<T>(method,path,body,headers);}
 async refresh():Promise<void>{return(await this.api()).refresh();}
 async add(id:string,quantity:number):Promise<boolean>{return(await this.api()).add(id,quantity);}
 async update(item:CartLine,quantity:number):Promise<boolean>{return(await this.api()).update(item,quantity);}
}
