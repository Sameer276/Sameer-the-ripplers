// Standard named colors are display fallbacks, not stored merchant swatch assignments.
const named: Readonly<Record<string,string>> = {
 black:'#000000',white:'#ffffff',blue:'#0000ff',green:'#008000',purple:'#800080',red:'#ff0000',
 yellow:'#ffff00',orange:'#ffa500',pink:'#ffc0cb',gray:'#808080',grey:'#808080',navy:'#000080',
 brown:'#a52a2a',beige:'#f5f5dc',ivory:'#fffff0',olive:'#808000',teal:'#008080',maroon:'#800000',
 indigo:'#4b0082',violet:'#ee82ee',silver:'#c0c0c0',gold:'#ffd700',skyblue:'#87ceeb',
 lightblue:'#add8e6',lightgray:'#d3d3d3',lightgrey:'#d3d3d3',darkgreen:'#006400',darkblue:'#00008b',
 darkgray:'#a9a9a9',darkgrey:'#a9a9a9',lavender:'#e6e6fa',coral:'#ff7f50',turquoise:'#40e0d0'
};
export function swatchColor(label:string,configured?:string|null):string|null {
 if(configured&&/^#[0-9a-f]{6}$/i.test(configured))return configured.toLowerCase();
 const key=label.trim().toLowerCase().replace(/\s+/g,'');
 return Object.hasOwn(named,key)?named[key]:null;
}
