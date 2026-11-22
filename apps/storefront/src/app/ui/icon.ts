import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
const paths: Record<string, string> = {
  instagram: 'M7 3h10a4 4 0 0 1 4 4v10a4 4 0 0 1-4 4H7a4 4 0 0 1-4-4V7a4 4 0 0 1 4-4Zm9 9a4 4 0 1 1-8 0 4 4 0 0 1 8 0Zm1-5h.01',
  facebook: 'M14 21v-8h3l.5-4H14V7c0-1 .5-1.5 1.5-1.5H18V2.2L15.5 2C12 2 10 4 10 7v2H7v4h3v8',
  tiktok: 'M14 3h3a5 5 0 0 0 4 4v3a8 8 0 0 1-4-1v8a5 5 0 1 1-5-5v3a2 2 0 1 0 2 2V3Z',
  play: 'm9 5 11 7-11 7Z', pause: 'M8 5v14M16 5v14',
  volume: 'M11 5 6 9H3v6h3l5 4Zm4 3a6 6 0 0 1 0 8m3-11a10 10 0 0 1 0 14',
  volumeOff: 'M11 5 6 9H3v6h3l5 4Zm5 4 6 6m0-6-6 6',
  search: 'm21 21-4.8-4.8M19 10.5a8.5 8.5 0 1 1-17 0 8.5 8.5 0 0 1 17 0Z',
  heart: 'M20.8 4.6a5.5 5.5 0 0 0-7.8 0L12 5.7l-1.1-1.1a5.5 5.5 0 0 0-7.8 7.8L12 21l8.8-8.6a5.5 5.5 0 0 0 0-7.8Z',
  user: 'M20 21v-2a7 7 0 0 0-14 0v2ZM17 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0Z',
  bag: 'M5 7h14l1 14H4L5 7Zm4 0V5a3 3 0 0 1 6 0v2',
  arrow: 'M3 12h18m-6-6 6 6-6 6', upRight: 'M5 19 19 5M5 5h14v14',
  close: 'm5 5 14 14M5 19 19 5', menu: 'M3 6h18M3 12h18M3 18h18',
  chevron: 'm7 10 5 5 5-5', plus: 'M12 5v14M5 12h14',
  grid: 'M3 3h7v7H3ZM14 3h7v7h-7ZM3 14h7v7H3ZM14 14h7v7h-7Z',
  box: 'm12 3 9 5-9 5-9-5 9-5Zm-9 5v10l9 5 9-5V8M12 13v10M7 5.8l9 5',
  mail: 'M3 5h18v14H3Zm0 0 9 8 9-8', check: 'm5 12 4 4L19 6',
  info: 'M12 11v6m0-10v.5M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0Z'
  ,filter: 'M3 6h18M3 12h18M3 18h18M7 3v6M16 9v6M10 15v6'
};
@Component({ selector: 'rip-icon', changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<svg viewBox="0 0 24 24" [attr.fill]="filled()?'currentColor':'none'" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path [attr.d]="path()" /></svg>`,
  styles: ':host{display:inline-flex;width:1.35rem;height:1.35rem;flex-shrink:0}svg{width:100%;height:100%}' })
export class Icon { readonly name = input('arrow'); readonly filled = input(false); readonly path = computed(() => paths[this.name()] ?? paths['arrow']); }
