import { ChangeDetectionStrategy, Component } from '@angular/core';
import { CartPanel } from './cart-panel';
@Component({imports:[CartPanel],changeDetection:ChangeDetectionStrategy.OnPush,template:`<section class="sf-container shopping-page"><p class="sf-eyebrow">THE RIPPLERS / YOUR SELECTION</p><h1>Your shopping bag</h1><rip-cart-panel/></section>`,styleUrl:'./shopping.scss'})
export class CartPage {}
