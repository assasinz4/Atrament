# PROJECT SEREIN — ATRAMENT

[Scope refinement III](SPECIFICATION-III.md) overrides any conflicting earlier proposal. The specification also includes [the worldbuilding and organization requirements](SPECIFICATION-II.md) and [the implementation contract](WORLDBUILDING.md). The expansion supersedes conflicting earlier proposals. All modules, including optional and official extensions, are permanently AI-free. Generic text and file import is independent of the originating service.

## 1. Project Overview

Project Name: **Atrament**

Parent Organization: **Project Serein**

Product Category: Personal Knowledge Management, Document Editing and Productivity Software

Tagline: *One workspace. Every form of knowledge.*

Develop a comprehensive, modern, local-first desktop application named Atrament.

Atrament is inspired by Obsidian, Notion, Microsoft Word, Microsoft Excel, OneNote and other personal knowledge management tools. However, it must not be a simple clone of any of these applications.

Its primary purpose is to unify personal knowledge management, document creation, spreadsheet calculations, information visualization, file organization and interconnected workspaces within a single application.

A user should be able to write a novel, organize university notes, manage personal finances, document a software project, archive documents and construct an interconnected encyclopedia without leaving Atrament.

The application should be suitable for ordinary users, students, academics, writers, researchers, developers and professionals.

The name Atrament references black writing ink and the Black Book from the Serein fictional universe. This influence should remain subtle, elegant and professional. The application must not resemble a fantasy game interface.

---

## 2. Fundamental Design Principles

The following principles are essential and should influence every architectural decision:

- Local-first operation.
- Full offline functionality for all core features.
- User ownership of information.
- No mandatory account creation.
- No mandatory cloud service or subscription.
- Modular and extensible architecture.
- High performance with large workspaces.
- Long-term maintainability.
- Extensive interoperability between internal components.
- Data portability through open file formats.
- Minimal vendor lock-in.
- Non-destructive editing and import operations.
- Professional and visually consistent user experience.
- Support for future integration with other Project Serein applications.

Atrament must be designed as a serious, distributable software product rather than a temporary prototype or a collection of disconnected demonstrations.

Prioritize actual functionality over superficial visual completeness.

---

## 3. Technical Architecture

Evaluate the existing repository, if one exists, before making architectural decisions.

If starting from scratch, consider the following technology stack:

- Tauri or an appropriate alternative for the desktop application.
- React and TypeScript for the user interface.
- Rust or an appropriate systems-level backend where necessary.
- SQLite for local structured data storage.
- A suitable extensible rich-text editor framework such as TipTap, ProseMirror or Lexical.
- A dedicated spreadsheet and formula evaluation engine.
- A suitable graph visualization library.
- A dedicated indexing and full-text search layer.

These technologies are recommendations, not absolute requirements. Alternative technologies may be selected if they offer clear architectural advantages.

Evaluate dependencies for licensing compatibility, maintainability, security, performance and distribution requirements.

Target Windows initially while preserving architectural compatibility with Linux and macOS.

Do not unnecessarily implement mature, reliable libraries from scratch.

However, ensure that the central data model and business logic remain under the project's control.

Separate the application into independent architectural layers:

1. Application shell.
2. Workspace management.
3. Storage and persistence.
4. Document and block engine.
5. Rich-text editor.
6. Spreadsheet engine.
7. Relationship and reference engine.
8. Search and indexing engine.
9. Import/export engine.
10. Visualization engine.
11. Version history and recovery.
12. Extension and integration API.

Avoid tightly coupling the storage format to a specific UI framework.

---

## 4. Workspace System

Atrament must support multiple independent workspaces.

A workspace is a collection of pages, documents, databases, relationships, attachments, settings and other information.

Users must be able to:

