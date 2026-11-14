import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
export interface InventoryRow {id:string;version:number;productId:string;title:string;slug:string;status:string;sku:string|null;tracked:boolean;retired:boolean;lowStockThreshold:number;onHand:number;reserved:number;options:string[];}
export interface Balance {locationId:string;name:string;enabled:boolean;onHand:number;reserved:number;version:number;}
export interface InventoryView {variant:InventoryRow;balances:Balance[];}
export interface Page<T> {items:T[];totalItems:number;page:number;totalPages:number;alertsEnabled?:boolean;}
export interface Movement {id:string;operationId:string;location:string;kind:string;onHandDelta:number;reservedDelta:number;reason:string;actorId:string|null;reservationId:string|null;createdAt:string;}
export interface Reservation {id:string;state:string;units:number;createdAt:string;expiresAt:string;}
@Injectable({providedIn:'root'})
export class InventoryApi {
 private readonly http=inject(HttpClient);private readonly root='/api/v1/admin/inventory';
 get<T>(path:string,params:Record<string,string|number>={}):Promise<T>{return firstValueFrom(this.http.get<T>(this.root+path,{params}));}
 adjust(id:string,body:{locationId:string;delta:number;reason:string;version:number},key:string):Promise<unknown>{return firstValueFrom(this.http.post(this.root+`/variants/${id}/adjustments`,body,{headers:{'Idempotency-Key':key}}));}
 threshold(id:string,value:number,version:number):Promise<unknown>{return firstValueFrom(this.http.put(this.root+`/variants/${id}/threshold`,{lowStockThreshold:value},{headers:{'If-Match':`"${version}"`}}));}
 release(id:string,reason:string):Promise<unknown>{return firstValueFrom(this.http.post(this.root+`/reservations/${id}/release`,{reason}));}
}
