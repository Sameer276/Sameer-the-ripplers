import {ChangeDetectionStrategy, Component, computed, input} from '@angular/core';
import {RouterLink} from '@angular/router';

interface Part {text:string;href:string|null;local:boolean;external:boolean}
interface Block {kind:'heading'|'paragraph'|'list';parts:Part[];items:Part[][]}
// Deliberately small text-formatting subset: no HTML execution, embedded images or scripts.
function destination(value:string):string|null {
 if(/[\s<>\\\u0000-\u001f]/.test(value))return null;
 if(value.startsWith('/')&&!value.startsWith('//'))return value;
 if(/^mailto:[^@\s]+@[^@\s]+$/.test(value)||/^tel:\+?[0-9()-]+$/.test(value))return value;
 try {const url=new URL(value);return url.protocol==='https:'&&!url.username&&!url.password&&url.port===''?value:null;}catch{return null;}
}
function inline(text:string):Part[] {
 const result:Part[]=[];const pattern=/\[([^\]\n]+)\]\(([^)\s]+)\)/g;let start=0;
 for(const match of text.matchAll(pattern)){
  if(match.index!>start)result.push({text:text.slice(start,match.index),href:null,local:false,external:false});
  const href=destination(match[2]);result.push({text:match[1],href,local:!!href?.startsWith('/'),external:!!href?.startsWith('https:')});start=match.index!+match[0].length;
 }
 if(start<text.length)result.push({text:text.slice(start),href:null,local:false,external:false});return result;
}
function parse(text:string):Block[] {
 const lines=text.replace(/\r\n/g,'\n').split('\n'),blocks:Block[]=[];
 for(let index=0;index<lines.length;){
  const line=lines[index].trim();if(!line){index++;continue;}
  if(/^#{1,6} /.test(line)){blocks.push({kind:'heading',parts:inline(line.replace(/^#{1,6} /,'')),items:[]});index++;continue;}
  if(/^- /.test(line)){
   const items:Part[][]=[];
   while(index<lines.length){const item=lines[index].trim();if(!item){index++;continue;}if(!/^- /.test(item))break;items.push(inline(item.slice(2)));index++;}
   blocks.push({kind:'list',parts:[],items});continue;
  }
  const paragraph:string[]=[];
  while(index<lines.length&&lines[index].trim()&&!/^(#{1,6} |- )/.test(lines[index].trim()))paragraph.push(lines[index++]);
  blocks.push({kind:'paragraph',parts:inline(paragraph.join('\n')),items:[]});
 }
 return blocks;
}
@Component({selector:'rip-content-body',imports:[RouterLink],changeDetection:ChangeDetectionStrategy.OnPush,
 template:`@for(block of blocks();track $index){@switch(block.kind){
 @case('heading'){<h2>@for(part of block.parts;track $index){@if(part.href&&part.local){<a [routerLink]="part.href">{{part.text}}</a>}@else if(part.href){<a [href]="part.href" [attr.target]="part.external?'_blank':null" rel="noopener noreferrer">{{part.text}}</a>}@else{{{part.text}}}}</h2>}
 @case('list'){<ul>@for(item of block.items;track $index){<li>@for(part of item;track $index){@if(part.href&&part.local){<a [routerLink]="part.href">{{part.text}}</a>}@else if(part.href){<a [href]="part.href" [attr.target]="part.external?'_blank':null" rel="noopener noreferrer">{{part.text}}</a>}@else{{{part.text}}}}</li>}</ul>}
 @default{<p>@for(part of block.parts;track $index){@if(part.href&&part.local){<a [routerLink]="part.href">{{part.text}}</a>}@else if(part.href){<a [href]="part.href" [attr.target]="part.external?'_blank':null" rel="noopener noreferrer">{{part.text}}</a>}@else{{{part.text}}}}</p>}
 }}`,
 styles:`:host{display:block;min-width:0;line-height:1.75;overflow-wrap:anywhere;color:inherit}h2{font-size:clamp(1.15rem,2vw,1.4rem);font-weight:500;line-height:1.4;margin:1.8em 0 .65em}p{white-space:pre-line;margin:0 0 1em}ul{padding-inline-start:1.4em;margin:0 0 1.2em}li{margin:.4em 0}a{color:inherit;text-decoration:underline;text-underline-offset:3px}a:focus-visible{outline:2px solid currentColor;outline-offset:3px}:host(.editorial){line-height:1.85}:host(.editorial) h2{font-size:17px;letter-spacing:-.015em;font-weight:500;line-height:1.5;border-top:1px solid #e8e8e4;padding-top:26px;margin:32px 0 16px;color:#171717}:host(.editorial)>h2:first-child{border-top:0;padding-top:0;margin-top:0}:host(.editorial) p{margin-bottom:20px}:host(.editorial) li{margin:10px 0;padding-left:4px}:host(.editorial) a{text-decoration-color:#a3a39b;transition:text-decoration-color .15s}:host(.editorial) a:hover{text-decoration-color:#111}:host(.contact-body) p{line-height:2.2;margin:0}:host(.contact-body) a{font-weight:500;color:#171717}@media(max-width:640px){:host(.editorial) h2{font-size:16px;margin-top:26px;padding-top:22px}}`})
export class ContentBody {readonly text=input('');readonly blocks=computed(()=>parse(this.text()));}
