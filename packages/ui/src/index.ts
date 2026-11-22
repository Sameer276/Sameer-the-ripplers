import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'rip-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '<section><h2>{{ heading() }}</h2><ng-content /></section>',
  styles: `:host { display: block; } section { padding: var(--space-6); background: var(--color-surface); border: 1px solid var(--color-line); border-radius: var(--radius-card); box-shadow: var(--shadow-card); } h2 { margin: 0 0 var(--space-4); font-size: 1rem; }`
})
export class PanelComponent { readonly heading = input.required<string>(); }

@Component({
  selector: 'rip-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '<span><ng-content /></span>',
  styles: `span { display: inline-block; padding: 0.2rem 0.65rem; border-radius: 2rem; background: var(--color-warning-bg); color: var(--color-warning-ink); font-size: 0.75rem; font-weight: 600; }`
})
export class BadgeComponent {}

export {swatchColor} from './color';

export {ContentBody} from './content-body';