- Create, rename, duplicate and delete workspaces.
- Open existing workspaces from the local filesystem.
- Switch between workspaces.
- Export and back up entire workspaces.
- Restore workspaces from backups.
- Customize workspace appearance and settings.
- Organize pages through folders and hierarchical structures.
- Search across individual workspaces or all accessible workspaces.
- Open multiple pages simultaneously.
- Maintain recently opened pages and workspace navigation history.
- Assign favorites, bookmarks and pinned pages.
- Archive pages without permanently deleting them.
- Recover deleted pages from a trash system.

Where practical, workspaces should be portable between computers.

Moving a workspace should not invalidate its internal relationships.

---

## 5. Block-Based Document Architecture

This is one of the most important requirements of the entire project.

Atrament must not treat a page as a simple Markdown file or static text document.

Every page must be composed of independent, typed, addressable content blocks.

A single page may contain multiple different block types, each with its own functionality.

For example, a university page may simultaneously contain:

- Richly formatted lecture notes.
- Mathematical equations.
- An editable spreadsheet calculating examination averages.
- A chart generated from that spreadsheet.
- Embedded PDF documents.
- Programming examples.
- Links to other pages.
- A task list.
- Images and diagrams.

All these elements must exist naturally within the same page.

Each page and block must have a persistent unique identifier that is independent of its title, location and displayed content.

Moving or renaming a page or block must not invalidate its references.

Each block should support, where relevant:

- Creation.
- Editing.
- Deletion.
- Duplication.
- Drag-and-drop.
- Copying and pasting.
- Resizing.
- Independent configuration.
- Internal references.
- External references.
- Version tracking.
- Serialization.
- Export.
- Nesting within supported container blocks.

Implement a documented block registration system so that additional block types can be introduced in future versions without rewriting the core application.

Initially supported block types should include:

- Paragraph.
- Heading.
- Rich text.
- Markdown.
- Quote.
- Divider.
- Ordered and unordered lists.
- Checklist.
- Image.
- File attachment.
- PDF.
- Audio.
- Video.
- Code.
- Mathematical equation.
- Spreadsheet.
- Table.
- Database.
- Chart.
- Page reference.
- Live embedded page.
- Live embedded block.
- Callout.
- Collapsible section.
- Column layout.
- Canvas.
- Timeline.

A conventional document should remain easy to create. Users must not be forced to manually manage complex block structures for ordinary writing.

---

## 6. Word-Like Document Editing

Atrament must provide a powerful, comfortable document editing experience comparable to the essential functionality of Microsoft Word.

The rich-text editor must support:

- Font family and size.
- Bold, italic, underline and strikethrough.
- Text colors.
- Background highlighting.
- Heading levels.
- Paragraph alignment.
- Indentation.
- Line spacing.
- Paragraph spacing.
- Bulleted and numbered lists.
- Nested lists.
- Hyperlinks.
- Footnotes.
- Superscript and subscript.
- Tables.
- Image insertion.
- Horizontal separators.
- Find and replace.
- Undo and redo.
- Keyboard shortcuts.
- Word and character counts.
- Document outline.
- Spellchecking where supported.
- Custom text styles.
- Copy and paste from external applications.

Provide two primary document presentation modes:

### Continuous Mode

A modern, uninterrupted editing experience suitable for notes and mixed-content pages.

### Paginated Mode

A traditional document editing experience suitable for essays, reports, manuscripts and printable documents.

Paginated mode should eventually support:

- A4 and other paper sizes.
- Page margins.
- Page breaks.
- Headers and footers.
- Page numbering.
- Print preview.
- PDF export.

Markdown editing must also be supported through shortcuts, dedicated blocks and an appropriate source-editing experience.

Users should not need to understand Markdown to use Atrament.

---

## 7. Excel-Like Spreadsheet Functionality

This is a defining feature of Atrament.

A user must be able to insert a fully functional spreadsheet directly into any page without opening another application.

A spreadsheet is not merely a visual table. It must contain an actual formula evaluation engine and persistent spreadsheet data.

Initial spreadsheet functionality must include:

