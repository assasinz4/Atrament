# PROJECT SEREIN — ATRAMENT
## Extended Product Specification II: Worldbuilding, Living Knowledge and Advanced Organization

[Scope refinement III](SPECIFICATION-III.md) takes precedence. The [worldbuilding implementation contract](WORLDBUILDING.md) defines how this expansion shares the document model, storage and relationships. The [roadmap](ROADMAP.md) distinguishes released increments from open acceptance criteria.

This specification extends the original Atrament product specification. All previously defined requirements remain valid unless explicitly overridden by this document.

The following requirements must be incorporated into the central architecture and long-term development roadmap.

---

# 31. Absolute Exclusion of Artificial Intelligence

Atrament must not contain artificial intelligence functionality of any kind.

This is a permanent product-level requirement, not a temporary development limitation.

Do not implement:

- Generative AI.
- Large language model integration.
- AI writing assistants.
- AI-generated content.
- AI summarization.
- AI-powered search.
- Embedding models.
- Vector-based semantic search using AI models.
- AI-generated relationship suggestions.
- AI-based continuity checking.
- AI-powered image generation.
- Local AI models.
- External AI service integrations.
- AI provider configuration.
- AI-specific conversation management modules.
- AI-powered extensions developed as part of the official product.

Remove any previously proposed AI-related functionality from the original product roadmap.

Generic importing of JSON, Markdown, HTML and plain text remains supported regardless of the original source of those files.

All advanced functionality must be implemented using conventional software engineering techniques, deterministic algorithms, explicitly defined rules, structured data, graph traversal, indexing and dependency tracking.

Conventional functionality such as spellchecking using dictionaries, regular expressions, fuzzy string matching, mathematical formula evaluation and procedural generation is permitted.

The use of development tools during the creation of Atrament is separate from the functionality of the distributed product.

Atrament itself must remain entirely AI-free.

This requirement should be reflected in the product's identity, documentation and privacy guarantees.

---

# 32. Modular Workspace Profiles

Atrament must remain a general-purpose knowledge and productivity application.

Worldbuilding functionality must not interfere with users who only want to write documents, manage spreadsheets or organize ordinary notes.

Introduce configurable workspace profiles:

- Personal.
- Academic.
- Research.
- Writing.
- Worldbuilding.
- Software Development.
- Project Management.
- Financial Organization.
- Custom.

Profiles configure the initial interface, available tools, templates and navigation elements.

They must not create incompatible workspace formats.

Users must be able to enable or disable individual modules at any time.

All modules must operate on the same canonical storage, block, relationship and reference systems.

A worldbuilding workspace must still support spreadsheets, document editing, research and project management.

An academic workspace must still be capable of using timelines, relationship diagrams and custom entities.

Avoid creating isolated subsystems that cannot communicate with one another.

---

# 33. Universal Entity System

Introduce a universal entity system for representing structured information.

An entity is fundamentally an Atrament page with additional configurable properties, relationships and specialized representations.

Do not implement characters, countries, religions and organizations as entirely separate incompatible data models.

Instead, implement reusable entity definitions.

Provide optional default entity types:

- Character.
- Family.
- Dynasty.
- Species.
- Civilization.
- Nation.
- State.
- Province.
- Settlement.
- Geographic region.
- Organization.
- Political party.
- Military organization.
- Religious institution.
- Religion.
- Deity.
- Mythological being.
- Language.
- Culture.
- Historical event.
- Conflict.
- Treaty.
- Artifact.
- Technology.
- Magic system.
- Economic institution.
- Currency.
- Resource.
- Literary work.
- Manuscript.
- Concept.

Users must be able to:

- Create custom entity types.
- Modify existing entity definitions.
- Create entities without completing predefined fields.
- Add or remove properties.
- Assign multiple categories.
- Create reusable entity templates.
- Define required and optional fields.
- Configure default values.
- Configure validation rules.
- Define relationships between entity types.
- Change an entity's type without unnecessarily losing information.
- Convert ordinary pages into entities.
- Convert entities back into ordinary pages while preserving their content.

Every entity must retain the complete functionality of an ordinary Atrament page.

A character profile must be capable of containing rich text, spreadsheets, charts, images, references and any other supported block type.

The system must never force users to complete excessively detailed forms.

Users should be able to create an entity by entering only its name and adding information later.

---

# 34. Advanced Properties and Structured Information

Extend the existing custom property system.

Support property types including:

- Text.
- Rich text.
- Integer.
- Decimal.
- Boolean.
- Date.
- Fictional date.
- Date range.
- Duration.
- Currency.
- Percentage.
- Measurement.
- Geographic coordinate.
- Color.
- Enumeration.
- Multi-selection.
- Entity reference.
- Block reference.
- File reference.
- Spreadsheet reference.
- Formula.
- Computed value.
- Historical value.
- Relationship.
- Canon status.
- Source reference.
- Custom composite property.

Properties must be individually addressable where appropriate.

Allow properties to reference other properties.

Support computed properties that update when their dependencies change.

Example:

A character's age may be calculated from its birth date and the selected historical date.

