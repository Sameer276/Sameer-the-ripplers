import { HttpClient,HttpErrorResponse } from '@angular/common/http';
import { Injectable,inject,signal,PLATFORM_ID,TransferState,makeStateKey,effect,computed } from '@angular/core';
import { isPlatformServer,DOCUMENT } from '@angular/common';
import { catchError,throwError,timeout } from 'rxjs';
import { CATALOG_ORIGIN } from '../catalog/catalog.tokens';
export interface BusinessConfiguration{brandName:string;dispatchCity:string;contactEmail:string|null;supportPhone:string|null;whatsApp:string|null;address:string|null;hours:string|null;socialLinks:{label:string;href:string}[]|null;logoId:string|null;logoAlt:string|null;faviconId:string|null;}
export interface ContentData{title:string;body:string;seoTitle:string|null;seoDescription:string|null;imageId:string|null;imageAlt:string|null;link:string|null;linkLabel:string|null;placement:string;sortOrder:number;navigation:{label:string;href:string}[]|null;footerText:string|null;featuredCategoryIds:string[]|null;featuredCollectionIds:string[]|null;newsletterEnabled:boolean;business?:BusinessConfiguration|null;featuredProductIds?:string[]|null;}
export interface ContentImage{url:string;width:number;height:number;sources:{url:string;width:number;height:number}[];}
export interface PublishedContent{id:string;slug:string;content:ContentData;image:ContentImage|null;logo?:ContentImage|null;favicon?:ContentImage|null;publishedAt:string;canonical?:string|null;}
export interface SiteContent{localTestMode?:boolean;secureOrigin:string;site:PublishedContent|null;banners:PublishedContent[];privacyPublished:boolean;pages:string[];}
@Injectable({providedIn:'root'})
export class ContentStore{
 private readonly http=inject(HttpClient);private readonly base=inject(CATALOG_ORIGIN)+'/api/v1/content';private readonly state=inject(TransferState);private readonly server=isPlatformServer(inject(PLATFORM_ID));
 readonly data=signal<SiteContent|null>(null);
 readonly business=computed(()=>this.data()?.site?.content.business||null);private readonly document=inject(DOCUMENT);
 constructor(){this.get<SiteContent>('/site').subscribe({next:d=>this.data.set(d),error:()=>this.data.set(null)});effect(()=>{const icon=this.data()?.site?.favicon;let link=this.document.querySelector<HTMLLinkElement>('link[data-business-favicon]');if(!icon){link?.remove();return;}if(!link){link=this.document.createElement('link');link.rel='icon';link.setAttribute('data-business-favicon','');this.document.head.appendChild(link);}link.type='image/webp';link.href=icon.url;});}
 get<T>(path:string){const key=makeStateKey<number>('content-error:'+path);if(!this.server&&this.state.hasKey(key)){const status=this.state.get(key,503);this.state.remove(key);return throwError(()=>new HttpErrorResponse({status}));}return this.http.get<T>(this.base+path).pipe(timeout(8000),catchError(e=>{if(this.server)this.state.set(key,e.status||503);return throwError(()=>e);}));}
 secure(path:string){if(typeof location!=='undefined'&&location.protocol==='https:')return location.origin+path;return(this.data()?.secureOrigin||'https://localhost:7080')+path;}
 sources(c:PublishedContent){return c.image?.sources.map(s=>s.url+' '+s.width+'w').join(', ')||'';}
}
