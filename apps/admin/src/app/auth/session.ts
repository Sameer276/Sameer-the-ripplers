import { computed, inject, Injectable, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { firstValueFrom } from 'rxjs';

interface StaffSession { id: string; roles: string[]; expiresAt: string; }
@Injectable({ providedIn: 'root' })
export class Session {
  private readonly http = inject(HttpClient); private readonly router = inject(Router);
  readonly user = signal<StaffSession | null>(null);
  readonly catalogAllowed = computed(() => this.user()?.roles.some(role => role === 'Admin' || role === 'CatalogManager') ?? false);
  readonly contentAllowed=computed(()=>this.user()?.roles.some(r=>['Admin','ContentEditor'].includes(r))??false);
  readonly customersAllowed=computed(()=>this.user()?.roles.some(r=>['Admin','CustomerSupport'].includes(r))??false);
  readonly adminAllowed = computed(() => this.user()?.roles.includes('Admin') ?? false);
  readonly ordersAllowed = computed(() => this.user()?.roles.some(role => ['Admin','Fulfillment'].includes(role)) ?? false);
  readonly inventoryAllowed = computed(() => this.user()?.roles.some(role => ['Admin','CatalogManager','Fulfillment'].includes(role)) ?? false);
  private csrf = ''; private csrfPending?: Promise<string>; private restoration?: Promise<boolean>; private expiry?: ReturnType<typeof setTimeout>;
  async token(force = false): Promise<string> {
    if (force) this.csrf = '';
    if (this.csrf) return this.csrf;
    return this.csrfPending ??= firstValueFrom(this.http.get<{token: string}>('/api/v1/auth/admin/csrf')).then(value => this.csrf = value.token).finally(() => this.csrfPending = undefined);
  }
  restore(): Promise<boolean> {
    return this.restoration ??= firstValueFrom(this.http.get<StaffSession>('/api/v1/auth/admin/me')).then(async user => { this.accept(user); await this.token(true); return true; }).catch(() => { this.user.set(null); return false; });
  }
  private accept(user: StaffSession): void {
    this.user.set(user); clearTimeout(this.expiry);
    const remaining = new Date(user.expiresAt).getTime() - Date.now();
    this.expiry = setTimeout(() => this.expired(), Math.max(0, Math.min(remaining, 7200000)));
  }
  async login(email: string, password: string): Promise<void> {
    await this.token(true);
    await firstValueFrom(this.http.post('/api/v1/auth/admin/login', { email, password }));
    this.csrf = ''; this.restoration = undefined;
    if (!await this.restore()) throw new Error('Your session could not be restored.');
  }
  async logout(): Promise<void> {
    await firstValueFrom(this.http.post('/api/v1/auth/admin/logout', {})); this.reset(); await this.router.navigateByUrl('/login');
  }
  expired(): void { this.reset(); void this.router.navigate(['/login'], { queryParams: { expired: '1' } }); }
  private reset(): void { clearTimeout(this.expiry); this.user.set(null); this.csrf = ''; this.restoration = undefined; }
}
export const secureApi: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);
  if (!request.url.startsWith('/api/v1/')) return next(request);
  const unsafe = !['GET', 'HEAD', 'OPTIONS'].includes(request.method);
  const response = unsafe ? from(session.token()).pipe(switchMap(token => next(request.clone({ setHeaders: { 'X-CSRF-TOKEN': token } })))) : next(request);
  return response.pipe(catchError(error => { if (error.status === 401 && session.user()) session.expired(); return throwError(() => error); }));
};
const roleGuard=(allowed:(session:Session)=>boolean):CanActivateFn=>async()=>{const session=inject(Session),router=inject(Router);return await session.restore()?allowed(session)||router.parseUrl('/forbidden'):router.parseUrl('/login');};
export const staffGuard=roleGuard(()=>true);
export const catalogGuard=roleGuard(s=>s.catalogAllowed());
export const inventoryGuard=roleGuard(s=>s.inventoryAllowed());
export function apiError(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'The API is unavailable. Check your connection and the local HTTPS certificate.';
    if (error.status === 403) return 'Your role does not permit this action.';
    if (error.status === 401) return 'Sign in again to continue.';
    const data = error.error;
    if (data?.errors) return Object.values(data.errors).flat().join(' ');
    return data?.title ?? `Request failed (${error.status}).`;
  }
  return 'The request could not be completed. Please try again.';
}

export const ordersGuard=roleGuard(s=>s.ordersAllowed());
export const adminGuard=roleGuard(s=>s.adminAllowed());
export const contentGuard=roleGuard(s=>s.contentAllowed());
export const customersGuard=roleGuard(s=>s.customersAllowed());
