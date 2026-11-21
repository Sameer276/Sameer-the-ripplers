import {DOCUMENT} from '@angular/common';
import {ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterNextRender, afterRenderEffect, computed, inject, signal, viewChild, viewChildren} from '@angular/core';
import {HttpClient} from '@angular/common/http';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {catchError, of, switchMap, timeout, timer} from 'rxjs';
import {CATALOG_ORIGIN} from '../catalog/catalog.tokens';
import {Icon} from '../ui/icon';
import {Modal} from '../ui/modal';

interface InstagramAsset {id:string;type:'IMAGE'|'VIDEO';url:string|null;thumbnailUrl:string|null}
interface InstagramPost {id:string;type:string;productType:string|null;caption:string;permalink:string;timestamp:string|null;assets:InstagramAsset[]}
interface InstagramFeed {username:string;profileUrl:string;status:string;updatedAt:string|null;posts:InstagramPost[]}
const unavailable:InstagramFeed={username:'theripplersclothing',profileUrl:'https://www.instagram.com/theripplersclothing/',status:'unavailable',updatedAt:null,posts:[]};

@Component({selector:'rip-instagram-feed',imports:[Icon,Modal],changeDetection:ChangeDetectionStrategy.OnPush,
  templateUrl:'./instagram-feed.html',styleUrl:'./instagram-feed.scss'})
