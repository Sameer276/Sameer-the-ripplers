import {afterNextRender,ChangeDetectionStrategy,Component,inject,signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {RouterLink} from '@angular/router';
import {ContentStore} from '../content/content.store';
import {customerCall} from './customer.client';

@Component({selector:'rip-newsletter-signup',imports:[FormsModule,RouterLink],changeDetection:ChangeDetectionStrategy.OnPush,template:`
@if(error()){<p class="feedback error" role="alert">{{error()}}</p>}
@if(message()){<p class="feedback" role="status">{{message()}}</p>}
@if(content.data()?.site?.content?.newsletterEnabled&&content.data()?.privacyPublished){
 @if(secure()){
 <form #signup="ngForm" (ngSubmit)="submit(signup.valid===true)">
  <label class="email-label" for="newsletter-email">Email address</label>
  <div class="email-row"><input id="newsletter-email" name="email" type="email" [(ngModel)]="email" autocomplete="email" maxlength="254" placeholder="Your email address" required email [disabled]="busy()"><button type="submit" [disabled]="busy()||!signup.valid">{{busy()?'Submitting…':'Subscribe'}}</button></div>
  <label class="consent"><input name="consent" type="checkbox" [(ngModel)]="consent" required [disabled]="busy()"><span>I agree to receive The Ripplers newsletter and can unsubscribe at any time.</span></label>
  <p class="note">Email confirmation required. <a routerLink="/pages/privacy-policy">Read our privacy policy</a>.</p>
 </form>
 }@else{<a class="preferences" [href]="content.secure('/newsletter')">Open secure newsletter preferences <span aria-hidden="true">↗</span></a><p class="note">Your consent and email confirmation are required.</p>}
}@else{
 <a class="preferences" routerLink="/newsletter">Newsletter preferences <span aria-hidden="true">→</span></a>
 <p class="note">Signup awaits activation and approved privacy information. No email address is collected yet.</p>
}`,styles:`
:host{display:block;min-width:0;width:100%;max-width:520px;color:#111}form{display:grid;gap:12px}.email-label{font-size:.75rem}.email-row{display:flex;min-width:0;border:1px solid #bcbcbc;background:#fff}.email-row:focus-within{border-color:#111;outline:1px solid #111;outline-offset:2px}.email-row input{flex:1;min-width:0;width:100%;border:0;border-radius:0;background:transparent;padding:14px 16px;font:inherit;font-size:.85rem;color:#111}.email-row input:focus-visible{outline:2px solid #111;outline-offset:-4px}button,.preferences{display:inline-flex;align-items:center;justify-content:center;gap:28px;min-height:48px;padding:12px 24px;border:1px solid #111;border-radius:0;background:#111;color:#fff;font:inherit;font-size:.75rem;letter-spacing:.04em;text-decoration:none;transition:background-color .15s;cursor:pointer}button:hover:not(:disabled),.preferences:hover{background:#333}button:focus-visible,.preferences:focus-visible,a:focus-visible{outline:2px solid #111;outline-offset:4px}button:disabled{opacity:.55;cursor:default}.consent{display:flex;align-items:flex-start;gap:10px;font-size:.73rem;line-height:1.6}.consent input{width:18px;height:18px;margin:0;flex-shrink:0;accent-color:#111}.note{font-size:.72rem;line-height:1.7;color:#555;margin:12px 0 0}.note a{color:inherit;text-underline-offset:3px}.feedback{font-size:.8rem;line-height:1.7;margin:0 0 16px;overflow-wrap:anywhere}.error{color:#8b362c}@media(max-width:450px){.email-row input{padding:12px}button{padding-inline:18px}}@media(prefers-reduced-motion:reduce){button,.preferences{transition:none}}
`})
export class NewsletterSignup{
 readonly content=inject(ContentStore);readonly secure=signal(false);readonly error=signal('');readonly message=signal('');readonly busy=signal(false);email='';consent=false;
 constructor(){afterNextRender(()=>this.secure.set(location.protocol==='https:'));}
 async submit(valid:boolean){
  if(!valid||!this.consent||!this.secure()||this.busy()||!this.content.data()?.site?.content?.newsletterEnabled||!this.content.data()?.privacyPublished)return;
  this.busy.set(true);this.error.set('');this.message.set('');
  try{const result=await customerCall<{message:string}>('POST','/newsletter/subscribe',{email:this.email,consent:this.consent});this.message.set(result.message);this.email='';this.consent=false;}
  catch(e){this.error.set((e as Error).message);}finally{this.busy.set(false);}
 }
}
