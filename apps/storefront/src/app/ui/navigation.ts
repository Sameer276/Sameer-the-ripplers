import { ChangeDetectionStrategy, Component, ElementRef, HostListener, inject, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from './icon';
import { ContentStore } from '../content/content.store';
import { CatalogMenu } from '../catalog/catalog-menu';
@Component({ selector: 'rip-store-navigation', imports: [RouterLink, Icon, CatalogMenu], changeDetection: ChangeDetectionStrategy.OnPush, templateUrl: './navigation.html', styleUrl: './navigation.scss' })
export class StoreNavigation {
  readonly content=inject(ContentStore);
  readonly mode = input<'desktop' | 'drawer'>('desktop'); readonly navigated = output<void>(); readonly expanded = signal(false);
  private readonly element: ElementRef<HTMLElement> = inject(ElementRef);
  close(): void { this.expanded.set(false); }
  onFocusOut(event: FocusEvent): void { if (!this.element.nativeElement.contains(event.relatedTarget as Node | null)) this.close(); }
  @HostListener('document:keydown.escape') onEscape(): void { if (this.expanded()) { this.close(); this.element.nativeElement.querySelector<HTMLButtonElement>('#shop-toggle')?.focus(); } }
}
