export interface ImageSource { url: string; width: number; height: number; }
export interface CatalogImage { id: string; url: string; alt: string; width: number; height: number; sources: ImageSource[]; }
export interface CatalogColor { label: string; hex: string | null; }
export interface CatalogCard { id: string; slug: string; title: string; price: number; maxPrice: number; compareAtPrice: number | null; currency: 'PKR'; available: boolean; image: CatalogImage | null; colors: CatalogColor[]; }
export interface CatalogOption { name: string; value: string; color: string | null; }
export interface CatalogVariant { id: string; price: number; compareAtPrice: number | null; currency: 'PKR'; available: boolean; availableQuantity: number | null; options: CatalogOption[]; mediaId?: string | null; }
export interface Category { id: string; slug: string; name: string; parentId: string | null; sortOrder: number; }
export interface Collection { id: string; slug: string; name: string; description: string; isFeatured: boolean; }
export interface TaxonomyPage<T> { items: T[]; page: number; pageSize: number; totalItems: number; totalPages: number; }
export interface CatalogFacets { sizes: string[]; colors: CatalogColor[]; minPrice: number | null; maxPrice: number | null; }
export interface CatalogPage { items: CatalogCard[]; page: number; pageSize: number; totalItems: number; totalPages: number; facets: CatalogFacets; }
export interface CatalogProduct { id: string; slug: string; title: string; description: string; seoTitle: string | null; seoDescription: string | null; sizeGuide: string | null; vendor: string | null; productType: string | null; tags: string[]; categories: Category[]; variants: CatalogVariant[]; media: CatalogImage[]; related: CatalogCard[]; currency: 'PKR'; shippingInformation: string | null; returnPolicy: string | null; descriptionHtml?: string | null; attributes?: {name:string;value:string}[]; }
export interface CatalogHome { newArrivals: CatalogCard[]; featuredProducts: CatalogCard[]; categories: Category[]; featuredCollections: Collection[]; bestSellers: CatalogCard[]; popularitySupported: boolean; }
export type CatalogParams = Record<string, string | string[]>;
export interface LoadState<T> { loading: boolean; data: T | null; error: string | null; status: number; }
export const loading = <T>(): LoadState<T> => ({ loading: true, data: null, error: null, status: 0 });
export const loaded = <T>(data: T): LoadState<T> => ({ loading: false, data, error: null, status: 200 });
export function imageSources(image: CatalogImage | null): string { return image?.sources.map(source => `${source.url} ${source.width}w`).join(', ') ?? ''; }
const priceFormat = new Intl.NumberFormat('en-PK', { minimumFractionDigits: 0, maximumFractionDigits: 2 });
export function pkr(value: number): string { return `PKR ${priceFormat.format(value)}`; }
export function discountPercent(price: number, compare: number | null): number { return compare && compare > price ? Math.floor(((compare - price) / compare) * 100 + 1e-9) : 0; }
