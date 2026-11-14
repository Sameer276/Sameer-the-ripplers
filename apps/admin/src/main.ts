import { bootstrapApplication } from '@angular/platform-browser';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { secureApi } from './app/auth/session';
import { provideRouter } from '@angular/router';
import { App } from './app/app';
import { routes } from './app/app.routes';
bootstrapApplication(App, { providers: [provideHttpClient(withFetch(), withInterceptors([secureApi])), provideRouter(routes)] }).catch(() => document.body.textContent = 'The admin could not load. Please refresh.');
