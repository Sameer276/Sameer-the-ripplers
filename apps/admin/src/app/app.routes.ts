import { Routes, CanDeactivateFn } from '@angular/router';
import { catalogGuard, staffGuard, inventoryGuard, ordersGuard, adminGuard,contentGuard,customersGuard } from './auth/session';
export interface DirtyEditor {canLeave():boolean;}
const unsaved:CanDeactivateFn<DirtyEditor>=(component)=>component.canLeave();
export const routes:Routes=[
{path:'reviews',canActivate:[adminGuard],canDeactivate:[unsaved],title:'Reviews | The Ripplers Admin',loadComponent:()=>import('./reviews/reviews').then(m=>m.ReviewsManager)},
{path:'login',title:'Sign in | The Ripplers Admin',loadComponent:()=>import('./auth/login').then(m=>m.Login)},
{path:'forbidden',canActivate:[staffGuard],loadComponent:()=>import('./auth/forbidden').then(m=>m.Forbidden)},
{path:'',canActivate:[staffGuard],title:'Overview | The Ripplers Admin',loadComponent:()=>import('./overview/overview').then(m=>m.Overview)},
{path:'customers',canActivate:[customersGuard],title:'Customers | The Ripplers Admin',loadComponent:()=>import('./engagement/customers').then(m=>m.Customers)},
{path:'customers/:id',canActivate:[customersGuard],title:'Customer | The Ripplers Admin',loadComponent:()=>import('./engagement/customers').then(m=>m.Customers)},
{path:'discounts',canActivate:[adminGuard],title:'Discounts | The Ripplers Admin',loadComponent:()=>import('./engagement/coupons').then(m=>m.Coupons)},
...['pages','banners','site'].map((part,index)=>({path:'content/'+part,data:{kind:['Page','Banner','Site'][index]},canActivate:[contentGuard],title:'Content | The Ripplers Admin',loadComponent:()=>import('./engagement/content').then(m=>m.ContentManager)})),
{path:'newsletter',canActivate:[adminGuard],title:'Newsletter | The Ripplers Admin',loadComponent:()=>import('./engagement/communications').then(m=>m.Communications)},
{path:'notifications',canActivate:[adminGuard],data:{notifications:true},title:'Notifications | The Ripplers Admin',loadComponent:()=>import('./engagement/communications').then(m=>m.Communications)},
{path:'orders',canActivate:[ordersGuard],title:'Orders | The Ripplers Admin',loadComponent:()=>import('./orders/orders').then(m=>m.Orders)},
{path:'orders/:id',canActivate:[ordersGuard],title:'Order details | The Ripplers Admin',loadComponent:()=>import('./orders/detail').then(m=>m.OrderDetails)},
{path:'cod',canActivate:[ordersGuard],data:{cod:true},title:'COD management | The Ripplers Admin',loadComponent:()=>import('./orders/orders').then(m=>m.Orders)},
{path:'shipping',canActivate:[adminGuard],title:'Shipping settings | The Ripplers Admin',loadComponent:()=>import('./orders/shipping').then(m=>m.ShippingSettings)},
{path:'settings/business',canActivate:[adminGuard],title:'Business and branding | The Ripplers Admin',loadComponent:()=>import('./engagement/business').then(m=>m.BusinessSettings)},
{path:'products',canActivate:[catalogGuard],title:'Products | The Ripplers Admin',loadComponent:()=>import('./catalog/products').then(m=>m.Products)},
{path:'inventory',canActivate:[inventoryGuard],title:'Inventory | The Ripplers Admin',loadComponent:()=>import('./inventory/inventory').then(m=>m.Inventory)},
{path:'inventory/reservations',canActivate:[inventoryGuard],title:'Reservations | The Ripplers Admin',loadComponent:()=>import('./inventory/reservations').then(m=>m.Reservations)},
{path:'inventory/:id',canActivate:[inventoryGuard],title:'Variant stock | The Ripplers Admin',loadComponent:()=>import('./inventory/variant').then(m=>m.VariantInventory)},
{path:'products/new',canActivate:[catalogGuard],canDeactivate:[unsaved],title:'Add product | The Ripplers Admin',loadComponent:()=>import('./catalog/editor').then(m=>m.ProductEditor)},
{path:'products/:id',canActivate:[catalogGuard],canDeactivate:[unsaved],title:'Edit product | The Ripplers Admin',loadComponent:()=>import('./catalog/editor').then(m=>m.ProductEditor)},
{path:'categories',canActivate:[catalogGuard],title:'Categories | The Ripplers Admin',loadComponent:()=>import('./catalog/taxonomy').then(m=>m.TaxonomyManager)},
{path:'collections',canActivate:[catalogGuard],title:'Collections | The Ripplers Admin',loadComponent:()=>import('./catalog/taxonomy').then(m=>m.TaxonomyManager)},
{path:'system',canActivate:[staffGuard],title:'System | The Ripplers Admin',loadComponent:()=>import('./system/system').then(m=>m.System)},
{path:'**',redirectTo:''}];
