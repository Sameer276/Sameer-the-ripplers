import { ChangeDetectionStrategy, Component, input } from '@angular/core';
@Component({ selector: 'rip-image-frame', changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (src()) {<img [src]="src()" [style.--image-fit]="fit()" [style.--mobile-image-fit]="mobileFit()||fit()" [attr.srcset]="srcset() || null" [attr.sizes]="sizes()" [alt]="alt()" [width]="width()" [height]="height()" [attr.loading]="priority() ? 'eager' : 'lazy'" [attr.fetchpriority]="priority() ? 'high' : deprioritize() ? 'low' : 'auto'" decoding="async">} @else {<div class="art" [class]="'art art-' + variant()" role="img" [attr.aria-label]="alt()"><div class="cloth"></div><div class="plinth"></div><span>Image unavailable</span></div>}<ng-content />`,
  styles: `:host{display:block;position:relative;overflow:hidden;background:var(--sf-surface);isolation:isolate}img{width:100%;height:100%;object-fit:var(--image-fit,cover);object-position:center;display:block}.art{height:100%;min-height:120px;display:grid;place-items:center;background:var(--sf-surface);color:var(--sf-muted)}.cloth,.plinth{display:none}@media(max-width:767px){img{object-fit:var(--mobile-image-fit,var(--image-fit,cover))}}.art span{font-size:.65rem;letter-spacing:.08em;padding:1rem;text-align:center}` })
export class ImageFrame {
  readonly fit=input<'cover'|'contain'>('cover');readonly mobileFit=input<'cover'|'contain'|null>(null); readonly src = input<string | null>(null); readonly srcset = input(''); readonly sizes = input('100vw');
  readonly alt = input('Conceptual textile image placeholder. Not a product for sale.');
  readonly width = input(600); readonly height = input(800); readonly priority = input(false); readonly deprioritize = input(false); readonly variant = input(1);
}