- Editable cells.
- Rows and columns.
- Cell addresses such as A1 and B2.
- Cell range selection.
- Multiple-cell editing operations.
- Row and column insertion and deletion.
- Resizable rows and columns.
- Copy and paste.
- Autofill.
- Sorting.
- Filtering.
- Numeric formatting.
- Currency formatting.
- Percentage formatting.
- Date formatting.
- Text formatting.
- Cell borders and background colors.
- Formula bar.
- Formula error reporting.
- Automatic recalculation.
- Absolute and relative references.
- Circular dependency detection.
- Conditional formatting where practical.

Support essential spreadsheet operations and functions, including:

- Arithmetic operators.
- SUM.
- AVERAGE.
- MIN.
- MAX.
- COUNT.
- COUNTA.
- COUNTIF.
- SUMIF.
- AVERAGEIF.
- IF.
- AND.
- OR.
- NOT.
- ROUND.
- ABS.
- MEDIAN.
- CONCAT.
- TODAY.
- DATE.
- VLOOKUP.
- XLOOKUP where practical.

The architecture must allow additional functions to be implemented later.

Support references between different spreadsheet blocks, including spreadsheets located on different pages.

For example, a personal finance overview page should be able to calculate values using income and expenditure spreadsheets stored elsewhere in the workspace.

Use stable identifiers internally for cross-page references while exposing human-readable references through the interface.

Dependency tracking must ensure that linked calculations update when their source data changes.

Errors and circular dependencies must be visible and understandable.

Do not claim complete Microsoft Excel compatibility. Establish and document a supported subset of functionality.

---

## 8. Charts and Data Visualization

Spreadsheet blocks and structured databases must be capable of supplying data to live chart blocks.

Supported chart types should include:

- Line charts.
- Bar charts.
- Column charts.
- Pie charts.
- Doughnut charts.
- Area charts.
- Scatter plots.

Users must be able to:

- Select the source data.
- Configure the chart title.
- Configure axis labels.
- Select data series.
- Customize colors.
- Display or hide legends.
- Resize charts.
- Export charts as images where practical.

Charts must automatically update when their source data changes.

A chart should be able to reference data stored elsewhere within the workspace.

The architecture should eventually support dashboards composed of multiple linked data sources, calculations and visualizations.

---

## 9. Page Hierarchy and Drag-and-Drop

Atrament must provide extensive drag-and-drop functionality.

Pages must not be restricted to a conventional static folder hierarchy.

When a user drags one page onto another, provide contextually relevant actions.

### Nest

Make the selected page a child of the destination page.

### Embed

Display the original page's live content inside the destination page.

Changes to the source page must be reflected in its embedded representations.

### Merge

Combine the contents of two pages into a single page.

This operation must be reversible and non-destructive wherever possible.

### Link

Create a relationship between two pages without relocating or duplicating their contents.

### Duplicate

Create an independent copy.

### Stack

Group pages together in a freeform visual workspace or canvas.

### Move Blocks

Allow individual blocks, groups of blocks and entire sections to be dragged between pages.

The system must preserve valid references during these operations.

Prevent impossible hierarchies, circular containment and infinite recursive embeddings.

Clearly distinguish between an independent copy, a relocated block and a live reference.

Provide visual drag targets and insertion indicators.

Important operations must support undo and redo.

---

## 10. Live References and Transclusion

Atrament must provide a comprehensive system for referencing and reusing information.

The same original block should be capable of appearing in multiple pages without creating separate copies of its data.

For example:

- A writer maintains a canonical character profile.
- Multiple chapters contain live references to that profile.
- Editing the original profile updates its embedded representations.
- The profile remains a single canonical information source.

Support:

- Page-to-page links.
- Block-to-block links.
- Page-to-block links.
- Backlinks.
- Live embedded content.
- Referenced spreadsheet cells.
- Referenced database records.
- Referenced charts.
- Contextual navigation to source content.

Provide an intuitive method for distinguishing live content from copied content.

Where appropriate, allow editing embedded content directly, with changes propagated to its canonical source.

Provide the ability to convert live references into independent copies.

Handle deleted, unavailable and invalid references gracefully.

---

## 11. Knowledge Graph

