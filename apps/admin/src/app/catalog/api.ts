import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

export interface OptionInput {name:string;values:string[];colorValues?:Record<string,string|null>|null;}
export interface Stock {locationId:string;version:number;available:number;}
export interface Variant {id:string|null;options:Record<string,string>;sku:string|null;barcode:string|null;price:number;compareAtPrice:number|null;cost:number|null;taxable:boolean;trackInventory:boolean;physical:boolean;weightKg:number|null;lengthCm:number;widthCm:number;heightCm:number;countryOfOrigin:string|null;hsCode:string|null;lowStockThreshold:number;continueSellingWhenOutOfStock:boolean;mediaId:string|null;stock:Stock[];}
export interface ProductAttribute {name:string;value:string;}
export interface ProductInput {media?:{id:string;altText:string;sortOrder:number}[];title:string;slug:string;descriptionDocument:string|null;description:string;status:number;isFeatured:boolean;sizeGuide:string|null;vendor:string|null;productType:string|null;seoTitle:string|null;seoDescription:string|null;categoryIds:string[];collectionIds:string[];tags:string[];options:OptionInput[];variants:Variant[];attributes?:ProductAttribute[];}
export interface Media {id:string;altText:string;sortOrder:number;width:number;height:number;url:string|null;originalAvailable?:boolean;}
export interface ProductView {id:string;version:number;data:ProductInput;media:Media[];}
export interface ProductRow {id:string;version:number;title:string;slug:string;status:string;price:number|null;inventory:number;untracked:boolean;categories:string[];imageId:string|null;createdAt:string;needsReview?:boolean;stockConfigured?:boolean;}
export interface Page<T> {items:T[];page:number;totalPages:number;totalItems:number;}
export interface Taxonomy {id:string;version:number;name:string;slug:string;parentId?:string|null;status?:string;description?:string;isFeatured?:boolean;}
export interface Location {id:string;name:string;}
export function blankVariant(options:Record<string,string> = {}):Variant {return {id:null,options,sku:null,barcode:null,price:0,compareAtPrice:null,cost:null,taxable:false,trackInventory:true,physical:true,weightKg:0,lengthCm:0,widthCm:0,heightCm:0,countryOfOrigin:null,hsCode:null,lowStockThreshold:0,continueSellingWhenOutOfStock:false,mediaId:null,stock:[]};}
export function blankProduct():ProductInput {return {title:'',slug:'',descriptionDocument:null,description:'',status:0,isFeatured:false,sizeGuide:null,vendor:null,productType:null,seoTitle:null,seoDescription:null,categoryIds:[],collectionIds:[],tags:[],options:[],variants:[blankVariant()],attributes:[]};}
@Injectable({providedIn:'root'})
export class AdminApi {
  private readonly http=inject(HttpClient); readonly root='/api/v1/admin/catalog';
  get<T>(path:string,params:Record<string,string|number>={}):Promise<T> {return firstValueFrom(this.http.get<T>(this.root+path,{params:new HttpParams({fromObject:params})}));}
  send<T>(method:string,path:string,body:unknown,version?:number):Promise<T> {return firstValueFrom(this.http.request<T>(method,this.root+path,{body,headers:version===undefined?{}:{'If-Match':`"${version}"`}}));}
}
