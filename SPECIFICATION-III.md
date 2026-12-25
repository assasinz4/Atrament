# Atrament · Additional features and scope refinement

This specification takes precedence over the original brief, specification II and the earlier worldbuilding contract. Atrament remains an offline, user-owned document and knowledge workspace. The permanent exclusion of artificial intelligence applies to the application, extensions supplied with it and optional integrations.

## Relationship contract

Only the user creates a relationship. The user selects the target and chooses a name, direction, optional inverse label, properties and usage. Labels are opaque strings. Matching a title, name, alias, dialogue, narrative passage or another relationship label never proposes a relationship, instantiates an edge or merges entities. Duplicate review may group identical identifiers or labels for manual inspection. It must never select a retained entity automatically. Templates and inherited properties do not create relationship edges.

Generic trees and graphs consume the same explicit edge set. The stored owner is the page on which the relationship was authored. Direction may point away from or toward that page, or be undirected. Inverse text changes a displayed label only. Filtering by user-selected name must not determine direction, parentage or constraints. Repeated nodes and cycles are indicated without discarding links. An undirected tree uses traversal order only. Its display root conveys no meaning. Family trees, organizational structures, religious hierarchies, evolutionary trees and succession diagrams all use this contract.

Item ownership is represented by any explicitly named reference, with the dates, source and perspective the user enters. Changing ownership adds a new dated record. The program never assigns ownership or enforces exclusivity based on a name. A relationship matrix, custom form or scene planner should reuse queries, templates, fields, tables and layouts. Do not add dedicated domain editors.

## Shared editing and review

One selection dialog handles bulk edits, literal workspace replacement and exports. The user can opt into all worlds. Show only compatible shared properties, compute a before/after preview, invalidate it after input changes and apply it in one revision-checked transaction. An undo must refuse to overwrite a subsequent edit. Preserve IDs and styles outside matching text. Files and spreadsheet formulas require their own editors.

A page layout carries text size, width, installed font, reading direction and an optional named alphabet. Save named workspace layouts containing active and open pages, folded navigation, width, panel state and focus mode. Focus mode remains reversible from the keyboard. Reuse existing menus, a single editor and contextual dialogs.

Comments support whole pages, blocks and quoted passages. Preserve the original quote if edited out. When tracking is enabled, retain document snapshots on committed changes. Compare a prior revision or another document with the current page. Restoration creates a new revision. Detect orphaned pages and show dependencies before moving referenced pages to trash.

## Worlds and projections

Worlds share a workspace file, settings and immutable attachment storage. Pages, entity indexes, sheet lookups, layouts and navigation are scoped to the selected world. A full backup covers all worlds. Independent worlds are not branches of each other. A branch changes a projection of its own world.

Views apply explicit filters for perspective and validity. Show unrestricted facts plus those assigned to the chosen perspective. Do not infer perspective from text. The author retains access to the underlying records. Visibility in an editorial projection is not access control. A dated display name is an ordinary text fact explicitly marked as a historical name. Concurrent names can coexist. All references keep using UUIDs.

A recurrence is one event with a bounded repeat interval and occurrence count. Reuse the existing calendar and timeline arithmetic. Narrative order is independent of chronology. Plot arcs, mysteries, scenes and chapters share one dated visualization. The first version supports intervals measured in calendar years.

Type and template inheritance use a chosen base page and an acyclic reference. The nearest explicit type and eligible property values override defaults. Relationship rows, private publication permissions and map features are not inherited. Dynamic queries apply explicit comparisons and aggregates to visible properties. Calculated properties select an aggregation, a source field and an optional exact relationship label. They cannot execute code or infer semantics.

## Interchange

Provide batch text archives and EPUB books from a deliberate page selection. Show the included pages and export limitations. Keep private exports separate from the restricted wiki publisher. Monitor external sources only after an explicit local file selection. Detect modification or unavailability without overwriting stored bytes. Never take a filesystem path from an imported workspace as permission to read it.

## Product boundaries

- Defer guided worldbuilding, astronomical calendars and optional resource tracking.
- Keep basic imported raster overlays compatible. Advanced mapping, geographical calculations, heraldry, weather, planetary modeling, demographics, procedural geography and floor plans belong to a future independent Project Serein mapping application.
- Support character entry, alphabets and fonts here. Advanced language construction is outside this release and may become a separate application if demand warrants it.
- Exclude economic simulation, dedicated magic-system or constitutional designers, local network synchronization and self-hosting. User-authored documents and calculations about these subjects remain ordinary data.

## Acceptance

Use synthetic workspaces to check isolation, revision conflicts, reversible batches, retained styling, annotations, source change detection, explicit tree traversal, perspective filtering, recurrence, inheritance cycles, aggregate invalidation and export structure. Test clean upgrades, offline use and unrelated existing editors. Track limits in KNOWN_LIMITATIONS.md.
