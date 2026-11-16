import {isPlatformBrowser} from '@angular/common';
import {DestroyRef,Injectable,PLATFORM_ID,inject} from '@angular/core';
import {NavigationStart,Router} from '@angular/router';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import type {CatalogPage,Category,Collection,TaxonomyPage} from './catalog.models';

export interface ListingData {page:CatalogPage;categories:TaxonomyPage<Category>;collections:TaxonomyPage<Collection>;heading:string;description:string;subcategories?:TaxonomyPage<Category>;}
interface Snapshot {data:ListingData;y:number;at:number;}

// Public display data only. Cart writes always revalidate current server stock/prices.
@Injectable({providedIn:'root'})
export class ListingCache {
 private readonly browser=isPlatformBrowser(inject(PLATFORM_ID));
 private readonly entries=new Map<string,Snapshot>();private capture:(()=>void)|null=null;private restoring=false;
 constructor(){inject(Router).events.pipe(takeUntilDestroyed(inject(DestroyRef))).subscribe(event=>{if(this.browser&&event instanceof NavigationStart){this.capture?.();this.restoring=event.navigationTrigger==='popstate';}});}
 bind(capture:()=>void){this.capture=capture;return()=>{if(this.capture===capture)this.capture=null;};}
 read(key:string):Snapshot|null {if(!this.browser||!this.restoring)return null;const entry=this.entries.get(key);if(!entry||Date.now()-entry.at>120000){this.entries.delete(key);return null;}return entry;}
 save(key:string,data:ListingData,y:number){if(!this.browser||data.page.items.length>600)return;this.entries.delete(key);this.entries.set(key,{data,y,at:Date.now()});while(this.entries.size>4||Array.from(this.entries.values()).reduce((n,e)=>n+e.data.page.items.length,0)>600)this.entries.delete(this.entries.keys().next().value!);}
}
