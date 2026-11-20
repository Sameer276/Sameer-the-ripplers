import {afterNextRender,ChangeDetectionStrategy,Component,computed,DestroyRef,ElementRef,inject,signal,viewChild} from '@angular/core';
import {RouterLink} from '@angular/router';
import {CAMPAIGN_MEDIA} from './hero-media';

@Component({selector:'rip-video-hero',imports:[RouterLink],changeDetection:ChangeDetectionStrategy.OnPush,templateUrl:'./video-hero.html',styleUrl:'./video-hero.scss'})
export class VideoHero{
 readonly media=CAMPAIGN_MEDIA;readonly mobileView=signal(false);readonly videoAvailable=computed(()=>!!(this.mobileView()?this.media.mobile.src:this.media.desktop.src));
 readonly started=signal(false);readonly failed=signal(false);readonly ready=signal(false);
 private readonly video=viewChild.required<ElementRef<HTMLVideoElement>>('video');private readonly poster=viewChild.required<ElementRef<HTMLImageElement>>('poster');private readonly destroy=inject(DestroyRef);
 private mobile?:MediaQueryList;private motion?:MediaQueryList;private visible=true;private canAutoplay=false;private saveData=false;
 constructor(){afterNextRender(()=>{
  const video=this.video().nativeElement;this.mobile=matchMedia('(max-width:767px)');this.motion=matchMedia('(prefers-reduced-motion: reduce)');this.mobileView.set(this.mobile.matches);this.saveData=!!(navigator as Navigator&{connection?:{saveData?:boolean}}).connection?.saveData;this.ready.set(true);
  let timer:ReturnType<typeof setTimeout>|undefined;
  const schedule=()=>{timer=setTimeout(()=>{this.canAutoplay=true;void this.play();},300);};
  const preference=()=>{if(this.motion?.matches)this.video().nativeElement.pause();else void this.play();};
  const resize=()=>{this.mobileView.set(!!this.mobile?.matches);video.pause();video.removeAttribute('src');video.load();this.started.set(false);this.failed.set(false);void this.play();};
  const visibility=()=>{if(document.hidden)this.video().nativeElement.pause();else void this.play();};
  const observer=new IntersectionObserver(entries=>{this.visible=entries[0].isIntersecting;if(!this.visible)this.video().nativeElement.pause();else void this.play();},{threshold:.05});observer.observe(this.video().nativeElement);
  this.motion.addEventListener('change',preference);this.mobile.addEventListener('change',resize);document.addEventListener('visibilitychange',visibility);
  if(document.readyState==='complete')schedule();else window.addEventListener('load',schedule,{once:true});
  this.destroy.onDestroy(()=>{clearTimeout(timer);observer.disconnect();window.removeEventListener('load',schedule);this.motion?.removeEventListener('change',preference);this.mobile?.removeEventListener('change',resize);document.removeEventListener('visibilitychange',visibility);video.pause();});
 });}
 async play(){
  if(this.destroy.destroyed||!this.ready()||!this.videoAvailable()||(!this.canAutoplay||this.motion?.matches||this.saveData||!this.visible||document.hidden||this.failed()))return;
  const video=this.video().nativeElement;this.failed.set(false);video.muted=true;video.defaultMuted=true;
  const src=(this.mobileView()?this.media.mobile.src:this.media.desktop.src)!;
  video.poster=this.poster().nativeElement.currentSrc||this.poster().nativeElement.src;
  if(video.getAttribute('src')!==src){this.started.set(false);video.src=src;video.load();}
  try{await video.play();}catch{/* Keep the poster when autoplay is blocked. */}
 }
 onPlaying(){this.started.set(true);}
 onError(){this.failed.set(true);this.started.set(false);}
}


