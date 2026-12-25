# 0.9.8 preview · Editing and recovery

- Isolate rotating backups by workspace and exact filename, protect existing legacy backups, and expose recent backup locations. Shorter staging paths support encrypted copies.
- Unify workspace creation, fix save-copy completion and prevent closing on unresolved secondary editor saves. Support draft recovery and comparison.
- Preserve external sheet references, invalidate deleted single-cell references, contract ranges, move cell styles, evaluate IF lazily and handle repeated thousands separators.
- Add pinned, draggable, restorable tabs, command history and active shortcuts, contextual sheet actions and an optional selection toolbar. Fold overflowing actions into the page menu. Give narrow layouts a temporary inspector.
- Keep board filters, lanes and chart modes across views. Use compact embedded view summaries, contextual link details and a separate outline. Add responsive Atlas filters and searchable matrix pages.
- No workspace schema change. Existing 0.9.6 and 0.9.7 workspaces remain on schema 13.

# 0.9.7 preview · UI Polish, Editor Flow & Power Tools

- **UI Bug Fixes & Visual Polish:** Fix pitch-black active spreadsheet cell focus bug and phantom gray right-side gap; fix Atlas filter bar text clipping; lower sidebar auto-hide threshold from 1050px to 860px; add dynamic assembly version labels; polish image attachments into rounded cards with inline actions; style fenced code blocks with language badge and Copy button; replace permanent highlight tint on `A` button with live active caret formatting indicators (`B`, `I`, `U`, `S`, `A`); show encryption lock badges, timestamps and sizes on the Home screen.
- **Editor, Spreadsheets & Secondary Panes:** Add `/` slash block menu, `Ctrl+Shift+P` Command Palette, 3-tab Inspector (`Details`, `Links`, `Outline`) with `Role.Rule` enum schema quick-pickers, spreadsheet row/column insert & delete (with formula shifting) + arrow/Shift+Tab navigation, `IF`/`ROUND`/`FLOOR`/`CEIL`/`CLAMP` formulas and thousands-separator parsing, debounced saves & formatting shortcuts in secondary panes (`Panes.cs`), and rich styled + bordered-table A4 paged previews.
- **Atlas, Diff, Views & Data Safety:** Add `Appearance Matrix` (Scene × Entity with early spoiler detection), Master-Detail quick preview pane, single-query word counts & gallery indexing, embeddable live Kanban & Chart blocks (`serein.view.kanban` / `serein.view.chart`), word-level color-coded revision diff (`WordDiff`), Map point undo & per-feature delete, Canvas `Redo` + `Ctrl+Wheel` zoom, Permanent Delete / Empty Trash, Password Rekey / Decrypted Copy, and Rolling Backup rotation (`.backups/`, keeps last 5).

# 0.9.6 preview · Project Serein Hub

- Schema 13 (with automatic `.v12-*.atrament` pre-migration backup): adds `app_data` extension store for companion Project Serein apps, `asset_text` for PDF/document full-text indexing, `search_index` (SQLite FTS5 `unicode61`), and raises the attachment cap from 16 MiB to 128 MiB.
- Concurrent read-only hub access: switches workspaces to SQLite WAL mode with a single-writer `.lock` lease (`Workspace.OpenReadOnly` works live alongside an open Atrament editor, including encrypted workspaces).
- Preserve custom Serein extension blocks (`serein.*` / `ext.*`) safely across loads, saves, backups, JSON exports and duplicate merges; render them as read-only extension cards in the editor.
- Add headless `serein` CLI (`info`, `search --all-worlds`, `validate`, `export-md --bundle`, `export-json`, `import-json`, `app-data`, `apply-patch --dry-run`, `compact`) and `atrament://` deep-link startup routing.
- Add incremental block diff saves, cross-world FTS5 search, automatic PDF text indexing, orphan asset compaction (`VACUUM`), bidirectional JSON import, `SereinPatch/1` atomic patch preview/apply, Obsidian Markdown vault & single-file context bundle export, YAML frontmatter + `[[wikilink]]` folder import (up to 5,000 files with cancellation) and 500-row spreadsheets.

# 0.9.5 preview · Adaptive interfaces

- Add Windows Fluent, macOS, GNOME, KDE Plasma and Cinnamon layouts alongside Atrament Classic.
- Offer a first-launch and settings gallery with platform recommendations and independent appearance preferences.
- Preserve editor position, selection and open tabs while switching layouts. Use host-native window controls and Command shortcuts on macOS.

# 0.9.3 preview · Workspace encryption

- Create password-protected workspaces and encrypted copies of existing workspaces. Opening prompts for the password. Backups and imported copies retain encryption.

# 0.9.2 preview · Internal links and graph

