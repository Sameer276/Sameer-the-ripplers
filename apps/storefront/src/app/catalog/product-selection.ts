import { ApplicationRef, ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, DestroyRef, afterNextRender } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CatalogApi } from './catalog.api';
import { WishlistStore } from './wishlist.store';
import { discountPercent, pkr } from './catalog.models';
import type { CatalogProduct, CatalogVariant } from './catalog.models';
import { Icon } from '../ui/icon';
import { CartState } from '../shopping/cart.state';
import { OverlayState } from '../core/overlay-state';
import {Modal} from '../ui/modal';
import {swatchColor} from '@ripplers/ui';

@Component({ selector: 'rip-product-selection', imports: [Icon,Modal], changeDetection: ChangeDetectionStrategy.OnPush,host:{'[class.quick-add]':'quickAdd()'},
  template: `@if (selected(); as variant) {
    <div class="price"><strong>{{ money(variant.price) }}</strong>@if (variant.compareAtPrice && variant.compareAtPrice > variant.price) {<s>{{ money(variant.compareAtPrice) }}</s><span class="discount">−{{ discount() }}%</span>}</div>
    @for (option of options(); track option.name) {@if(option.values.length===1&&!isColor(option.name)&&!isSize(option.name)){<p class="fixed-option"><span>{{option.name}}</span> {{option.values[0].value}}</p>}@else{<fieldset [class.color-option]="isColor(option.name)" [class.size-option]="isSize(option.name)"><legend><span>@if(!isColor(option.name)){{{option.name}}: }<strong>{{quickAdd()&&option.values.length>1&&!confirmed().includes(option.name)?'Select':selectedValues()[option.name]}}</strong></span>@if(isSize(option.name)&&product().sizeGuide){<button class="size-guide" type="button" aria-haspopup="dialog" (click)="guide.set(true)">Size guide</button>}</legend><div class="choices">@for(value of option.values;track value.value){<button type="button" [disabled]="!interactive()||optionUnavailable(option.name,value.value)||(quickAdd()&&(cart.busy()||added()))" [attr.aria-label]="value.value" [attr.title]="value.value" [attr.aria-pressed]="selectedValues()[option.name]===value.value&&(!quickAdd()||option.values.length===1||confirmed().includes(option.name))" (click)="choose(option.name,value.value)">@if(isColor(option.name)){<span class="swatch-mark" [class.unmapped]="!swatchColor(value.value,value.color)" [style.background-color]="swatchColor(value.value,value.color)" aria-hidden="true"></span>}@else{ {{value.value}} }</button>}</div></fieldset>}}
    <div class="availability" role="status" aria-live="polite">@if (checking()) {Checking current availability…} @else if (stockError()) {{{ stockError() }}} @else if (stock(); as value) {@if (value.available) {<span class="stock-dot" aria-hidden="true"></span>In stock @if (value.availableQuantity !== null) {<span>· {{ value.availableQuantity }} available</span>}} @else {Out of stock for this selection.}}</div>
    @if(!interactive()){<span class="control-status" role="status">Preparing product options…</span>}
    <div class="purchase-tools"><label>Quantity<input type="number" min="1" [max]="maxQuantity()" [value]="quantity()" [disabled]="!interactive() || !stock()?.available || checking() || (quickAdd()&&(cart.busy()||added()))" (input)="setQuantity($event)"></label><button type="button" class="wish" [disabled]="!interactive()" [attr.aria-pressed]="wishlist.slugs().includes(product().slug)" (click)="wishlist.toggle(product().slug)"><rip-icon name="heart" [filled]="wishlist.slugs().includes(product().slug)"/>{{ wishlist.slugs().includes(product().slug) ? 'Saved to wishlist' : 'Save to wishlist' }}</button></div>
    <p class="wishlist-note" role="status">{{ wishlist.message() || 'Wishlist is saved on this browser, without an account.' }}</p>
    @if(quickAdd()&&!selectionReady()){<p class="selection-hint">Choose your available options before adding to your bag.</p>}
    <button class="add-to-bag" type="button" [attr.aria-busy]="cart.busy()" [disabled]="!interactive()||!stock()?.available||stock()?.availableQuantity===null||checking()||!!stockError()||cart.busy()||!selectionReady()||(quickAdd()&&added())" (click)="add()"><span>{{cart.busy()?'Adding…':!stock()?.available||stock()?.availableQuantity===null?'Out of stock':quickAdd()&&added()?'Added to bag':quickAdd()?'Add to bag':'Add to basket'}}</span>@if(cart.busy()){<span class="loading-mark" aria-hidden="true"></span>}@else{<rip-icon name="bag"/>}</button>
    @if(added()){<p class="add-confirmation" role="status">Added to your shopping bag.</p>}
    @if(stock()?.availableQuantity===null){<p class="cart-note">Stock tracking must be configured before this item can be ordered.</p>}
    @if(cart.error()){<p class="cart-note" role="alert">{{cart.error()}}</p>}
    <button class="refresh" type="button" [disabled]="!interactive()||checking()" (click)="refreshStock()">Refresh availability</button>
  }@if(guide()&&product().sizeGuide){<rip-modal label="Size guide" (closed)="guide.set(false)"><h2 class="guide-title">Size guide</h2><p class="guide-copy">{{product().sizeGuide}}</p></rip-modal>}`, styleUrl: './product-selection.scss' })