A nation's population may be calculated from regional population records.

A treasury value may be calculated from spreadsheet data.

A dynasty's duration may be calculated from its founding and dissolution dates.

Provide clearly documented behavior for missing values, invalid references and circular dependencies.

---

# 35. Advanced Relationship Engine

Expand the original relationship system into a general-purpose typed relationship engine.

Relationships must be first-class persistent entities.

A relationship should support:

- Unique identifier.
- Source entity.
- Target entity.
- Relationship type.
- Direction.
- Inverse relationship.
- Optional description.
- Start date.
- End date.
- Canon status.
- Source attribution.
- Custom properties.
- Visibility rules.
- Historical validity.
- Branch membership.

Only users define relationships. Start with a blank relationship name. Keep usage, inverse labels, direction and attributes under user control. Never suggest connections from content, naming or existing edge labels.

Support symmetric, asymmetric and inverse relationships.

Allow optional cardinality constraints.

For example, a relationship may be one-to-one, one-to-many or many-to-many.

Do not automatically impose real-world biological, political or social assumptions on fictional universes.

All constraints must be configurable.

Provide relationship views, filtering, search and graph visualization.

---

# 36. Map attachments

Continue supporting imported raster attachments and simple explicit overlays. Advanced mapping and geographical calculations belong to the future independent Project Serein mapping application.

# 37. Historical visibility

Use existing validity bounds and explicit event references for overlays. Keep the underlying files portable. Do not add geographic modeling or simulation.

# 38. Universal Chronology Engine

Implement a dedicated chronology engine rather than treating timelines as simple visual lists.

The engine must support historical periods ranging from extremely short intervals to billions of years.

Support:

- Multiple calendars.
- Custom calendar definitions.
- Different day lengths.
- Different month lengths.
- Different year lengths.
- Leap rules.
- Named months.
- Named weekdays.
- Eras.
- Epochs.
- Negative years.
- Pre-calendar events.
- Approximate dates.
- Unknown dates.
- Partially specified dates.
- Date ranges.
- Time ranges.
- Recurring events.
- Relative dates.
- Simultaneous events.
- Parallel timelines.

Avoid relying exclusively on conventional operating system date formats or Gregorian calendar libraries.

Use an appropriate numerical representation capable of handling the required historical range without precision loss.

Where calendars are mathematically convertible, support conversion between them.

Do not assume all fictional calendar systems share equivalent astronomical or temporal structures.

Provide user-defined calendar relationships when automatic conversion is impossible.

---

# 39. Relative Dates and Temporal Dependencies

Events must be capable of defining their dates relative to other events.

Examples:

- Three years after the founding of the Empire.
- Seven days after a character's death.
- Two centuries before a civilization's collapse.
- During the reign of a specific ruler.
- Between two known historical events.

Support deterministic recalculation when a referenced date changes.

Maintain a dependency graph for temporal relationships.

Detect:

- Circular temporal dependencies.
- Impossible date ranges.
- Contradictory temporal constraints.
- Missing references.
- Ambiguous calculations.

Allow users to decide whether a relative date is dynamically linked or converted into an independent absolute date.

Support different levels of precision.

Changing an approximate event date must not create false precision in dependent events.

Preserve the distinction between exact dates, estimated dates and inferred dates.

---

# 40. Advanced Timeline Visualization

Provide multiple timeline representations.

Support:

- Horizontal timelines.
- Vertical timelines.
- Parallel timelines.
- Swimlane timelines.
- Character-specific timelines.
- Nation-specific timelines.
- Dynasty timelines.
- Historical era timelines.
- Manuscript timelines.
- Geographic timelines.
- Filtered timelines.
- Nested timelines.
- Event dependency diagrams.

Users must be able to zoom from broad historical eras into individual years, days and hours.

Provide hierarchical time scales and event aggregation to prevent overcrowding.

Allow events to be filtered by:

- Entity.
- Category.
- Location.
- Canon status.
- Branch.
- Date range.
- Participants.
- Importance.
- Custom properties.

An event may appear in multiple timelines without duplicating its underlying data.

Distinguish chronological order from narrative presentation order.

A manuscript may describe events in an order entirely different from the order in which they occurred.

---

# 41. Generic relationship projections

Build trees and graphs only from explicitly recorded relationships. Filter the selected relationship set and project directions exactly as specified. Shared children and cycles must be navigable without endless recursion. No biological, religious, organizational or linguistic hierarchy is assumed. These are possible user configurations of the same general-purpose view.

# 42. Canon Management

Implement a comprehensive canon management system.

Not every piece of information stored in a worldbuilding workspace is necessarily an established fact.

Provide configurable canon statuses.

Default statuses:

- Canon.
- Provisional.
- Draft.
- Speculation.
- In-universe belief.
- Disputed.
- Unknown.
- Contradicted.
- Decanonized.
- Archived.

Canon status must be assignable at multiple levels:

- Entire pages.
- Entities.
- Individual blocks.
- Properties.
- Relationships.
- Historical events.
- Individual structured claims.
- Manuscript sections where appropriate.

