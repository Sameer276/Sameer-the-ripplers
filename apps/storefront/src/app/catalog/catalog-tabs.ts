import {afterEveryRender,afterNextRender,ChangeDetectionStrategy,Component,DestroyRef,ElementRef,inject,input,signal,viewChild} from '@angular/core';
import {RouterLink} from '@angular/router';
import type {Category,Collection} from './catalog.models';
import {Icon} from '../ui/icon';
@Component({selector:'rip-catalog-tabs',imports:[RouterLink,Icon],changeDetection:ChangeDetectionStrategy.OnPush,templateUrl:'./catalog-tabs.html',styleUrl:'./catalog-tabs.scss'})
export class CatalogTabs {
 readonly categories=input<Category[]>([]);readonly collections=input<Collection[]>([]);readonly category=input('');readonly collection=input('');
 readonly rail=viewChild<ElementRef<HTMLElement>>('rail');readonly overflow=signal(false);readonly previous=signal(false);readonly next=signal(false);
 private activeKey='';
 constructor(){
  const destroy=inject(DestroyRef);
  afterNextRender(()=>{const rail=this.rail()?.nativeElement;if(!rail)return;const observer=new ResizeObserver(()=>this.measure());observer.observe(rail);destroy.onDestroy(()=>observer.disconnect());});
  afterEveryRender(()=>{
   const rail=this.rail()?.nativeElement;if(!rail)return;
   const key=this.category()+'|'+this.collection()+'|'+rail.childElementCount;
   if(key!==this.activeKey){this.activeKey=key;const active=rail.querySelector<HTMLElement>('[aria-current="page"]');if(active){const r=rail.getBoundingClientRect(),a=active.getBoundingClientRect();if(a.left<r.left+48||a.right>r.right-48)rail.scrollLeft+=a.left-r.left-48;}}
   this.measure();
  });
 }
 measure(){const rail=this.rail()?.nativeElement;if(!rail)return;this.overflow.set(rail.scrollWidth>rail.clientWidth+2);this.previous.set(rail.scrollLeft>2);this.next.set(rail.scrollLeft+rail.clientWidth<rail.scrollWidth-2);}
 scroll(direction:number){const rail=this.rail()?.nativeElement;if(!rail)return;rail.scrollBy({left:direction*Math.max(160,rail.clientWidth*.7),behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'instant':'smooth'});}
}
