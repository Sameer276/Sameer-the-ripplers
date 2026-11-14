import {Component,ChangeDetectionStrategy,inject,signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {RouterLink} from '@angular/router';
import {HttpClient,HttpHeaders} from '@angular/common/http';
import {firstValueFrom} from 'rxjs';
import {apiError} from '../auth/session';
import {blankBusiness,blankContent,ContentData,ContentDocument} from './content.models';
import {CmsReview} from './cms-review';
@Component({imports:[FormsModule,RouterLink,CmsReview],changeDetection:ChangeDetectionStrategy.OnPush,templateUrl:'./business.html'})
export class BusinessSettings {
 private readonly http=inject(HttpClient);readonly busy=signal(false);readonly error=signal('');readonly message=signal('');readonly loaded=signal(false);readonly saved=signal(false);readonly status=signal('Draft');readonly assets=signal<ContentDocument['assets']>([]);
 id:string=crypto.randomUUID();version=0;data:ContentData=blankContent();business=blankBusiness();social='';approved=false;dirty=false;
 constructor(){void this.task(async()=>{const list=await firstValueFrom(this.http.get<{items:{id:string}[]}>('/api/v1/admin/content/',{params:{kind:'Site'}}));if(list.items.length)this.accept(await firstValueFrom(this.http.get<ContentDocument>('/api/v1/admin/content/'+list.items[0].id)));this.loaded.set(true);});}
 private async task(fn:()=>Promise<void>){if(this.busy())return;this.busy.set(true);this.error.set('');this.message.set('');try{await fn();}catch(e){this.error.set(apiError(e));}finally{this.busy.set(false);}}
 private accept(d:ContentDocument){this.id=d.id;this.version=d.version;this.data=d.draft;this.business={...blankBusiness(),...d.draft.business};this.social=(this.business.socialLinks||[]).map(l=>l.label+' | '+l.href).join('\n');this.assets.set(d.assets);this.status.set(d.status);this.saved.set(true);this.dirty=false;this.approved=false;}
 private headers(){return{headers:new HttpHeaders({'If-Match':`"${this.version}"`})};}
 async save(){await this.task(async()=>{const links=this.social.split('\n').filter(l=>l.trim()).map(l=>{const i=l.indexOf('|');if(i<1)throw Error('Use Label | https://social.example/profile for each link.');return{label:l.slice(0,i).trim(),href:l.slice(i+1).trim()};});this.business.socialLinks=links;this.data.business=this.business;this.accept(await firstValueFrom(this.http.put<ContentDocument>('/api/v1/admin/content/'+this.id,{kind:2,slug:'main',content:this.data},this.headers())));this.message.set('Business draft saved. Public settings are unchanged.');});}
 async publish(){await this.task(async()=>{this.accept(await firstValueFrom(this.http.post<ContentDocument>('/api/v1/admin/content/'+this.id+'/publish',{approved:this.approved},this.headers())));this.message.set('Approved site settings published. Policies are published separately.');});}
 async unpublish(){await this.task(async()=>{this.accept(await firstValueFrom(this.http.post<ContentDocument>('/api/v1/admin/content/'+this.id+'/unpublish',{},this.headers())));this.message.set('Site settings unpublished. The draft is retained.');});}
 async prepare(){await this.task(async()=>{await firstValueFrom(this.http.post('/api/v1/admin/content/prepare-business',{}));this.message.set('Missing policy drafts prepared. Existing content and publication states retained.');});}
 async upload(event:Event){const input=event.target as HTMLInputElement,file=input.files?.[0];input.value='';if(!file)return;await this.task(async()=>{const form=new FormData();form.append('file',file);this.accept(await firstValueFrom(this.http.post<ContentDocument>('/api/v1/admin/content/'+this.id+'/images',form,this.headers())));this.message.set('Private image uploaded. Select its purpose, add logo alt text and save.');});}
}