Users must be able to filter workspace content according to canon status.

Provide visual indicators without unnecessarily cluttering the interface.

Support custom status definitions.

Record:

- Previous canon status.
- Current canon status.
- Date of modification.
- Optional reason for modification.
- Related changes.
- Relevant source material.

Decanonized information should remain recoverable and searchable.

Do not automatically delete obsolete lore.

Allow users to compare current canon with previous versions.

---

# 43. Structured Claims and Source Provenance

Introduce an optional structured claim system.

A claim represents an individually identifiable statement about an entity, event or relationship.

A claim may contain:

- Subject.
- Property or predicate.
- Value or object.
- Source.
- Canon status.
- Historical validity.
- Confidence or reliability classification.
- Perspective.
- Branch.
- Supporting references.
- Contradicting references.
- User-defined annotations.

Example:

Entity: Kingdom A.

Property: Founding date.

Value: Year 142.

Source: Historical manuscript B.

Status: Provisional.

Reliability: Uncertain.

Claims must be capable of coexisting with ordinary unstructured prose.

Do not force users to convert every sentence into structured information.

Allow users to create structured claims when they need more advanced validation, historical tracking or analysis.

The structured claim system should support future querying, continuity checking and change impact analysis.

---

# 44. Truth, Belief and Knowledge Perspectives

The application must distinguish between objective fictional reality and information available to individual observers.

A fictional world may contain unreliable narrators, misinformation, conflicting historical sources, religious beliefs, political propaganda and incomplete knowledge.

Support configurable knowledge perspectives, including:

- Objective canon.
- Individual character knowledge.
- Organizational knowledge.
- Government knowledge.
- Public knowledge.
- Religious belief.
- Historical interpretation.
- Narrator perspective.
- Reader knowledge.
- Player knowledge.
- Restricted or classified knowledge.

Users must be able to define:

- What a character knows.
- When the character acquired the information.
- The source of the information.
- Whether the information is true.
- Whether the character believes the information.
- Whether the character has forgotten it.
- Whether the information is intentionally concealed.
- Whether the information is disputed.

Allow conflicting claims to coexist.

Do not treat every contradiction as a continuity error.

For example, two historians may provide contradictory accounts of the same event while the objective truth remains undefined.

Support filtering information according to a selected perspective.

Provide dedicated views for comparing accounts of an event.

All classifications must be explicitly user-defined or derived from established deterministic rules.

No artificial intelligence may be used to interpret character beliefs or infer fictional truth.

---

# 45. Reader Knowledge and Spoiler Management

Implement spoiler management based on narrative progression.

Users must be capable of assigning information to:

- Books.
- Chapters.
- Episodes.
- Story arcs.
- Scenes.
- Campaign sessions.
- Custom narrative milestones.

Track:

- First mention.
- First appearance.
- First revelation.
- First confirmed revelation.
- Later reinterpretation.
- Character-specific discovery.

Allow users to preview information available to a reader at a selected narrative milestone.

For example, a character's true identity may be hidden until Chapter 20.

A reader-facing wiki export configured for Chapter 10 must not reveal that identity.

Ensure hidden information is excluded from the exported data rather than merely visually concealed.

This system should be integrated with claims, entities, manuscript management and publishing.

---

# 46. Retcon Management and Change Impact Analysis

This is a primary product differentiator.

Implement a deterministic dependency-based change impact analysis system.

When users modify important information, Atrament should identify other structured information that depends on it.

Possible impacted elements include:

- Entity properties.
- Related events.
- Historical dates.
- Character ages.
- Timelines.
- Maps.
- Relationships.
- Spreadsheets.
- Formulas.
- Charts.
- Manuscript references.
- Structured claims.
- Published pages.
- Canon classifications.

Support impact categories:

- Automatically recalculable.
- Requires manual review.
- Explicit contradiction.
- Broken reference.
- Indirect dependency.
- Informational impact.
- Intentional exception.

Before applying significant changes, allow users to inspect the expected impact.

After applying changes, generate a report identifying affected information.

Allow users to:

- Open affected pages.
- Resolve individual issues.
- Dismiss warnings.
- Mark intentional exceptions.
- Apply safe automatic recalculations.
- Revert the change.
- Inspect the dependency chain.
- Compare before and after states.

Use graph traversal, reverse dependency indexes and explicitly defined relationships.

Only follow explicit dependencies. Text matching is a search operation and must not drive relationship inference, retcon propagation or rewriting.

---

# 47. Historical World State Engine

This is another primary product differentiator.

Atrament must be capable of representing the state of a fictional world at a selected point in time.

Ordinary properties represent timeless or current information.

Historical properties represent information that changes over time.

Examples:

- A character's title.
- A character's political affiliation.
- A character's residence.
- A character's physical condition.
- A nation's ruler.
- A nation's population.
- A nation's political system.
- A nation's territorial boundaries.
- A city's name.
- A city's ownership.
- An organization's membership.
- A currency's value.
- A religion's geographical distribution.
- A civilization's technological capabilities.

Support property validity periods.

Distinguish between:

