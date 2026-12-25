# Workspace format

## Version 13

Project Serein Hub foundation. Rebuilds `assets` to raise the binary limit from 16 MiB to 128 MiB (`134217728` bytes). Adds `app_data(owner, app, kind, schema_version, payload, updated)` for companion Project Serein applications (e.g., mapping, language construction, game data compilers) keyed to canonical page UUIDs and redirected automatically on duplicate merges. Adds `asset_text(hash, content)` for extracted PDF/document text and `search_index` (SQLite FTS5 `unicode61`) backfilled across all existing pages, blocks, details and facts. Workspaces run in SQLite `WAL` mode with a single-writer `.lock` lease (`FileShare.None`), enabling concurrent read-only access (`Workspace.OpenReadOnly`) by companion apps and `serein` CLI. Custom extension block kinds matching `(serein|ext).*` are preserved intact without failing validation.

## Version 12

blocks.markdown_source is an optional per-block source hint. Use only when reparsing it reproduces the block's text, task state, type, level, list prefix, fence, spans and URLs. A rich-text edit regenerates syntax for changed content. Presentation adds Marker and Fence. The code style bit is 32 for text spans only. Older applications reject this schema. Opening an older workspace first writes a dated backup. The UI projects legacy markdown rows into native blocks, preserving the first ID and deriving stable subsequent IDs from the original block and ordinal. A page write stores that projection in the normal transaction.

## Version 11

The migration adds nullable blocks.presentation with JSON for heading rank, paragraph and image layout, citations, a note and an optional drawing. Tile coordinates and ink are local to that block. Lines connect tile IDs and never create facts. PageDesign gains Header, Footer and PaperSize with backward-compatible defaults. pins stores named targets, saved query text or local reminders with UTC ticks and a world ID. Block IDs are resolved on navigation because page saves recreate block rows. Blank metadata remains null. The full JSON export and native backups include the new records. Shortcuts stay in device preferences.

## Version 10

pages.folder marks an organizational container. Existing pages default to false. pages.parent and ordering remain authoritative. blocks.cell_styles holds optional per-cell row, column and emphasis flags. The results block stores a JSON TableQuery. Its rows are derived on display. Native backups and full JSON include the definition. Plain document exports omit it.

A Pages field holds explicit ordered page UUIDs in Binding.Pages. The field has no semantic Target. Scope and reference tracking inspect these UUIDs, while relationship graphs consume only facts with a Target. Binding.Unset retains a property definition with no value on a template copy. Role.Template uses ordinary pages. The version 9 migration creates a dated backup before applying both new columns.

## Version 9

pages.locked gates writes together with the expected revision. Lock changes increment the revision. pages.ordering stores manual order. text_links.destination is an optional block UUID. The locator stores a cell address or a PDF page and optional mark. Block movement retains the UUID and updates target ownership in the same transaction. A reference block stores one link, with a fallback caption. Resolve one level against the current workspace. blocks.urls stores serialized explicit external hyperlink ranges.

pdf_marks uses a stable block UUID, one-based page, normalized rectangle, mark kind, quote and comment. It survives full rewrites of the blocks table, as do attachments. Session files under the device preferences directory store workspace and world specific tabs, cursor positions, fold state, sort and layout. These files stay out of SQLite backups.

## Version 8

text_links stores one explicit range per (block UUID, UTF-16 start), a positive length and a target page UUID. The target name is resolved when displayed. Rows cascade on block removal and are restored inside the page transaction when blocks are rewritten. A newly linked page and the source link commit together. The scope validator rejects cross-world targets. Inline links are navigational references only and never feed the relationship graph. Deleting the text removes its link. Splitting a linked phrase preserves each surviving range. Restoring an old source revision does not delete a created destination.

Device preferences store the spelling language, inspector visibility, left navigation visibility and width. Custom words are stored per language on this device. They are outside workspace backups and exports.

One portable SQLite file per workspace with the .atrament extension. UUIDs are strings, independent of file paths, titles and ordering. A reference resolves within a workspace by page or block UUID. A backup represents the same logical workspace. Do not combine two restored copies as distinct workspaces without remapping identities.

A singleton workspace owns pages. Each page has a nullable parent page, revision, favorite and trash state. Each block belongs to a page and has a stable ID, position, type key and payload. Block order is unique within a page. Unknown types must never be silently discarded. Only canonical data goes in these tables. Derived search and display data can be regenerated. Future relationships will reference IDs rather than titles.

Use SQLite user_version for sequential migrations in a transaction and application_id to reject unrelated files. Reject newer schemas. Create only at a new path. Opening an existing file must not silently initialize an empty workspace.

## Physical layout

The authoritative SQL is in Core/Schema.cs. Application ID is 0x4154524D. All tables are STRICT.

| Table | Fields |
|---|---|
| workspace | singleton = 1 primary key, id unique UUID, name nonblank text |
| pages | id UUID primary key, title text, parent nullable foreign key, revision positive integer, modified UTC .NET ticks, starred and trashed integer booleans |
| blocks | id UUID primary key, page foreign key, position zero-based integer, kind text, content text, done integer boolean |

