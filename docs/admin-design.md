# Administration design

## Reference and scope

The supplied screenshots show a dark left navigation, white/light workspace,
rounded grouped panels, and a wide primary product column with a narrow secondary
column. Read the screenshots as layout references, not as approval to copy Shopify
branding, unrelated apps, dollar defaults, store addresses, or AI assistant features.

Phase 1 implements the responsive navigation shell, overview, system connection
page, shared panel/badge, and a labeled product-layout plan. Product forms, CRUD,
uploads, database persistence, and rich text are explicitly deferred to Phase 5.
No Save button pretends to persist nonexistent entities. Planned modules appear as
plain text rather than broken links. The shell exposes no private business data.

## Phase 5 implementation

The editor is implemented; see [setup and first product](phase-5-admin.md) and
[verification](phase-5-results.md). Authenticated server uploads are processed and
finalized into owned object keys in one operation rather than exposing signed
upload URLs. Custom metafields remain outside this phase.

## Original product editor blueprint (Phase 5)

| Primary column | Secondary column |
| --- | --- |
| Title and description with accessible rich-text toolbar | Draft/Active/Archived status |
| Ordered media upload/reorder/alt text | Publication controls |
| Category selection | Type and vendor |
| PKR price, compare-at, cost, tax configuration | Collections and tags |
| Inventory tracking, location quantities, SKU/barcode | Field validation summary |
| Physical product, packaging, dimensions, weight, origin, HS code | Save state/version information |
| Size/color options, generated variants and per-variant stock/prices | |
| Typed custom metafields | |
| SEO preview, title, description, slug | |

Keep two columns above approximately 1100px once measured; stack logically below.
Panel boundaries match mental tasks, with compact persistent labels and inline help.
Use a sticky save/discard bar only after changes exist, and warn before losing dirty
forms. Save writes all validated fields to the API, handles concurrency conflict,
and reports real success/failure. Archive is reversible; destructive media deletion
requires ownership checks and explicit intent.

Reactive typed forms own field state and validation. Use CDK where it solves focus,
overlay, drag/reorder, and keyboard accessibility. Rich text must use a maintained
editor with an explicit allowed-node/attribute schema and server sanitization;
never use raw `innerHTML` or browser `execCommand` as the persistence security model.
Document editor licensing before adoption. Media uploads use signed temporary
object keys, MIME sniffing, decode/re-encode, size/dimension limits, scanning where
appropriate, and a finalize ownership check. File extension alone is insufficient.

## Modules and interaction rules

Overview metrics must distinguish collected COD from order value. An empty database
shows honest empty states instead of fabricated sales. Products use server search,
status filters, pagination and reversible archive. Inventory adjustments require
quantity, location, reason, actor and append-only history. Orders use explicit
allowed transitions, separate payment state, shipping/tracking details, cancellation
and return handling. Customer pages enforce permission checks and redact PII where
unnecessary. Marketing/content/settings use preview/draft/publish/versioning.

Every admin endpoint requires the appropriate server policy; frontend guards hide
unavailable routes but do not grant access. Proposed roles: Admin, CatalogManager,
Fulfillment, CustomerSupport, and ContentEditor. Final permission matrix belongs in
Phase 2 and must include negative authorization tests. Cookies/CSRF and audited
changes apply to every write; no secrets or database connections enter browser code.

The reusable system consists of semantic tokens, Panel, Badge, future Field/Error,
SaveBar, EmptyState, DataTable, StatusTimeline, ImagePicker, OptionEditor, and
MoneyInput. Keep feature rules local and introduce abstractions only when used.
