import { Directive, input, HostBinding } from '@angular/core';
@Directive({ selector: 'a[ripButton],button[ripButton]', host: { class: 'sf-button' } })
export class Button {
  readonly tone = input<'dark' | 'light' | 'outline'>('dark');
  @HostBinding('attr.data-tone') get buttonTone(): string { return this.tone(); }
}
