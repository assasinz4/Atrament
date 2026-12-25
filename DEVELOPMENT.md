# Development

Use .NET 10 SDK from the Atrament directory. In PowerShell run each step separately.

```powershell
dotnet restore Atrament.slnx --locked-mode -m:1
dotnet build Atrament.slnx -c Release --no-restore -m:1
.\Checks\bin\Release\net10.0\Checks.exe
.\Checks\OfflinePolicy.ps1
.\UiChecks\bin\Release\net10.0\UiChecks.exe
.\UiChecks\bin\Release\net10.0\UiChecks.exe --links
.\UiChecks\bin\Release\net10.0\UiChecks.exe --polish
.\UiChecks\bin\Release\net10.0\UiChecks.exe --interfaces
dotnet publish Cli -c Release --no-restore --no-build -p:PublishDir=../out/Atrament-0.9.8/ -m:1
dotnet publish Desktop -c Release --no-restore --no-build -p:PublishDir=../out/Atrament-0.9.8/ -m:1
.\out\Atrament-0.9.8\Atrament.exe
```

The relative PublishDir avoids a publish failure on this host with an apostrophe in its absolute path. When all packages are cached offline, add `--source "$env:USERPROFILE\.nuget\packages" -p:NuGetAudit=false` to restore. Preview 0.9 uses cached packages after restoring the HTML and PDF dependencies. Run an online advisory review before distribution.

Checks uses unique temporary SQLite files and a child process that exits inside a write transaction. Launch its executable directly so the child runs the same program. UiChecks opens editor windows and dialogs using an isolated temporary preferences directory. Run on an interactive Windows desktop. --polish covers workspace copies, recovery, tab dragging, folding, formatting, table edits, the palette, full boards and Atlas filters. --interfaces exercises six layouts in three appearance modes and can capture previews when ATRAMENT_INTERFACE_PREVIEWS points to a directory. --encryption exercises password prompts and locking. --links exercises note completion, anchors and the interactive graph. --markdown tests the native document flow, legacy conversion and the source toggle. --nine tests 0.9 commands and selections. --eight tests home, pointer moves, real folder import and signed update fixtures. --release isolates the 0.7 window and PDF tests. --flow runs spelling and paragraph tests. Optional --preview saves images to an existing .local directory. Both executables return a nonzero exit code on failure. See UPDATES.md for the signed channel format. OfflinePolicy permits one narrowly scoped update client and checks direct package references, known network and model APIs and model file extensions. Review any new dependency against specification II section 31.

Before release, test native dialogs, multiple display scales, system theme transitions, read-only disks and large workspaces manually. Retain the lockfiles. Add migration fixtures and tests whenever changing the schema.

## Interface designs

The workspace chrome composes the same editor, tab strip, navigation, inspector and commands in every design. The user's interface and per-interface appearance settings live in application preferences. Workspaces use the existing schema and session files.

Design references are [Windows Fluent](https://learn.microsoft.com/en-us/windows/apps/design/), [macOS Human Interface Guidelines](https://developer.apple.com/design/human-interface-guidelines/designing-for-macos), [GNOME Header Bars](https://developer.gnome.org/hig/patterns/containers/header-bars.html), [KDE Human Interface Guidelines](https://develop.kde.org/hig/) and the [Linux Mint Cinnamon guide](https://www.linuxmint.com/documentation/user-guide/Cinnamon/english_18.0.pdf).

## Note links

`Workspace.NoteIndex` builds an in-memory index within the active world. `TextLink` retains the page and optional block IDs independently of the display label. The rich editor accepts explicit bracket syntax and the paste path resolves only unambiguous existing destinations. `NoteMap` projects these links onto pages or sections and can include explicit references from the existing world index. Local graph depth counts page hops before category nodes are added. Outline and category edges are never persisted as relationships.

## Adding a block

Register a permanent lowercase key in Core/Models.cs BlockTypes.All and define payload validation. Add both translations in Desktop/Words.cs, a path in Visuals.Icons and rendering in Editor.BlockRow. The toolbar derives entries from the registry. Use Changed to update immutable page snapshots. Bind handlers to the current editor generation. Add round-trip, duplication and invalid-data checks. Types with richer payloads need a versioned migration and a type-specific serializer. Do not reinterpret an existing key. This registry is compiled into the application.
