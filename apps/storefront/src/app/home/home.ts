import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal,computed,effect } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Button } from '../ui/button';
import { Icon } from '../ui/icon';
import { CategoryCard, CollectionCard, ProductCard } from '../ui/cards';
import { ImageFrame } from '../ui/image-frame';
import { EmptyState } from '../ui/empty-state';
import { StoreBadge } from '../ui/badge';
import { OverlayState } from '../core/overlay-state';
import { CatalogApi, failure } from '../catalog/catalog.api';
import { CatalogSeo } from '../catalog/catalog.seo';
import { loaded, loading } from '../catalog/catalog.models';
import type { CatalogHome, LoadState } from '../catalog/catalog.models';
import { ContentStore } from '../content/content.store';
import { Skeleton } from '../ui/skeleton';
import { DOCUMENT } from '@angular/common';

@Component({ selector: 'rip-home', imports: [RouterLink, Button, Icon, CategoryCard, CollectionCard, ProductCard, ImageFrame, EmptyState, StoreBadge, Skeleton], changeDetection: ChangeDetectionStrategy.OnPush, templateUrl: './home.html', styleUrl: './home.scss' })
export class Home {
  readonly content=inject(ContentStore);readonly hero=computed(()=>this.content.data()?.banners.find(b=>b.content.placement==='Hero'));readonly promotions=computed(()=>this.content.data()?.banners.filter(b=>b.content.placement==='Promotion')||[]);
  readonly shell = inject(OverlayState); readonly catalog = signal<LoadState<CatalogHome>>(loading()); private readonly api = inject(CatalogApi); private readonly destroy = inject(DestroyRef);
  constructor() {
    const document=inject(DOCUMENT);
    // Discover the same responsive LCP image in the SSR head, before the body
    // and module preloads compete for bandwidth. Keep CMS and fallback sources
    // identical to the rendered image; clean up when leaving the home route.
    effect(onCleanup=>{
      const hero=this.hero();
      const preload=document.querySelector<HTMLLinkElement>('link[data-ripplers-hero-preload]')??document.createElement('link');
      preload.setAttribute('data-ripplers-hero-preload','');preload.rel='preload';preload.setAttribute('as','image');
      preload.href=hero?.image?.url??'/images/material-study-1536.webp';
      preload.setAttribute('imagesrcset',hero?this.content.sources(hero):'/images/material-study-640.webp 640w, /images/material-study-1024.webp 1024w, /images/material-study-1536.webp 1536w');
      preload.setAttribute('imagesizes','100vw');preload.setAttribute('fetchpriority','high');
      // Keep charset/base/viewport ahead of responsive image selection. Use
      // attributes/DOM Level 2 methods supported by Angular's server DOM.
      document.head.insertBefore(preload,document.head.querySelector('style, link[rel="stylesheet"], script'));
      onCleanup(()=>preload.parentNode?.removeChild(preload));
    });
    const seo=inject(CatalogSeo);effect(()=>{const data=this.content.data()?.site?.content;seo.update(data?.seoTitle||'A first look',data?.seoDescription||'Explore The Ripplers, a fashion storefront for Pakistan. Published collections and products in PKR.','/');});
    this.api.home().pipe(takeUntilDestroyed(this.destroy)).subscribe({ next: data => this.catalog.set(loaded(data)), error: error => this.catalog.set(failure(error)) });
  }
}