- When a fictional fact was valid.
- When the user recorded or modified that fact.

Historical changes must not overwrite previous historical values.

Provide an as-of-date query system.

When users select a historical date, allow compatible pages, entity profiles, maps, tables, relationships and charts to display values valid at that time.

Support:

- Historical state comparison.
- Historical snapshots.
- State reconstruction.
- Historical queries.
- Temporal filtering.
- Historical property charts.
- Change history.
- Uncertain historical states.
- Overlapping claims.
- Undefined periods.

Do not invent missing historical information.

Clearly indicate unknown values and contradictory states.

---

# 48. Alternate Canon and Branching

Introduce an advanced branching system inspired by version control.

Users must be able to explore alternative versions of their world without duplicating the entire workspace.

Support:

- Main canon.
- Alternative timelines.
- Alternative endings.
- Experimental lore branches.
- Non-canonical scenarios.
- Draft revisions.
- Parallel fictional universes.
- Shared canonical information.

Branches should inherit unchanged information from a defined parent state.

Support branch-specific overrides for:

- Pages.
- Blocks.
- Properties.
- Claims.
- Relationships.
- Events.
- Historical states.
- Manuscript sections.
- Map objects.

Provide:

- Branch creation.
- Branch switching.
- Branch naming.
- Branch comparison.
- Difference visualization.
- Branch history.
- Selective merging.
- Conflict detection.
- Conflict resolution.
- Branch archival.
- Branch deletion with appropriate safeguards.

Merging must not silently overwrite incompatible changes.

The system should preserve provenance and previous states.

Do not require users to understand Git terminology in order to use branching.

Expose advanced technical details only when useful.

Implement branching after the canonical data model and version history are sufficiently stable.

---

# 49. Deterministic Continuity Checker

Implement a rule-based continuity and consistency checking engine.

The continuity checker should function similarly to a linter used in software development.

Provide configurable validation rules.

Examples for user-configured rules with explicit property bindings. Never interpret a relationship name as a rule.

- An event occurs before a participant's birth.
- A character participates in an event after a recorded death.
- A character occupies incompatible locations simultaneously.
- A calculated character age conflicts with an explicitly stored age.
- A historical date conflicts with a relative date definition.
- An organization participates in an event outside its existence period.
- A political office has multiple holders despite an exclusive-holder constraint.
- A referenced entity does not exist.
- A relationship violates a user-defined constraint.
- A required structured property is missing.
- An event has an impossible duration.
- A relative date contains a circular dependency.
- A historical property has contradictory overlapping values.
- A manuscript contains a recognized reference to a decanonized entity.
- A plot thread remains unresolved.
- A character's acquisition of knowledge occurs after its documented use.

Rules must be configurable and individually disableable.

A fictional universe may permit resurrection, time travel, immortality, bilocation, simultaneous rulers or other exceptions.

Do not assume conventional real-world restrictions are universally applicable.

Users must be able to define exceptions at:

- Workspace level.
- Entity-type level.
- Entity level.
- Event level.
- Individual rule level.

Provide severity classifications:

- Error.
- Warning.
- Information.
- Intentional exception.
- Unverified potential issue.

Provide a dedicated validation report containing:

- Rule name.
- Affected entities.
- Affected properties.
- Explanation.
- Supporting references.
- Suggested manual actions.
- Available deterministic fixes.

Never fabricate issues using AI-generated interpretations.

The continuity engine must only report issues that can be derived from explicit records and user-defined rules.

---

# 50. Custom Rule Engine

Provide advanced users with the ability to define custom validation rules.

Initially implement a graphical or declarative rule builder.

A rule may specify:

- Applicable entity types.
- Required properties.
- Comparison operations.
- Temporal conditions.
- Relationship conditions.
- Numerical constraints.
- Existence constraints.
- Uniqueness constraints.
- Conditional exceptions.
- Severity.
- Custom diagnostic message.

Example:

A user defines that an imperial province must have exactly one governor during a specified historical period.

Another user defines that members of a particular fictional species cannot die naturally before reaching a specified age.

The engine must evaluate these rules deterministically.

If an advanced expression language is introduced, it must be sandboxed.

User-defined rules must not have unrestricted filesystem, network or operating system access.

---

# 51. Manuscript Management

Implement a dedicated optional writing module.

Support:

- Multiple books.
- Series.
- Volumes.
- Parts.
- Chapters.
- Scenes.
- Prologues.
- Epilogues.
- Appendices.
- Footnotes.
- Research notes.
- Editorial notes.
- Alternate scenes.
- Deleted scenes.
- Draft versions.

Users must be able to reorganize manuscripts through drag-and-drop.

Support writing in both continuous and paginated modes.

Provide:

- Manuscript outline.
- Chapter summaries.
- Scene summaries.
- Character appearances.
- Location references.
- Event references.
- Chapter status.
- Editing status.
- Writing goals.
- Word count.
- Character count.
- Reading time estimates.
- Daily writing statistics.
- Session statistics.
- Custom milestones.
- Manuscript compilation.
- Manuscript export.

Support opening manuscript pages beside relevant worldbuilding information.

