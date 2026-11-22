import {ChangeDetectionStrategy,Component,output,inject,computed} from '@angular/core';
import {RouterLink} from '@angular/router';
import {ContentStore} from '../content/content.store';
import {SupportDetails} from '../content/support-details';
import {Icon} from './icon';
import type {OverlayKind} from '../core/overlay-kind';
@Component({selector:'rip-store-footer',imports:[RouterLink,Icon,SupportDetails],changeDetection:ChangeDetectionStrategy.OnPush,styleUrl:'./footer.scss',template:`
<footer id="footer"><div class="footer-top sf-container"><div class="footer-brand"><a routerLink="/">THE RIPPLERS</a><p>@if(content.data()?.site?.content?.footerText){{{content.data()!.site!.content.footerText}}}@else{Clothing & streetwear.<br>Pakistan / PKR / Cash on Delivery.}</p><nav class="footer-socials" aria-label="Social media">@for(social of socials;track social.name){<a [href]="social.href" target="_blank" rel="noopener noreferrer" [attr.aria-label]="'The Ripplers on '+social.name+' (opens in a new tab)'"><rip-icon [name]="social.icon"/></a>}</nav></div><div class="columns" [class.without-support]="!hasSupport()"><details open><summary>Shop <rip-icon name="plus"/></summary><div><a routerLink="/products" [queryParams]="{sort:'newest'}">New arrivals</a><a routerLink="/products" [queryParams]="{sort:'best-selling'}">Best sellers</a><a routerLink="/products">Shop all products</a><a routerLink="/categories">Categories</a><a routerLink="/collections">Collections</a></div></details><details open><summary>Customer service <rip-icon name="plus"/></summary><div>@for(p of policies;track p.slug){@if(content.data()?.pages?.includes(p.slug)){<div><a [routerLink]="['/pages',p.slug]">{{p.label}}</a></div>}}</div></details>@if(hasSupport()){<details open><summary>THE RIPPLERS <rip-icon name="plus"/></summary><div>@if(content.data()?.pages?.includes('about-us')){<a routerLink="/pages/about-us">About Us</a>}<rip-support-details [pendingMessage]="false"/>@if(content.data()?.pages?.includes('contact')){<a routerLink="/pages/contact">Contact</a>}</div></details>}</div></div><div class="footer-bottom sf-container"><span>© {{year}} The Ripplers</span><div>@if(content.data()?.pages?.includes('privacy-policy')){<a routerLink="/pages/privacy-policy">Privacy</a>}@if(content.data()?.pages?.includes('terms-and-conditions')){<a routerLink="/pages/terms-and-conditions">Terms & conditions</a>}</div><span>PAKISTAN / PKR</span></div></footer>`})
export class StoreFooter{
 readonly content=inject(ContentStore);readonly requested=output<OverlayKind>();readonly year=new Date().getFullYear();
 readonly hasSupport=computed(()=>{const b=this.content.business();return !!(this.content.data()?.pages?.includes('contact')||this.content.data()?.pages?.includes('about-us')||b?.contactEmail||b?.supportPhone||b?.whatsApp||b?.address||b?.hours||b?.socialLinks?.length);});
 readonly socials=[
  {name:'Instagram',icon:'instagram',href:'https://www.instagram.com/theripplersclothing/'},
  {name:'TikTok',icon:'tiktok',href:'https://www.tiktok.com/@the.ripplers?_r=1&_t=ZS-9Bd1yhHkk6f'},
  {name:'Facebook',icon:'facebook',href:'https://www.facebook.com/theripplersclothing'}
 ];
 readonly policies=[{slug:'shipping-policy',label:'Shipping information'},{slug:'returns-exchanges',label:'Returns & exchanges'},{slug:'cash-on-delivery',label:'Cash on Delivery policy'},{slug:'cancellation-policy',label:'Cancellation policy'},{slug:'faq',label:'Frequently asked questions'},{slug:'privacy-policy',label:'Privacy Policy'},{slug:'terms-and-conditions',label:'Terms and Conditions'}];
}
