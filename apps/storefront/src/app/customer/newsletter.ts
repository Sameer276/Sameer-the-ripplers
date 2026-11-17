import { afterNextRender,ChangeDetectionStrategy,Component,inject,signal } from '@angular/core';
import {NewsletterSignup} from './newsletter-signup';
import { RouterLink } from '@angular/router';
import { Meta } from '@angular/platform-browser';
import { ContentStore } from '../content/content.store';
import { customerCall } from './customer.client';
@Component({imports:[NewsletterSignup,RouterLink],changeDetection:ChangeDetectionStrategy.OnPush,template:`<section class="sf-container account-page"><p class="sf-eyebrow">THE RIPPLERS / KEEP IN TOUCH</p><h1>Newsletter preferences</h1>@if(error()){<p class="notice error" role="alert">{{error()}}</p>}@if(message()){<p class="notice" role="status">{{message()}}</p>}@if(!secure()){<a class="shop-button" [href]="content.secure('/newsletter')">Open secure newsletter preferences</a>}@else if(action){<p>{{action==='confirm'?'Confirm that you requested newsletter updates.':'Stop receiving newsletter communications.'}}</p><button class="shop-button" [disabled]="busy()" (click)="submit()">{{action==='confirm'?'Confirm newsletter subscription':'Unsubscribe'}}</button>}@else{<rip-newsletter-signup/>}<nav class="account-links"><a routerLink="/">Back to the storefront</a></nav></section>`,styleUrl:'./customer.scss'})
export class Newsletter{
 readonly content=inject(ContentStore);readonly secure=signal(false);readonly error=signal('');readonly message=signal('');readonly busy=signal(false);action='';private token='';
 constructor(){inject(Meta).updateTag({name:'robots',content:'noindex, nofollow'});afterNextRender(()=>{this.secure.set(location.protocol==='https:');const params=new URLSearchParams(location.hash.slice(1));for(const a of ['confirm','unsubscribe'])if(params.has(a)){this.action=a;this.token=params.get(a)!;}if(location.hash)history.replaceState(null,'',location.pathname);});}
 async submit(){if(this.busy())return;this.busy.set(true);this.error.set('');try{const result=await customerCall<{message:string}>('POST','/newsletter/token',{action:this.action,token:this.token});this.message.set(result.message);}catch(e){this.error.set((e as Error).message);}finally{this.busy.set(false);}}
}
