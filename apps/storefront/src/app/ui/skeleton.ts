import { ChangeDetectionStrategy, Component } from '@angular/core';
@Component({ selector: 'rip-skeleton', changeDetection: ChangeDetectionStrategy.OnPush,
  template: '<div class="image"></div><div class="line"></div><div class="line short"></div>',
  host: { 'aria-hidden': 'true' }, styles: `:host{display:block}.image{aspect-ratio:var(--skeleton-image-ratio,3/4);background:#eeeeee}.line{height:7px;width:70%;margin-top:1rem;background:#eeeeee}.short{width:36%;margin:.6rem 0 1rem}:host{animation:pulse 1.6s ease-in-out infinite}@keyframes pulse{50%{opacity:.5}}` })
export class Skeleton {}
