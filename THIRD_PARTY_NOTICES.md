# Dependency inventory for preview 0.8

Based on the local NuGet metadata and Desktop/packages.lock.json. The lockfile lists exact transitive versions and package hashes.

- HtmlAgilityPack 1.13.1 (MIT), local HTML parsing.
- Docnet.Core 2.6.0 (MIT), with native PDFium binaries. [PDFium license and upstream credits](https://pdfium.googlesource.com/pdfium/+/main/LICENSE). Native third-party notices require separate review before redistribution.
- WeCantSpell.Hunspell 7.0.1, unmodified .NET dictionary engine. The package includes the MPL 1.1 / GPL 2.0 / LGPL 2.1 notice copied to Desktop/Dictionaries/license.txt. [Upstream source at the packaged revision](https://github.com/aarondandy/WeCantSpell.Hunspell/tree/ab5709d95b2d23541984d22baa0ab2d1e783582f).
- dictionary-tr 2.0.0, Turkish Hunspell data, MIT, Harun Reşit Zafer. dictionary-en 4.0.0, US English SCOWL data, MIT and BSD package metadata. Both npm archives were verified against registry SHA-512 integrity. Only the .dic, .aff and license files ship in Dictionaries/tr and Dictionaries/en. No JavaScript runtime dependency.

- Avalonia 12.0.3, desktop backends, Fluent theme and Inter integration (MIT package metadata). Avalonia.BuildServices 11.3.2 (MIT, build tooling). Inter font uses SIL Open Font License 1.1.
- Avalonia.Angle.Windows.Natives 2.1.25547.20250602 uses the bundled LICENSE file.
- Microsoft.Data.Sqlite.Core 10.0.0 (MIT) and SQLitePCLRaw.core 3.0.2 (Apache-2.0). SQLite is public domain. The [SQLite3MC.PCLRaw bundle 2.8.0](https://www.nuget.org/packages/SQLite3MC.PCLRaw.bundle/2.8.0) supplies encryption support through SQLite3 Multiple Ciphers.
- SkiaSharp and native packages 3.119.4-preview.1.1, HarfBuzzSharp and native packages 8.3.1.3, MicroCom.Runtime 0.11.4 and Tmds.DBus.Protocol 0.92.0 (MIT package metadata).

These dependencies support a managed desktop shell and embedded database without requiring a local service. Native rendering adds binary size and per-platform testing. The transitive SkiaSharp package is a prerelease. Before public redistribution review native upstream notices, include full applicable license texts and font attribution, and audit locked versions for advisories. This inventory is not a completed redistribution review.
