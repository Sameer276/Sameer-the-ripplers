import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterNextRender, inject, input, output, viewChild } from '@angular/core';
import { Icon } from './icon';
const scrollLocks = new WeakMap<Document, { count: number; previous: string }>();
@Component({ selector: 'rip-modal', imports: [Icon], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<dialog #dialog [class]="variant()" [attr.aria-label]="label()" (close)="nativeClose()" (cancel)="cancel($event)" (click)="outside($event)" (keydown)="trapFocus($event)"><button class="close" type="button" [attr.aria-label]="'Close ' + label()" (click)="close()"><rip-icon name="close"/></button><ng-content /></dialog>`,
  styles: `dialog{border:0;margin:auto;padding:2.5rem;width:min(620px,calc(100% - 2rem));max-height:calc(100dvh - 2rem);color:var(--sf-ink);background:var(--sf-paper);overflow:auto;box-shadow:0 10px 70px #0003}dialog.lightbox{width:min(1200px,calc(100% - 2rem));max-width:none}dialog::backdrop{background:#11111180;backdrop-filter:blur(3px)}.close{position:absolute;right:1rem;top:1rem;display:grid;place-items:center;width:44px;height:44px;border:0;background:transparent;color:inherit}.close:hover{background:var(--sf-surface)}.drawer-left,.drawer-right{max-height:none;height:100dvh;max-width:min(440px,100%);width:100%;margin:0;margin-right:auto;padding:4rem 2rem 2rem}.drawer-right{margin-left:auto;margin-right:0}@media(max-width:767px){dialog.bottom-sheet{width:100%;max-width:none;max-height:90dvh;margin:auto 0 0;padding:48px 16px calc(16px + env(safe-area-inset-bottom));border-radius:12px 12px 0 0;overscroll-behavior:contain;animation:sheet-enter .18s ease-out}.bottom-sheet::before{content:'';position:absolute;top:10px;left:calc(50% - 18px);width:36px;height:3px;border-radius:2px;background:#ccc}.bottom-sheet .close{top:8px;right:8px}@keyframes sheet-enter{from{transform:translateY(24px);opacity:.7}to{transform:none;opacity:1}}}@media(prefers-reduced-motion:reduce){dialog.bottom-sheet{animation:none}}dialog.video-viewer{width:100%;max-width:none;height:100dvh;max-height:none;margin:0;padding:0;background:transparent;color:#fff;box-shadow:none;overflow:hidden}dialog.video-viewer::backdrop{background:#000b;backdrop-filter:none}.video-viewer .close{z-index:10;top:max(16px,env(safe-area-inset-top));right:max(16px,env(safe-area-inset-right));background:#1118;color:white;border-radius:50%}.video-viewer .close:hover{background:#333}@media(max-width:600px){dialog{padding:3rem 1.5rem 1.5rem}.drawer-left,.drawer-right{padding:4rem 1.5rem 2rem;max-width:calc(100% - 24px)}}` })
export class Modal {
  readonly label = input.required<string>(); readonly variant = input<'modal' | 'drawer-left' | 'drawer-right' | 'lightbox' | 'bottom-sheet' | 'video-viewer'>('modal'); readonly closed = output<void>();
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog'); private readonly document = inject(DOCUMENT); private readonly destroy = inject(DestroyRef);
  private release = () => {};
  constructor() { afterNextRender(() => {
    const lock = scrollLocks.get(this.document) ?? { count: 0, previous: this.document.body.style.overflow }; lock.count++; scrollLocks.set(this.document, lock);
    let released = false;
    this.release = () => { if (released) return; released = true; lock.count--; if (lock.count === 0) { this.document.body.style.overflow = lock.previous; scrollLocks.delete(this.document); } };
    this.document.body.style.overflow = 'hidden'; this.dialog().nativeElement.showModal(); this.dialog().nativeElement.querySelector<HTMLElement>('[autofocus]')?.focus();
    this.destroy.onDestroy(() => this.release());
  }); }
  close(): void { this.release(); this.dialog().nativeElement.close(); }
  nativeClose(): void { this.release(); this.closed.emit(); }
  cancel(event: Event): void { event.preventDefault(); this.close(); }
  trapFocus(event: KeyboardEvent): void {
    if (event.key !== 'Tab') return;
    const items = Array.from(this.dialog().nativeElement.querySelectorAll<HTMLElement>('a[href],button:not([disabled]),input:not([disabled]),summary,[tabindex="0"]')).filter(item => item.getClientRects().length > 0);
    if (!items.length) return;
    event.preventDefault();
    const current = items.indexOf(this.document.activeElement as HTMLElement);
    items[(current + (event.shiftKey ? -1 : 1) + items.length) % items.length].focus();
  }
  outside(event: MouseEvent): void { if (event.target !== this.dialog().nativeElement) return; const rect = this.dialog().nativeElement.getBoundingClientRect(); if (this.variant()==='video-viewer'||event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) this.close(); }
}

