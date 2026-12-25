# 0.9 integrations

Block presentation belongs to the same revision and undo history as the text. Canvas tiles resolve explicit page and block targets. Board movements use revision-checked property writes with ambiguity guards. Charts read ordinary cells or grouped pages. Live editing resolves the referenced source before saving. The optional browser extension transfers an inert HTML fragment through the clipboard on a user gesture. The application does not listen on a port. Recording uses Windows audio services and the existing attachment store.

# Architecture decision 001 · offline desktop

Start with .NET 10 and Avalonia 12. The host has the SDK and cached desktop and SQLite packages, no Rust compiler and no Atrament code. The neighbouring Obsidian vault is user data, not a code dependency. Avalonia provides native desktop windows without a web server, browser bridge or remote assets. Test Windows first. Verify packaging, file dialogs and fonts on each additional OS before advertising support.

Desktop owns presentation, language, themes and native file pickers. Core owns immutable page and block records, type registration, validation, migrations and workspace operations. Checks is an executable integration suite using real temporary files. Dependencies point toward Core. No dynamic plugin loading. Add separate services for derived indexes, references, attachments and formulas as their contracts become concrete.

The first editor uses native multiline text fields. Rich text needs a structured inline model, selection across blocks and command history. Keep control state out of the file. Search initially scans one workspace. Move reads to cancellable background queries and add a rebuildable incremental index before scaling. Writes are synchronous and short in this release. Use an exclusive editor lease and revision checks to avoid lost updates. Never run document text as code.

The native TextBox handles input, selection and composition. RichPresenter draws inline runs from Core.Formatting. History stores up to 100 page snapshots per open page and restores content against the live revision. Page navigation loads from SQLite after flushing pending changes. Assets are immutable and snapshots only retain their hash. Markdown preview renders literal native controls without executing or fetching embedded content.

Highest risks are interrupted writes and migrations, stale identities after copy or move, recursive embeds, parsing untrusted archives and rich content, and formula cycles. Verify rollback, identity and recovery first. Require bounded graph traversal, isolated import staging, and sandboxed formula evaluation before enabling those features.

## Decision 002 · AI-free shared knowledge

Section 31 of SPECIFICATION-II.md permanently excludes model use, provider integrations and conversation-specific tooling. All first-party extensions follow the same restriction. Keep operations deterministic and local. Generic text import is source agnostic. No user data is sent to a server. Checks/OfflinePolicy.ps1 guards against known network APIs, model payloads and unreviewed direct dependencies. It is a regression check, not proof of all transitive behavior.

An entity is a page annotated with Details. Its identity, editor, trash, revision and transaction are shared with ordinary notes. Profile flags change the tools shown. A Fact is a typed assertion with optional validity bounds and attributed perspective. Reference facts are edges with indexed endpoints. Reverse traversal identifies pages to inspect without rewriting prose or treating arbitrary links as causal. Derived displays resolve current titles and explicitly recorded facts only.

Sheet calculations use a small allowlisted grammar and decimal arithmetic with no host language evaluation. No suitable spreadsheet package was available in the offline cache. Parsing is isolated in Core.Calculation. One pass memoizes cell values and fetches only reachable external sheets, keyed by stable block IDs. Open grids recalculate on edits. No persistent cell dependency index yet.

Keep geometry separate from map assets, event chronology separate from narrative order, validity separate from recording time, and claims separate from confirmed facts. Full document branches require immutable revisions.

## Decision 003 · shared world projections

WorldIndex builds a read projection from active pages and Details. Optional scenario overrides replace structured values for the selected page IDs. Chronology resolves dependencies iteratively, memoizes dates per projection and reports missing anchors and cycles. Year arithmetic uses BigInteger. Roles, templates, diagrams, manuscripts, review and publication use those same records. Editing a fact or starting a new projection invalidates derived values. Affected uses a breadth-first traversal from the changed record and keeps the minimum number of edges. Only explicit edges drive recalculation. Exact name matching is confined to search and manual duplicate review. It cannot propose or create links.

