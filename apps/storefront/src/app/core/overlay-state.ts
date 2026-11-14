import { Injectable, signal } from '@angular/core';
import type { OverlayKind } from './overlay-kind';
@Injectable({ providedIn: 'root' })
export class OverlayState {
  readonly active = signal<OverlayKind | null>(null);
  open(kind: OverlayKind): void { this.active.set(kind); }
}
