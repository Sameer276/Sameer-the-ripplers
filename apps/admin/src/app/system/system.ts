import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { PanelComponent } from '@ripplers/ui';
import { StoreBootstrap } from '@ripplers/contracts';
@Component({
  selector: 'rip-admin-system', imports: [PanelComponent], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<p class="eyebrow muted">Platform</p><h1>System connection</h1><rip-panel heading="Public API"><p>Verify that this application can reach the shared backend.</p><button type="button" class="button" [disabled]="loading()" (click)="check()">{{ loading() ? 'Checking…' : 'Check connection' }}</button><p role="status">{{ status() }}</p></rip-panel><rip-panel heading="Access control"><p>Staff sign-in is enabled. Administrative routes require HTTPS and an authorized role. Use the existing secure provisioning scripts for initial setup.</p><p class="muted">There are no default admin credentials or authentication bypasses.</p></rip-panel>`,
  styles: `h1 { font-size: 2rem; letter-spacing: -0.04em; } rip-panel { margin-bottom: 1.5rem; } [role=status] { margin-top: 1rem; margin-bottom: 0; }`
})
export class System {
  private readonly http = inject(HttpClient);
  readonly loading = signal(false);
  readonly status = signal('Not checked yet.');
  check(): void {
    this.loading.set(true);
    this.http.get<StoreBootstrap>('/api/v1/store').subscribe({
      next: store => { this.status.set(`Connected · ${store.brandName} · ${store.currency} · Cash on Delivery`); this.loading.set(false); },
      error: () => { this.status.set('API unavailable. Start the backend and try again.'); this.loading.set(false); }
    });
  }
}