export class ProductSelection {
  // Wait for initial hydration and event replay, including pending bootstrap reads.
  readonly quickAdd=input(false);readonly confirmed=signal<string[]>([]);readonly addedToBag=output<void>();
  readonly selectionReady=computed(()=>!this.quickAdd()||this.options().filter(o=>o.values.length>1).every(o=>this.confirmed().includes(o.name)));
  readonly interactive=signal(false);
  readonly guide=signal(false);readonly added=signal(false);
  readonly product = input.required<CatalogProduct>(); readonly mediaSelected = output<string | null>(); readonly selectedValues = signal<Record<string, string>>({}); readonly quantity = signal(1);
  readonly checking = signal(false); readonly stockError = signal(''); readonly freshStock = signal<Record<string, Pick<CatalogVariant, 'available' | 'availableQuantity'>>>({});
  readonly wishlist = inject(WishlistStore); private readonly api = inject(CatalogApi); private readonly destroy = inject(DestroyRef); private request = 0;
  readonly cart=inject(CartState);private readonly overlay=inject(OverlayState);
  readonly money = pkr;readonly swatchColor=swatchColor;
  readonly options = computed(() => {
    const result = new Map<string, Map<string, { value: string; color: string | null }>>();
    for (const variant of this.product().variants) for (const option of variant.options) { if (!result.has(option.name)) result.set(option.name, new Map()); result.get(option.name)!.set(option.value, option); }
    return [...result].map(([name, values]) => ({ name, values: [...values.values()].filter(value=>!this.quickAdd()||!this.isColor(name)||this.product().variants.some(v=>v.options.some(o=>o.name===name&&o.value===value.value)&&this.purchasable(v))) }));
  });
  readonly selected = computed(() => this.product().variants.find(variant => variant.options.every(option => this.selectedValues()[option.name] === option.value)) ?? null);
  readonly stock = computed(() => { const selected = this.selected(); return selected ? this.freshStock()[selected.id] ?? selected : null; });
  readonly maxQuantity = computed(() => Math.max(1, Math.min(99, this.stock()?.availableQuantity ?? 99)));
  readonly discount = computed(() => { const variant = this.selected(); return variant ? discountPercent(variant.price, variant.compareAtPrice) : 0; });
  isColor(name:string){return /^(color|colour)$/i.test(name);}
  isSize(name:string){return /^size$/i.test(name);}
  purchasable(v:CatalogVariant){const stock=this.freshStock()[v.id]??v;return v.price>0&&stock.available&&stock.availableQuantity!==null&&stock.availableQuantity>0;}
  optionUnavailable(name:string,value:string){if(!this.quickAdd())return this.sizeUnavailable(name,value);const matches=this.product().variants.filter(v=>v.options.some(o=>o.name===name&&o.value===value));return !matches.some(v=>this.purchasable(v)&&(!this.isSize(name)||v.options.every(o=>o.name===name||this.selectedValues()[o.name]===o.value)));}
  sizeUnavailable(name:string,value:string):boolean {if(!this.isSize(name))return false;const all=this.product().variants.filter(v=>v.options.some(o=>o.name===name&&o.value===value));const exact=all.filter(v=>v.options.every(o=>o.name===name||this.selectedValues()[o.name]===o.value));return !(exact.length?exact:all).some(v=>{const stock=this.freshStock()[v.id]??v;return stock.available&&stock.availableQuantity!==null&&stock.availableQuantity>0;});}
  constructor() { const app=inject(ApplicationRef); afterNextRender(()=>{void app.whenStable().then(()=>{requestAnimationFrame(()=>{if(!this.destroy.destroyed)this.interactive.set(true);});});}); effect(()=>this.mediaSelected.emit(this.selected()?.mediaId??null)); effect(() => { const product = this.product(); const variant = product.variants.find(item => item.available&&(!this.quickAdd()||(item.availableQuantity!==null&&item.availableQuantity>0&&item.price>0))) ?? product.variants[0]; this.selectedValues.set(Object.fromEntries(variant?.options.map(option => [option.name, option.value]) ?? [])); this.quantity.set(1);this.confirmed.set([]); this.freshStock.set({}); this.stockError.set('');if(this.quickAdd())this.refreshStock(); }); }
  choose(name: string, value: string): void {
    if(this.optionUnavailable(name,value))return;this.added.set(false);
    const matches = this.product().variants.filter(variant => variant.options.some(option => option.name === name && option.value === value)&&(!this.quickAdd()||this.purchasable(variant)));
    const variant = matches.find(item => item.options.every(option => option.name === name || this.selectedValues()[option.name] === option.value)) ?? matches[0];
    if (!variant) return;
    const next=Object.fromEntries(variant.options.map(option => [option.name, option.value]));this.confirmed.update(names=>[...names.filter(n=>n!==name&&next[n]===this.selectedValues()[n]),name]);this.selectedValues.set(next); this.quantity.set(1); this.refreshStock();
  }
  setQuantity(event: Event): void { this.quantity.set(Math.min(this.maxQuantity(), Math.max(1, Math.trunc(Number((event.target as HTMLInputElement).value)) || 1))); }
  async add():Promise<void>{const variant=this.selected();if(!this.interactive()||!this.selectionReady()||(this.quickAdd()&&this.added())||!variant||!this.stock()?.available||this.stock()?.availableQuantity===null||this.checking()||this.stockError()||this.cart.busy())return;if(await this.cart.add(variant.id,this.quantity())){this.added.set(true);if(this.quickAdd())this.addedToBag.emit();else this.overlay.active.set('cart');}}
  refreshStock(): void {
    const request = ++this.request; this.checking.set(true); this.stockError.set('');
    this.api.availability(this.product().slug).pipe(takeUntilDestroyed(this.destroy)).subscribe({ next: values => { if (request !== this.request) return; this.freshStock.set(Object.fromEntries(this.product().variants.map(v=>[v.id,values.find(value=>value.id===v.id)??{available:false,availableQuantity:0}]))); this.checking.set(false); this.quantity.set(Math.min(this.quantity(), this.maxQuantity())); }, error: () => { if (request !== this.request) return; this.checking.set(false); this.freshStock.set({}); this.stockError.set('Current availability could not be verified. Please retry.'); } });
  }
}
