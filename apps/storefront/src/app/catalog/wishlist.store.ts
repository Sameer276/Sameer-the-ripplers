import { DOCUMENT } from '@angular/common';
import { Injectable, afterNextRender, inject, signal } from '@angular/core';

const key = 'ripplers-wishlist-v1';
@Injectable({ providedIn: 'root' })
export class WishlistStore {
  readonly slugs = signal<string[]>([]); readonly message = signal('');
  private readonly document = inject(DOCUMENT);
  constructor() { afterNextRender(() => { try { const value: unknown = JSON.parse(this.document.defaultView?.localStorage.getItem(key) ?? '[]'); if (Array.isArray(value)) this.slugs.set(value.filter((item): item is string => typeof item === 'string' && /^[a-z0-9]+(-[a-z0-9]+)*$/.test(item) && item.length <= 200).slice(0, 48)); } catch { this.message.set('Browser storage is unavailable; favourites will last for this visit.'); } if(this.document.defaultView?.location.protocol==='https:')void this.syncAccount().catch(()=>{}); }); }
  toggle(slug: string): void {
    const previous = this.slugs();
    if (!previous.includes(slug) && previous.length >= 48) { this.message.set('Your browser wishlist holds up to 48 products. Remove one to save another.'); return; }
    const next = previous.includes(slug) ? previous.filter(item => item !== slug) : [...previous, slug];
    this.slugs.set(next);if(this.account)void this.sync(previous.includes(slug)?[]:[slug],previous.includes(slug)?[slug]:[]);
    try { this.document.defaultView?.localStorage.setItem(key, JSON.stringify(next)); this.message.set('Wishlist updated on this browser.'); }
    catch { this.message.set('Browser storage is unavailable; favourites will last for this visit.'); }
  }
  private account=false;private generation=0;private revision=0;private queue:Promise<unknown>=Promise.resolve();
  async syncAccount():Promise<void>{if(this.document.defaultView?.location.protocol!=='https:')return;const generation=this.generation;const {customerCall}=await import('../customer/customer.client');const session=await customerCall<{authenticated:boolean}>('GET','/session');if(generation!==this.generation)return;this.account=session.authenticated;if(!this.account)return;await this.sync(this.slugs(),[]);}
  private async sync(add:string[],remove:string[]):Promise<void>{const version=++this.revision;const generation=this.generation;this.queue=this.queue.catch(()=>{}).then(async()=>{if(!this.account||generation!==this.generation)return;const {customerCall}=await import('../customer/customer.client');if(!this.account||generation!==this.generation)return;const result=await customerCall<{slugs:string[]}>('POST','/wishlist/sync',{add,remove});if(version===this.revision&&generation===this.generation){this.slugs.set(result.slugs);this.document.defaultView?.localStorage.setItem(key,JSON.stringify(result.slugs));this.message.set('Wishlist synchronized with your account.');}});try{await this.queue;}catch{this.message.set('Wishlist is saved here; account synchronization is temporarily unavailable.');}}
  clear(): void {this.generation++;this.account=false;this.revision++; this.slugs.set([]); try { this.document.defaultView?.localStorage.removeItem(key); } catch { /* Visit-only wishlist is already cleared. */ } }
}