Implement an interconnected knowledge management system inspired by Obsidian.

Users must be able to create internal links quickly using syntax such as [[Page Name]] or an equivalent intuitive mechanism.

Support:

- Backlinks.
- Outgoing links.
- Page aliases.
- Tags.
- Custom properties.
- Relationship types.
- References between specific blocks.
- Automatic link updates after renaming or moving content.

Provide a global graph visualization showing relationships throughout a workspace.

Also provide a local graph showing relationships surrounding a selected page.

Graph functionality should include:

- Zooming.
- Panning.
- Searching.
- Filtering.
- Node selection.
- Opening linked pages.
- Relationship highlighting.
- Coloring or grouping by page type, folder, tag or property.
- Configurable relationship depth.
- Optional relationship labels.
- Isolation of selected groups.
- Performance optimizations for large graphs.

The knowledge graph must be functional, not merely decorative.

All relationship definitions originate from explicit user input. Names, endpoints, directions, labels, attributes and usage are user data. Use one generic graph and tree renderer. Never derive an edge, inverse or hierarchy from prose, a title, dialogue or a label.

This should make Atrament suitable for complex research projects and fictional universe documentation.

---

## 12. Canvas and Freeform Workspace

Implement a freeform visual workspace where information can be arranged spatially.

Users should be able to place pages, blocks and other objects freely on a canvas.

Support:

- Infinite or sufficiently expansive canvas.
- Pan and zoom.
- Drag-and-drop.
- Multi-selection.
- Resizing.
- Alignment guides.
- Snap-to-grid.
- Grouping.
- Connections between elements.
- Connection labels.
- Overlapping and stacking.
- Layer ordering.
- Text cards.
- Sticky notes.
- Images.
- Embedded pages.
- Embedded spreadsheets.
- Embedded charts.
- Shapes.
- Frames and sections.

Canvas objects should be capable of referencing existing information rather than requiring independent copies.

Allow users to open and edit underlying pages directly from the canvas.

Persist canvas layout and object positions.

---

## 13. Structured Databases

Atrament should support structured databases directly within pages.

A database consists of records with configurable properties.

Supported property types should eventually include:

- Text.
- Number.
- Currency.
- Percentage.
- Date.
- Checkbox.
- Single selection.
- Multiple selection.
- URL.
- Page reference.
- File attachment.
- Formula.
- Relationship.
- Status.

Support multiple representations of the same underlying records:

- Table.
- List.
- Gallery.
- Kanban board.
- Calendar.
- Timeline.

Implement:

- Sorting.
- Filtering.
- Grouping.
- Searching.
- Custom property visibility.
- Record templates.
- Relationships between databases.
- Calculated properties.
- Opening database records as full Atrament pages.

A spreadsheet and a structured database must remain distinct concepts.

Spreadsheets focus on cells and calculations. Databases focus on records and properties.

Both must be capable of interacting with other Atrament components.

---

## 14. Importing External Notes and Documents

Import functionality is a core requirement, not an optional secondary feature.

Atrament must make migration from existing applications as painless as possible.

Users should be able to import individual files, multiple files, entire directories and supported exported workspaces.

### Required Import Formats

- Markdown (.md).
- Plain text (.txt).
- Microsoft Word (.docx).
- Microsoft Excel (.xlsx).
- CSV.
- HTML.
- JSON.
- PDF.
- Common image formats.
- Obsidian vaults.
- Notion exports.

### Obsidian Import

Preserve where supported:

- Folder hierarchy.
- Markdown content.
- Internal links.
- Wiki links.
- Tags.
- YAML frontmatter.
- Images.
- Attachments.
- Embedded content.
- Canvas information.
- Page aliases.

Convert imported links into Atrament's stable internal reference system.

Do not modify the source vault during import.

### Word Import

Convert supported content into editable Atrament document blocks.

Preserve text formatting, headings, lists, tables, images and hyperlinks where supported.

Unsupported formatting must be reported rather than silently discarded.

### Excel Import

Convert worksheets into editable spreadsheet blocks.