- Insert explicit links to pages, headings and blocks with [[ or Ctrl+L. New notes and their links save in one transaction. Show same-page anchors in both reference lists.
- Move backlinks, outgoing links and the graph command to the left sidebar. Open the graph in the document tab strip, with explicit detach and reattach controls.
- Explore the active world's note graph with Ctrl+G. Filter pages, inspect a neighborhood by depth, rearrange nodes and open destinations. Outline edges are display-only. The workspace continues to use schema 12.

# 0.9.1 preview · Inline Markdown

- Replace the boxed Markdown editor and preview with native document editing and an optional source toggle. Add Markdown typing shortcuts, consistent text metrics, cross-paragraph arrow navigation and contextual block actions.
- Import Markdown as editable blocks. Preserve supported formatting on export and keep attached originals intact. Schema 12 adds source hints and accepts inline code spans.

# 0.9.0 preview · Writing and views

- Add the Tools and paragraph menus, configurable shortcuts, in-page find, operator searches, bookmarks, reminders, text range editing and block selection.
- Add a local canvas with freehand marks, explicit cards and image backgrounds, Kanban and chart projections, in-place editing of live text sources, local WAV recording and an optional Chromium clipboard extension.
- Add heading levels, print-size previews, page furniture, notes, bibliography, paragraph formatting, a format painter, image sizing, Markdown rendering and DOCX export improvements. Update the document export notification.
- Upgrade to schema 11 with an automatic pre-migration backup. See KILAVUZ-0.9.md for supported behavior.

# 0.8.2 preview · Editor toolbar

- Formatting tools and page actions stay visible when scrolling long documents. The title and content scroll together. Focus mode retains its minimal layout.

# 0.8.1 preview · Folder import

- Home imports now show an editable .atrament destination with a suggested name and a folder picker. Save and import opens the completed workspace. Existing files remain protected.
- A temporary workspace is committed after at least one successful import. A failed conversion shows the report and allows retry without creating an empty workspace.

# 0.8.0 preview · Workspaces and import

- Added a home screen, recents, optional workspace reopening and a configurable signed update reader.
- Added nested folders, drag and drop, promotion, manual ranks and reversible page placement.
- Added editable multi-file and directory imports with a per-file report and an original attachment option.
- Added multi-page properties, dynamic result tables, dated projections and selective template cloning.
- Upgrades schema 9 to 10 after a local backup. Keep the previous executable and its matching backup for rollback.

# 0.7.0 preview · Documents

- Added move and copy extraction, block and cell destinations, live previews, contextual backlinks, heading reordering and text block conversion.
- Added independent continuous, split and mini page editing, session restoration, history navigation, tab shortcuts, tree sorting and page protection.
- Added occurrence selection to batch replacement, local PDF reading and annotations, editable Office imports, subset exports and formatted clipboard operations.
- Migrates schema 8 to 9 after creating a dated backup. Retain that backup to use 0.6.

# 0.6.0 preview · Editor flow

- Open the contextual sidebar by default and remember visibility and navigation width.
- Create or choose a linked page from a selection, set an entity type and assign properties. Schema 8 persists links independently of typed relationships.
- Added offline Turkish and English Hunspell dictionaries, low-contrast indicators, contextual corrections, session ignore and persistent custom words.
- Split normal paragraphs with Enter, keep Shift+Enter for line breaks and leave tables by click or keyboard.

# 0.5.0 preview · Scope refinement

- Removed prose-based link suggestions and built-in relationship labels. Added explicit direction, user-entered attributes and generic relationship trees.
- Added multi-world navigation, saved layouts, bulk edit previews with undo, text replacement, EPUB and ZIP exports.
- Added document snapshots and review, annotations, script and font settings, focus mode and opt-in source checks.
- Added inherited defaults, perspective and date projections, recurrence, generic aggregates, story arcs and reference-aware deletion. Schema 7 migrates earlier pages into the main world.

# 0.4.0 preview · Worldbuilding

- Added an optional atlas with time, relationship, diagram, writing, research, inbox, mention, impact, review, scenario and gallery views.
- Added calendar and relative-date projections, linked age and date values, event-bound validity, raster map layers, saved geometric features and scenario overrides.
- Added page instantiation, duplicate review and transactional consolidation, rule exceptions, seeded table generation and opt-in local wiki export.
- Schema 6 upgrades older workspaces after saving a dated copy. No new runtime dependencies.

# 0.3.0 preview

- Integrated the second specification and removed superseded product proposals. Added offline dependency and source checks.
- Added nine profiles, a collapsible details panel, custom entity labels, aliases, typed properties, reference navigation, reverse lookups, provenance, integer-year filters and history restore.
- Added spreadsheet blocks with bounded arithmetic, ranges, cross-page references and visible formula errors. Added a full JSON export.
- Schema 5 upgrades earlier workspaces after an automatic backup.

# 0.2.0 preview

- Added inline bold, italic, underline, strikethrough and highlight spans, plus page-specific undo and redo across saves.
- Added tabs, nested pages, a move dialog and cycle protection.
- Added Markdown source editing, basic preview, UTF-8 block import and export, and deduplicated binary attachments.
- Added migrations 3 and 4. Back up files before upgrading. Older binaries cannot read schema 4.

# 0.1.0 preview · 2026-12-16

- Added the offline Windows desktop shell with local workspace creation, open, rename, backup and last workspace preferences.
- Added typed document blocks, page search, favorites, trash, restore, automatic saving and Turkish and English UI.
- Added schema versions 1 and 2, integration checks and a real-window regression check.

Phase 0 is functional and Phase 1 is partial. See KNOWN_LIMITATIONS.md for gaps.
