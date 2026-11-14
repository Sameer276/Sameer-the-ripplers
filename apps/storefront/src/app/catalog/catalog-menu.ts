import { ChangeDetectionStrategy, Component, DestroyRef, inject, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin } from 'rxjs';
import { CatalogApi } from './catalog.api';
import type { Category, Collection } from './catalog.models';
@Component({ selector: 'rip-catalog-menu', imports: [RouterLink], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<p class="sf-eyebrow">Published catalog</p><div class="menu-groups"><div><strong>Categories</strong>@for (category of categories(); track category.id) {<a [routerLink]="['/categories', category.slug]" (click)="navigated.emit()">{{ category.name }}</a>}<a routerLink="/categories" (click)="navigated.emit()">All categories →</a></div><div><strong>Collections</strong>@for (collection of collections(); track collection.id) {<a [routerLink]="['/collections', collection.slug]" (click)="navigated.emit()">{{ collection.name }}</a>}<a routerLink="/collections" (click)="navigated.emit()">All collections →</a></div></div>@if (loading()) {<p class="note" role="status">Loading catalog navigation…</p>} @else if (error()) {<p class="note">Catalog navigation is temporarily unavailable.</p>} @else if (!categories().length && !collections().length) {<p class="note">Categories and collections are awaiting publication.</p>}`,
  styles: `.menu-groups{display:grid;grid-template-columns:1fr 1fr;gap:1.2rem}strong{font-size:.75rem;font-weight:500;display:block;margin-bottom:.5rem}a{font-size:.72rem;display:flex;align-items:center;min-height:36px;text-decoration:none;overflow-wrap:anywhere}a:hover{text-decoration:underline}.note{font-size:.65rem;color:var(--sf-muted);line-height:1.7;margin-top:1rem}.sf-eyebrow{margin-bottom:1rem}` })
export class CatalogMenu {
  readonly navigated = output<void>(); readonly categories = signal<Category[]>([]); readonly collections = signal<Collection[]>([]); readonly loading = signal(true); readonly error = signal(false);
  constructor() { const api = inject(CatalogApi); forkJoin({ categories: api.categories(1, 6), collections: api.collections(1, 6) }).pipe(takeUntilDestroyed(inject(DestroyRef))).subscribe({ next: data => { this.categories.set(data.categories.items); this.collections.set(data.collections.items); this.loading.set(false); }, error: () => { this.error.set(true); this.loading.set(false); } }); }
}
