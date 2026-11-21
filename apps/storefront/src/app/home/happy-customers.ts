import {DOCUMENT} from '@angular/common';
import {ChangeDetectionStrategy,Component,DestroyRef,ElementRef,afterNextRender,afterRenderEffect,inject,signal,viewChild} from '@angular/core';
import {HttpClient} from '@angular/common/http';
import {RouterLink} from '@angular/router';
import {firstValueFrom,timeout} from 'rxjs';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {CATALOG_ORIGIN} from '../catalog/catalog.tokens';
import {Icon} from '../ui/icon';
import {EmptyState} from '../ui/empty-state';
interface ReviewPhoto{id:string;imageUrl:string;displayOrder:number}
interface Review{ id:string;customerName:string;title:string;description:string;rating:number;imageUrl:string|null;images?:ReviewPhoto[];product:{id:string;name:string;slug:string;imageUrl:string|null}|null }
interface ReviewPage{items:Review[];page:number;totalItems:number;totalPages:number}
@Component({selector:'rip-happy-customers',imports:[RouterLink,Icon,EmptyState],changeDetection:ChangeDetectionStrategy.OnPush,templateUrl:'./happy-customers.html',styleUrl:'./happy-customers.scss'})
export class HappyCustomers{
 readonly photoIndices=signal<Record<string,number>>({});private touch:{x:number;y:number}|null=null;private swiped=false;
 readonly reviews=signal<Review[]>([]);readonly expanded=signal(new Set<string>());readonly total=signal(0);readonly first=signal(0);readonly loading=signal(true);readonly busy=signal(false);readonly error=signal('');readonly atStart=signal(true);readonly atEnd=signal(true);
 private readonly rail=viewChild<ElementRef<HTMLElement>>('rail');private readonly http=inject(HttpClient);private readonly origin=inject(CATALOG_ORIGIN);private readonly destroy=inject(DestroyRef);private readonly document=inject(DOCUMENT);private page=0;private pages=0;
 constructor(){
  afterNextRender(()=>{void this.load(1);const refresh=()=>{if(!this.document.hidden)void this.load(1);};this.document.addEventListener('visibilitychange',refresh);this.destroy.onDestroy(()=>this.document.removeEventListener('visibilitychange',refresh));});
  afterRenderEffect(onCleanup=>{const rail=this.rail()?.nativeElement;if(!rail)return;const resize=new ResizeObserver(()=>this.position());resize.observe(rail);onCleanup(()=>resize.disconnect());});
 }
 async load(page:number){if(this.busy())return;this.busy.set(true);this.error.set('');try{
  const data=await firstValueFrom(this.http.get<ReviewPage>(this.origin+'/api/v1/reviews',{params:{page,pageSize:12}}).pipe(timeout(10000),takeUntilDestroyed(this.destroy)));
  this.reviews.set(page===1?data.items:[...this.reviews(),...data.items.filter(r=>!this.reviews().some(existing=>existing.id===r.id))]);this.total.set(data.totalItems);this.page=data.page;this.pages=data.totalPages;
  if(page===1){this.first.set(0);this.rail()?.nativeElement.scrollTo({left:0,behavior:'instant'});}requestAnimationFrame(()=>this.position());
 }catch{this.error.set('Customer feedback is temporarily unavailable. Please try again.');}finally{this.loading.set(false);this.busy.set(false);}}
 position(){const rail=this.rail()?.nativeElement;if(!rail)return;const card=rail.querySelector<HTMLElement>('.review-card');const step=card?card.getBoundingClientRect().width+parseFloat(getComputedStyle(rail).columnGap):1;this.first.set(Math.max(0,Math.round(rail.scrollLeft/step)));this.atStart.set(rail.scrollLeft<=2);this.atEnd.set(rail.scrollLeft+rail.clientWidth>=rail.scrollWidth-2&&this.page>=this.pages);}
 async move(direction:number){
  const rail=this.rail()?.nativeElement;if(!rail)return;
  if(direction>0&&rail.scrollLeft+rail.clientWidth>=rail.scrollWidth-2&&this.page<this.pages){await this.load(this.page+1);requestAnimationFrame(()=>this.scroll(direction));}else this.scroll(direction);
 }
 private scroll(direction:number){const rail=this.rail()?.nativeElement;if(!rail)return;const gap=parseFloat(getComputedStyle(rail).columnGap);rail.scrollBy({left:direction*(rail.clientWidth+gap),behavior:matchMedia('(prefers-reduced-motion:reduce)').matches?'instant':'smooth'});}
 key(event:KeyboardEvent){if(event.target!==event.currentTarget)return;if(event.key==='ArrowRight'||event.key==='ArrowLeft'){event.preventDefault();void this.move(event.key==='ArrowRight'?1:-1);}}
 scrolled(){this.position();const rail=this.rail()?.nativeElement;if(rail&&rail.scrollLeft+rail.clientWidth>=rail.scrollWidth-16&&this.page<this.pages&&!this.busy())void this.load(this.page+1);}
 images(review:Review){return review.images??(review.imageUrl?[{id:review.id,imageUrl:review.imageUrl,displayOrder:0}]:[]);}
 photoIndex(review:Review){return Math.min(this.photoIndices()[review.id]||0,Math.max(0,this.images(review).length-1));}
 movePhoto(review:Review,direction:number){const count=this.images(review).length;if(count<2)return;this.photoIndices.update(current=>({...current,[review.id]:(this.photoIndex(review)+direction+count)%count}));}
 photoKey(review:Review,event:KeyboardEvent){if(event.key==='ArrowLeft'||event.key==='ArrowRight'){event.preventDefault();event.stopPropagation();this.movePhoto(review,event.key==='ArrowRight'?1:-1);}}
 photoStart(event:PointerEvent){this.swiped=false;this.touch=event.pointerType==='touch'?{x:event.clientX,y:event.clientY}:null;}
 photoEnd(review:Review,event:PointerEvent){const touch=this.touch;this.touch=null;if(!touch||this.images(review).length<2)return;const dx=event.clientX-touch.x,dy=event.clientY-touch.y;if(Math.abs(dx)>35&&Math.abs(dx)>Math.abs(dy)){this.swiped=true;event.preventDefault();this.movePhoto(review,dx<0?1:-1);}}
 photoCancel(){this.touch=null;}
 photoClick(event:MouseEvent){if(this.swiped){event.preventDefault();event.stopPropagation();this.swiped=false;}}
 counter(value:number){return String(value).padStart(2,'0');}
 toggleReview(id:string){this.expanded.update(current=>{const next=new Set(current);if(next.has(id))next.delete(id);else next.add(id);return next;});}
 stars(value:number){return '\u2605'.repeat(value)+'\u2606'.repeat(5-value);}
}