Atlas is opt-in through workspace module bit 32. Keep the desktop shell responsible for layout, dialogs and file pickers. The Core project has no Avalonia dependency. Its UUIDs, invariant numerical strings, normalized geometry and versioned JSON records are portable across devices. Keep thumbnails, zoom, graph coordinates and other transient controls outside the canonical model.

Scenarios use copy-on-write details with a live inherited base. A merge checks baseline equality before applying a single SQLite transaction under the exclusive workspace lease. Deduplication has a separate transaction and retains the original page. Publishing constructs a fresh allowlisted HTML tree and uses no scripts. SQLite and JSON exports retain private information and must stay separate from that projection.

For future mobile clients and collaboration, keep reads available through the same projection contracts. Transfer stable IDs, base revisions, portable content hashes and explicit change sets. Validate each imported set locally and preview conflicts before atomic application. Never share the writable SQLite file between simultaneous clients. There is no sync transport or mobile application in this release.

## Decision 004 · explicit relationships and scoped operations

SPECIFICATION-III.md supersedes previous relationship and distribution proposals. A stored relationship has an authoring page and a target. The direction flag alone controls directed graph endpoints. The tree traverses the filtered edge set and emits a repeat marker for already visited IDs. Inverse labels, usage strings and attributes cannot imply new edges. Entity names and prose are never used to establish or suggest relationships. Date dependencies, hierarchy and inheritance are separate explicit references.

An independent world partitions the workspace by page ID and world key. Each workspace stores an active world. The editor, entity index, navigation, scenarios and spreadsheets use this key. Batch operations may address multiple worlds by explicit selection. Workspace backup and JSON always cover all worlds. Worlds are organizational boundaries, not separate access-control domains.

Batch previews capture immutable page revisions. One transaction applies the selected snapshots, checks each revision and produces the reverse plan. A conflicting edit rolls back the complete plan. The same writer handles single changes, merge transactions and optional document snapshots. Annotations retain UUIDs and literal excerpts. Local file monitoring reads only an explicit device-side binding, hashes the selected source on demand and never writes its contents back.

Projection order is world, scenario, validity, perspective and inherited defaults, followed by explicit query predicates and aggregation. A base page can supply a type and non-reference fields. A local property overrides a base value by exact name. No inferred relationships or executable expressions. Page graphs, tree traversal, narrative timelines, conditional views and collection exports operate on this shared data. No new service, synchronization transport or hosting dependency.

## 0.7 document operations

Extraction, presentation conversion, outline reordering, clipboard fragments and per-occurrence replacement operate on the same immutable blocks and UTF-16 ranges. Extraction writes both pages in one transaction. Page revisions guard changes from additional views. Navigation uses explicit link metadata independently of user-defined relationships. The continuous and split windows edit the selected pages individually. They use the same database connection and revision checks as the main editor.

Office uses bounded ZIP input and XML with external resolution and DTDs disabled. HTML clipboard input is parsed to a subset of native runs, sheets and embedded image assets. External resources are never fetched. PDFium renders local bytes on demand. Annotation geometry is independent of rendering resolution.

## 0.8 workspace lifecycle and projections

Home owns device preferences, recents and an appearance host. Explicit file arguments override the startup preference. Switching workspaces flushes the main editor, closes secondary views and resets navigation state. A signed package reader in Desktop is the only exception to offline transport. It accepts a manually configured publisher key and either local files or HTTPS, without sending workspace data. See UPDATES.md.

TreeMoves uses transactional position snapshots. A successful edit returns its inverse. The current tree must still match before an inverse can run. Parent edges stay organizational. No hierarchy operation writes semantic facts. Folders use normal page IDs, blocks, revisions and permissions.

File pickers, folder enumerations and dropped files feed NativeImport. Conversion builds a Fragment before committing a native page and its assets. Source files are opened read-only. Each input commits independently. File format limits and per-file failures appear in the import report.

TableQuery persists filter inputs. Sidebar tables call Workspace.List and Atlas tables share comparison and projected state logic with the query view. Multi-target properties resolve through the same projected index. Template creation rekeys blocks, facts and local sheet targets. Empty definitions are excluded from computed projections.
