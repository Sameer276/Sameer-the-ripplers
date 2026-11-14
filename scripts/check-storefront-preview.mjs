// Keep the Phase 3 check command usable after the catalog/search became live.
process.env.CATALOG_PREVIEW_URL ??= process.env.STOREFRONT_URL ?? 'http://127.0.0.1:4200';
process.env.CATALOG_PREVIEW_OUTPUT ??= '.local/storefront-preview';
await import('./check-catalog-preview.mjs');
