import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal,computed,effect } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Button } from '../ui/button';
import { CategoryCard, CollectionCard, ProductCard } from '../ui/cards';
import { ImageFrame } from '../ui/image-frame';
import { EmptyState } from '../ui/empty-state';
import { OverlayState } from '../core/overlay-state';
import { CatalogApi, failure } from '../catalog/catalog.api';
import { CatalogSeo } from '../catalog/catalog.seo';
import { loaded, loading } from '../catalog/catalog.models';
import type { CatalogCard, CatalogHome, Collection, Category, LoadState } from '../catalog/catalog.models';
import { ContentStore } from '../content/content.store';
import {NewsletterSignup} from '../customer/newsletter-signup';
import {VideoHero} from './video-hero';
import {CAMPAIGN_MEDIA} from './hero-media';
import { Skeleton } from '../ui/skeleton';
import { DOCUMENT } from '@angular/common';
import {InstagramFeedSection} from './instagram-feed';
import {HappyCustomers} from './happy-customers';

@Component({ selector: 'rip-home', imports: [RouterLink, Button, CategoryCard, CollectionCard, ProductCard, ImageFrame, EmptyState, Skeleton, NewsletterSignup, VideoHero, InstagramFeedSection, HappyCustomers], changeDetection: ChangeDetectionStrategy.OnPush, templateUrl: './home.html', styleUrl: './home.scss' })
export class Home {
  readonly content=inject(ContentStore);readonly hero=computed(()=>this.content.data()?.banners.find(b=>b.content.placement==='Hero'));readonly promotions=computed(()=>this.content.data()?.banners.filter(b=>b.content.placement==='Promotion')||[]);
  readonly shell = inject(OverlayState); readonly catalog = signal<LoadState<CatalogHome>>(loading()); private readonly api = inject(CatalogApi); private readonly destroy = inject(DestroyRef);
  readonly more = signal<CatalogCard[]>([]);
  readonly merchandisingSizes='(max-width:767px) calc((100vw - 12px)/2), (max-width:1023px) calc((100vw - 52px)/2), (max-width:1199px) calc((100vw - 72px)/3), calc((100vw - 92px)/4)';
  readonly categorySizes='(max-width:767px) calc((100vw - 8px)/2), (max-width:1199px) calc((100vw - 20px)/3), calc((100vw - 50px)/6)';
  readonly browseCollections=signal<Collection[]>([]);
  readonly categoryTiles=computed(()=>{
    const home=this.catalog().data;const collections=[...(home?.featuredCollections||[]),...this.browseCollections()].filter((c,i,rows)=>rows.findIndex(r=>r.id===c.id)===i).slice(0,6);
    return [...collections.map(collection=>({id:collection.id,collection,category:null as Category|null})),...(home?.categories||[]).slice(0,Math.max(0,6-collections.length)).map(category=>({id:category.id,category,collection:null as Collection|null}))];
  });
  constructor() {
    const document=inject(DOCUMENT);
    // Discover the same responsive LCP image in the SSR head, before the body
    // and module preloads compete for bandwidth. Keep CMS and fallback sources
    // identical to the rendered image; clean up when leaving the home route.
    effect(onCleanup=>{
      const hero=this.hero();
      const sources=hero?[{href:hero.image!.url,srcset:this.content.sources(hero),media:null}]:[
        {href:CAMPAIGN_MEDIA.desktop.poster,srcset:CAMPAIGN_MEDIA.desktop.srcset,media:'(min-width:768px)'},
        {href:CAMPAIGN_MEDIA.mobile.poster,srcset:CAMPAIGN_MEDIA.mobile.srcset,media:'(max-width:767px)'}
      ];
      const existing=Array.from(document.head.querySelectorAll<HTMLLinkElement>('link[data-ripplers-hero-preload]'));
      const links=sources.map(source=>{const preload=existing.find(link=>link.getAttribute('media')===source.media)||document.createElement('link');preload.setAttribute('data-ripplers-hero-preload','');preload.rel='preload';preload.setAttribute('as','image');preload.href=source.href;preload.setAttribute('imagesrcset',source.srcset);preload.setAttribute('imagesizes','100vw');preload.setAttribute('fetchpriority','high');if(source.media)preload.setAttribute('media',source.media);document.head.insertBefore(preload,document.head.querySelector('style, link[rel="stylesheet"], script'));return preload;});
      existing.filter(link=>!links.includes(link)).forEach(link=>link.remove());
      onCleanup(()=>links.forEach(link=>link.parentNode?.removeChild(link)));
    });
    const seo=inject(CatalogSeo);effect(()=>{const data=this.content.data()?.site?.content;seo.update(data?.seoTitle||'Clothing & Streetwear in Pakistan',data?.seoDescription||'Explore The Ripplers clothing and streetwear collections in Pakistan. Discover the latest pieces, with prices in PKR.','/');});
    this.api.collections().pipe(takeUntilDestroyed(this.destroy)).subscribe({next:page=>this.browseCollections.set(page.items),error:()=>this.browseCollections.set([])});
    this.api.home().pipe(takeUntilDestroyed(this.destroy)).subscribe({ next: data => this.catalog.set(loaded(data)), error: error => this.catalog.set(failure(error)) });
    this.api.products({page:'2',pageSize:'4',sort:'newest'}).pipe(takeUntilDestroyed(this.destroy)).subscribe({next:page=>this.more.set(page.items),error:()=>this.more.set([])});
  }
}
