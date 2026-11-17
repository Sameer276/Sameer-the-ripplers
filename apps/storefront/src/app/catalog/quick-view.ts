import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, input, output, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CatalogApi, failure } from './catalog.api';
import { imageSources } from './catalog.models';
import type { CatalogProduct, LoadState } from './catalog.models';
import { Modal } from '../ui/modal';
import { ImageFrame } from '../ui/image-frame';
import { Skeleton } from '../ui/skeleton';
import { ProductSelection } from './product-selection';
@Component({ selector: 'rip-quick-view', imports: [Modal, ImageFrame, Skeleton, ProductSelection, RouterLink], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<rip-modal [label]="label()" [variant]="compact()?'bottom-sheet':'modal'" (closed)="closed.emit()">@if (state().data; as product) {<div class="quick-grid" [class.compact]="compact()"><rip-image-frame [src]="product.media[0]?.url ?? null" [srcset]="sources(product.media.at(0) ?? null)" sizes="(max-width: 600px) 100vw, 250px" [alt]="product.media[0]?.alt || product.title" [width]="product.media[0]?.width ?? 600" [height]="product.media[0]?.height ?? 800" [priority]="true"/><div><p class="sf-eyebrow">The Ripplers / {{label()}}</p><h2>{{ product.title }}</h2><rip-product-selection [product]="product" [quickAdd]="compact()" (addedToBag)="purchaseAdded()"/><a [routerLink]="['/products', product.slug]" (click)="frame().close()">View full product details →</a></div></div>} @else if (state().loading) {<p role="status">Loading product…</p><rip-skeleton/>} @else {<h2>Product unavailable</h2><p role="alert">{{ state().error }}</p>}</rip-modal>`,
  styles: `h2{font-size:1.6rem;letter-spacing:-.04em;font-weight:400}.quick-grid{display:grid;grid-template-columns:1fr;gap:1.5rem}rip-image-frame{aspect-ratio:3/4;max-height:260px}a{font-size:.8rem;min-height:44px;display:inline-flex;align-items:center}rip-skeleton{max-width:240px}.compact rip-image-frame{max-height:160px;max-width:120px}.compact h2{font-size:1.25rem}@media(max-width:767px){.quick-grid.compact{gap:12px}.compact>rip-image-frame{display:none}.compact h2{font-size:.85rem;line-height:1.5;letter-spacing:.02em;text-transform:uppercase;margin:0 44px 8px 0}.compact .sf-eyebrow{font-size:.6rem;margin:0 0 8px}.compact a{font-size:.7rem}}` })
export class QuickView {
  readonly addedToBag=output<void>();private closeTimer:ReturnType<typeof setTimeout>|undefined;
  purchaseAdded(){this.addedToBag.emit();this.closeTimer=setTimeout(()=>{if(!this.destroy.destroyed)this.frame().close();},1400);}
  readonly label=input('Quick view');readonly compact=input(false);
  readonly slug = input.required<string>(); readonly closed = output<void>(); readonly state = signal<LoadState<CatalogProduct>>({ loading: true, data: null, error: null, status: 0 });
  readonly sources = imageSources; readonly frame = viewChild.required(Modal); private readonly api = inject(CatalogApi); private readonly destroy = inject(DestroyRef);
  constructor() { this.destroy.onDestroy(()=>clearTimeout(this.closeTimer));effect(onCleanup => { const subscription = this.api.product(this.slug()).pipe(takeUntilDestroyed(this.destroy)).subscribe({ next: data => this.state.set({ loading: false, data, error: null, status: 200 }), error: error => this.state.set(failure(error)) }); onCleanup(() => subscription.unsubscribe()); }); }
}
