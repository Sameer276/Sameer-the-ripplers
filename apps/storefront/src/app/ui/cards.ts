import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ImageFrame } from './image-frame';
import { Icon } from './icon';
import { StoreBadge } from './badge';
import { QuickView } from '../catalog/quick-view';
import { WishlistStore } from '../catalog/wishlist.store';
import { discountPercent, imageSources, pkr } from '../catalog/catalog.models';
import type { CatalogCard, Category, Collection } from '../catalog/catalog.models';

@Component({ selector: 'rip-product-card', imports: [ImageFrame, Icon, StoreBadge, RouterLink, QuickView], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (product(); as item) {<article>
    <div class="product-image"><a [routerLink]="['/products', item.slug]"><rip-image-frame [src]="item.image?.url ?? null" [srcset]="sources(item.image)" [priority]="priority()" sizes="(max-width: 760px) 50vw, (max-width: 1100px) 33vw, 25vw" [alt]="item.image?.alt || item.title + '. Product image awaiting publication.'" [width]="item.image?.width ?? 600" [height]="item.image?.height ?? 800"/></a>
      @if (!item.available) {<rip-store-badge>Out of stock</rip-store-badge>} @else if (discount() > 0) {<rip-store-badge>−{{ discount() }}%</rip-store-badge>}
      <button type="button" class="wish" [attr.aria-label]="(wishlist.slugs().includes(item.slug) ? 'Remove ' : 'Save ') + item.title + (wishlist.slugs().includes(item.slug) ? ' from wishlist' : ' to wishlist')" [attr.aria-pressed]="wishlist.slugs().includes(item.slug)" (click)="wishlist.toggle(item.slug)"><rip-icon name="heart"/></button>
      <button type="button" class="quick" [attr.aria-label]="'Quick view ' + item.title" aria-haspopup="dialog" (click)="quick.set(true)">Quick view <rip-icon name="plus"/></button>
    </div>
    <div class="product-info"><h3><a [routerLink]="['/products', item.slug]">{{ item.title }}</a></h3><p>@if (item.maxPrice > item.price) {<span>From </span>}{{ money(item.price) }} @if (item.compareAtPrice && item.compareAtPrice > item.price) {<s>{{ money(item.compareAtPrice) }}</s>}</p>
    @if (item.colors.length) {<div class="colors" aria-label="Available colors">@for (color of item.colors.slice(0, 5); track color.label) {<span [style.background-color]="color.hex || '#d4d4cd'" [attr.title]="color.label" [attr.aria-label]="color.label" role="img"></span>}@if (item.colors.length > 5) {<small>+{{ item.colors.length - 5 }}</small>}</div>}
    <span class="availability">{{ item.available ? 'Available' : 'Currently unavailable' }}</span></div>
    @defer (when quick()) {@if (quick()) {<rip-quick-view [slug]="item.slug" (closed)="quick.set(false)"/>}}
  </article>} @else {<article class="placeholder" aria-label="Product layout placeholder; no inventory published"><div class="product-image"><rip-image-frame [variant]="index()"/><rip-store-badge>Preview only</rip-store-badge></div><div class="placeholder-info"><span class="line"></span><span class="line short"></span></div></article>}`,
  styleUrl: './product-card.scss' })
export class ProductCard {
  readonly product = input<CatalogCard | null>(null); readonly index = input(1); readonly priority = input(false); readonly quick = signal(false); readonly wishlist = inject(WishlistStore);
  readonly sources = imageSources; readonly money = pkr;
  readonly discount = computed(() => { const item = this.product(); return item ? discountPercent(item.price, item.compareAtPrice) : 0; });
}

@Component({ selector: 'rip-category-card', imports: [ImageFrame, Icon, RouterLink], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (category(); as item) {<a [routerLink]="['/categories', item.slug]"><rip-image-frame [variant]="index()" [alt]="item.name + '. Category image awaiting publication.'"/><span class="caption"><span><small>EXPLORE CATEGORY</small><strong>{{ item.name }}</strong></span><rip-icon name="upRight"/></span></a>}`,
  styles: `:host{display:block;min-width:0}a{display:block;text-decoration:none}rip-image-frame{aspect-ratio:4/3;transition:filter .2s}a:hover rip-image-frame{filter:brightness(.97)}.caption{padding:1.1rem 0;display:flex;justify-content:space-between;align-items:center}small{display:block;font-size:.52rem;letter-spacing:.11em;color:var(--sf-muted);margin-bottom:.35rem}strong{font-size:1rem;font-weight:500}` })
export class CategoryCard { readonly category = input<Category | null>(null); readonly index = input(1); }

@Component({ selector: 'rip-collection-card', imports: [ImageFrame, Icon, RouterLink], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (collection(); as item) {<a [routerLink]="['/collections', item.slug]"><rip-image-frame [variant]="index()" [alt]="item.name + '. Collection image awaiting publication.'"/><div class="caption"><small>THE RIPPLERS / COLLECTION</small><h3>{{ item.name }} <rip-icon name="upRight"/></h3>@if (item.description) {<p>{{ item.description.slice(0, 160) }}</p>}</div></a>}`,
  styles: `:host{display:block;min-width:0}a{display:block;text-decoration:none}rip-image-frame{aspect-ratio:16/10}.caption{padding:1.3rem 0}small{font-size:.55rem;letter-spacing:.12em;color:var(--sf-muted)}h3{font-size:clamp(1.15rem,2vw,1.7rem);font-weight:400;letter-spacing:-.035em;margin:.65rem 0;display:flex;justify-content:space-between;align-items:center}p{font-size:.76rem;color:var(--sf-muted);margin:0}` })
export class CollectionCard { readonly collection = input<Collection | null>(null); readonly index = input(1); }