Preserve supported:

- Cell values.
- Formulas.
- Sheet names.
- Formatting.
- Basic relationships between worksheets.
- Data types.

Identify unsupported formulas and advanced features.

Retain original files where appropriate.

Never silently replace unsupported formulas with incorrect calculations.

### PDF Import

Support at least two modes:

1. Embed or attach the original document.
2. Extract text into editable Atrament pages where possible.

OCR for scanned documents may be implemented later as an optional module.

### Notion Import

Support importing available Markdown, HTML and CSV exports.

Preserve supported folder structures, pages, attachments and database records.

Reconstruct relationships where the exported information permits it.

### Import Workflow

Provide a dedicated import interface containing:

- Source selection.
- Import preview.
- Destination selection.
- Duplicate detection.
- Conflict resolution.
- Progress reporting.
- Import cancellation.
- Error reporting.
- Unsupported feature reporting.
- Import summary.

All imports must be non-destructive.

The user must be able to retain the original source files.

Support dragging external files and directories into the application.

Do not silently discard information.

---

## 15. Generic document import

Specification II section 31 supersedes the original section 15. Support generic JSON, Markdown, HTML and plain text independent of source. All local data is treated as untrusted input.

---

## 16. Search and Indexing

Atrament must provide fast and comprehensive search.

Search should cover:

- Page titles.
- Page contents.
- Block contents.
- Tags.
- Properties.
- File names.
- Spreadsheet contents.
- Database records.
- Extracted document text.

Support:

- Global search.
- Workspace-specific search.
- Search within a page.
- Exact phrase matching.
- Filters.
- Fuzzy matching where appropriate.
- Search result previews.
- Highlighted matches.
- Navigation directly to the matching block.
- Recently searched queries.

Implement incremental indexing.

Do not rebuild the entire search index after every modification.

Search and indexing operations should not block the user interface.

The index must be rebuildable from canonical workspace data.


---

## 17. Attachments and Media

Implement an independent attachment management system.

Users should be able to:

- Attach files to pages.
- Embed supported files.
- Preview supported media.
- Open files in external applications.
- Rename attachments.
- Move attachments.
- Reference attachments from multiple pages.
- Locate the pages referencing an attachment.
- Export attachments.
- Identify unused attachments.

Store attachments using stable identifiers.

Avoid unnecessary duplication where practical.

Handle missing and externally modified files gracefully.

Provide safeguards against accidentally deleting attachments referenced by other pages.

---

## 18. User Interface and User Experience

Atrament should feature a modern, professional, minimalist desktop interface.

The visual identity should subtly reference ink, paper, archives and preserved knowledge.

Avoid excessive decoration, fantasy-inspired ornaments and unnecessary visual effects.

### Main Layout

The primary interface should contain:

- Top application bar.
- Left navigation sidebar.
- Central editing workspace.
- Page tabs.
- Optional right contextual sidebar.
- Bottom status bar.
- Command palette.

### Left Sidebar

Provide access to:

- Workspace selector.
- Page and folder tree.
- Search.
- Favorites.
- Recent pages.
- Tags.
- Knowledge graph.
- Canvas workspaces.
- Trash.
- Settings.

The sidebar must support resizing and collapsing.

### Central Workspace

Support:

- Multiple open tabs.
- Tab reordering.
- Tab pinning.
- Split-screen editing.
- Side-by-side page comparison.
- Opening pages in new panes.
- Dragging pages into panes.
- Distraction-free writing mode.
- Adjustable zoom.
- Fullscreen mode.

### Right Sidebar

Contextually display:

- Page outline.
- Backlinks.
- Outgoing links.
- Page properties.
- Block properties.
- References.
- Document statistics.
- Version history.
- Formatting options.

### Command Palette

Provide a searchable command interface accessible through a keyboard shortcut.

Commands should include:

- Open page.
- Create page.
- Insert block.
- Search workspace.
- Import file.
- Export page.
- Switch workspace.
- Toggle theme.
- Open settings.
- Navigate to references.
- Execute relevant editing operations.

