// Compatibility entry for the original Phase 3 feature path. The live collection
// directory now shares the PostgreSQL-backed catalog directory implementation.
export { CatalogDirectory as Collection } from '../catalog/directory';
