import { ChangeDetectionStrategy, Component, afterNextRender, DestroyRef, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {toSignal} from '@angular/core/rxjs-interop';
import {filter,map,startWith} from 'rxjs';
import { Icon } from './ui/icon';
import { StoreNavigation } from './ui/navigation';
import { StoreFooter } from './ui/footer';
import { StoreOverlay } from './ui/store-overlay';
import type { OverlayKind } from './core/overlay-kind';
import { StoreState } from './core/store-state';
import { OverlayState } from './core/overlay-state';
import { CartState } from './shopping/cart.state';
import {ContentStore} from './content/content.store';

@Component({ selector: 'rip-root', imports: [RouterLink, RouterLinkActive, RouterOutlet, Icon, StoreNavigation, StoreFooter, StoreOverlay], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<a class="skip-link" href="#main">Skip to content</a><div class="storefront" [class.home-hero]="homePage()">
    <div class="announcement" role="region" aria-label="Store announcement"><span>PAKISTAN / PKR</span><a routerLink="/" fragment="new-arrivals">@if(content.data()?.localTestMode){LOCAL TEST STORE / TEST ORDERS ONLY}@else{Explore The Ripplers — Pakistan / PKR}</a><span>CASH ON DELIVERY</span></div>
    <header class="store-header" [class.over-hero]="homePage()&&!scrolled()&&!overlay()"><div class="masthead sf-container"><div class="left-tools"><button type="button" class="icon-button menu-button" aria-label="Open menu" aria-haspopup="dialog" (click)="open('menu')"><rip-icon name="menu"/></button><button type="button" class="search-button" aria-label="Search products" aria-haspopup="dialog" (click)="open('search')"><rip-icon name="search"/><span>Search</span></button><span class="market-label">PAKISTAN</span></div>
    <a class="wordmark" routerLink="/">@if(content.data()?.site?.logo;as logo){<img [src]="logo.url" [width]="logo.width" [height]="logo.height" [alt]="content.business()?.logoAlt||store.brandName()" style="height:48px;width:auto;max-width:190px;object-fit:contain">}@else{{{ store.brandName().toUpperCase() }}}</a>
    <div class="right-tools"><button type="button" class="icon-button mobile-search" aria-label="Search products" aria-haspopup="dialog" (click)="open('search')"><rip-icon name="search"/></button><button type="button" class="icon-button desktop-tool" aria-label="Open wishlist" aria-haspopup="dialog" (click)="open('wishlist')"><rip-icon name="heart"/></button><button type="button" class="icon-button desktop-tool" aria-label="Open account" aria-haspopup="dialog" (click)="open('account')"><rip-icon name="user"/></button><button type="button" class="icon-button bag-button" [attr.aria-label]="'Open shopping bag, '+cart.count()+' items'" aria-haspopup="dialog" (click)="open('cart')"><rip-icon name="bag"/><span>{{cart.count()}}</span></button></div></div>@defer (hydrate on hover; hydrate on interaction) {<rip-store-navigation class="desktop-navigation"/>}</header>
    <main id="main" tabindex="-1"><router-outlet /></main>@defer (hydrate on viewport; hydrate on interaction) {<rip-store-footer (requested)="open($event)"/>}
    <nav class="mobile-bottom" aria-label="Quick navigation"><a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{exact:true}" ariaCurrentWhenActive="page" aria-label="Home"><rip-icon name="grid"/><span>Home</span></a><a routerLink="/collections" routerLinkActive="active" ariaCurrentWhenActive="page"><rip-icon name="box"/><span>Collections</span></a><button type="button" (click)="open('wishlist')"><rip-icon name="heart"/><span>Wishlist</span></button><button type="button" (click)="open('account')"><rip-icon name="user"/><span>Account</span></button></nav>
    @defer (when overlay()) {@if (overlay(); as kind) {<rip-store-overlay [kind]="kind" (closed)="overlay.set(null)"/>}}
  </div>`, styleUrl: './store-shell.scss' })
export class App {
  readonly store = inject(StoreState); readonly overlay = inject(OverlayState).active;
  readonly cart=inject(CartState);readonly content=inject(ContentStore);
  private readonly router=inject(Router);private readonly destroy=inject(DestroyRef);
  readonly homePage=toSignal(this.router.events.pipe(filter((event):event is NavigationEnd=>event instanceof NavigationEnd),map(event=>event.urlAfterRedirects.split(/[?#]/)[0]==='/'),startWith(this.router.url.split(/[?#]/)[0]==='/')),{requireSync:true});
  readonly scrolled=signal(false);
  constructor() { afterNextRender(() => {
    this.store.load();let frame:number|undefined;
    const update=()=>{frame=undefined;this.scrolled.set(window.scrollY>24);};
    const scroll=()=>{if(frame===undefined)frame=requestAnimationFrame(update);};
    update();window.addEventListener('scroll',scroll,{passive:true});
    this.destroy.onDestroy(()=>{window.removeEventListener('scroll',scroll);if(frame!==undefined)cancelAnimationFrame(frame);});
  }); }

  open(kind: OverlayKind): void { this.overlay.set(kind); }
}