export class InstagramFeedSection {
  readonly feed=signal<InstagramFeed>(unavailable);readonly loading=signal(true);
  readonly posts=computed(()=>this.feed().posts.filter(post=>post.type==='VIDEO'&&post.assets[0]?.type==='VIDEO'&&!!post.assets[0].url));
  readonly playing=signal<string|null>(null);readonly failed=signal(new Set<string>());
  readonly selectedId=signal<string|null>(null);
  readonly selected=computed(()=>this.posts().find(post=>post.id===this.selectedId())??null);
  readonly viewerIndex=computed(()=>this.posts().findIndex(post=>post.id===this.selectedId()));
  readonly viewerPlaying=signal(false);readonly viewerMuted=signal(false);readonly viewerError=signal(false);
  private readonly viewerVideo=viewChild<ElementRef<HTMLVideoElement>>('viewerVideo');
  private trigger:HTMLElement|null=null;
  readonly atStart=signal(true);readonly atEnd=signal(false);
  private readonly rail=viewChild<ElementRef<HTMLElement>>('rail');
  private readonly clips=viewChildren<ElementRef<HTMLVideoElement>>('clip');
  private readonly http=inject(HttpClient);private readonly origin=inject(CATALOG_ORIGIN);private readonly destroy=inject(DestroyRef);private readonly document=inject(DOCUMENT);
  private current:HTMLVideoElement|null=null;
  constructor(){
    // Below the fold: no Meta/API requests on the SSR/hero critical path.
    afterNextRender(()=>{
      const pause=()=>{if(this.document.hidden)this.pauseAll();};
      const motion=matchMedia('(prefers-reduced-motion: reduce)');const motionChanged=()=>{if(motion.matches)this.pauseAll();};
      this.document.addEventListener('visibilitychange',pause);motion.addEventListener('change',motionChanged);
      this.destroy.onDestroy(()=>{this.pauseAll();this.document.removeEventListener('visibilitychange',pause);motion.removeEventListener('change',motionChanged);});
      timer(0,15*60*1000).pipe(
        switchMap(()=>this.http.get<InstagramFeed>(this.origin+'/api/v1/instagram/feed').pipe(timeout(15000),catchError(()=>of(unavailable)))),
        takeUntilDestroyed(this.destroy)
      ).subscribe(feed=>{this.feed.set(feed);this.loading.set(false);});
    });
    afterRenderEffect(onCleanup=>{
      const clips=this.clips();
      if(this.current&&!clips.some(clip=>clip.nativeElement===this.current))this.pause();
      const observer=new IntersectionObserver(entries=>{for(const entry of entries)if(entry.intersectionRatio<.25&&(entry.target as HTMLVideoElement)===this.current)this.pause();},{threshold:[0,.25]});
      for(const clip of clips)observer.observe(clip.nativeElement);
      onCleanup(()=>observer.disconnect());
    });
    afterRenderEffect(onCleanup=>{
      const video=this.viewerVideo()?.nativeElement,post=this.selected();
      if(!video||!post)return;
      this.pause();let cancelled=false;
      // Opening/navigating the viewer is explicit activation, including reduced motion.
      void video.play().catch(()=>{if(!cancelled)this.viewerPlaying.set(false);});
      onCleanup(()=>{cancelled=true;video.pause();});
    });
  }
  label(post:InstagramPost){return post.productType==='REELS'?'Reel':'Video';}
  alt(post:InstagramPost){return post.caption?post.caption.slice(0,180):`The Ripplers Instagram ${this.label(post).toLowerCase()}`;}
  imageFailed(id:string){this.failed.update(current=>new Set([...current,id]));}
  hover(post:InstagramPost,video:HTMLVideoElement){
    if(this.selected())return;
    const connection=(navigator as Navigator&{connection?:{saveData?:boolean}}).connection;
    if(matchMedia('(hover:hover) and (pointer:fine)').matches&&!matchMedia('(prefers-reduced-motion: reduce)').matches&&!connection?.saveData)void this.play(post,video);
  }
  toggle(post:InstagramPost,video:HTMLVideoElement){if(this.current===video&&!video.paused)this.pause();else void this.play(post,video);}
  openViewer(post:InstagramPost,event:Event){
    this.trigger=event.currentTarget as HTMLElement;this.pause();this.viewerMuted.set(false);this.viewerError.set(false);this.selectedId.set(post.id);
  }
  closeViewer(){
    this.viewerVideo()?.nativeElement.pause();this.selectedId.set(null);this.viewerPlaying.set(false);
    const trigger=this.trigger;requestAnimationFrame(()=>{if(trigger?.isConnected)trigger.focus({preventScroll:true});});
  }
  moveViewer(direction:number){
    const next=this.posts()[this.viewerIndex()+direction];if(!next)return;
    this.viewerVideo()?.nativeElement.pause();this.viewerPlaying.set(false);this.viewerError.set(false);this.selectedId.set(next.id);
  }
  toggleViewer(){const video=this.viewerVideo()?.nativeElement;if(!video)return;if(video.paused)void video.play().catch(()=>this.viewerPlaying.set(false));else video.pause();}
  toggleSound(){this.viewerMuted.update(value=>!value);}
  viewerKey(event:KeyboardEvent){
    if(event.key==='ArrowDown'||event.key==='ArrowRight'){event.preventDefault();this.moveViewer(1);}
    if(event.key==='ArrowUp'||event.key==='ArrowLeft'){event.preventDefault();this.moveViewer(-1);}
  }
  private pauseAll(){this.pause();this.viewerVideo()?.nativeElement.pause();}
  leave(video:HTMLVideoElement){if(matchMedia('(hover:hover) and (pointer:fine)').matches&&this.current===video)this.pause();}
  private async play(post:InstagramPost,video:HTMLVideoElement){
    if(this.current&&this.current!==video)this.pause();this.current=video;
    if(!video.getAttribute('src'))video.src=post.assets[0].url!;
    video.muted=true;
    try{await video.play();}catch{if(this.current===video){this.playing.set(null);this.current=null;}}
  }
  pause(){this.current?.pause();this.current=null;this.playing.set(null);}
  started(id:string,video:HTMLVideoElement){if(this.current!==video){video.pause();return;}this.playing.set(id);}
  stopped(id:string){if(this.playing()===id)this.playing.set(null);}
  scroll(direction:number){
    const rail=this.rail()?.nativeElement;if(!rail)return;
    const cards=rail.querySelectorAll<HTMLElement>('.post');
    const pairs=matchMedia('(max-width:767px)').matches&&cards.length>2;
    const step=pairs?cards[2].offsetLeft-cards[0].offsetLeft:rail.clientWidth*.8;
    const left=pairs?(Math.round(rail.scrollLeft/step)+direction)*step:rail.scrollLeft+direction*step;
    rail.scrollTo({left,behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'instant':'smooth'});
  }
  position(){const rail=this.rail()?.nativeElement;if(!rail)return;this.atStart.set(rail.scrollLeft<=2);this.atEnd.set(rail.scrollLeft+rail.clientWidth>=rail.scrollWidth-2);}
  keyboard(event:KeyboardEvent){if(event.target!==event.currentTarget)return;if(event.key==='ArrowRight'||event.key==='ArrowLeft'){event.preventDefault();this.scroll(event.key==='ArrowRight'?1:-1);}}
}