Support slash commands for inserting blocks.

For example:

- /table
- /spreadsheet
- /chart
- /image
- /code
- /equation
- /database
- /canvas
- /embed

Ensure keyboard accessibility and logical navigation.

Support customizable keyboard shortcuts where practical.

---

## 19. Visual Identity and Themes

Atrament is a Project Serein product.

The interface should feel refined, restrained and distinctive.

Default dark theme direction:

- Near-black and charcoal backgrounds.
- Muted gray secondary surfaces.
- Off-white text.
- Restrained accent colors.
- Clear borders and visual hierarchy.
- Minimal use of gradients.

Default light theme direction:

- Warm white or paper-like surfaces.
- Dark ink-like text.
- Muted secondary colors.
- Restrained contrast between surfaces.

Maintain accessibility and adequate text contrast.

Support:

- Dark theme.
- Light theme.
- System theme.
- Custom accent colors.
- Configurable editor fonts.
- Configurable interface density.
- Future custom themes.

The application must look appropriate in an academic, professional or corporate environment.

Do not sacrifice usability for aesthetics.

---

## 20. Data Storage and Integrity

This section is critical.

Develop a reliable, documented storage architecture.

The canonical data model should distinguish between:

- Workspaces.
- Pages.
- Blocks.
- Block-specific content.
- Page hierarchy.
- Relationships.
- References.
- Spreadsheet data.
- Database records.
- Canvas objects.
- Attachments.
- User settings.
- Versions.
- Search indexes.

Every entity requiring persistent references should have a stable identifier.

Use appropriate database transactions for operations affecting multiple entities.

Implement:

- Automatic saving.
- Atomic or transactional writes.
- Database migrations.
- Crash recovery.
- Data validation.
- Referential integrity.
- Workspace backups.
- Recovery tools.
- Storage format versioning.

Handle interrupted writes and unexpected application termination safely.

Never assume that the application will always close normally.

Do not treat search indexes, generated previews or temporary caches as canonical user data.

Use open or publicly documented export formats.

Prefer portable workspace structures and accessible attachments where practical.

The storage design must allow future applications to read or interact with workspace data through documented interfaces.

---

## 21. Undo, Redo and Version History

Users must be able to recover from accidental changes.

Implement undo and redo for relevant editing operations, including:

- Text editing.
- Block insertion and deletion.
- Block movement.
- Page movement.
- Spreadsheet editing.
- Canvas editing.
- Page merging.

Provide longer-term page version history independently of immediate undo and redo.

Users should eventually be able to:

- Inspect previous versions.
- Compare versions.
- Restore previous versions.
- Create named snapshots.
- Recover deleted pages.
- Recover deleted blocks where possible.

Version retention should be configurable.

Large binary attachments should not be unnecessarily duplicated for every minor edit.

This subsystem may eventually integrate with a separate Project Serein version management application.

---

## 22. Export and Data Portability

Users must always have a meaningful way to retrieve their information from Atrament.

Support exporting individual blocks, pages, folders and entire workspaces where applicable.

Target export formats:

- Markdown.
- Plain text.
- HTML.
- PDF.
- DOCX.
- CSV.
- XLSX.
- JSON.
- Complete Atrament workspace archive.

Rich documents should support printing and PDF generation.

Spreadsheet blocks should support CSV and XLSX export.

Explain when an export format cannot preserve advanced Atrament functionality.

For example, exporting a complex page to Markdown may require flattening charts, databases and live references.

The user must be informed of these limitations.

A full native workspace export must preserve supported relationships, blocks, attachments and configuration.

---

## 23. Extension System and Project Serein Integration

Atrament is intended to become part of a broader ecosystem of independent applications developed under Project Serein.

Design the application so that future software can interact with Atrament without requiring major architectural rewrites.

Potential integration categories include:

- Fictional universe management.
- Timeline and historical documentation tools.
- File versioning.
- Software project visualization.
- Financial analysis.
- Research management.
- Task and project planning.

Implement internal service interfaces and documented extension points.