A writer should be able to view a character profile, historical timeline or map without closing the manuscript.

Allow manuscript sections to reference structured entities.

Provide optional hover previews for linked entities.

---

# 52. Plot Thread Management

Introduce a configurable plot thread system.

A plot thread may represent:

- Mystery.
- Character arc.
- Conflict.
- Political development.
- Unanswered question.
- Foreshadowing.
- Promise.
- Secret.
- Narrative objective.
- Unresolved event.

A plot thread should support:

- Title.
- Description.
- Status.
- Introduction point.
- Development milestones.
- Resolution point.
- Related characters.
- Related events.
- Related locations.
- Related manuscript sections.
- Narrative importance.
- Branch.
- Canon status.
- Custom properties.

Default statuses may include:

- Planned.
- Introduced.
- Developing.
- Dormant.
- Resolved.
- Abandoned.
- Intentionally unresolved.

Provide visualization of plot threads across chapters and timelines.

Allow users to identify unresolved plot threads through explicit structured status and milestone information.

Do not attempt to infer unresolved narratives using AI.

---

# 53. Character and Entity Appearance Tracking

Allow users to track where entities appear throughout manuscripts and workspace content.

Support:

- Explicit appearances.
- Explicit mentions.
- Referenced aliases.
- Participation in events.
- Chapter references.
- Scene references.
- Point-of-view assignments.
- First appearance.
- Last appearance.
- Appearance frequency.

Provide an appearance matrix showing entities across selected chapters or historical events.

Require explicit reference records for all appearance tracking. Names can coincide. Only stable identifiers distinguish subjects.

---

# 54. Advanced Search, Mentions and Navigation

Extend search with deterministic relationship-aware functionality.

Support:

- Exact text search.
- Fuzzy search.
- Regular expression search.
- Alias search.
- Structured property queries.
- Relationship queries.
- Canon status filters.
- Date range filters.
- Historical as-of-date queries.
- Branch filters.
- Entity-type filters.
- Source filters.
- Manuscript filters.
- Saved queries.
- Dynamic collections.

Provide a graphical query builder for ordinary users.

An advanced query interface may be introduced for technical users.

Example queries:

- All characters alive during a selected war.
- All nations using a selected currency.
- All events involving a particular dynasty.
- All unresolved plot threads introduced before Chapter 10.
- All provisional claims about a particular deity.
- All entities belonging to a historical organization during a selected year.

Support quick navigation through:

- Hover previews.
- Backlinks.
- Recent pages.
- Navigation history.
- Quick-open dialogs.
- Keyboard shortcuts.
- Contextual references.

All search functionality must operate without AI models.

---

# 55. Quick Capture and Inbox

Implement a frictionless idea capture system.

Users must be able to record ideas without immediately assigning categories, entity types or locations.

Support:

- Quick note capture.
- Global keyboard shortcut where supported.
- Temporary notes.
- Scratchpad.
- Inbox.
- Unsorted attachments.
- Clipboard capture.
- Timestamped entries.
- Quick reminders.
- Conversion into ordinary pages.
- Conversion into entities.
- Conversion into tasks.
- Conversion into historical events.
- Conversion into manuscript notes.

The user must be able to organize captured information later.

Minimize the number of actions required to record a new idea.

---

# 56. Templates and Reusable Structures

Implement a comprehensive template engine.

Support templates for:

- Pages.
- Entities.
- Characters.
- Nations.
- Historical events.
- Organizations.
- Locations.
- Manuscripts.
- Chapters.
- Scenes.
- Research notes.
- Spreadsheets.
- Dashboards.
- Databases.
- Canvas workspaces.

Allow templates to contain:

- Rich text.
- Default properties.
- Spreadsheet structures.
- Formulas.
- Relationships.
- Default blocks.
- Conditional sections.
- Placeholder variables.
- Formatting.
- Custom validation rules.

Support importing and exporting templates.

Users must be able to share templates as ordinary files.

Provide a small selection of useful default templates without overwhelming users.

Avoid mandatory template usage.

---

# 57. Dictionaries and Constructed Languages

Implement an optional language and dictionary module.

Support:

- Multiple fictional languages.
- Words.
- Definitions.
- Alternative meanings.
- Pronunciation.
- Phonetic notation.
- Grammatical categories.
- Etymology.
- Dialects.
- Regional usage.
- Historical usage.
- Related words.
- Synonyms.
- Antonyms.
- Example sentences.
- Custom writing systems.
- Images representing written symbols.
- Audio pronunciation recordings.
- Word relationships.
- Translation equivalents.
- User-defined grammatical properties.

Support linking dictionary entries to cultures, civilizations and historical periods.

Provide searchable dictionary views.

Allow users to export dictionaries into supported structured and document formats.

Do not implement AI translation.

---

# 58. Procedural Generators

Implement optional deterministic and randomized generators.

These are conventional procedural generation tools, not artificial intelligence.

Allow users to define:

- Name components.
- Prefixes.
- Suffixes.
- Syllable lists.
- Naming rules.
- Weighted selection tables.
- Random encounter tables.
- Event tables.
- Character trait tables.
- Location name tables.
- Custom probability tables.
- Conditional generation rules.

