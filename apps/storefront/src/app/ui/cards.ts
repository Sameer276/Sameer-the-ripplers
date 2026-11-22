import {isPlatformServer} from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, PLATFORM_ID, TransferState, makeStateKey } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ImageFrame } from './image-frame';
import { Icon } from './icon';
import { StoreBadge } from './badge';
import { QuickView } from '../catalog/quick-view';
import { WishlistStore } from '../catalog/wishlist.store';
import { discountPercent, imageSources, pkr } from '../catalog/catalog.models';
import type { CatalogCard, CatalogImage, Category, Collection } from '../catalog/catalog.models';
import { CatalogApi } from '../catalog/catalog.api';
import {CardQuickAdd} from '../catalog/card-quick-add';
import {ColorSwatches} from './color-swatches';

@Component({ selector: 'rip-product-card', imports: [ImageFrame, Icon, StoreBadge, RouterLink, QuickView,CardQuickAdd,ColorSwatches], host:{'[class.catalog-card]':'catalog()'}, changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (product(); as item) {<article>
    <div class="product-image"><a [routerLink]="['/products', item.slug]"><rip-image-frame [src]="item.image?.url ?? null" [fit]="imageFit()" [srcset]="sources(item.image)" [priority]="priority()" [deprioritize]="catalog() && !priority()" [sizes]="responsiveSizes()" [alt]="item.image ? (item.image.alt || item.title) : item.title + '. Image unavailable.'" [width]="item.image?.width ?? 600" [height]="item.image?.height ?? 800"/></a>
      <div class="badges">@if (!item.available) {<rip-store-badge>Out of stock</rip-store-badge>} @if (discount() > 0) {<rip-store-badge>−{{ discount() }}%</rip-store-badge>}</div>
      <button type="button" class="wish" [attr.aria-label]="(wishlist.slugs().includes(item.slug) ? 'Remove ' : 'Save ') + item.title + (wishlist.slugs().includes(item.slug) ? ' from wishlist' : ' to wishlist')" [attr.aria-pressed]="wishlist.slugs().includes(item.slug)" (click)="wishlist.toggle(item.slug)"><rip-icon name="heart" [filled]="wishlist.slugs().includes(item.slug)"/></button>
      @if(catalog()){<div class="catalog-actions"><rip-card-quick-add [product]="item"/><button type="button" class="catalog-quick" [attr.aria-label]="'Quick view '+item.title" aria-haspopup="dialog" (click)="quick.set(true)"><rip-icon name="search"/></button></div>}@else{<button type="button" class="quick" [attr.aria-label]="'Quick view ' + item.title" aria-haspopup="dialog" (click)="quick.set(true)">Quick view <rip-icon name="plus"/></button><rip-card-quick-add class="mobile-quick-add" [product]="item" [mobileOnly]="true"/>}
    </div>
    <div class="product-info"><h3><a [routerLink]="['/products', item.slug]">{{ item.title }}</a></h3><p>@if (item.maxPrice > item.price) {<span>From </span>}{{ money(item.price) }} @if (item.compareAtPrice && item.compareAtPrice > item.price) {<s>{{ money(item.compareAtPrice) }}</s>}</p>
    @if(catalog()){<rip-color-swatches [colors]="item.colors"/>}@else if (item.colors.length) {<div class="colors" role="group" aria-label="Available colors">@for (color of item.colors.slice(0, 5); track color.label) {<span [style.background-color]="color.hex || '#d4d4cd'" [attr.title]="color.label" [attr.aria-label]="color.label" role="img"></span>}@if (item.colors.length > 5) {<small>+{{ item.colors.length - 5 }}</small>}</div>}
    <span class="availability" [class.available]="item.available">{{ item.available ? 'Available' : 'Currently unavailable' }}</span></div>
    @defer (when quick()) {@if (quick()) {<rip-quick-view [slug]="item.slug" (closed)="quick.set(false)"/>}}
  </article>} @else {<article class="placeholder" aria-label="Product layout placeholder; no inventory published"><div class="product-image"><rip-image-frame [variant]="index()"/><rip-store-badge>Preview only</rip-store-badge></div><div class="placeholder-info"><span class="line"></span><span class="line short"></span></div></article>}`,
  styleUrl: './product-card.scss' })
export class ProductCard {
  readonly catalog=input(false);
  readonly product = input<CatalogCard | null>(null); readonly index = input(1); readonly priority = input(false); readonly quick = signal(false); readonly wishlist = inject(WishlistStore);
  readonly imageFit=input<'cover'|'contain'>('cover'); readonly sizes = input('(max-width: 760px) 50vw, (max-width: 1100px) 33vw, 25vw');
  readonly responsiveSizes=computed(()=>{const image=this.product()?.image;const scale=image&&image.height>0?Math.max(1,(image.width/image.height)/(2/3)):1;return '(max-width:767px) calc((100vw - 12px) * '+(scale/2).toFixed(4)+'), '+this.sizes();});
  readonly sources = imageSources; readonly money = pkr;
  readonly discount = computed(() => { const item = this.product(); return item ? discountPercent(item.price, item.compareAtPrice) : 0; });
}

@Component({ selector: 'rip-category-card', host:{'[class.editorial]':'editorial()'}, imports: [ImageFrame, RouterLink], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (category()||collection(); as item) {<a [routerLink]="[collection()?'/collections':'/categories', item.slug]" [class.has-image]="!!image()">@if(image();as photo){<rip-image-frame [src]="photo.url" [srcset]="sources(photo)" [sizes]="sizes()" [width]="photo.width" [height]="photo.height" [alt]="photo.alt||item.name"/>}@else{<div class="category-type"><strong>{{item.name}}</strong><span>Explore category</span></div>}<span class="caption"><strong>{{ item.name }}</strong></span></a>}`,
  styles: `:host{display:block;min-width:0}a{display:block;text-decoration:none}rip-image-frame,.category-type{aspect-ratio:3/4;filter:var(--category-media-filter,none);transition:filter .18s ease}.category-type{display:flex;flex-direction:column;align-items:center;justify-content:center;gap:.7rem;background:#eee;padding:1rem;text-align:center}.category-type strong{font-size:clamp(1.1rem,2.5vw,2rem)}.category-type span{font-size:.75rem;color:var(--sf-muted)}a:focus-visible{outline:2px solid var(--sf-ink);outline-offset:4px}@media(prefers-reduced-motion:reduce){rip-image-frame,.category-type{transition:none}}.caption{padding:1rem 0;display:flex;justify-content:space-between;align-items:center;gap:.5rem}strong{font-size:.9rem;font-weight:500;text-transform:uppercase;letter-spacing:.025em}.caption rip-icon{width:1rem;height:1rem;flex-shrink:0}:host(.editorial) a{position:relative;overflow:hidden;color:#fff}:host(.editorial) rip-image-frame,:host(.editorial) .category-type{aspect-ratio:4/5}:host(.editorial) .category-type{background:#e9e9e7}:host(.editorial) .category-type strong,:host(.editorial) .category-type span{display:none}:host(.editorial) .caption{position:absolute;inset:0;padding:16px;display:flex;align-items:center;justify-content:center;text-align:center;pointer-events:none;z-index:1}:host(.editorial) .caption strong{font-size:clamp(11px,.85vw,14px);font-weight:700;line-height:1.4;letter-spacing:0;text-shadow:0 1px 5px #0009}:host(.editorial) a:not(.has-image){color:#171717}:host(.editorial) a:not(.has-image) .caption strong{text-shadow:none}:host(.editorial) .has-image:after{content:"";position:absolute;inset:0;background:#0002;pointer-events:none}:host(.editorial) a:focus-visible{outline:2px solid #111;outline-offset:-4px}` })
