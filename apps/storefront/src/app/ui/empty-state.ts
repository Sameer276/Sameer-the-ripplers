import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from './icon';
@Component({ selector: 'rip-empty-state', imports: [Icon], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div [class.compact]="compact()"><rip-icon [name]="icon()"/>@if(headingLevel()===2){<h2>{{heading()}}</h2>}@else{<h3>{{ heading() }}</h3>}<p>{{ message() }}</p><ng-content /></div>`,
  styles: `div{padding:3rem 1.5rem;text-align:center;border:1px solid var(--sf-line);background:var(--sf-paper)}rip-icon{width:1.7rem;height:1.7rem;color:var(--sf-muted);margin-bottom:1rem}:is(h2,h3){font-size:1.1rem;font-weight:400;letter-spacing:-.02em;margin:0 0 .6rem}p{font-size:.8rem;color:var(--sf-muted);max-width:32rem;margin:0 auto 1rem;line-height:1.7}.compact{padding:2rem 1rem;border:0;background:transparent}.compact :is(h2,h3){font-size:1rem}` })
export class EmptyState { readonly heading = input.required<string>(); readonly headingLevel=input<2|3>(3);readonly message = input(''); readonly icon = input('box'); readonly compact = input(false); }
