import { Routes } from '@angular/router';
export const routes: Routes = [
  {path:'account/orders/:number',title:'Your order | The Ripplers',loadComponent:()=>import('./customer/tracking').then(m=>m.CustomerTracking)},
  ...['login','register','forgot','reset','orders'].map(mode=>({path:'account/'+mode,data:{mode},title:'Your account | The Ripplers',loadComponent:()=>import('./customer/account').then(m=>m.CustomerAccount)})),
  {path:'account',data:{mode:'home'},title:'Your account | The Ripplers',loadComponent:()=>import('./customer/account').then(m=>m.CustomerAccount)},
  {path:'track',title:'Private tracking | The Ripplers',loadComponent:()=>import('./customer/tracking').then(m=>m.CustomerTracking)},
  {path:'newsletter',title:'Newsletter | The Ripplers',loadComponent:()=>import('./customer/newsletter').then(m=>m.Newsletter)},
  {path:'pages/:slug',loadComponent:()=>import('./content/page').then(m=>m.ContentPage)},
  { path: 'cart', title:'Your bag | The Ripplers', loadComponent:()=>import('./shopping/cart-page').then(m=>m.CartPage) },
  { path: 'checkout', title:'Cash on Delivery checkout | The Ripplers', loadComponent:()=>import('./shopping/checkout').then(m=>m.Checkout) },
  { path: 'order-confirmation/:number', title:'Your order | The Ripplers', loadComponent:()=>import('./shopping/confirmation').then(m=>m.Confirmation) },
  { path: '', title: 'The Ripplers', loadComponent: () => import('./home/home').then(m => m.Home) },
  { path: 'products', loadComponent: () => import('./catalog/listing').then(m => m.CatalogListing) },
  { path: 'products/:slug', loadComponent: () => import('./catalog/product').then(m => m.ProductDetail) },
  { path: 'search', data: { kind: 'search' }, loadComponent: () => import('./catalog/listing').then(m => m.CatalogListing) },
  { path: 'categories', data: { kind: 'categories' }, loadComponent: () => import('./catalog/directory').then(m => m.CatalogDirectory) },
  { path: 'categories/:slug', data: { kind: 'category' }, loadComponent: () => import('./catalog/listing').then(m => m.CatalogListing) },
  { path: 'collections', data: { kind: 'collections' }, loadComponent: () => import('./catalog/directory').then(m => m.CatalogDirectory) },
  { path: 'collections/:slug', data: { kind: 'collection' }, loadComponent: () => import('./catalog/listing').then(m => m.CatalogListing) },
  { path: '**', title: 'Page not found | The Ripplers', loadComponent: () => import('./not-found/not-found').then(m => m.NotFound) }
];
