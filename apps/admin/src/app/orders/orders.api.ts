import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
export interface OrderRow{id:string;number:string;status:string;paymentStatus:string;customer:string;total:number;createdAt:string;version:number;}
export interface OrderPage{items:OrderRow[];totalItems:number;totalPages:number;page:number;}
export interface OrderDetail{id:string;version:number;order:{number:string;status:string;paymentStatus:string;total:number;subtotal:number;discountAmount:number;shippingFee:number;codFee:number;createdAt:string;items:{title:string;options:string;quantity:number;unitPrice:number;lineTotal:number}[]};delivery:{Details:{FullName:string;Phone:string;Email:string|null;Locality:string;Address:string;PostalCode:string|null;Instructions:string|null};Province:string;City:string};reservation:{id:string;status:string;expiresAt:string;allocations:{variantId:string;locationId:string;quantity:number}[]};history:{status:string;reason:string;actorId:string|null;createdAt:string}[];shipment:{courier:string;trackingNumber:string;notes:string;shippedAt:string}|null;shipmentHistory:{event:string;courier:string;trackingNumber:string;notes:string;createdAt:string}[];cod:{kind:string;amount:number;reference:string;notes:string;occurredAt:string;actorId:string}[];restock:{inspection:string;createdAt:string}|null;}
export const orderStatuses=['PendingConfirmation','Confirmed','Processing','Packed','Shipped','Delivered','DeliveryFailed','Cancelled','Returned'];
export const paymentStatuses=['Uncollected','Collected','FailedCollection','Refunded'];
@Injectable({providedIn:'root'})
export class OrdersApi{
 private readonly http=inject(HttpClient);
 get<T>(path:string,params:Record<string,string|number>={}){return firstValueFrom(this.http.get<T>('/api/v1/admin/orders'+path,{params:new HttpParams({fromObject:params})}));}
 action(id:string,version:number,key:string,body:unknown){return firstValueFrom(this.http.post<OrderDetail>('/api/v1/admin/orders/'+id+'/actions',body,{headers:new HttpHeaders({'If-Match':`"${version}"`,'Idempotency-Key':key})}));}
}
export const pkr=(amount:number)=>'PKR '+new Intl.NumberFormat('en-PK',{maximumFractionDigits:2}).format(amount);
export const localDate=(value:string)=>new Intl.DateTimeFormat('en-PK',{dateStyle:'medium',timeStyle:'short'}).format(new Date(value));