Potential extension capabilities should include:

- Registering new block types.
- Registering new commands.
- Adding importers and exporters.
- Adding visualization types.
- Accessing authorized workspace information.
- Adding custom editor components.
- Introducing new relationship types.
- Adding custom database property types.

A public third-party plugin marketplace is not required initially.

However, avoid architectural decisions that would make such functionality impossible.

Future extensions must be permission-aware and isolated where appropriate.

---

## 24. Security and Privacy

User information must remain local unless explicitly shared or exported.

Implement sensible desktop application security practices.

Requirements include:

- Secure handling of imported files.
- HTML sanitization.
- Protection against script injection.
- Safe archive extraction.
- Prevention of path traversal.
- Restricted execution of untrusted content.
- Safe spreadsheet formula evaluation.
- Validation of external links.
- Secure handling of credentials if optional integrations are added.
- No unauthorized telemetry.
- No hidden background uploads.

Code blocks are content and must not execute automatically.

Spreadsheet formulas must not have unrestricted operating system or network access.

Imported files and conversations must never be treated as trusted executable instructions.

Portability uses local files and explicit exports. Do not implement local network synchronization or self-hosting.

---

## 25. Performance Requirements

Atrament should remain responsive as workspaces grow.

Design for workspaces containing thousands of pages and potentially hundreds of thousands of blocks.

Performance considerations include:

- Virtualized long lists.
- Lazy loading.
- Incremental indexing.
- Efficient database queries.
- Appropriate database indexes.
- Cached derived information.
- Background processing for expensive tasks.
- Efficient spreadsheet dependency tracking.
- Optimized graph rendering.
- Progressive loading of media.
- Avoidance of unnecessary UI rerenders.

Large imports must provide visible progress and must not freeze the entire application.

Long documents must remain editable without severe performance degradation.

Measure performance using reproducible benchmarks rather than assuming the system is efficient.

---

## 26. Localization

The application should be designed for international use.

Initially prioritize:

- English.
- Turkish.

Implement a centralized localization system.

Avoid hardcoding user-facing strings throughout the codebase.

Support locale-sensitive formatting for:

- Numbers.
- Dates.
- Currencies.
- Percentages.

Account for locale-specific decimal separators and spreadsheet formula conventions.

Additional languages should be easy to introduce.

---

## 27. Development Roadmap

Implement Atrament through incremental, functional releases.

The complete specification represents the intended long-term product.

Do not attempt to superficially implement every feature simultaneously.

### Phase 0 — Foundation

- Repository structure.
- Desktop application shell.
- Storage architecture.
- Database schema.
- Migration system.
- Workspace management.
- Page and block data models.
- Persistent identifiers.
- Basic settings.
- Theme architecture.
- Testing infrastructure.

### Phase 1 — Core Document Editor

- Page creation and management.
- Folder and page hierarchy.
- Rich-text editing.
- Markdown support.
- Core block types.
- Automatic saving.
- Undo and redo.
- File attachments.
- Page tabs.
- Basic search.

### Phase 2 — References and Organization

- Drag-and-drop page management.
- Drag-and-drop block management.
- Page nesting.
- Internal links.
- Backlinks.
- Live embedded pages.
- Live embedded blocks.
- Stable reference resolution.
- Split-screen editing.
- Command palette.

### Phase 3 — Spreadsheet Engine

- Functional spreadsheet blocks.
- Cell formatting.
- Formula evaluation.
- Dependency tracking.
- Automatic recalculation.
- Cross-block references.
- Cross-page references.
- Dynamic charts.

### Phase 4 — Import and Export

- Markdown.
- Plain text.
- Obsidian vaults.
- CSV.
- Word.
- Excel.
- PDF.
- HTML.
- Supported Notion exports.
- Workspace backups and native exports.

### Phase 5 — Knowledge Management

- Advanced search.
- Tags.
- Custom properties.
- Global knowledge graph.
- Local knowledge graph.
- Relationship types.
- Version history.

### Phase 6 — Advanced Workspaces

