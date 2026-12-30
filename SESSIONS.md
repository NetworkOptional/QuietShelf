# Sessions

A record of development sessions: what was built, what was decided and what is still open.

## 2026-12-30: project kickoff and design blueprint

### Decisions

| Topic | Decision |
|---|---|
| Name | Keep **QuietShelf** (no competing game or media catalog apps on GitHub or NuGet; fits `QuietKeep`, `QuietLedger` and `QuietHealth`) |
| Primary goal | Practical Network Optional™ physical game preservation app that also serves as a portfolio showcase of modern, idiomatic C# and .NET engineering |
| Runtime and stack | .NET 10 LTS, Avalonia UI, `CommunityToolkit.Mvvm`, EF Core with SQLite, `SkiaSharp`, `ZXing.Net`, `ClosedXML`, `CsvHelper` and `xUnit` |
| Licensing | Strictly GPL-3.0-or-later with 100% open source dependencies only (MIT, Apache-2.0 or Public Domain). Exclude `ImageSharp` and `QuestPDF` |
| Data layer | Local SQLite via EF Core (`DbContext`, Fluent API, LINQ, Migrations) so data access patterns transfer directly to SQL Server work while staying 100% local |
| Data model | Normalized `GameTitle` (1) to `PhysicalCopy` (many) plus `Tag` join table; 100% physical media only (no digital storefronts) |
| Barcode scope (v1.0) | Manual UPC/EAN entry (also supports USB HID keyboard scanners) plus temporary barcode image upload. Webcam capture deferred to post-v1.0 |
| Collection grid | Sortable, selectable and filterable Avalonia data grid with column chooser and batch edits (does not need Excel UI compatibility) |
| Web lookups | Strictly opt-in behind `INetworkConsentGate` using community/open sources only (DoesItPlay and open metadata), no proprietary commercial APIs and no developer server |
| Update checker | Ship the unified Network Optional™ inform-only update checker in the very first version behind the network consent gate |
| Conventions | Follow all standing Network Optional™ writing rules (no em/en dashes, no Oxford commas, American spelling, Dennis Ayotte as author), UI rules, NSIS `setup.exe` only on Windows + `.deb` on Linux and Forgejo canonical before GitHub mirror |
| Public history note | Public mentions (README, FAQ, website copy or posts) should note that QuietShelf went through over a month (4 to 6 weeks) of requirements planning before code began |
| Repositories | Private Forgejo repo `NetworkOptional/QuietShelf` created by Dennis. Zero GitHub actions until Dennis explicitly creates the GitHub repo or asks |

### Done

- Reviewed `/mnt/data/Devin_Projects/QuietShelf/quietshelf_c_project_proposal.md`
- Checked GitHub and NuGet for name collisions on `QuietShelf` and alternatives (`QuietCase`, `QuietArchive`, `QuietCatalog`, `QuietVault`)
- Created local `AGENTS.md`, `DESIGN.md` and `SESSIONS.md` in `/mnt/data/Devin_Projects/QuietShelf` (no git repository initialized yet)
- Dennis reviewed and approved the design docs and created the private Forgejo repo `NetworkOptional/QuietShelf`
- Completed Phase 1 foundation (verified on VM with `.NET 10.0.405` SDK and synced to `/mnt/data/Devin_Projects/QuietShelf`, still no git init):
  - Created `QuietShelf.slnx`, `Directory.Build.props` (`.NET 10`, nullable, strict analyzers, warnings as errors), `.editorconfig`, `.gitignore`, `LICENSE` (GPL-3.0-or-later), `PRIVACY.md`, `THIRD_PARTY_NOTICES.md`, `CHANGELOG.md` and `assets/quietshelf.svg`
  - Built `QuietShelf.Core` (entities, enums, `SemVersion`, `BarcodeValidator`, update models and service interfaces)
  - Built `QuietShelf.Data` (EF Core `QuietShelfDbContext`, Fluent API configurations, `InitialCreate` migration, WAL mode + `DatabaseSchemaTooNewException` guard and `SqliteBackupService` with `BackupDatabase` + SHA-256 manifest)
  - Built `QuietShelf.Services` (`NetworkConsentGate` default OFF + HTTPS only + no redirects, `UpdateCheckerService` matching the unified Network Optional™ contract)
  - Built `QuietShelf.App` (Avalonia 12.1.2 desktop shell with DI, `CommunityToolkit.Mvvm`, offline toggle, disabled-button tooltip and footer links)
  - Built `QuietShelf.Tests` (25/25 xUnit tests passing, 0 warnings, 0 vulnerable packages)

### Open

- Confirm when to initialize git, make the initial commit and push to Forgejo `NetworkOptional/QuietShelf`
- Install `.NET 10` SDK on the laptop (if building locally there) and start Phase 2 (collection grid, clickable detail card, manual CRUD, local cover art upload and backup/restore UI)
