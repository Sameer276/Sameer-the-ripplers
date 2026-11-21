import {swatchColor} from '@ripplers/ui';
import {ChangeDetectionStrategy,Component,input} from '@angular/core';
import type {CatalogColor} from '../catalog/catalog.models';
@Component({selector:'rip-color-swatches',changeDetection:ChangeDetectionStrategy.OnPush,template:`<div role="group" aria-label="Available colors">@for(color of colors();track color.label){@if(swatchColor(color.label,color.hex);as hex){<span class="swatch" role="img" [style.background-color]="hex" [attr.aria-label]="color.label" [title]="color.label"></span>}@else{<span class="name">{{color.label}}</span>}}</div>`,styles:`:host{display:block}div{display:flex;align-items:center;flex-wrap:wrap;gap:6px;min-height:18px}.swatch{width:12px;height:12px;border:1px solid #888;outline-offset:2px}.name{font-size:.65rem;line-height:1.5;color:var(--sf-muted)}`})
export class ColorSwatches {readonly swatchColor=swatchColor;readonly colors=input<CatalogColor[]>([]);}