- Freeform canvas.
- Structured databases.
- Kanban boards.
- Timelines.
- Calendar views.
- Dashboards.
- Advanced document layout.
- Improved printing and PDF generation.

### Phase 7 — Ecosystem and Extensibility

- Documented extension API.
- Additional block types.
- External application integration.
- Advanced customization.

Each phase must produce a functional, persistent and testable application.

---

## 28. Testing and Quality Assurance

Maintain automated tests throughout development.

Include unit, integration and end-to-end tests where appropriate.

Critical test scenarios include:

1. Creating a workspace, closing the application and reopening it without losing data.
2. Creating a page containing text, a spreadsheet, an image and a chart.
3. Editing spreadsheet values and verifying automatic formula and chart updates.
4. Moving a page and confirming that its existing references remain functional.
5. Renaming a page without breaking links.
6. Embedding one block in multiple pages and verifying synchronized updates.
7. Preventing recursive embeddings and circular page hierarchies.
8. Detecting circular spreadsheet references.
9. Importing an Obsidian vault containing nested directories, links and attachments.
10. Importing supported Word and Excel files.
11. Reporting unsupported imported features accurately.
12. Recovering a deleted page.
13. Undoing a page merge.
14. Recovering after unexpected application termination.
15. Exporting and restoring a complete workspace.
16. Searching across multiple content types.
17. Handling large workspaces without freezing the interface.
18. Operating without an internet connection.
19. Preventing malicious imported content from executing.
20. Migrating an older workspace schema without losing information.

Do not mark functionality as complete unless its core behavior has been verified.

---

## 29. Documentation

Maintain comprehensive project documentation from the beginning.

Required documentation should include:

- README.md.
- ARCHITECTURE.md.
- ROADMAP.md.
- DATA_MODEL.md.
- DEVELOPMENT.md.
- CHANGELOG.md.
- SUPPORTED_FORMATS.md.
- THIRD_PARTY_NOTICES.md.
- KNOWN_LIMITATIONS.md.

Document important architectural decisions and their reasoning.

Maintain an accurate list of implemented, partially implemented and planned features.

Document all important storage schemas, reference mechanisms and extension interfaces.

The repository should be understandable to a new developer without requiring access to the original development conversations.

---

## 30. Development Instructions

Act as the principal software architect and implementation agent for Atrament.

Before implementation:

1. Inspect the existing repository and environment.
2. Identify existing technologies and reusable components.
3. Determine the most appropriate technical architecture.
4. Establish the canonical data model.
5. Identify technically difficult or high-risk features.
6. Create a dependency-aware implementation roadmap.
7. Begin implementing the foundation.

Do not stop after producing a plan or architecture document. Proceed with actual implementation.

Do not create non-functional placeholder buttons and present them as implemented features.

Do not rely on mock data for functionality that requires persistent storage.

Do not use simulated spreadsheet calculations in place of a real formula engine.

Do not create disconnected feature demonstrations that cannot interact with the central workspace.

Do not unnecessarily rewrite stable existing code.

Do not silently remove existing functionality.

Do not hide errors or incomplete implementations.

Avoid large monolithic files and components.

Keep interfaces typed, modular and documented.

Use consistent naming conventions and maintainable code organization.

When a significant technical decision is not explicitly specified, select a reasonable solution, document the assumption and continue development.

Ask for clarification only when a decision cannot reasonably be made without user input.

Prioritize architecture, data integrity and genuine functionality over decorative features.

Run relevant builds, tests and validation procedures after meaningful changes.

Do not claim that tests passed unless they were actually executed successfully.

Maintain the roadmap and known limitations as development progresses.

The ultimate objective is to develop a cohesive, reliable, extensible personal knowledge and productivity environment capable of replacing multiple separate applications for everyday work.

Atrament must become more than a note-taking application.

It must become an environment in which information can be written, calculated, structured, connected, visualized, preserved and reused.

**ATRAMENT**

**A Project Serein Product.**

*One workspace. Every form of knowledge.*
