import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, PLATFORM_ID, TransferState, inject, makeStateKey } from '@angular/core';
import { isPlatformServer } from '@angular/common';
import { catchError, throwError, timeout } from 'rxjs';
import { CATALOG_ORIGIN } from './catalog.tokens';
import type { CatalogHome, CatalogPage, CatalogParams, CatalogProduct, CatalogVariant, Category, Collection, LoadState, TaxonomyPage } from './catalog.models';

@Injectable({ providedIn: 'root' })
export class CatalogApi {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(CATALOG_ORIGIN)}/api/v1/catalog`;
  private readonly transfer = inject(TransferState); private readonly server = isPlatformServer(inject(PLATFORM_ID));
  products(params: CatalogParams = {}) { return this.get<CatalogPage>('/products', params); }
  product(slug: string) { return this.get<CatalogProduct>(`/products/${encodeURIComponent(slug)}`); }
  availability(slug: string) { return this.get<Pick<CatalogVariant, 'id' | 'available' | 'availableQuantity'>[]>(`/products/${encodeURIComponent(slug)}/availability`); }
  home() { return this.get<CatalogHome>('/home'); }
  categories(page = 1, pageSize = 100, parent?: string) { return this.get<TaxonomyPage<Category>>('/categories', { page: String(page), pageSize: String(pageSize), ...(parent ? { parent } : {}) }); }
  collections(page = 1, pageSize = 100) { return this.get<TaxonomyPage<Collection>>('/collections', { page: String(page), pageSize: String(pageSize) }); }
  category(slug: string) { return this.get<Category>(`/categories/${encodeURIComponent(slug)}`); }
  collection(slug: string) { return this.get<Collection>(`/collections/${encodeURIComponent(slug)}`); }
  private get<T>(path: string, values: CatalogParams = {}) {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(values)) for (const part of Array.isArray(value) ? value : [value]) if (part !== '') params = params.append(key, part);
    // Angular transfers successful public responses. Transfer sanitized failures
    // too, so a 404/outage hydrates the same DOM without repeating a failed read.
    const key = makeStateKey<{ status: number; error: { errors?: Record<string, string[]> } }>(`catalog-error:${path}?${params.toString()}`);
    if (!this.server && this.transfer.hasKey(key)) { const saved = this.transfer.get(key, { status: 503, error: {} }); this.transfer.remove(key); return throwError(() => new HttpErrorResponse(saved)); }
    return this.http.get<T>(this.base + path, { params }).pipe(timeout(8000), catchError(error => {
      const status = error instanceof HttpErrorResponse ? error.status || 503 : 503;
      if (this.server) this.transfer.set(key, { status, error: { errors: error instanceof HttpErrorResponse ? error.error?.errors : undefined } });
      return throwError(() => error);
    }));
  }
}
export function failure<T>(error: unknown): LoadState<T> {
  const status = error instanceof HttpErrorResponse ? error.status : 503;
  const fields = error instanceof HttpErrorResponse ? error.error?.errors : null;
  const message = status === 404 ? 'This catalog page is not available.' : status === 400
    ? Object.values(fields ?? {}).flat().filter(value => typeof value === 'string').join(' ') || 'Check the filters and try again.'
    : 'The catalog service is unavailable. Please try again.';
  return { loading: false, data: null, error: message, status: status || 503 };
}