Support reproducible generation using seeds.

Generated content must remain editable.

Users must be able to save, modify and share generator definitions.

Do not claim that generated names are linguistically accurate unless the relevant rules explicitly establish that behavior.

---

# 59. Research Library and Source Management

Implement an optional research management module.

Support:

- Books.
- Academic articles.
- Websites.
- Historical documents.
- Interviews.
- Images.
- Videos.
- Audio recordings.
- Personal observations.
- External files.
- Fictional in-universe sources.

Store configurable metadata:

- Title.
- Author.
- Publication date.
- Publisher.
- URL.
- DOI.
- ISBN.
- Access date.
- Source type.
- Page numbers.
- Reliability classification.
- Notes.
- Tags.
- Attachments.

Allow users to associate research sources with:

- Pages.
- Blocks.
- Entities.
- Claims.
- Events.
- Manuscript sections.

Support citation insertion and bibliographies where appropriate.

Provide source usage tracking.

Allow users to locate all pages or claims referencing a selected source.

Support distinguishing external real-world research from fictional in-universe documents.

---

# 60. Moodboards and Visual Reference Collections

Extend the canvas and media systems to support visual reference management.

Support:

- Moodboards.
- Image collections.
- Character reference boards.
- Architecture reference boards.
- Costume references.
- Geographic references.
- Color palettes.
- Visual style collections.
- Image annotations.
- Cropped display regions.
- Grouping.
- Labels.
- Tags.
- Source attribution.
- Linked entities.

Media must remain reusable across the workspace.

Avoid unnecessary duplication when the same image is referenced in multiple collections.

Provide optional gallery views for visually oriented projects.

---

# 61. Entity Deduplication and Merging

Implement deterministic duplicate detection.

Potential duplicate detection may use:

- Exact title matching.
- Alias matching.
- Fuzzy string matching.
- Matching identifiers.
- Matching selected structured properties.
- User-defined uniqueness rules.

Never automatically merge entities, even for exact matches.

Provide a merge preview containing:

- Conflicting properties.
- Compatible properties.
- Relationships.
- References.
- Attachments.
- Historical values.
- Claims.
- Manuscript appearances.
- Canon statuses.

Allow selective conflict resolution.

After a merge, redirect valid references to the retained entity.

Preserve previous identifiers where necessary for compatibility.

Make merges reversible wherever practical.

---

# 62. Workspace Maintenance Tools

Provide dedicated tools for maintaining large workspaces.

Support identifying:

- Orphaned pages.
- Unused attachments.
- Broken references.
- Missing files.
- Duplicate entities.
- Empty pages.
- Unfinished pages.
- Unresolved placeholders.
- Invalid relationships.
- Circular dependencies.
- Outdated derived data.
- Decanonized references.
- Missing required properties.
- Stale provisional claims.

Provide maintenance reports with filters and navigation.

Allow users to perform safe batch operations.

Destructive operations must require clear confirmation.

Provide a random page or random entity navigation feature.

Allow users to revisit neglected parts of large projects.

---

# 63. Task and Project Management

Introduce optional task management functionality using the existing block and database systems.

Support:

- Tasks.
- Subtasks.
- Checklists.
- Deadlines.
- Priorities.
- Statuses.
- Dependencies.
- Milestones.
- Recurring tasks.
- Task categories.
- Project boards.
- Kanban views.
- Calendar views.
- Timeline views.

Tasks must be linkable to ordinary workspace information.

Examples:

- Revise a manuscript chapter.
- Complete a character biography.
- Resolve a continuity issue.
- Update a map after a historical change.
- Review a provisional claim.
- Finish an academic assignment.

Do not create an independent task database that cannot reference existing pages and entities.

---

# 64. Dashboards and Dynamic Views

Extend the existing spreadsheet, database and visualization systems into reusable dashboards.

A dashboard should be an ordinary Atrament page containing dynamically generated or referenced blocks.

Support:

- Saved search results.
- Dynamic entity collections.
- Spreadsheet summaries.
- Charts.
- Progress indicators.
- Timeline previews.
- Calendar previews.
- Unresolved issues.
- Recent changes.
- Task summaries.
- Historical statistics.
- Custom counters.
- Filterable tables.

Examples:

A worldbuilding dashboard may display:

- Total characters.
- Active organizations.
- Number of established nations.
- Unresolved continuity issues.
- Provisional claims.
- Recently modified lore.
- Incomplete character profiles.
- Upcoming manuscript milestones.

An academic dashboard may display:

- Course notes.
- Examination dates.
- Calculated grades.
- Pending assignments.
- Study progress.

All dashboard values must be calculated from actual workspace data.

---

# 65. Wiki Publishing and Reader-Facing Exports

Implement optional publishing functionality.

Users should be able to export selected workspace content as a static website without requiring an Atrament-hosted service.

Support:

- Static HTML generation.
- Navigation hierarchy.
- Internal links.
- Entity pages.
- Images.
- Supported embedded charts.
- Supported map representations.
- Search indexes.
- Tags.
- Categories.
- Custom themes.
- Workspace branding.

