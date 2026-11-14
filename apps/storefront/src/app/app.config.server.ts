import { ApplicationConfig, REQUEST, inject, mergeApplicationConfig } from '@angular/core';
import { HTTP_TRANSFER_CACHE_ORIGIN_MAP } from '@angular/common/http';
import { provideServerRendering, withRoutes, RenderMode } from '@angular/ssr';
import { appConfig } from './app.config';
import { CATALOG_ORIGIN, SITE_ORIGIN } from './catalog/catalog.tokens';
const requestOrigin=()=>{const request=inject(REQUEST,{optional:true});return new URL(request?.headers.get('x-ripplers-render-origin')??request?.url??'http://localhost:4000').origin;};
const apiOrigin = () => new URL(process.env['API_ORIGIN'] ?? 'http://127.0.0.1:5080').origin;
const serverConfig: ApplicationConfig = { providers: [
  provideServerRendering(withRoutes([{ path: '**', renderMode: RenderMode.Server }])),
  { provide: CATALOG_ORIGIN, useFactory: apiOrigin },
  { provide: SITE_ORIGIN, useFactory: () => process.env['SITE_ORIGIN'] ? new URL(process.env['SITE_ORIGIN']).origin : requestOrigin() },
  { provide: HTTP_TRANSFER_CACHE_ORIGIN_MAP, useFactory: () => ({ [apiOrigin()]: requestOrigin() }) }
] };
export const config = mergeApplicationConfig(appConfig, serverConfig);
