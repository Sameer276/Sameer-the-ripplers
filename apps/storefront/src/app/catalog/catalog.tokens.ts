import { DOCUMENT } from '@angular/common';
import { InjectionToken, inject } from '@angular/core';
export const CATALOG_ORIGIN = new InjectionToken<string>('Catalog API origin', { providedIn: 'root', factory: () => inject(DOCUMENT).location.origin });
export const SITE_ORIGIN = new InjectionToken<string>('Canonical site origin', { providedIn: 'root', factory: () => {
  const doc = inject(DOCUMENT);
  const canonical = doc.querySelector<HTMLLinkElement>('link[rel="canonical"]');
  return canonical ? new URL(canonical.href).origin : doc.location.origin;
} });
