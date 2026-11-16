import {ChangeDetectionStrategy,Component,input} from '@angular/core';
import {RouterLink} from '@angular/router';
import {Icon} from '../ui/icon';
import type {CatalogParams} from './catalog.models';
export interface FilterChip {label:string;query:CatalogParams;}
@Component({selector:'rip-active-filters',imports:[RouterLink,Icon],changeDetection:ChangeDetectionStrategy.OnPush,template:`@if(chips().length){<nav aria-label="Active filters">@for(chip of chips();track chip.label){<a [routerLink]="[]" [queryParams]="chip.query" [attr.aria-label]="'Remove '+chip.label">{{chip.label}} <rip-icon name="close"/></a>}</nav>}`,styles:`nav{display:flex;gap:8px;flex-wrap:wrap;padding:0 20px 14px}a{display:inline-flex;align-items:center;gap:8px;min-height:36px;padding:6px 10px;border:1px solid var(--sf-line);text-decoration:none;font-size:.72rem}rip-icon{width:12px;height:12px}`})
export class ActiveFilters {readonly chips=input<FilterChip[]>([]);}
