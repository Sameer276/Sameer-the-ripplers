import {DestroyRef,Injectable,afterNextRender,computed,inject,signal} from '@angular/core';
@Injectable({providedIn:'root'})
export class CatalogGridPreference {
 private readonly width=signal<number|null>(null);private readonly requested=signal<number|null>(null);
 readonly ready=computed(()=>this.width()!==null);
 readonly columns=computed(()=>{const width=this.width();if(width===null)return null;const limit=width<768?2:width<1200?3:4;return Math.min(this.requested()??(width<1024?2:width<1200?3:4),limit);});
 readonly sizes=computed(()=>{const cols=this.columns();if(cols===null)return '(max-width:767px) calc((100vw - 24px)/2), (max-width:1023px) calc((100vw - 6px)/2), (max-width:1199px) calc((100vw - 12px)/3), calc((100vw - 18px)/4)';return `calc((100vw - ${this.width()!<768?16+(cols-1)*8:(cols-1)*6}px)/${cols})`;});
 constructor(){const destroy=inject(DestroyRef);afterNextRender(()=>{try{const value=Number(localStorage.getItem('ripplers.catalog.columns'));if([2,3,4].includes(value))this.requested.set(value);}catch{}const update=()=>this.width.set(innerWidth);update();window.addEventListener('resize',update,{passive:true});destroy.onDestroy(()=>window.removeEventListener('resize',update));});}
 select(value:number){if(![2,3,4].includes(value))return;this.requested.set(value);try{localStorage.setItem('ripplers.catalog.columns',String(value));}catch{}}
}