export class CategoryCard {
 readonly editorial=input(false);readonly collection=input<Collection|null>(null);
 readonly sizes=input('(max-width:760px) 50vw, 33vw');readonly category=input<Category|null>(null);readonly index=input(1);readonly image=signal<CatalogImage|null>(null);readonly sources=imageSources;private readonly api=inject(CatalogApi);
 constructor(){
  const transfer=inject(TransferState),server=isPlatformServer(inject(PLATFORM_ID));
  effect(onCleanup=>{
   const item=this.category()||this.collection();if(!item){this.image.set(null);return;}
   const key=makeStateKey<CatalogImage|null>('browse-photo:'+(this.collection()?'collection:':'category:')+item.id+':'+this.index());
   if(transfer.hasKey(key)){this.image.set(transfer.get(key,null));if(!server)transfer.remove(key);return;}
   this.image.set(null);
   const request=this.api.products({[this.collection()?'collection':'category']:item.slug,pageSize:this.collection()?'6':'1'}).subscribe({next:page=>{const photo=(this.collection()?page.items[Math.min(this.index()-1,page.items.length-1)]?.image:null)||page.items.find(p=>p.image)?.image||null;this.image.set(photo);if(server)transfer.set(key,photo);},error:()=>{this.image.set(null);if(server)transfer.set(key,null);}});
   onCleanup(()=>request.unsubscribe());
  });
 }
}

@Component({ selector: 'rip-collection-card', imports: [ImageFrame, RouterLink], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (collection(); as item) {<a [routerLink]="['/collections', item.slug]"><rip-image-frame [src]="image()?.url||null" [srcset]="sources(image())" [sizes]="sizes()" [width]="image()?.width||600" [height]="image()?.height||800" [alt]="image()?.alt||item.name + '. Browse this collection.'"/><div class="caption"><h3>{{ item.name }}</h3><span>Explore collection</span></div></a>}`,
  styles: `:host{display:block;min-width:0}a{display:block;text-decoration:none}rip-image-frame{aspect-ratio:3/4;transition:filter .15s}a:hover rip-image-frame{filter:brightness(.97)}.caption{padding:1rem 0}h3{font-size:.9rem;font-weight:500;text-transform:uppercase;letter-spacing:.02em;margin:0 0 .5rem;display:flex;justify-content:space-between;gap:.4rem;align-items:center}h3 rip-icon{width:1rem;height:1rem;flex-shrink:0}span{font-size:.75rem;color:var(--sf-muted)}` })
export class CollectionCard {
 readonly sizes=input('(max-width:1000px) 50vw, 25vw');readonly collection=input<Collection|null>(null);readonly index=input(1);readonly image=signal<CatalogImage|null>(null);readonly sources=imageSources;private readonly api=inject(CatalogApi);
 constructor(){effect(onCleanup=>{const item=this.collection();this.image.set(null);if(!item)return;const request=this.api.products({collection:item.slug,pageSize:'1'}).subscribe({next:page=>this.image.set(page.items[0]?.image||null),error:()=>this.image.set(null)});onCleanup(()=>request.unsubscribe());});}
}