Allow users to select which pages and properties are published.

Support publication filters based on:

- Canon status.
- Branch.
- Reader knowledge.
- Narrative milestone.
- Explicit visibility rules.
- Entity category.
- Folder.
- Tag.

Provide a publication preview.

Private notes, hidden claims and spoiler-restricted information must be excluded from the generated output.

Users should be able to host the exported site through their own preferred hosting service.

Do not require a proprietary Atrament publishing subscription.

---

# 66. Advanced Collaboration and Portability

Local-first operation remains mandatory.

Future collaboration functionality must not require abandoning local ownership.

Potential later functionality includes:

- Portable workspace packages.
- Selective page sharing.
- Read-only workspace exports.
- Shared template packages.
- Change packages.
- Workspace comparison.
- Conflict resolution.
- Multiple contributor attribution.

Do not implement mandatory online accounts.

Do not design the core application around dependence on a centralized commercial service.

Plan for mobile-compatible data structures and future mobile readers or editors without making mobile support a requirement for the first desktop release.

---

# 67. Unified Dependency and Query Architecture

All newly introduced functionality must integrate with the original Atrament architecture.

The relationship engine, chronology engine, spreadsheet engine, structured properties, historical state engine and canon system must not become isolated systems.

Establish shared infrastructure for:

- Stable entity identifiers.
- Stable property identifiers.
- Stable block identifiers.
- Structured references.
- Forward dependencies.
- Reverse dependencies.
- Change notifications.
- Incremental recalculation.
- Historical queries.
- Branch-aware queries.
- Validation.
- Transactional updates.
- Undo and redo.
- Version tracking.

A change to one canonical piece of information must propagate to its explicitly dependent representations.

Example:

A fictional ruler's death date is changed.

The system should be capable of updating or identifying impacts on:

- The ruler's lifespan.
- The ruler's calculated age.
- The ruler's reign duration.
- The dynasty's succession timeline.
- Dependent historical events.
- Political office validity periods.
- Historical world state.
- Relevant map layers where explicitly connected.
- Dependent spreadsheet calculations.
- Associated charts.
- Manuscript references requiring manual review.

Only established dependencies should trigger automatic changes.

Potential textual impacts should be presented separately.

Avoid global recalculation after every edit.

Maintain dependency indexes and invalidate only affected derived data.

---

# 68. Transactional Changes and Historical Integrity

Advanced operations may modify multiple related entities.

Operations such as entity merging, historical date changes, branch merging and canon revisions must be handled transactionally.

Support:

- Change previews.
- Validation before commit.
- Atomic updates.
- Rollback.
- Recovery after interruption.
- Change summaries.
- Dependency recalculation.
- Auditable history.
- User-defined exceptions.

The system must not leave a workspace partially modified after a failed operation.

Preserve historical and versioned information independently from current state.

Derived information must remain reproducible from its canonical sources.

---

# 69. Expanded Interface Requirements

Introduce optional dedicated workspace views for:

- Entities.
- Relationships.
- Maps.
- Historical maps.
- Timelines.
- Calendars.
- Generic trees from user-defined relationships.
- Historical world states.
- Canon management.
- Continuity reports.
- Change impact analysis.
- Manuscripts.
- Plot threads.
- Research library.
- Dictionaries.
- Moodboards.
- Dashboards.
- Tasks.
- Publishing.

Users must be able to hide unused views.

Avoid presenting every available module simultaneously.

The interface should progressively disclose advanced functionality when required.

A new user creating an ordinary note should encounter a simple editor, not a complex world simulation interface.

Support configurable sidebars, keyboard shortcuts, command palette entries and context menus.

Maintain a consistent visual identity across all modules.

---

# 70. Expanded Development Roadmap

Integrate the additional functionality into the original development roadmap.

Do not disregard unfinished foundational work in favor of immediately implementing advanced worldbuilding systems.

### Stage A — Shared Foundation

- Stable storage.
- Block architecture.
- Workspace system.
- Rich-text editor.
- Search.
- Spreadsheet engine.
- Reference engine.
- Import and export.
- Reliable persistence.

### Stage B — Structured Knowledge

- Universal entities.
- Custom properties.
- Templates.
- Typed relationships.
- Structured claims.
- Advanced queries.
- Custom dashboards.

### Stage C — Worldbuilding Essentials

- Interactive maps.
- Entity profiles.
- Generic trees from user-defined relationships.
- Organizational diagrams.
- Chronology engine.
- Custom calendars.
- Timeline visualization.
- Quick capture.
- Research library.

### Stage D — Canon and Historical Information

- Canon statuses.
- Historical properties.
- Relative dates.
- Temporal dependencies.
- Historical world states.
- Historical maps.
- Source provenance.
- Change tracking.

### Stage E — Writing and Narrative

- Manuscript management.
- Plot threads.
- Appearance tracking.
- Reader knowledge.
- Spoiler management.
- Writing statistics.
- Manuscript compilation.

### Stage F — Advanced Validation

