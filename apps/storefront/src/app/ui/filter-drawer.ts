import {DOCUMENT} from '@angular/common';
import {ChangeDetectionStrategy,Component,DestroyRef,ElementRef,afterNextRender,inject,input,signal,viewChild} from '@angular/core';
import {Icon} from './icon';
import {lockDocumentScroll} from './scroll-lock';
@Component({selector:'rip-filter-drawer',imports:[Icon],changeDetection:ChangeDetectionStrategy.OnPush,template:`<details #fallback (toggle)="toggle()"><summary role="button" [attr.aria-controls]="enhanced()?'catalog-filter-dialog':'catalog-filter-panel'" [attr.aria-haspopup]="enhanced()?'dialog':null"><rip-icon name="filter"/><span class="filter-label">Filters</span><span class="filter-mobile-label">Filters / Sort</span> @if(count()){<span>({{count()}})</span>}</summary><div #panel id="catalog-filter-panel" class="panel"><header><h2>FILTER</h2></header><ng-content/></div></details><dialog #dialog id="catalog-filter-dialog" aria-label="Filters" (close)="finish()" (cancel)="cancel($event)" (click)="outside($event)" (keydown)="trap($event)"><button class="close" type="button" aria-label="Close filters" (click)="close()"><rip-icon name="close"/></button></dialog>`,styleUrl:'./filter-drawer.scss'})
export class FilterDrawer {
 readonly count=input(0);readonly enhanced=signal(false);private readonly fallback=viewChild.required<ElementRef<HTMLDetailsElement>>('fallback');private readonly panel=viewChild.required<ElementRef<HTMLElement>>('panel');private readonly dialog=viewChild.required<ElementRef<HTMLDialogElement>>('dialog');private readonly document=inject(DOCUMENT);private readonly destroy=inject(DestroyRef);private release=()=>{};
 constructor(){afterNextRender(()=>{this.dialog().nativeElement.append(this.panel().nativeElement);this.enhanced.set(true);if(this.fallback().nativeElement.open)this.open();this.destroy.onDestroy(()=>this.release());});}
 toggle(){if(!this.enhanced())return;if(this.fallback().nativeElement.open)this.open();else this.close();}
 private open(){const dialog=this.dialog().nativeElement;if(dialog.open)return;this.release=lockDocumentScroll(this.document);dialog.showModal();}
 close(){this.release();this.fallback().nativeElement.open=false;this.dialog().nativeElement.close();}
 finish(){this.release();this.fallback().nativeElement.open=false;if(!this.destroy.destroyed)this.fallback().nativeElement.querySelector('summary')?.focus({preventScroll:true});}
 cancel(event:Event){event.preventDefault();this.close();}
 outside(event:MouseEvent){const dialog=this.dialog().nativeElement;if(event.target!==dialog)return;const r=dialog.getBoundingClientRect();if(event.clientX<r.left||event.clientX>r.right||event.clientY<r.top||event.clientY>r.bottom)this.close();}
 trap(event:KeyboardEvent){if(event.key!=='Tab')return;const nodes=Array.from(this.dialog().nativeElement.querySelectorAll<HTMLElement>('a[href],button:not([disabled]),input:not([disabled]),select:not([disabled]),textarea:not([disabled]),summary,[tabindex="0"]')).filter(n=>n.getClientRects().length);if(!nodes.length)return;event.preventDefault();const i=nodes.indexOf(this.document.activeElement as HTMLElement);nodes[(i+(event.shiftKey?-1:1)+nodes.length)%nodes.length].focus();}
}
