import {ChangeDetectionStrategy,Component,DestroyRef,ElementRef,afterNextRender,effect,inject,input,output,signal,viewChild} from '@angular/core';
import {CatalogGridPreference} from './grid-preference';

@Component({selector:'rip-load-more',changeDetection:ChangeDetectionStrategy.OnPush,template:`<div #sentinel aria-hidden="true" class="sentinel"></div><div class="progress"><p role="status">Showing {{count()}} of {{total()}} products.@if(busy()){ Loading more…}@else if(!hasMore()){ All products in this selection are shown.}</p>@if(error()){<p role="alert">{{error()}}</p>}@if(hasMore()){<button type="button" [disabled]="busy()" (click)="manual()">{{error()?'Retry loading products':busy()?'Loading products…':'Load more products'}}</button>}</div>`,styles:`:host{display:block}.sentinel{height:1px}.progress{text-align:center;padding:24px 12px 36px;font-size:.75rem;color:var(--sf-muted)}p{line-height:1.6;margin:8px 0}button{min-height:44px;padding:12px 24px;background:white;color:var(--sf-ink);border:1px solid var(--sf-line);font:inherit}button:disabled{cursor:wait}`})
export class LoadMore {
 readonly count=input(0);readonly total=input(0);readonly hasMore=input(false);readonly busy=input(false);readonly error=input<string|null>(null);readonly request=output<void>();
 private readonly sentinel=viewChild.required<ElementRef<HTMLElement>>('sentinel');private readonly ready=signal(false);private readonly grid=inject(CatalogGridPreference);private automatic=0;private frame=0;
 constructor(){const destroy=inject(DestroyRef);let observer:IntersectionObserver|undefined;
  afterNextRender(()=>{this.ready.set(true);if('IntersectionObserver'in window){observer=new IntersectionObserver(entries=>{if(entries[0]?.isIntersecting)this.schedule();else this.automatic=0;},{rootMargin:'600px 0px'});observer.observe(this.sentinel().nativeElement);}destroy.onDestroy(()=>{observer?.disconnect();cancelAnimationFrame(this.frame);});});
  effect(()=>{this.count();this.busy();this.error();this.hasMore();this.grid.columns();if(this.ready())this.schedule();});
 }
 private schedule(){cancelAnimationFrame(this.frame);this.frame=requestAnimationFrame(()=>{const rect=this.sentinel().nativeElement.getBoundingClientRect();if(rect.top>innerHeight+600||rect.bottom< -600){this.automatic=0;return;}if(!this.busy()&&!this.error()&&this.hasMore()&&this.automatic<4){this.automatic++;this.request.emit();}});}
 manual(){this.automatic=0;this.request.emit();}
}
