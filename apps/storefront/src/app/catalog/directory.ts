import { ChangeDetectionStrategy, Component, DestroyRef, RESPONSE_INIT, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, map, of, startWith, switchMap, type Observable } from 'rxjs';
import { CatalogApi, failure } from './catalog.api';
import { CatalogSeo } from './catalog.seo';
import { loaded, loading } from './catalog.models';
import type { Category, Collection, LoadState, TaxonomyPage } from './catalog.models';
import { EmptyState } from '../ui/empty-state';
import { Skeleton } from '../ui/skeleton';
import { Button } from '../ui/button';
import { Icon } from '../ui/icon';
@Component({ selector: 'rip-catalog-directory', imports: [RouterLink, EmptyState, Skeleton, Button, Icon], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<section class="heading"><p class="sf-eyebrow">The Ripplers / Explore</p><h1>{{ categories ? 'Categories' : 'Collections' }}</h1><p>Find your next direction.</p></section><div class="sf-container body"><nav aria-label="Breadcrumb"><a routerLink="/">Home</a> / {{ categories ? 'Categories' : 'Collections' }}</nav>
  @if (state().loading) {<div class="grid" aria-busy="true"><rip-skeleton/><rip-skeleton/></div>} @else if (state().error) {<rip-empty-state [headingLevel]="2" heading="We could not load this page." [message]="state().error || ''"><a ripButton routerLink="/products">Browse products</a></rip-empty-state>}
  @else if (state().data; as page) {@if (page.items.length) {<div class="grid">@for (item of page.items; track item.id) {<a class="directory-card" [routerLink]="[categories ? '/categories' : '/collections', item.slug]"><span class="sf-eyebrow">{{ categories ? 'Category' : 'Collection' }}</span><h2>{{ item.name }} <rip-icon name="upRight"/></h2>@if (description(item)) {<p>{{ description(item) }}</p>}@if (parent(item, page.items); as name) {<p>Within {{ name }}</p>}<span class="explore">Explore published products →</span></a>}</div>} @else {<rip-empty-state [headingLevel]="2" [heading]="categories ? 'Categories are being prepared.' : 'Our collection is still in the making.'" message="Approved collections and products will appear here. No preview inventory has been added."><a ripButton tone="outline" routerLink="/products">Browse all products</a></rip-empty-state>}
  @if (page.totalPages > 1) {<nav class="pagination" aria-label="Directory pagination">@if (page.page > 1) {<a [routerLink]="[]" [queryParams]="{ page: page.page - 1 }" queryParamsHandling="merge">← Previous</a>}<span>Page {{ page.page }} of {{ page.totalPages }}</span>@if (page.page < page.totalPages) {<a [routerLink]="[]" [queryParams]="{ page: page.page + 1 }" queryParamsHandling="merge">Next →</a>}</nav>}}
  </div>`, styles: `.heading{text-align:center;padding:3.5rem 1rem;background:var(--sf-surface);border-bottom:1px solid var(--sf-line)}h1{font-size:clamp(2.5rem,5vw,4rem);font-weight:400;letter-spacing:-.06em;margin:1rem 0}.heading>p:last-child{font-size:.8rem;color:var(--sf-muted)}.body{padding-block:2rem 4rem;min-height:450px}.body>nav{font-size:.7rem;margin-bottom:2rem}.grid{display:grid;grid-template-columns:1fr 1fr;gap:1.5rem}.directory-card{padding:2rem;background:var(--sf-surface);text-decoration:none;min-height:240px;display:flex;flex-direction:column;justify-content:center}.directory-card:hover{background:#eeeeee}h2{font-weight:400;letter-spacing:-.04em;font-size:1.7rem;display:flex;justify-content:space-between;gap:1rem;margin:1rem 0}.directory-card p{font-size:.8rem;color:var(--sf-muted);line-height:1.8}.explore{font-size:.7rem;margin-top:.7rem}.pagination{display:flex;gap:1.5rem;align-items:center;justify-content:center;margin-top:2rem}.pagination a{min-height:44px;display:flex;align-items:center}.pagination span{font-size:.7rem;color:var(--sf-muted)}@media(max-width:760px){.heading{padding:2.2rem 1rem}.grid{grid-template-columns:1fr}.directory-card{padding:1.5rem;min-height:210px}}` })
export class CatalogDirectory {
  private readonly route = inject(ActivatedRoute); private readonly api = inject(CatalogApi); private readonly seo = inject(CatalogSeo); private readonly destroy = inject(DestroyRef); private readonly response = inject(RESPONSE_INIT, { optional: true });
  readonly categories = this.route.snapshot.data['kind'] === 'categories'; readonly state = signal<LoadState<TaxonomyPage<Category | Collection>>>(loading());
  constructor() {
    this.route.queryParamMap.pipe(switchMap(params => {
      const request: Observable<TaxonomyPage<Category | Collection>> = this.categories ? this.api.categories(Number(params.get('page') ?? '1'), 24, params.get('parent') ?? undefined) : this.api.collections(Number(params.get('page') ?? '1'), 24);
      return request.pipe(map(data => loaded<TaxonomyPage<Category | Collection>>(data)), catchError(error => of(failure<TaxonomyPage<Category | Collection>>(error))), startWith(loading<TaxonomyPage<Category | Collection>>()));
    }), takeUntilDestroyed(this.destroy)).subscribe(state => {
      this.state.set(state); if (this.response && state.error) this.response.status = state.status;
      this.seo.update(this.categories ? 'Categories' : 'Collections', 'Explore the published Ripplers catalog, priced in PKR.', this.categories ? '/categories' : '/collections');
    });
  }
  description(item: Category | Collection): string { return 'description' in item ? item.description.slice(0, 200) : ''; }
  parent(item: Category | Collection, items: (Category | Collection)[]): string { return 'parentId' in item ? items.find(parent => parent.id === item.parentId)?.name ?? '' : ''; }
}