Version 1 defines the base tables. Version 2 adds starred, trashed, the parent index and the trash/modified index. Page snapshots update parent, title, flags, revision, time and ordered blocks in one transaction. Keys paragraph, heading, task and quote store literal Unicode text. Only task permits done = 1.

Version 3 adds a parent cycle trigger and nullable blocks.styles JSON. Sorted non-overlapping runs carry Start and Length in UTF-16 code units and numeric Style flags. Bold is 1, italic 2, underline 4, strike 8 and highlight 16. End is derived. Parent references survive trash and restore. A visible child of a hidden parent appears at the root.

Version 4 adds assets(hash TEXT PRIMARY KEY, data BLOB) and blocks.asset, a nullable foreign key. Uppercase SHA-256 hex identifies immutable bytes up to 16 MiB. The file block stores its displayed filename in content. The markdown block stores literal source. Both use null styles. Asset insertion and block addition commit together. Extraction checks the hash. Disconnected assets remain available to undo. An older supported schema gets a timestamped SQLite backup next to the source before migration.

The connection uses exclusive locking, foreign key enforcement, trusted_schema off and FULL synchronization. A rollback journal may exist during editing or recovery. Do not remove it. Native backup uses the SQLite backup API and publishes a closed temporary file by same-directory rename without overwrite. Local preferences are outside the database.

## Version 5

Workspace columns profile and modules select a preset and bit mask. Bits 1, 2, 4, 8 and 16 enable links, spreadsheets, structured entities, chronology and open task navigation. The profile is stored in the workspace, not the device preferences. Personal is the default. Hiding modules never deletes content.

- details stores one row per annotated page keyed by page UUID. Nonempty kind designates an entity. Aliases, categories and canon are free text. Removing kind keeps all other values.
- facts stores UUID, owner page, name, optional value, type, optional target page, inverse label, since, until, source, perspective and canon. Types are Text, Integer, Decimal, Boolean and Reference. Reference requires a target. Source and perspective are user text. Different records may make competing claims. Integer years are signed 64-bit, inclusive on both ends. Null means an open bound. A gap is unknown. Dates are workspace years without calendar conversion.
- Incoming and outgoing queries use facts_reverse and facts_forward. Inverse labels are projections of the same row. No reciprocal duplicate. Trash retains edges. Cyclic associations are permitted. Impact follows incoming links with a visited set, independent of prose.
- detail_history keeps a UTC timestamp and complete details JSON snapshot for each revision changing structured fields. The current page, all block changes, outgoing facts and snapshot commit together. Restoring an older snapshot adds a new revision and leaves ordinary content intact.
- sheet blocks use tab-separated raw strings and LF-separated rows. Empty content means the default six rows and four columns. Cross-sheet formulas use the block UUID. Calculated results are transient. See SUPPORTED_FORMATS.md for syntax.

## Version 6

The Atlas bit is 32. Existing Worldbuilding profiles gain this flag during migration. The optional details.world JSON object holds role, calendar configuration, date definition, narrative order, goal, completion, exceptions and publication choices. details.anchor mirrors the event parent with a page foreign key. DateSpec uses signed year and offset fields, an optional calendar or anchor page UUID, ordinal day, duration and precision. Null means no recorded date.

facts.binding adds optional event limits, computed source, age mode, relationship usage, reveal milestone and map geometry. Shape points use integer coordinates in [0,10000] relative to a specific image block. A marker, region, route or border retains its fact ID. New dated records represent historical changes. These fields participate in Details history and undo.

scenarios stores a UUID, unique label and creation timestamp. overrides stores a baseline and proposal per scenario and page. Unchanged pages are read from the current workspace. Selected merges compare structured baselines and commit proposed snapshots, revisions and override removal atomically. redirects and block_redirects retain old IDs after duplicate consolidation. A recursive lookup resolves old spreadsheet references. The native backup and JSON export include all four tables. Device preferences and rendered previews are excluded.

## Version 7

- worlds holds a stable world key and name. Older pages and scenarios default to main. workspace.active_world stores the most recently selected world. Page and scenario IDs remain workspace-unique. layouts uses (space,name) to store JSON for tabs, selection, sidebar and focus settings.
- details.design contains optional base UUID, installed font family name, typographic size, content width, direction, alphabet, script name and document tracking flag. facts.binding adds explicit Direction (Forward, Reverse, Undirected), Attributes, HistoricalName, Aggregate, Measure and Via. Alias text and relationship labels never determine behavior by their meaning.
- DateSpec adds RepeatYears and RepeatCount. The count includes the first occurrence. Zero interval displays only the original date. Up to 1,000 occurrences are projected without storing copies. Relative anchors refer to the first occurrence.
- revisions stores a previous document snapshot and UTC timestamp keyed by page and revision. Existing immutable attachment content remains referenced by hash. annotations stores an ID, page, optional block UUID, original quote, body, timestamp and resolution flag. An annotation remains when its block changes.
- Device-only file-links.json associates a workspace and block UUID with a path selected on that machine. This file is never part of the native workspace, JSON, EPUB or wiki export. Monitoring compares the current SHA-256 digest to the stored asset digest.
