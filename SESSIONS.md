# Sessions

A record of development sessions: what was built, what was decided and what is still open.

## 2026-12-30: project kickoff and Phases 1 through 3

### Decisions

| Topic | Decision |
|---|---|
| Name | Keep **QuietShelf** (no competing game or media catalog apps on GitHub or NuGet; fits `QuietKeep`, `QuietLedger` and `QuietHealth`) |
| Primary goal | Practical Network Optional™ physical game preservation app that also serves as a portfolio showcase of modern, idiomatic C# and .NET engineering |
| Runtime and stack | .NET 10 LTS, Avalonia UI, `CommunityToolkit.Mvvm`, EF Core with SQLite, `SkiaSharp` (3.119.4 aligned with Avalonia 12.1.2), `ZXing.Net`, `ClosedXML`, `CsvHelper` and `xUnit` |
| Licensing | Strictly GPL-3.0-or-later with 100% open source dependencies only (MIT, Apache-2.0 or Public Domain). Exclude `ImageSharp` and `QuestPDF` |
| Data layer | Local SQLite via EF Core (`DbContext`, Fluent API, LINQ, Migrations) so data access patterns transfer directly to SQL Server work while staying 100% local |
| Data model | Normalized `GameTitle` (1) to `PhysicalCopy` (many) plus `Tag` join table; 100% physical media only (no digital storefronts) |
| Barcode scope (v1.0) | Manual UPC/EAN entry (also supports USB HID keyboard scanners) plus temporary barcode image upload. Webcam capture deferred to post-v1.0 |
| Collection grid | Sortable, selectable and filterable Avalonia data grid with column chooser and batch edits (does not need Excel UI compatibility) |
| Web lookups | Strictly opt-in behind `INetworkConsentGate` using community/open sources only (DoesItPlay.org and Wikidata CC0), no proprietary commercial APIs and no developer server |
| Update checker | Ship the unified Network Optional™ inform-only update checker in the very first version behind the network consent gate |
| Conventions | Follow all standing Network Optional™ writing rules (no em/en dashes, no Oxford commas, American spelling, Dennis Ayotte as author), UI rules, NSIS `setup.exe` only on Windows + `.deb` on Linux and Forgejo canonical before GitHub mirror |
| Public history note | Public mentions (README, FAQ, website copy or posts) should note that QuietShelf went through over a month (4 to 6 weeks) of requirements planning before code began |
| Repositories | Private Forgejo repo `NetworkOptional/QuietShelf` created by Dennis. Zero GitHub actions until Dennis explicitly creates the GitHub repo or asks |

### Done

- Reviewed `/mnt/data/Devin_Projects/QuietShelf/quietshelf_c_project_proposal.md`
- Checked GitHub and NuGet for name collisions on `QuietShelf` and alternatives (`QuietCase`, `QuietArchive`, `QuietCatalog`, `QuietVault`)
- Created `AGENTS.md`, `DESIGN.md` and `SESSIONS.md` in `/mnt/data/Devin_Projects/QuietShelf`
- Installed `.NET 10` SDK and `dotnet-ef` on laptop, plus `.NET 10` SDK and NSIS on `lab-Win11`
- **Phase 1 (`fe27b75`):** Multi-project .NET 10 solution, EF Core + SQLite migrations, WAL-safe backup/restore with SHA-256 manifest, `NetworkConsentGate`, unified inform-only `UpdateCheckerService` and Avalonia shell
- **Phase 2 (`2af80e9`, `deddf40`, `6a454e3`):** `CatalogService`, `CoverArtService` (`SkiaSharp 3.119.4`), sortable/filterable collection grid with labeled filters, detail card with local cover art upload/removal, multi-copy CRUD editor with duplicate warnings, batch edit dialog, typed-confirmation dialogs and backup/restore pickers
- **Phase 3:**
  - Temporary barcode image decoding (`BarcodeImageDecoder` via `ZXing.Net` + `SkiaSharp`, never saves photo)
  - CSV, JSON and XLSX export and import (`CatalogTransferService` via `CsvHelper`, `System.Text.Json` and `ClosedXML`, with spreadsheet formula-injection protection)
  - Printable multi-page preservation PDF report (`CatalogPdfService` via `SkiaSharp.SKDocument.CreatePdf`)
  - Consent-gated online lookup (`DoesItPlayLookupProvider` + `WikidataMetadataProvider`) with `LookupReviewWindow` review-before-save (existing user values unchecked by default)
  - Offline in-app `UserGuideWindow`
  - Verified on VM and laptop with 0 warnings, 0 errors, 38/38 xUnit tests passing and 0 vulnerable packages

### Open

- Phase 4: Packaging (`.deb` for Debian/Pop!_OS, NSIS `setup.exe` for Windows 11), `README.md` and FAQ with 4 to 6 week planning history note, Forgejo CI workflow, Windows validation on `lab-Win11` and public GitHub mirror only when Dennis explicitly authorizes it
