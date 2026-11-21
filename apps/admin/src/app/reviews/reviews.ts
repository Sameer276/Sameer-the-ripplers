import {ChangeDetectionStrategy,Component,DestroyRef,inject,signal} from '@angular/core';
import {DatePipe} from '@angular/common';
import {FormsModule} from '@angular/forms';
import {HttpClient,HttpHeaders} from '@angular/common/http';
import {firstValueFrom,Subject,debounceTime,switchMap,catchError,of} from 'rxjs';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {apiError} from '../auth/session';
interface ReviewInput{customerName:string;title:string;description:string;rating:number;productId:string|null;reviewDate:string|null;displayOrder:number;isPublished:boolean}
interface ReviewImage{id:string;imageUrl:string;displayOrder:number}
interface Photo{key:string;id?:string;url:string;file?:File}
interface Review extends ReviewInput{id:string;version:number;createdAt:string;updatedAt:string;imageUrl:string|null;images:ReviewImage[];product:{id:string;name:string;slug:string;imageUrl:string|null}|null}
interface ReviewPage{items:Review[];page:number;pageSize:number;totalItems:number;totalPages:number}
@Component({imports:[FormsModule,DatePipe],changeDetection:ChangeDetectionStrategy.OnPush,templateUrl:'./reviews.html',styleUrl:'./reviews.scss'})
export class ReviewsManager{
 private readonly http=inject(HttpClient);private readonly destroy=inject(DestroyRef);private readonly root='/api/v1/admin/reviews';
 readonly result=signal<ReviewPage|null>(null);readonly busy=signal(false);readonly error=signal('');readonly message=signal('');readonly editing=signal(false);readonly saved=signal<Review|null>(null);
 readonly products=signal<{id:string;name:string;status:string}[]>([]);readonly productSearch=new Subject<string>();readonly photos=signal<Photo[]>([]);readonly stars=[1,2,3,4,5];
 draft=this.blank();query='';status='';productQuery='';dirty=false;
 constructor(){this.productSearch.pipe(debounceTime(250),switchMap(q=>this.http.get<{id:string;name:string;status:string}[]>(this.root+'/products',{params:{q}}).pipe(catchError(()=>of([])))),takeUntilDestroyed()).subscribe(rows=>this.products.set(rows));this.destroy.onDestroy(()=>this.releasePreview());void this.load(1);}
 private blank():ReviewInput{return{customerName:'',title:'',description:'',rating:0,productId:null,reviewDate:null,displayOrder:0,isPublished:false};}
 private headers(version:number){return{headers:new HttpHeaders({'If-Match':`"${version}"`})};}
 private releasePreview(){for(const photo of this.photos())if(photo.url.startsWith('blob:'))URL.revokeObjectURL(photo.url);}
 private accept(review:Review){this.saved.set(review);this.draft={customerName:review.customerName,title:review.title,description:review.description,rating:review.rating,productId:review.productId,reviewDate:review.reviewDate,displayOrder:review.displayOrder,isPublished:review.isPublished};this.releasePreview();this.photos.set(review.images.map(image=>({key:image.id,id:image.id,url:image.imageUrl})));this.dirty=false;}
 canLeave(){return !this.dirty||confirm('Discard unsaved review changes?');}
 async load(page:number){this.busy.set(true);this.error.set('');try{this.result.set(await firstValueFrom(this.http.get<ReviewPage>(this.root,{params:{q:this.query,status:this.status,page,pageSize:20}})));}catch(e){this.error.set(apiError(e));}finally{this.busy.set(false);}}
 create(){this.saved.set(null);this.draft=this.blank();this.releasePreview();this.photos.set([]);this.editing.set(true);this.error.set('');this.message.set('');this.dirty=false;this.productQuery='';this.productSearch.next('');}
 async open(review:Review){this.busy.set(true);this.error.set('');try{this.accept(await firstValueFrom(this.http.get<Review>(this.root+'/'+review.id)));this.editing.set(true);this.productSearch.next('');}catch(e){this.error.set(apiError(e));}finally{this.busy.set(false);}}
 cancel(){if(!this.canLeave())return;this.editing.set(false);this.dirty=false;this.releasePreview();this.photos.set([]);void this.load(this.result()?.page||1);}
 pick(event:Event,replaceIndex?:number){
  const input=event.target as HTMLInputElement,files=Array.from(input.files||[]);input.value='';if(!files.length)return;this.error.set('');
  if((replaceIndex===undefined?this.photos().length+files.length:files.length)>3||(replaceIndex!==undefined&&files.length!==1)){this.error.set('A review can contain a maximum of 3 photos. Remove a photo before adding more.');return;}
  if(files.some(file=>!['image/jpeg','image/png','image/webp'].includes(file.type)||file.size<=0||file.size>5*1024*1024)){this.error.set('Choose still JPEG, PNG or WebP photos, maximum 5 MB each.');return;}
  const next=[...this.photos()];if(replaceIndex!==undefined){const previous=next[replaceIndex];if(previous.url.startsWith('blob:'))URL.revokeObjectURL(previous.url);next[replaceIndex]={key:previous.key,id:previous.id,url:URL.createObjectURL(files[0]),file:files[0]};}
  else next.push(...files.map(file=>({key:crypto.randomUUID(),url:URL.createObjectURL(file),file})));this.photos.set(next);this.dirty=true;
 }
 removePhoto(index:number){const next=[...this.photos()],removed=next.splice(index,1)[0];if(removed.url.startsWith('blob:'))URL.revokeObjectURL(removed.url);this.photos.set(next);this.dirty=true;}
 movePhoto(index:number,direction:number){const next=[...this.photos()],target=index+direction;if(target<0||target>=next.length)return;[next[index],next[target]]=[next[target],next[index]];this.photos.set(next);this.dirty=true;}
 async save(publish:boolean){
  if(this.busy())return;if(!this.draft.customerName.trim()||!this.draft.title.trim()||!this.draft.description.trim()||this.draft.rating<1||this.draft.rating>5){this.error.set('Complete the customer name, title, description and a rating from 1 to 5.');return;}
  this.busy.set(true);this.error.set('');this.message.set('');
  const wanted:ReviewInput={...this.draft,reviewDate:this.draft.reviewDate||null,productId:this.draft.productId||null,isPublished:publish||this.draft.isPublished};
  try{
   const current=this.saved(),photos=[...this.photos()];const changingImages=photos.some(p=>p.file)||JSON.stringify(photos.map(p=>p.id))!==JSON.stringify(current?.images.map(i=>i.id)||[]);
   const input={...wanted,isPublished:changingImages?false:wanted.isPublished};
   let review=await firstValueFrom(current?this.http.put<Review>(this.root+'/'+current.id,input,this.headers(current.version)):this.http.post<Review>(this.root,input));this.saved.set(review);
   if(changingImages){
    for(const existing of review.images.filter(image=>!photos.some(photo=>photo.id===image.id))){review=await firstValueFrom(this.http.delete<Review>(this.root+'/'+review.id+'/images/'+existing.id,this.headers(review.version)));this.saved.set(review);}
    for(let index=0;index<photos.length;index++){
     const photo=photos[index];if(!photo.file)continue;const before=new Set(review.images.map(i=>i.id)),form=new FormData();form.append('file',photo.file);
     review=await firstValueFrom(photo.id?this.http.put<Review>(this.root+'/'+review.id+'/images/'+photo.id,form,this.headers(review.version)):this.http.post<Review>(this.root+'/'+review.id+'/images',form,this.headers(review.version)));this.saved.set(review);
     const uploaded=review.images.find(i=>!before.has(i.id))!;if(photo.url.startsWith('blob:'))URL.revokeObjectURL(photo.url);photos[index]={key:photo.key,id:uploaded.id,url:uploaded.imageUrl};this.photos.set([...photos]);
    }
    review=await firstValueFrom(this.http.put<Review>(this.root+'/'+review.id+'/images/order',{imageIds:photos.map(photo=>photo.id)},this.headers(review.version)));this.saved.set(review);
    if(wanted.isPublished)review=await firstValueFrom(this.http.put<Review>(this.root+'/'+review.id,wanted,this.headers(review.version)));
   }
   this.accept(review);this.message.set(review.isPublished?'Review saved and published.':'Review draft saved.');
  }catch(e){this.error.set(apiError(e));}finally{this.busy.set(false);}
 }
 async publish(review:Review){this.busy.set(true);this.error.set('');try{await firstValueFrom(this.http.patch<Review>(this.root+'/'+review.id+'/publish',{isPublished:!review.isPublished},this.headers(review.version)));this.message.set(review.isPublished?'Review unpublished.':'Review published.');}catch(e){this.error.set(apiError(e));return;}finally{this.busy.set(false);}await this.load(this.result()?.page||1);}
 async remove(review:Review){if(!confirm('Delete this review permanently? Its associated product will be preserved.'))return;this.busy.set(true);this.error.set('');try{await firstValueFrom(this.http.delete(this.root+'/'+review.id,this.headers(review.version)));this.message.set('Review deleted.');}catch(e){this.error.set(apiError(e));return;}finally{this.busy.set(false);}await this.load(this.result()?.page||1);}
 rating(value:number){return '\u2605'.repeat(value)+'\u2606'.repeat(5-value);}
 selectedMissing(){return !!this.draft.productId&&!this.products().some(p=>p.id===this.draft.productId);}
}
