import {ContentBody} from '@ripplers/ui';
import {Component,inject,input,signal,effect,ChangeDetectionStrategy} from '@angular/core';
import {HttpClient} from '@angular/common/http';
import {DatePipe} from '@angular/common';
import {firstValueFrom} from 'rxjs';
import {apiError} from '../auth/session';
import type {BusinessConfiguration} from './content.models';
@Component({selector:'rip-cms-review',imports:[DatePipe,ContentBody],changeDetection:ChangeDetectionStrategy.OnPush,template:`
<section class="panel stack" style="margin-top:24px"><h2>Review and modification history</h2><div class="row-actions"><button class="button secondary" type="button" [disabled]="unsaved()" (click)="preview.set(!preview())" [attr.aria-expanded]="preview()">Preview saved draft</button><button class="button secondary" type="button" (click)="load(1)" [disabled]="busy()">View modification history</button></div>
<p class="muted">Save first to review the exact draft. History lists recorded saves, uploads and publishing actions; it does not restore earlier text.</p>
@if(error()){<p class="error" role="alert">{{error()}}</p>}
@if(preview()){<article class="panel" aria-label="Private saved draft preview"><p class="badge">PRIVATE DRAFT PREVIEW · NOT PUBLICATION</p><h3>{{title()}}</h3><rip-content-body [text]="body()"/>@if(business();as b){<dl><dt>Brand / dispatch</dt><dd>{{b.brandName}} / {{b.dispatchCity}}, Pakistan</dd><dt>Contact email</dt><dd>{{b.contactEmail||'Not supplied'}}</dd><dt>Support phone / WhatsApp</dt><dd>{{b.supportPhone||'Not supplied'}} / {{b.whatsApp||'Not supplied'}}</dd><dt>Address</dt><dd>{{b.address||'Not supplied'}}</dd><dt>Business hours</dt><dd>{{b.hours||'Not supplied'}}</dd></dl>}</article>}
@if(history();as h){<div class="table-scroll" tabindex="0" role="region" aria-label="Content modification events"><table><thead><tr><th>Time</th><th>Action</th><th>Staff identifier</th></tr></thead><tbody>@for(row of h.items;track row.id){<tr><td>{{row.createdAt|date:'medium'}}</td><td>{{row.action}}</td><td style="overflow-wrap:anywhere">{{row.actorId||'Offline setup'}}</td></tr>}@empty{<tr><td colspan="3">No recorded events for this document.</td></tr>}</tbody></table></div><div class="pagination"><span>History page {{h.page}} of {{h.totalPages||1}}</span><button type="button" class="button secondary" [disabled]="busy()||h.page<=1" (click)="load(h.page-1)">Previous history</button><button type="button" class="button secondary" [disabled]="busy()||h.page>=h.totalPages" (click)="load(h.page+1)">Next history</button></div>}
</section>`})
export class CmsReview {
 readonly documentId=input.required<string>();readonly version=input.required<number>();readonly title=input('');readonly body=input('');readonly business=input<BusinessConfiguration|null>(null);readonly unsaved=input(false);
 readonly preview=signal(false);readonly history=signal<{items:{id:string;createdAt:string;action:string;actorId:string|null}[];page:number;totalPages:number}|null>(null);readonly busy=signal(false);readonly error=signal('');private readonly http=inject(HttpClient);
 constructor(){effect(()=>{this.documentId();this.version();this.history.set(null);this.preview.set(false);});}
 async load(page:number){if(this.busy())return;this.busy.set(true);this.error.set('');try{this.history.set(await firstValueFrom(this.http.get<any>('/api/v1/admin/content/'+this.documentId()+'/history',{params:{page}})));}catch(e){this.error.set(apiError(e));}finally{this.busy.set(false);}}
}
