import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
@Component({imports:[RouterLink],template:`<section class="panel"><h1>Access restricted</h1><p>Your staff role does not permit access to this workspace. Use the navigation to open an authorized area.</p><a routerLink="/">Back to overview</a></section>`})
export class Forbidden {}
