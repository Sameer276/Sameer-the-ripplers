import {ContentBody} from '@ripplers/ui';
import { ChangeDetectionStrategy,Component,DestroyRef,RESPONSE_INIT,inject,signal } from '@angular/core';
import { ActivatedRoute,RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { switchMap,catchError,map,of,tap } from 'rxjs';
import { ContentStore,PublishedContent } from './content.store';
import { CatalogSeo } from '../catalog/catalog.seo';
import {SupportDetails} from './support-details';
import {Meta} from '@angular/platform-browser';
@Component({imports:[RouterLink,SupportDetails,ContentBody],changeDetection:ChangeDetectionStrategy.OnPush,templateUrl:'./page.html',styleUrl:'./page.scss'})
export class ContentPage{
 readonly navigation=[{slug:'about-us',label:'About Us'},{slug:'contact',label:'Contact'},{slug:'shipping-policy',label:'Shipping information'},{slug:'returns-exchanges',label:'Returns & exchanges'},{slug:'privacy-policy',label:'Privacy Policy'},{slug:'terms-and-conditions',label:'Terms & conditions'},{slug:'cash-on-delivery',label:'Cash on Delivery policy'},{slug:'cancellation-policy',label:'Cancellation policy'},{slug:'faq',label:'Frequently asked questions'}];
 hasApprovedSupport(){const b=this.content.business();return !!(b?.contactEmail||b?.supportPhone||b?.whatsApp||b?.address||b?.hours||b?.socialLinks?.length);}
 readonly content=inject(ContentStore);readonly page=signal<PublishedContent|null>(null);readonly error=signal(false);readonly route=inject(ActivatedRoute);private readonly meta=inject(Meta);private readonly response=inject(RESPONSE_INIT,{optional:true});private readonly seo=inject(CatalogSeo);
 constructor(){this.route.paramMap.pipe(tap(()=>{this.error.set(false);this.page.set(null);}),switchMap(p=>this.content.get<PublishedContent>('/pages/'+encodeURIComponent(p.get('slug')||'')).pipe(map(value=>({value,error:null})),catchError(error=>of({value:null,error})))),takeUntilDestroyed(inject(DestroyRef))).subscribe(state=>{const p=state.value;if(p){this.page.set(p);this.seo.update(p.content.seoTitle||p.content.title,p.content.seoDescription||p.content.body.slice(0,160),p.canonical||this.content.secure('/pages/'+p.slug));}else{this.error.set(true);if(this.response)this.response.status=state.error?.status||503;this.seo.update('Content awaiting publication','This page awaits approved publication.','/pages/'+this.route.snapshot.paramMap.get('slug'));this.meta.updateTag({name:'robots',content:'noindex,follow'});}});}
}
