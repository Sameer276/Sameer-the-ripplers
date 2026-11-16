import { ChangeDetectionStrategy, Component, ElementRef, HostListener, computed, inject, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from './icon';
import { ContentStore } from '../content/content.store';
import { CatalogMenu, CatalogNavigationData, matchesGroup, type CatalogMenuGroup } from '../catalog/catalog-menu';
@Component({ selector: 'rip-store-navigation', imports: [RouterLink, Icon, CatalogMenu], changeDetection: ChangeDetectionStrategy.OnPush, templateUrl: './navigation.html', styleUrl: './navigation.scss' })
export class StoreNavigation {
  readonly content=inject(ContentStore);
  readonly mode = input<'desktop' | 'drawer'>('desktop'); readonly navigated = output<void>(); readonly expanded = signal(false);
  readonly catalog=inject(CatalogNavigationData);readonly group=signal<CatalogMenuGroup>('all');
  readonly hasTops=computed(()=>[...this.catalog.categories(),...this.catalog.collections()].some(c=>matchesGroup(c.name,'tops')));
  readonly hasBottoms=computed(()=>[...this.catalog.categories(),...this.catalog.collections()].some(c=>matchesGroup(c.name,'bottoms')));
  readonly sale=computed(()=>this.catalog.discounted()?this.catalog.collections().find(c=>/sale|friday/i.test(c.name+' '+c.slug)):undefined);
  show(group:CatalogMenuGroup){this.group.set(group);this.expanded.set(true);}
  hover(group:CatalogMenuGroup,event:MouseEvent){
    // Use bubbling mouseover for first-hover hydration/replay. Suppress
    // compatibility mouse events on touch devices so a tap toggles only once.
    const touch=(event as MouseEvent&{sourceCapabilities?:{firesTouchEvents:boolean}}).sourceCapabilities?.firesTouchEvents;
    if(!touch&&typeof matchMedia==='function'&&matchMedia('(hover: hover)').matches)this.show(group);
  }
  private readonly element: ElementRef<HTMLElement> = inject(ElementRef);
  close(): void { this.expanded.set(false); }
  onFocusOut(event: FocusEvent): void { if (!this.element.nativeElement.contains(event.relatedTarget as Node | null)) this.close(); }
  @HostListener('document:keydown.escape') onEscape(): void { if (this.expanded()) { const trigger=this.element.nativeElement.querySelector<HTMLButtonElement>('button[aria-expanded="true"]');this.close();trigger?.focus(); } }
}