- Dependency-based impact analysis.
- Continuity checker.
- Custom rule engine.
- Knowledge perspectives.
- Workspace maintenance.
- Entity deduplication.
- Advanced change previews.

### Stage G — Advanced World Models

- Alternate canon.
- Branch-specific overrides.
- Branch comparison.
- Selective merging.
- Historical state comparisons.
- Advanced temporal queries.

### Stage H — Ecosystem and Distribution

- Static wiki publishing.
- Portable template packages.
- Optional collaboration.
- Advanced import and export.
- Documented extension interfaces.
- Future mobile compatibility.
- Integration with other Project Serein applications.

Some features may be developed earlier when their infrastructure is required by a preceding stage.

Maintain a dependency-aware implementation sequence.

---

# 71. Additional Testing Requirements

Expand automated tests to cover:

1. Creating custom entity types.
2. Converting ordinary pages into entities.
3. Maintaining references when entities are renamed.
4. Creating custom relationship definitions.
5. Enforcing configurable relationship constraints.
6. Creating a fictional calendar.
7. Calculating dates across long historical periods.
8. Preserving approximate and unknown dates.
9. Recalculating relative historical dates.
10. Detecting circular temporal dependencies.
11. Rendering interactive maps.
12. Preserving linked map markers.
13. Displaying historical map objects.
14. Generating family trees from relationships.
15. Changing canon statuses without deleting information.
16. Preserving contradictory claims.
17. Distinguishing objective truth from character belief.
18. Identifying explicit dependency impacts.
19. Reconstructing historical entity states.
20. Detecting overlapping incompatible historical values.
21. Creating alternate canon branches.
22. Preserving inherited branch information.
23. Detecting branch merge conflicts.
24. Running configurable continuity checks.
25. Respecting intentional continuity exceptions.
26. Tracking explicitly recorded appearances.
27. Identifying unresolved structured plot threads.
28. Filtering information by reader knowledge.
29. Excluding spoilers from exported websites.
30. Merging duplicate entities while preserving references.
31. Recovering from interrupted multi-entity operations.
32. Restoring previous historical states.
33. Operating all core functionality without internet access.
34. Verifying that no AI functionality is included.
35. Exporting and restoring advanced worldbuilding data without loss.
36. Maintaining performance in large interconnected workspaces.

Use synthetic datasets and reproducible test fixtures.

Include tests covering fictional worlds that intentionally violate ordinary real-world assumptions.

---

# 72. Product Acceptance Scenarios

The long-term product must be capable of supporting the following complete workflows.

### Scenario A — Personal Knowledge

A university student imports existing Markdown notes, creates rich-text lecture pages, inserts spreadsheets for grade calculations, embeds reference documents and organizes their information through interconnected pages.

### Scenario B — Fictional Universe

A writer creates a fictional civilization containing nations, characters, religions, dynasties, languages, historical events and maps.

The writer can navigate these entities through timelines, relationships, maps and ordinary pages without duplicating their canonical information.

### Scenario C — Historical Reconstruction

A user selects a specific fictional historical year.

The workspace displays the relevant rulers, political boundaries, historical properties, active organizations and relationships valid at that time.

Unknown historical information remains explicitly unknown.

### Scenario D — Retcon

A writer changes an important historical event.

Atrament identifies dependent dates, calculated values, structured relationships and potentially affected manuscript references.

Safe deterministic recalculations are performed while uncertain textual impacts are presented for manual review.

### Scenario E — Alternate Canon

A writer creates an alternative ending without duplicating the entire universe.

Shared information remains inherited from the original branch.

Branch-specific changes can be compared, reviewed and selectively merged.

### Scenario F — Manuscript and Lore Integration

A writer creates a manuscript while viewing linked character profiles, maps, research materials and historical timelines.

Character appearances, plot threads and reader knowledge are tracked through structured information.

### Scenario G — Reader-Facing Wiki

A writer exports a selected portion of the fictional universe as a static website.

The export respects canon status, branch selection, privacy settings and spoiler restrictions.

### Scenario H — Long-Term Data Ownership

A user exports their complete workspace, including documents, spreadsheets, entities, relationships, maps, calendars and historical information.

The user retains meaningful access to their information even if Atrament is no longer maintained.

---

# 73. Updated Product Positioning

Atrament must not become merely another note-taking application.

It must not become merely another fictional encyclopedia.

It must not become an artificial intelligence writing product.

Atrament should become a comprehensive local-first environment in which information can be:

- Written.
- Structured.
- Calculated.
- Connected.
- Visualized.
- Referenced.
- Validated.
- Historically reconstructed.
- Compared.
- Preserved.
- Reused.
- Published.

Its defining advantage should be the integration of ordinary documents, structured knowledge and deterministic relationships within a unified workspace.

Information should be capable of interacting with other information.

Changes should be traceable.

Dependencies should be visible.

Historical information should remain accessible.

Users should retain ownership of everything they create.

**ATRAMENT**

*A Project Serein Product.*

**One workspace. Every form of knowledge.**

**Local-first. AI-free. Yours.**
