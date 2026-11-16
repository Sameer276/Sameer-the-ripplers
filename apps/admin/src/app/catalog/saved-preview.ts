import { AfterViewInit, ChangeDetectionStrategy, Component, ElementRef, input, output, viewChild } from '@angular/core';
import type { Location, ProductView, Variant } from './api';

@Component({
 selector:'rip-saved-product-preview',changeDetection:ChangeDetectionStrategy.OnPush,
 template:`<dialog #dialog aria-labelledby="saved-product-preview-title" (close)="closed.emit()">
 <header><div><p class="muted">THE RIPPLERS · STAFF PREVIEW</p><h2 id="saved-product-preview-title">Private saved product preview</h2></div><button type="button" class="button secondary" (click)="dismiss()" autofocus>Close preview</button></header>
 <p>Saved product details. Drafts remain hidden from customers.</p>
 @let product=view().data;
 <div class="preview-grid"><section aria-label="Saved product images"><h3>Images</h3><div class="preview-images">@for(image of view().media;track image.id){<figure>@if(image.url){<img [src]="image.url" [alt]="image.altText||product.title" [width]="image.width" [height]="image.height" [attr.loading]="$first?'eager':'lazy'">}@else{<p class="muted">Image preview unavailable.</p>}<figcaption>{{image.altText||'Alt text not supplied'}}@if($first){ · Primary image}</figcaption></figure>}@empty{<p class="muted">No images uploaded.</p>}</div></section>
 <section aria-label="Saved product details"><h3>{{product.title}}</h3><p class="badge">{{product.status===0?'Draft':product.status===1?'Active':'Archived'}}</p><p class="plain-text">{{product.description||'No description supplied.'}}</p>
 @if(product.vendor){<p>Vendor: {{product.vendor}}</p>}@if(product.productType){<p>Type: {{product.productType}}</p>}
 @if(product.tags.length){<p>Tags: {{product.tags.join(', ')}}</p>}
 @if(product.attributes?.length){<dl>@for(attribute of product.attributes;track attribute.name){<dt>{{attribute.name}}</dt><dd class="plain-text">{{attribute.value}}</dd>}</dl>}
 @if(product.sizeGuide){<h4>Size guide</h4><p class="plain-text">{{product.sizeGuide}}</p>}
 <h4>Search engine listing</h4><p class="preview-seo-title">{{product.seoTitle||product.title}}</p><p class="plain-text">{{product.seoDescription||'No SEO description supplied.'}}</p><p class="muted">/products/{{product.slug}}</p></section></div>
 <section aria-label="Saved variants"><h3>Variant prices and stock</h3><p class="muted">Stock is shown per saved location. Storefront availability also depends on publication and enabled stock locations.</p>
 <div class="preview-table" role="region" aria-label="Saved variant table" tabindex="0"><table><caption>Saved variants</caption><thead><tr><th scope="col">Options</th><th scope="col">SKU</th><th scope="col">Price</th><th scope="col">Compare-at</th><th scope="col">Weight</th><th scope="col">Saved available stock</th></tr></thead><tbody>@for(variant of product.variants;track variant.id){<tr><th scope="row">{{options(variant)}}</th><td>{{variant.sku||'Not supplied'}}</td><td>{{money(variant.price)}}</td><td>{{variant.compareAtPrice===null?'—':money(variant.compareAtPrice)}}</td><td>{{variant.physical?(variant.weightKg===null?'Not configured':variant.weightKg+' kg'):'Not physical'}}</td><td>@if(!variant.trackInventory){Inventory tracking off}@else{@for(stock of variant.stock;track stock.locationId){<p>{{locationName(stock.locationId)}}: {{stock.available}} available</p>}@empty{No stock recorded}}</td></tr>}</tbody></table></div></section>
 <p class="muted">This private review is a saved-data preview. Review the customer-facing layout after approved publication. Purchasing is unavailable in this preview.</p>
 </dialog>`,
 styles:`dialog{width:min(1040px,calc(100vw - 24px));max-height:calc(100dvh - 32px);box-sizing:border-box;margin:auto;padding:24px;border:1px solid #d8ddd0;border-radius:12px;background:#fff;color:#171c15;overflow:auto;box-shadow:0 12px 60px #0004}dialog::backdrop{background:#1118}header{display:flex;align-items:start;justify-content:space-between;gap:16px}header p{font-size:10px;letter-spacing:.12em}h2{font-size:21px;margin:8px 0}h3{font-size:18px}h4{font-size:14px}p,td,th,dt,dd,figcaption,caption{font-size:13px;line-height:1.6}.preview-grid{display:grid;grid-template-columns:1fr 1fr;gap:28px}.preview-images{display:grid;grid-template-columns:1fr 1fr;gap:12px}figure{margin:0;min-width:0}img{display:block;width:100%;height:auto;max-height:340px;object-fit:contain;background:#f4f4f0}figcaption{margin-top:8px}.plain-text{white-space:pre-line;overflow-wrap:anywhere}dt{font-weight:600}dd{margin:0 0 12px}.preview-seo-title{color:#23479c}.preview-table{overflow:auto;border:1px solid #d8ddd0;border-radius:6px}table{width:100%;border-collapse:collapse}th,td{padding:10px;text-align:left;border-bottom:1px solid #e6e8e1;vertical-align:top}td p{margin:0 0 5px}caption{text-align:left;padding:10px;font-weight:600}@media(max-width:700px){dialog{padding:16px}.preview-grid{grid-template-columns:1fr;gap:8px}header{flex-wrap:wrap}}`
})
export class SavedProductPreview implements AfterViewInit {
 readonly view=input.required<ProductView>();readonly locations=input<Location[]>([]);readonly closed=output<void>();
 private readonly dialog=viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
 private readonly format=new Intl.NumberFormat('en-PK',{maximumFractionDigits:2});
 ngAfterViewInit():void{this.dialog().nativeElement.showModal();}
 dismiss():void{this.dialog().nativeElement.close();}
 money(value:number):string{return 'PKR '+this.format.format(value);}
 options(variant:Variant):string{return Object.entries(variant.options).map(([name,value])=>name+': '+value).join(' / ')||'Default variant';}
 locationName(id:string):string{return this.locations().find(location=>location.id===id)?.name??'Stock location';}
}
