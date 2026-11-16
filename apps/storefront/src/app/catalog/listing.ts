import { ChangeDetectionStrategy, Component, RESPONSE_INIT, afterNextRender, computed, inject, signal, DestroyRef,viewChild } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, combineLatest, forkJoin, map, of, shareReplay, startWith, Subject, Subscription, switchMap, tap } from 'rxjs';
import { CatalogApi, failure } from './catalog.api';
import { CatalogSeo } from './catalog.seo';
import type { CatalogParams, Category, LoadState } from './catalog.models';
import { loaded, loading } from './catalog.models';
import {ProductGrid} from './product-grid';
import {GridDensity} from './grid-density';
import {FilterDrawer} from '../ui/filter-drawer';
import {FilterAccordion} from '../ui/filter-accordion';
import {ActiveFilters,type FilterChip} from './active-filters';
import {CatalogTabs} from './catalog-tabs';
import { EmptyState } from '../ui/empty-state';
import { Button } from '../ui/button';
import { Icon } from '../ui/icon';
import {ListingCache,type ListingData} from './listing-cache';
import {LoadMore} from './load-more';

@Component({ selector: 'rip-catalog-listing', imports: [RouterLink,ProductGrid,GridDensity,FilterDrawer,FilterAccordion,ActiveFilters,CatalogTabs,LoadMore, EmptyState, Button, Icon], changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './listing.html', styleUrl: './listing.scss' })
export class CatalogListing {
  readonly route = inject(ActivatedRoute); private readonly router = inject(Router); private readonly api = inject(CatalogApi); private readonly seo = inject(CatalogSeo);
  private readonly response = inject(RESPONSE_INIT, { optional: true }); private readonly destroy = inject(DestroyRef); private readonly retry$ = new Subject<void>();
  readonly state = signal<LoadState<ListingData>>(loading()); readonly params = signal<CatalogParams>({});
  readonly drawer=viewChild(FilterDrawer);
  readonly enhanced=signal(false);readonly appending=signal(false);readonly appendError=signal<string|null>(null);readonly exhausted=signal(false);
  readonly hasMore=computed(()=>{const page=this.state().data?.page;return !!page&&!this.exhausted()&&page.items.length>0&&page.page<page.totalPages;});
  private readonly cache=inject(ListingCache);private cacheKey='';private appendSubscription?:Subscription;private generation=0;private restoreY:number|null=null;private restoreFrame=0;
  readonly filterKey = computed(() => JSON.stringify(this.params()));
  readonly heading = computed(() => this.state().data?.heading ?? (this.route.snapshot.data['kind'] === 'search' ? 'Search products' : 'All products'));
  readonly chips=computed<FilterChip[]>(()=>Object.entries(this.params()).flatMap(([key,value])=>{
    if(!['category','collection','size','color','minPrice','maxPrice','availability','featured','q'].includes(key)||(key==='category'&&this.kind==='category')||(key==='collection'&&this.kind==='collection'))return [];
    return (Array.isArray(value)?value:[value]).filter(v=>v!=='').map(v=>{const name=key==='category'?this.state().data?.categories.items.find(c=>c.slug===v)?.name:key==='collection'?this.state().data?.collections.items.find(c=>c.slug===v)?.name:undefined;const prefix:Record<string,string>={category:'Category',collection:'Collection',size:'Size',color:'Color',minPrice:'Min PKR',maxPrice:'Max PKR',availability:'Availability',featured:'Featured',q:'Search'};return {label:prefix[key]+': '+(name||(v==='in-stock'?'In stock':v==='out-of-stock'?'Out of stock':v)),query:this.withoutFilter(key,v)};});
  }));
  readonly activeCount=computed(()=>this.chips().length);
  readonly kind = this.route.snapshot.data['kind'] as string | undefined;
  readonly children = computed(() => this.state().data?.subcategories?.items ?? []);
  constructor() {
    const unbind=this.cache.bind(()=>{const data=this.state().data;if(data&&!this.state().loading&&!this.state().error)this.cache.save(this.cacheKey,data,window.scrollY);});
    afterNextRender(()=>{this.enhanced.set(true);this.restoreScroll();});
    this.destroy.onDestroy(()=>{unbind();this.appendSubscription?.unsubscribe();if(this.enhanced())cancelAnimationFrame(this.restoreFrame);});
    const taxonomy$ = forkJoin({ categories: this.api.categories(), collections: this.api.collections() }).pipe(shareReplay({ bufferSize: 1, refCount: true }));
    combineLatest([this.route.paramMap, this.route.queryParamMap, this.retry$.pipe(startWith(undefined))]).pipe(switchMap(([path, query]) => {
      this.generation++;this.appendSubscription?.unsubscribe();this.appending.set(false);this.appendError.set(null);this.exhausted.set(false);this.restoreY=null;
      const params: CatalogParams = {};
      for (const key of query.keys) if (['q','category','collection','size','color','minPrice','maxPrice','availability','sort','page','featured'].includes(key)) { const values = query.getAll(key).filter(value=>value.trim()!==''); if(values.length)params[key] = values.length > 1 ? values : values[0]; }
      const slug = path.get('slug'); if (this.kind === 'category' && slug) params['category'] = slug; if (this.kind === 'collection' && slug) params['collection'] = slug; if(this.kind==='collection'&&!params['sort'])params['sort']='manual';
      this.params.set(params);
      this.cacheKey=`${this.kind||'products'}:${slug||''}:${JSON.stringify(params)}`;
      const cached=this.cache.read(this.cacheKey);if(cached){this.restoreY=cached.y;this.restoreScroll();return of(loaded(cached.data));}
      const context$ = this.kind === 'category' && slug ? forkJoin({ category: this.api.category(slug), subcategories: this.api.categories(1, 12, slug) }).pipe(map(data => ({ heading: data.category.name, description: 'Explore published products in this category and its subcategories.', subcategories: data.subcategories }))) :
        this.kind === 'collection' && slug ? this.api.collection(slug).pipe(map(item => ({ heading: item.name, description: item.description }))) :
        of({ heading: this.kind === 'search' ? 'Search products' : params['featured'] === 'true' ? 'Featured products' : 'All products', description: 'Explore The Ripplers catalog. Prices in PKR.' });
      return forkJoin({ page: this.api.products({...params,pageSize:'12'}), taxonomy: taxonomy$, context: context$ }).pipe(map(({ page, taxonomy, context }) => loaded<ListingData>({ page, ...taxonomy, ...context })), catchError(error => of(failure<ListingData>(error))), startWith(loading<ListingData>()));
    }), tap(state => {
      if (!state.loading) {
        if (this.response && state.error) this.response.status = state.status;
        this.seo.update(state.data?.heading ?? 'Catalog unavailable', state.data?.description ?? state.error ?? '', this.router.url.split('?')[0]);
      }
    }), takeUntilDestroyed(this.destroy)).subscribe(state => this.state.set(state.loading ? { ...state, data: this.state().data } : state));
  }
  private restoreScroll(){if(!this.enhanced()||this.restoreY===null)return;const generation=this.generation,y=this.restoreY;this.restoreY=null;cancelAnimationFrame(this.restoreFrame);this.restoreFrame=requestAnimationFrame(()=>{this.restoreFrame=requestAnimationFrame(()=>{if(!this.destroy.destroyed&&generation===this.generation)window.scrollTo({top:y,behavior:'instant'});});});}
  loadMore():void {
    const data=this.state().data;if(!data||this.state().loading||this.appending()||!this.hasMore())return;
    const generation=this.generation,next=data.page.page+1;this.appending.set(true);this.appendError.set(null);
    this.appendSubscription=this.api.products({...this.params(),page:String(next),pageSize:'12'}).subscribe({next:page=>{
      if(generation!==this.generation)return;
      if(!Array.isArray(page.items)||page.page!==next||page.pageSize!==12||page.items.length>12||page.items.some(item=>!item||typeof item.id!=='string'||!item.id)||!Number.isInteger(page.totalPages)||page.totalPages<0||!Number.isInteger(page.totalItems)||page.totalItems<0){
        this.appendError.set('The catalog response was unexpected. Please retry.');this.appending.set(false);return;
      }
      const seen=new Set(data.page.items.map(item=>item.id));const fresh=page.items.filter(item=>!seen.has(item.id)&&!!seen.add(item.id));
      if(page.items.length&&!fresh.length){this.appendError.set('The catalog changed while browsing. Refresh this selection to continue.');this.appending.set(false);return;}
      if(!page.items.length){this.appendError.set('No further products were returned. Refresh this selection or retry to check the latest catalog.');this.appending.set(false);return;}
      this.state.set(loaded({...data,page:{...page,facets:data.page.facets,items:[...data.page.items,...fresh]}}));this.appending.set(false);
    },error:()=>{if(generation!==this.generation)return;this.appendError.set('More products could not be loaded. Your current selection is preserved.');this.appending.set(false);}});
  }
  value(key: string): string { const value = this.params()[key]; return Array.isArray(value) ? value[0] ?? '' : value ?? ''; }
  selected(key: string, value: string): boolean { const stored = this.params()[key]; return Array.isArray(stored) ? stored.includes(value) : stored === value; }
  label(category: Category, categories: Category[]): string { const parent = categories.find(item => item.id === category.parentId); return parent ? `${parent.name} / ${category.name}` : category.name; }
  apply(event: Event): void {
    event.preventDefault(); const form = new FormData(event.currentTarget as HTMLFormElement); const query: Record<string, string | string[]> = {};
    const keys = new Set<string>(); form.forEach((_, key) => keys.add(key));
    for (const key of keys) { const values = form.getAll(key).map(String).filter(value => value.trim() !== ''); if (values.length) query[key] = values.length > 1 ? values : values[0]; }
    query['page'] = '1'; this.drawer()?.close(); void this.router.navigate([], { relativeTo: this.route, queryParams: query });
  }
  private withoutFilter(key:string,value:string):CatalogParams {const query:CatalogParams={};for(const name of this.route.snapshot.queryParamMap.keys){const values=this.route.snapshot.queryParamMap.getAll(name).filter(v=>name!==key||v!==value);if(values.length)query[name]=values.length===1?values[0]:values;}query['page']='1';return query;}
  retry(): void { this.retry$.next(); }
}
