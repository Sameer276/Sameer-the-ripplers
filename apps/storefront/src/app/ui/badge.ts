import { ChangeDetectionStrategy, Component, input } from '@angular/core';
@Component({ selector: 'rip-store-badge', changeDetection: ChangeDetectionStrategy.OnPush,
  template: '<span [class.light]="light()"><ng-content /></span>',
  styles: 'span{display:inline-block;border:1px solid #e8e8e8;padding:.3rem .6rem;font-size:.58rem;font-weight:600;letter-spacing:.09em;text-transform:uppercase;line-height:1.3;background:#ffffffb8}.light{color:white;background:#0004;border-color:#fff6}' })
export class StoreBadge { readonly light = input(false); }
