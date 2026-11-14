import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal, viewChild, DestroyRef } from '@angular/core';
import { NavigationStart, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import { Modal } from './modal';
import { Icon } from './icon';
import { EmptyState } from './empty-state';
import { StoreNavigation } from './navigation';
import { Button } from './button';
import { WishlistPanel } from '../catalog/wishlist-panel';
import type { OverlayKind } from '../core/overlay-kind';
import { ContentStore } from '../content/content.store';
import { CartPanel } from '../shopping/cart-panel';
const copy: Record<OverlayKind, { title: string; message: string }> = {
  menu: { title: 'Menu', message: '' }, search: { title: 'Find your next favourite.', message: '' }, wishlist: { title: 'Your wishlist', message: '' },
  cart: { title: 'Your shopping bag', message: '' },
  account: { title: 'Your account', message: 'Customer sign-in is not connected to this storefront yet. You can browse the catalog without an account.' },
  newsletter: { title: 'Updates, when we’re ready.', message: 'Newsletter sign-up is coming soon. No email address is collected or saved in this preview.' },
  shipping: { title: 'Shipping information', message: 'Delivery coverage, charges and timelines will appear here once confirmed. No shipping rates have been published yet.' },
  returns: { title: 'Returns & exchanges', message: 'Our approved return and exchange policy will be published here before shopping opens.' },
  privacy: { title: 'Privacy', message: 'The approved privacy policy is awaiting publication. This is a content placeholder, not the store’s confirmed policy.' },
  terms: { title: 'Terms & conditions', message: 'Approved terms and conditions will be published before shopping opens. This is a content placeholder.' },
  contact: { title: 'Get in touch', message: 'Official contact details are awaiting confirmation. No phone number, address or email has been published yet.' },
  about: { title: 'About The Ripplers', message: 'A fashion storefront for Pakistan, with prices in PKR and Cash on Delivery. Our approved brand story is still being prepared.' }
};
@Component({ selector: 'rip-store-overlay', imports: [Modal, Icon, EmptyState, StoreNavigation, Button, RouterLink, WishlistPanel,CartPanel], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<rip-modal [label]="content().title" [variant]="kind() === 'menu' ? 'drawer-left' : kind() === 'cart' || kind() === 'wishlist' ? 'drawer-right' : 'modal'" (closed)="closed.emit()">
    @if (kind() === 'menu') {<p class="sf-eyebrow">The Ripplers / Explore</p><h2>Explore the catalog.</h2><rip-store-navigation mode="drawer" (navigated)="dismiss()"/><div class="drawer-foot"><span>PAKISTAN / PKR</span><p>Browse published categories and collections.</p></div>}
    @else if (kind() === 'search') {<p class="sf-eyebrow">The Ripplers / Search</p><h2>{{ content().title }}</h2><form action="/search" method="get" (submit)="search($event)"><label for="store-search">Search products</label><div class="search-box"><input #searchInput id="store-search" type="search" name="q" placeholder="What are you looking for?" autocomplete="off" maxlength="100" required autofocus [value]="query()" (input)="query.set(searchInput.value)"><button type="submit" aria-label="Submit product search"><rip-icon name="arrow"/></button></div></form><p class="search-status">Search published product names and descriptions. Refine results by size, color, price and availability.</p><a routerLink="/products" class="text-link" (click)="dismiss()">Explore all products <rip-icon name="arrow"/></a>}
    @else if (kind() === 'wishlist') {<p class="sf-eyebrow">The Ripplers</p><h2>{{ content().title }}</h2>@defer (when kind() === 'wishlist') {<rip-wishlist-panel/>}}
    @else if(kind()==='cart'){<p class="sf-eyebrow">The Ripplers</p><h2>{{content().title}}</h2>@defer(when kind()==='cart'){<rip-cart-panel [compact]="true"/>}}
    @else if(kind()==='account'){<h2>Your account</h2><p>Sign in, manage delivery addresses and view your private order history. Guest checkout remains available.</p><a ripButton [href]="site.secure('/account')">Open secure account</a>}
    @else if(kind()==='newsletter'){<h2>Newsletter preferences</h2><a ripButton [href]="site.secure('/newsletter')">Manage newsletter consent</a>}
    @else {<p class="sf-eyebrow">The Ripplers</p><h2>{{ content().title }}</h2><rip-empty-state [heading]="kind() === 'cart' ? 'Nothing in your bag just yet.' : 'Coming soon'" [message]="content().message" [icon]="kind() === 'account' ? 'user' : kind() === 'newsletter' ? 'mail' : kind() === 'cart' ? 'bag' : 'info'" [compact]="true"/><a ripButton routerLink="/products" (click)="dismiss()">Continue exploring <rip-icon name="arrow"/></a>}
  </rip-modal>`,
  styles: `h2{font-size:clamp(1.7rem,4vw,2.3rem);font-weight:400;letter-spacing:-.05em;margin:0 0 2rem}.sf-eyebrow{margin-bottom:.7rem}.drawer-foot{margin-top:3rem;font-size:.62rem;color:var(--sf-muted)}.drawer-foot span{letter-spacing:.1em}.drawer-foot p{font-size:.75rem;margin-top:.7rem}form label{font-size:.7rem;display:block;margin-bottom:.6rem}.search-box{display:flex;border-bottom:1px solid var(--sf-ink)}input{min-width:0;flex:1;border:0;background:none;padding:.8rem 0;font-size:1rem;color:inherit;outline-offset:0}form button{width:48px;min-height:48px;background:none;border:0;color:inherit}.search-status{margin:1.5rem 0;font-size:.8rem;min-height:90px;color:var(--sf-muted);line-height:1.8}.text-link{display:inline-flex;gap:1rem;align-items:center;min-height:44px;font-size:.8rem}` })
export class StoreOverlay {
  readonly site=inject(ContentStore);
  readonly kind = input.required<OverlayKind>(); readonly closed = output<void>(); readonly query = signal(''); readonly content = computed(() => copy[this.kind()]);
  private readonly router = inject(Router); private readonly frame = viewChild.required(Modal);
  constructor() { this.router.events.pipe(filter(event => event instanceof NavigationStart), takeUntilDestroyed(inject(DestroyRef))).subscribe(() => this.dismiss()); }
  dismiss(): void { this.frame().close(); }
  search(event: Event): void { event.preventDefault(); const query = this.query().trim(); if (query) { this.dismiss(); void this.router.navigate(['/search'], { queryParams: { q: query } }); } }
}
