import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { SITE_ORIGIN } from './catalog.tokens';
import type { CatalogProduct } from './catalog.models';

@Injectable({ providedIn: 'root' })
export class CatalogSeo {
  private readonly document = inject(DOCUMENT); private readonly title = inject(Title); private readonly meta = inject(Meta);
  private readonly origin = inject(SITE_ORIGIN);
  update(title: string, description: string, path: string, product?: CatalogProduct): void {
    const name = title.endsWith(' | The Ripplers') ? title : `${title} | The Ripplers`, canonical = new URL(path, this.origin).href;
    this.title.setTitle(name);this.meta.removeTag('name="robots"');this.meta.updateTag({name:'twitter:card',content:'summary_large_image'});this.meta.updateTag({name:'twitter:title',content:name});this.meta.updateTag({name:'twitter:description',content:description});
    this.meta.updateTag({ name: 'description', content: description });
    this.meta.updateTag({ property: 'og:title', content: name });
    this.meta.updateTag({ property: 'og:description', content: description });
    this.meta.updateTag({ property: 'og:url', content: canonical });
    this.meta.updateTag({ property: 'og:type', content: product ? 'product' : 'website' });
    let link = this.document.querySelector<HTMLLinkElement>('link[rel="canonical"]');
    if (!link) { link = this.document.createElement('link'); link.rel = 'canonical'; this.document.head.appendChild(link); }
    link.href = canonical;
    this.document.getElementById('catalog-structured-data')?.remove();
    this.document.getElementById('catalog-media-preconnect')?.remove();
    this.meta.removeTag('property="og:image"');
    if (!product || !product.media.length || !product.variants.length) return;
    const mediaOrigin = new URL(product.media[0].url).origin;
    if (mediaOrigin !== this.origin) { const connection = this.document.createElement('link'); connection.id = 'catalog-media-preconnect'; connection.rel = 'preconnect'; connection.href = mediaOrigin; this.document.head.appendChild(connection); }
    this.meta.updateTag({ property: 'og:image', content: product.media[0].url });
    const prices = product.variants.map(variant => variant.price);
    const data = { '@context': 'https://schema.org', '@type': 'Product', name: product.title, description: product.description,
      image: product.media.map(image => image.url), url: canonical,
      offers: { '@type': 'AggregateOffer', priceCurrency: 'PKR', lowPrice: Math.min(...prices), highPrice: Math.max(...prices), offerCount: prices.length,
        availability: product.variants.some(variant => variant.available) ? 'https://schema.org/InStock' : 'https://schema.org/OutOfStock', url: canonical } };
    const script = this.document.createElement('script'); script.id = 'catalog-structured-data'; script.type = 'application/ld+json';
    script.textContent = JSON.stringify(data).replace(/</g, '\\u003c'); this.document.head.appendChild(script);
  }
}
