export interface BusinessConfiguration {
 brandName:string;dispatchCity:string;contactEmail:string|null;supportPhone:string|null;whatsApp:string|null;address:string|null;hours:string|null;
 socialLinks:{label:string;href:string}[]|null;logoId:string|null;logoAlt:string|null;faviconId:string|null;
}
export const blankBusiness=():BusinessConfiguration=>({brandName:'The Ripplers',dispatchCity:'Lahore',contactEmail:null,supportPhone:null,whatsApp:null,address:null,hours:null,socialLinks:[],logoId:null,logoAlt:null,faviconId:null});
export interface ContentData {title:string;body:string;seoTitle:string|null;seoDescription:string|null;imageId:string|null;imageAlt:string|null;link:string|null;linkLabel:string|null;placement:string;sortOrder:number;navigation:{label:string;href:string}[]|null;footerText:string|null;featuredCategoryIds:string[]|null;featuredCollectionIds:string[]|null;newsletterEnabled:boolean;business?:BusinessConfiguration|null;featuredProductIds?:string[]|null;}
export interface ContentDocument {id:string;version:number;status:string;draft:ContentData;assets:{id:string;width:number;height:number;preview:string}[];}
export const blankContent=():ContentData=>({title:'The Ripplers business configuration',body:'',seoTitle:null,seoDescription:null,imageId:null,imageAlt:null,link:null,linkLabel:null,placement:'Promotion',sortOrder:0,navigation:[],footerText:null,featuredCategoryIds:[],featuredCollectionIds:[],newsletterEnabled:false,business:blankBusiness()});
