import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { timeout } from 'rxjs';
import { StoreBootstrap } from '@ripplers/contracts';

@Injectable({ providedIn: 'root' })
export class StoreState {
  private readonly http = inject(HttpClient);
  readonly data = signal<StoreBootstrap | null>(null);
  readonly status = signal<'idle' | 'loading' | 'ready' | 'unavailable'>('idle');
  readonly brandName = computed(() => this.data()?.brandName ?? 'The Ripplers');
  load(): void {
    if (this.status() === 'loading') return;
    this.status.set('loading');
    this.http.get<StoreBootstrap>('/api/v1/store').pipe(timeout(5000)).subscribe({
      next: value => { this.data.set(value); this.status.set('ready'); },
      error: () => this.status.set('unavailable')
    });
  }
}
