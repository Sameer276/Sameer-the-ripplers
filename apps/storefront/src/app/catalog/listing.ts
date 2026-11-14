import { ChangeDetectionStrategy, Component, RESPONSE_INIT, computed, inject, signal, DestroyRef } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, combineLatest, forkJoin, map, of, shareReplay, startWith, Subject, switchMap, tap } from 'rxjs';
import { CatalogApi, failure } from './catalog.api';
import { CatalogSeo } from './catalog.seo';
import type { CatalogPage, CatalogParams, Category, Collection, LoadState, TaxonomyPage } from './catalog.models';
import { loaded, loading } from './catalog.models';
import { ProductCard } from '../ui/cards';
import { Skeleton } from '../ui/skeleton';
import { EmptyState } from '../ui/empty-state';
import { Button } from '../ui/button';
import { Icon } from '../ui/icon';

interface ListingData { page: CatalogPage; categories: TaxonomyPage<Category>; collections: TaxonomyPage<Collection>; heading: string; description: string; subcategories?: TaxonomyPage<Category>; }
@Component({ selector: 'rip-catalog-listing', imports: [RouterLink, ProductCard, Skeleton, EmptyState, Button, Icon], changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './listing.html', styleUrl: './listing.scss' })
export class CatalogListing {
  readonly route = inject(ActivatedRoute); private readonly router = inject(Router); private readonly api = inject(CatalogApi); private readonly seo = inject(CatalogSeo);
  private readonly response = inject(RESPONSE_INIT, { optional: true }); private readonly destroy = inject(DestroyRef); private readonly retry$ = new Subject<void>();
  readonly filtersOpen = signal(false); readonly state = signal<LoadState<ListingData>>(loading()); readonly params = signal<CatalogParams>({});
  readonly filterKey = computed(() => JSON.stringify(this.params()));
  readonly heading = computed(() => this.state().data?.heading ?? (this.route.snapshot.data['kind'] === 'search' ? 'Search products' : 'All products'));
  readonly pages = computed(() => { const page = this.state().data?.page; if (!page) return []; const start = Math.max(1, Math.min(page.page - 2, page.totalPages - 4)); return Array.from({ length: Math.min(5, page.totalPages) }, (_, index) => start + index); });
  readonly activeCount = computed(() => Object.entries(this.params()).filter(([key]) => ['category','size','color','minPrice','maxPrice','availability','collection','featured','q'].includes(key)).reduce((count, [, value]) => count + (Array.isArray(value) ? value.length : 1), 0));
  readonly kind = this.route.snapshot.data['kind'] as string | undefined;
  readonly children = computed(() => this.state().data?.subcategories?.items ?? []);
  constructor() {
    const taxonomy$ = forkJoin({ categories: this.api.categories(), collections: this.api.collections() }).pipe(shareReplay({ bufferSize: 1, refCount: true }));
    combineLatest([this.route.paramMap, this.route.queryParamMap, this.retry$.pipe(startWith(undefined))]).pipe(switchMap(([path, query]) => {
      const params: CatalogParams = {};
      for (const key of query.keys) if (['q','category','collection','size','color','minPrice','maxPrice','availability','sort','page','featured'].includes(key)) { const values = query.getAll(key); params[key] = values.length > 1 ? values : values[0]; }
      const slug = path.get('slug'); if (this.kind === 'category' && slug) params['category'] = slug; if (this.kind === 'collection' && slug) params['collection'] = slug; if(this.kind==='collection'&&!params['sort'])params['sort']='manual';
      this.params.set(params);
      const context$ = this.kind === 'category' && slug ? forkJoin({ category: this.api.category(slug), subcategories: this.api.categories(1, 12, slug) }).pipe(map(data => ({ heading: data.category.name, description: 'Explore published products in this category and its subcategories.', subcategories: data.subcategories }))) :
        this.kind === 'collection' && slug ? this.api.collection(slug).pipe(map(item => ({ heading: item.name, description: item.description }))) :
        of({ heading: this.kind === 'search' ? 'Search products' : params['featured'] === 'true' ? 'Featured products' : 'All products', description: 'Explore The Ripplers catalog. Prices in PKR.' });
      return forkJoin({ page: this.api.products(params), taxonomy: taxonomy$, context: context$ }).pipe(map(({ page, taxonomy, context }) => loaded<ListingData>({ page, ...taxonomy, ...context })), catchError(error => of(failure<ListingData>(error))), startWith(loading<ListingData>()));
    }), tap(state => {
      if (!state.loading) {
        if (this.response && state.error) this.response.status = state.status;
        this.seo.update(state.data?.heading ?? 'Catalog unavailable', state.data?.description ?? state.error ?? '', this.router.url.split('?')[0]);
      }
    }), takeUntilDestroyed(this.destroy)).subscribe(state => this.state.set(state.loading ? { ...state, data: this.state().data } : state));
  }
  value(key: string): string { const value = this.params()[key]; return Array.isArray(value) ? value[0] ?? '' : value ?? ''; }
  selected(key: string, value: string): boolean { const stored = this.params()[key]; return Array.isArray(stored) ? stored.includes(value) : stored === value; }
  label(category: Category, categories: Category[]): string { const parent = categories.find(item => item.id === category.parentId); return parent ? `${parent.name} / ${category.name}` : category.name; }
  apply(event: Event): void {
    event.preventDefault(); const form = new FormData(event.currentTarget as HTMLFormElement); const query: Record<string, string | string[]> = {};
    const keys = new Set<string>(); form.forEach((_, key) => keys.add(key));
    for (const key of keys) { const values = form.getAll(key).map(String).filter(value => value.trim() !== ''); if (values.length) query[key] = values.length > 1 ? values : values[0]; }
    query['page'] = '1'; this.filtersOpen.set(false); void this.router.navigate([], { relativeTo: this.route, queryParams: query });
  }
  retry(): void { this.retry$.next(); }
}
