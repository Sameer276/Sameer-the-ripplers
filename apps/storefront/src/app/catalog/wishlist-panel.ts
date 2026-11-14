import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { CatalogApi, failure } from './catalog.api';
import { WishlistStore } from './wishlist.store';
import type { CatalogPage, LoadState } from './catalog.models';
import { ProductCard } from '../ui/cards';
import { EmptyState } from '../ui/empty-state';
import { Button } from '../ui/button';
@Component({ selector: 'rip-wishlist-panel', imports: [RouterLink, ProductCard, EmptyState, Button], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<p class="note">Saved on this browser. Your wishlist is not linked to an account.</p>@if (!wishlist.slugs().length) {<rip-empty-state heading="Your wishlist is empty." message="Save published products using the heart on a product card or detail page." icon="heart" [compact]="true"/>} @else if (state().loading) {<p role="status">Loading saved products…</p>} @else if (state().error) {<p role="alert">{{ state().error }}</p>} @else if (state().data; as data) {<div class="grid">@for (product of data.items; track product.id) {<rip-product-card [product]="product"/>}</div>@if (data.items.length < wishlist.slugs().length) {<p class="note">Some saved products are no longer published and are hidden.</p>}}@if (wishlist.slugs().length) {<button class="clear" type="button" (click)="wishlist.clear()">Clear saved items</button>}<a ripButton tone="outline" routerLink="/products">Explore products</a>`,
  styles: `.note{font-size:.75rem;color:var(--sf-muted);line-height:1.8}.grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:1rem;margin:1.5rem 0}.clear{display:block;background:none;border:0;color:inherit;text-decoration:underline;min-height:44px;padding:.6rem 0;margin-bottom:1rem;font-size:.72rem}` })
export class WishlistPanel {
  readonly wishlist = inject(WishlistStore); readonly state = signal<LoadState<CatalogPage>>({ loading: false, data: null, error: null, status: 0 }); private readonly api = inject(CatalogApi); private readonly destroy = inject(DestroyRef);
  constructor() { effect(onCleanup => { const slugs = this.wishlist.slugs(); if (!slugs.length) return; this.state.set({ loading: true, data: null, error: null, status: 0 }); const subscription = this.api.products({ slug: slugs, pageSize: '48' }).pipe(takeUntilDestroyed(this.destroy)).subscribe({ next: data => this.state.set({ loading: false, data, error: null, status: 200 }), error: error => this.state.set(failure(error)) }); onCleanup(() => subscription.unsubscribe()); }); }
}
