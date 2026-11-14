import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
@Component({ selector: 'rip-not-found', imports: [RouterLink], changeDetection: ChangeDetectionStrategy.OnPush, template: '<section><h1>Page not found</h1><p>This page is not available.</p><a class="button" routerLink="/">Return home</a></section>', styles: 'section { padding: 5rem 5vw; min-height: 60vh; }' })
export class NotFound {}
