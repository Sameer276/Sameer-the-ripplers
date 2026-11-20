import { ChangeDetectionStrategy, Component, DestroyRef, RESPONSE_INIT, inject, signal, computed } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, map, of, startWith, Subject, switchMap, combineLatest, tap } from 'rxjs';
import { CatalogApi, failure } from './catalog.api';
import { CatalogSeo } from './catalog.seo';
import { imageSources, loaded, loading } from './catalog.models';
import type { CatalogCard, CatalogImage, CatalogProduct, LoadState } from './catalog.models';
import { ImageFrame } from '../ui/image-frame';
import { Skeleton } from '../ui/skeleton';
import { EmptyState } from '../ui/empty-state';
import { ProductCard } from '../ui/cards';
import { ProductSelection } from './product-selection';
import { Modal } from '../ui/modal';
import { Button } from '../ui/button';
import { Icon } from '../ui/icon';

@Component({ selector: 'rip-product-detail', imports: [RouterLink, ImageFrame, Skeleton, EmptyState, ProductCard, ProductSelection, Modal, Button, Icon], changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './product.html', styleUrl: './product.scss' })
export class ProductDetail {
  readonly state = signal<LoadState<CatalogProduct>>(loading()); readonly activeImage = signal(0); readonly zoom = signal(false); readonly sources = imageSources;
  readonly zoomScale = signal(1);
  readonly fit=computed(()=>this.state().data?.attributes?.find(a=>a.name.trim().toLowerCase()==='fit')?.value||'');
  readonly care=computed(()=>this.state().data?.attributes?.filter(a=>/^(fabric|material|care instructions|care)$/i.test(a.name.trim()))||[]);
  readonly composition=computed(()=>this.state().data?.attributes?.filter(a=>!/^(fabric|material|care instructions|care)$/i.test(a.name.trim()))||[]);
  private readonly api = inject(CatalogApi); private readonly route = inject(ActivatedRoute); private readonly seo = inject(CatalogSeo); private readonly destroy = inject(DestroyRef);
  private readonly response = inject(RESPONSE_INIT, { optional: true }); private readonly retry$ = new Subject<void>();
  constructor() {
    combineLatest([this.route.paramMap, this.retry$.pipe(startWith(undefined))]).pipe(switchMap(([params]) => this.api.product(params.get('slug') ?? '').pipe(map(loaded), catchError(error => of(failure<CatalogProduct>(error))), startWith(loading<CatalogProduct>()))),
      tap(state => { if (state.loading) return; this.activeImage.set(0); this.zoom.set(false); if (this.response && state.error) this.response.status = state.status;
        const product = state.data;
        this.seo.update(product?.seoTitle || product?.title || 'Product unavailable', product?.seoDescription || product?.description.slice(0, 160) || 'This product is not currently available.', `/products/${encodeURIComponent(this.route.snapshot.paramMap.get('slug') ?? '')}`, product ?? undefined);
      }), takeUntilDestroyed(this.destroy)).subscribe(state => this.state.set(state));
  }
  selectMedia(id: string | null): void { if (!id) {this.activeImage.set(0);return;} const index = this.state().data?.media.findIndex(image => image.id === id) ?? -1; if (index >= 0) this.activeImage.set(index); }
  gallerySizes(image:CatalogImage):string {
    const scale=image.width>0&&image.height>0?Math.max(1,(image.width/image.height)/(3/4)):1;
    return `(max-width:760px) ${(100*scale).toFixed(4)}vw, (max-width:1600px) ${(58*scale).toFixed(4)}vw, ${(910*scale).toFixed(2)}px`;
  }
  recommendationSizes(card:CatalogCard):string {
    // A square image covering a portrait frame paints wider than the frame.
    // Let srcset select enough real source pixels for that centered crop.
    const image=card.image,scale=image&&image.width>0&&image.height>0?Math.max(1,(image.width/image.height)/(3/4)):1;
    const size=(vw:number)=>(vw*scale).toFixed(4)+'vw';
    return `(min-width:1440px) ${size(20)}, (min-width:1024px) ${size(25)}, (min-width:768px) ${size(100/3)}, calc((100vw - 12px)/2)`;
  }
  private pointer:{x:number;y:number;id:number}|null=null;private suppressZoom=false;
  pointerStart(event:PointerEvent):void{if(event.pointerType==='touch'&&event.isPrimary)this.pointer={x:event.clientX,y:event.clientY,id:event.pointerId};}
  pointerEnd(event:PointerEvent):void{const start=this.pointer;this.pointer=null;if(!start||start.id!==event.pointerId)return;const x=event.clientX-start.x,y=event.clientY-start.y;if(Math.abs(x)>50&&Math.abs(x)>Math.abs(y)*1.3&&(this.state().data?.media.length||0)>1){this.moveImage(x<0?1:-1);this.suppressZoom=true;setTimeout(()=>this.suppressZoom=false,250);}}
  pointerCancel():void{this.pointer=null;}
  openZoom(event:Event):void{if(this.suppressZoom){event.preventDefault();this.suppressZoom=false;return;}this.zoomScale.set(1);this.zoom.set(true);}
  galleryKey(event:KeyboardEvent):void{if(event.key==='ArrowLeft'||event.key==='ArrowRight'){event.preventDefault();this.moveImage(event.key==='ArrowRight'?1:-1);}}
  retry(): void { this.retry$.next(); }
  moveImage(delta: number): void { const length = this.state().data?.media.length ?? 0; if (length) this.activeImage.set((this.activeImage() + delta + length) % length); }
}
