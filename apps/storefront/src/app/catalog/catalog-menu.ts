import { ChangeDetectionStrategy, Component, DestroyRef, Injectable, PLATFORM_ID, TransferState, computed, inject, input, makeStateKey, output, signal } from '@angular/core';
import {isPlatformServer} from '@angular/common';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin } from 'rxjs';
import { CatalogApi } from './catalog.api';
import type { Category, Collection } from './catalog.models';
export type CatalogMenuGroup='all'|'tops'|'bottoms';
export const matchesGroup=(name:string,group:CatalogMenuGroup)=>group==='all'||(group==='tops'?/hoodie|polo|shirt|tee|sweater|top/i:/trouser|pant|jogger|bottom/i).test(name);
@Injectable({providedIn:'root'})
export class CatalogNavigationData {
 readonly categories=signal<Category[]>([]);readonly collections=signal<Collection[]>([]);readonly loading=signal(true);readonly error=signal(false);readonly discounted=signal(false);
 constructor(){
  const state=inject(TransferState),server=isPlatformServer(inject(PLATFORM_ID));
  const key=makeStateKey<{categories:Category[];collections:Collection[];discounted:boolean}|null>('ripplers-public-navigation');
  // Incremental navigation may hydrate after Angular's ordinary HTTP transfer
  // cache expires. Keep its public SSR links stable during the very first tap.
  const restored=state.get(key,null);if(!server&&restored){this.apply(restored);state.remove(key);return;}
  const api=inject(CatalogApi);forkJoin({categories:api.categories(1,100),collections:api.collections(1,100),home:api.home()}).pipe(takeUntilDestroyed(inject(DestroyRef))).subscribe({next:data=>{const snapshot={categories:data.categories.items,collections:data.collections.items,discounted:[...data.home.newArrivals,...data.home.featuredProducts].some(p=>(p.compareAtPrice||0)>p.price)};this.apply(snapshot);if(server)state.set(key,snapshot);},error:()=>{this.error.set(true);this.loading.set(false);}});
 }
 private apply(data:{categories:Category[];collections:Collection[];discounted:boolean}){this.categories.set(data.categories);this.collections.set(data.collections);this.discounted.set(data.discounted);this.loading.set(false);}
}
@Component({ selector: 'rip-catalog-menu', imports: [RouterLink], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<p class="sf-eyebrow">Published catalog</p><div class="menu-groups"><div><strong>Categories</strong>@for (category of categories(); track category.id) {<a [routerLink]="['/categories', category.slug]" (click)="navigated.emit()">{{ category.name }}</a>}<a routerLink="/categories" (click)="navigated.emit()">All categories →</a></div><div><strong>Collections</strong>@for (collection of collections(); track collection.id) {<a [routerLink]="['/collections', collection.slug]" (click)="navigated.emit()">{{ collection.name }}</a>}<a routerLink="/collections" (click)="navigated.emit()">All collections →</a></div></div>@if (loading()) {<p class="note" role="status">Loading catalog navigation…</p>} @else if (error()) {<p class="note">Catalog navigation is temporarily unavailable.</p>} @else if (!categories().length && !collections().length) {<p class="note">Categories and collections are awaiting publication.</p>}`,
  styles: `.menu-groups{display:grid;grid-template-columns:1fr 1fr;gap:1.2rem}strong{font-size:.75rem;font-weight:500;display:block;margin-bottom:.5rem}a{font-size:.72rem;display:flex;align-items:center;min-height:36px;text-decoration:none;overflow-wrap:anywhere}a:hover{text-decoration:underline}.note{font-size:.65rem;color:var(--sf-muted);line-height:1.7;margin-top:1rem}.sf-eyebrow{margin-bottom:1rem}` })
export class CatalogMenu {
  readonly navigated=output<void>();readonly group=input<CatalogMenuGroup>('all');readonly data=inject(CatalogNavigationData);
  readonly categories=computed(()=>this.data.categories().filter(c=>matchesGroup(c.name,this.group())));readonly collections=computed(()=>this.data.collections().filter(c=>matchesGroup(c.name,this.group())));readonly loading=this.data.loading;readonly error=this.data.error;
}
