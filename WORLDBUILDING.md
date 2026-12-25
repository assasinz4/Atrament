# Atrament Worldbuilding · release contract

[Scope refinement III](SPECIFICATION-III.md) overrides earlier language. This document extends sections 31–73. Section 31 is permanent across every edition and every optional module. No model, embedding service, provider setup or AI extension belongs in the product. Search uses literal comparisons, reports traverse user records, and random tables replay explicit choices from a seed. Offline access, native backups, readable exports and the original general-purpose editor are mandatory.

## Entity and time contract

A page can be a note, an entity, a reusable starting point, or a page with an optional role. A role activates behavior independently of user-supplied type names. A family, religion, nation, species or settlement can use any combination of properties, rich text, file attachments and sheets. Creating from a page gives new identifiers to its blocks and facts without creating relationship edges. Authored types and status labels must stay editable. Removing a profile or disabling a module must preserve the data it displays.

A calendar page defines fixed month lengths and a named era relative to workspace year zero. Dates use a year and one-based day or an anchor plus signed year and day offsets. Exact and approximate dates must remain distinguishable. Dependent events inherit their anchor’s calendar and uncertainty. A missing anchor is unresolved. Dependency loops produce a diagnostic. Never convert unrelated calendars by guessing a date. An event occupies its start through its end, inclusive. A zero-day duration is a single date.

Historical state uses the selected year. It shows all matching facts, including competing claims, without filling gaps. Age is a difference of year numbers. Year-based filters include events overlapping that year. Facts may depend on an event start, an event end, or a computed event date or age. Both independent limits and event limits apply. The same record controls the inspector, atlas, graph and dated map views. Future precision levels must refine these queries without inventing a day for undocumented history.

## Maps and diagrams

Use a page’s raster attachment as the base map. Keep annotations on facts and store normalized geometry relative to the attachment block. Markers and polygons can open pages, including pages with their own maps. A feature can have its own layer and validity period. Record changes as successive dated features. Do not interpolate territory between snapshots. The thumbnail board reuses attachment bytes.

Generic tree and graph views read only explicitly defined links. Filter by a relationship label to examine ancestry, marriage, succession, dynasties, membership or organizational structures. Users define what each link means. Directed cycles and non-human family arrangements remain representable. Never infer parentage, exclusivity or death rules.

## Canon, review and alternative scenarios

Canon is a user-defined label, separate from perspective, citation text and historical validity. A claim can be a character belief, public account, narrator report, reader knowledge or a fact explicitly declared objective. The program makes no truth judgment. Overlapping literal claims with the same perspective and canon are flagged for review. A different perspective can coexist without that warning. Review codes can be marked intentional per page.

The impact view follows explicit event and reference dependencies. Only a deliberate user action can create a relationship. Changes to dates recalculate projected values. Narrative text is never automatically rewritten. A scenario overlays selected structured records on the live main workspace. Its first change stores a conflict baseline. Recompute derived dates in the chosen scenario. Show differences and select pages before merging. If any selected baseline differs, abort the entire transaction. Full manuscript and spreadsheet forks need independent version history before expansion.

Duplicate detection uses exact titles and aliases, ignoring case. Require review, a local backup and explicit confirmation before combining pages. Keep the selected page’s identity, append block and fact copies, retain the second page in trash, and redirect structured references. No fuzzy auto-merge.

## Writing, research and publishing

Book, chapter and scene pages use the ordinary page tree. Narrative sequence and historical dates are independent. A manuscript view uses order, word goals, plot and mystery status, and explicitly labeled references to people and places. Research sources and dictionary entries use ordinary properties for authors, citations, pronunciation, definitions or vocabulary. Type names, categories and typed links connect them to cultures and language pages. The generator uses one explicit table of alternatives per line. The result remains editable.

Publication is opt-in and local. Only selected main-canon pages with publication permission and an eligible reveal milestone enter the exported file. Include title, paragraphs, quotes and headings. Omit attachments, tasks, Markdown, sheet data, internal fields, revisions, unselected identifiers, hidden links and private records. Links require their own milestone and an eligible target. Review the actual output before saving. No attempt is made to detect secrets in authored prose. Split text with different audiences across pages. Never use the full workspace JSON export as a public wiki.

## Delivery criteria

1. Upgrade an existing offline workspace without changing its page or block identifiers. A pre-upgrade copy must remain readable.
2. Template a page with a sheet and external links. Edits to a new instance must leave the source unchanged.
3. Change a date in an alternate scenario. Verify an age, a dependent event and a dated relationship in both contexts before merging. Reject conflicting merges atomically.
4. Preserve contradictory perspectives, surface missing or duplicate information, and let users review explicit exceptions.
5. Check map rendering and removal from view outside the validity period. Verify a restored workspace still has its image, feature IDs and targets.
6. Confirm hidden pages and restricted identifiers are absent from the generated HTML bytes. No network connections or remote hosting are required.
7. Verify ordinary note editing and spreadsheet calculations with the atlas disabled. Read ROADMAP.md and KNOWN_LIMITATIONS.md for remaining scope.
