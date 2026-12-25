# Format support

| Format | Read | Write | Fidelity |
|---|---|---|---|
| Atrament SQLite schema 1 | Upgrades on open | No | Existing blocks and IDs retained. Favorite and trash flags default to false. |
| Atrament SQLite schemas 2–3 | Upgrades on open | No | Existing content retained, new fields start empty. |
| Atrament SQLite schema 4 | Upgrades on open | No | Hierarchy, formatting, attachments and Markdown preserved. |
| Atrament SQLite schema 5 | Upgrades on open | No | Profiles, page details, relationships, history and spreadsheets retained. |
| Atrament SQLite schema 6 | Upgrades on open | No | Calendar, writing, geometry, scenarios and redirects preserved. |
| Atrament SQLite schema 7 | Upgrades on open | No | Worlds, layouts, snapshots, annotations and recurrence preserved. |
| Atrament SQLite schema 12 | Yes | Yes | Native Markdown source hints and inline code runs. |
| Atrament SQLite schema 11 | Upgrades on open | No | Block presentation, ink, pins and page furniture. |
| Atrament SQLite schema 10 | Upgrades on open | No | Folder flags, worksheet emphasis, multi-page fields and live search definitions. |
| CSV | Native table | No | UTF-8 or BOM, comma, tab and semicolon delimiters, quoted cells. Cell line breaks flatten to spaces. |
| RTF | Native paragraphs | No | Plain runs, basic emphasis and Unicode escapes. Complex fields and embedded objects are omitted. |
| ODT | Editable copy | No | Headings, paragraphs, common inline styles and links, basic tables and embedded images in paragraphs. |
| ODS | Editable tables | No | Sheet names, values and simple local formulas. Advanced formulas, rich styles and charts have limited support. |
| HTML | Editable copy | No | Basic emphasis, safe explicit links, titles, paragraphs, data PNG/JPEG and simple tables. Remote resources and scripts are ignored. |
| Atrament SQLite schema 9 | Upgrades on open | No | Block targets, live references, URL ranges, locks, manual ordering and PDF annotations. |
| DOCX | Editable copy | New file | Basic paragraphs, headings, emphasis, explicit external hyperlinks and simple tables. Embedded images imported as attachment blocks. Export emits attachment names. Exports heading levels, paragraph alignment, spacing, header and footer text, page size and block footnotes. Imports heading levels and simple footnote text. Page layout, images, style sheets and comments have no full round trip. |
| XLSX | Editable tables | New file | Imports multiple sheets, ordinary strings, numeric values, simple cross-sheet formulas, bold, italic, underline, strike and a fill indicator. Output uses generic worksheet names. No macros, charts, date formats, merged cells or style export. Only the local formula subset evaluates. |
| PDF | Render and select text | Original bytes | Local area annotations, optional quotes and comments, page and passage targets. |
| Clipboard | HTML, text, TSV, bitmap | HTML, text, bitmap | Basic rich text and rectangular tables. Embedded PNG and JPEG data accepted. Remote images are skipped. Internal links use an in-session clipboard token. |
| Atrament SQLite schema 8 | Upgrades on open | No | Adds range-specific text links. Backups and JSON include text_links. Text exports retain display text. |
| EPUB 3 | No | Yes | Selected pages in narrative order, navigation and XHTML chapters. Text projection, not a lossless archive. |
| ZIP text archive | No | Yes | Selected pages in UTF-8 text files named by stable ID. |
| PNG, JPEG, BMP, WebP | Attached raster on a page | Extract original | Annotations belong to the workspace and are not burned into the image. |
| Local static wiki | No | HTML | Selected main pages and eligible links. Review output before saving. |
| Atrament workspace JSON | No | Yes | All canonical tables as arrays, binary data base64, styles and snapshots as structured JSON. Includes trash and previous values. No local device preferences. Use a reader with 64-bit integer support for large years and ticks. |
| UTF-8 Markdown, plain text | Native blocks | UTF-8 page projection | Initial BOM removed. Headings, quotes, list markers, tasks, simple tables, emphasis, inline and fenced code, safe external links and simple notation are editable. Original whitespace and unsupported syntax may be normalized. |
| Binary files | Attach | Extract | Up to 16 MiB per file. No automatic execution or conversion. |
| preferences.json | App settings only | App settings only | Device language, theme, last workspace path and last page ID. |

Choose a new filename for each backup or export. Copy older files before opening if you need the original schema version. Source preview is limited to 250,000 characters and 3,000 line-break characters.

## Sheet subset

Native import accepts up to 16 MiB per source and 64 MiB expanded Office archive content. Larger or malformed tables can fail the entire file conversion. Choose attachment mode to preserve the source.

Up to 100 rows and 26 columns, 2048 characters per cell. Select a cell to edit its raw expression. Enter moves down and leaves the sheet on the last row. Ctrl+Enter exits from any cell. Append rows and columns with the toolbar. Select a target and use the link picker to replace it with a reference.

Use = at the start, decimal literals with a dot, arithmetic + - * /, parentheses, A1 or $A$1 references, rectangular ranges inside SUM, AVERAGE, MIN, MAX, COUNT and one numeric argument for ABS. Separate arguments with comma or semicolon. Standalone cell numbers accept a decimal comma. A direct empty reference returns zero. Aggregates ignore empty cells and text in ranges. A reference to another block uses =[UUID]!A1. Dollar signs parse without copy or fill behavior.

Errors include #REF!, #CYCLE!, #DIV/0!, #VALUE!, #NAME?, #NUM!, #FORMULA! and #LIMIT!. A calculation limits expression depth, dependency depth and operations. No arbitrary evaluation, scripts, external functions, CSV or Excel compatibility claim.
