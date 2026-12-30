# QuietShelf Design Blueprint

Author: Dennis Ayotte <dennis@networkoptional.com>
License: GPL-3.0-or-later
Status: Local design blueprint (pre-repository)

## 1. Purpose and Goals

QuietShelf is a local first, open source C# desktop application for cataloging physical video game collections and verifying what is playable directly from the disc or cartridge without internet access, mandatory downloads or publisher servers.

The project serves two equal goals:

1. Deliver a practical Network Optional™ desktop app grounded in the physical media preservation audits published on The Captain Dumbass® (Case Files O-011 and O-013).
2. Showcase modern, cross-platform C# and .NET 10 engineering across UI, relational data modeling, dependency injection, testing and packaging without proprietary dependencies.

## 2. Scope

### Operating Systems (Single Cross-Platform Codebase)
- Windows 11+ (primary target, packaged as per-user NSIS `setup.exe` only, no MSI)
- Debian based Linux (secondary target, packaged as `.deb`)

### Supported Game Platforms (v1.0)
- PlayStation 4 and PlayStation 5
- Nintendo Switch and Nintendo Switch 2
- Xbox One and Xbox Series X|S

### Explicitly Out of Scope (v1.0)
- Pre-PS4, pre-Switch and pre-Xbox One retro platforms
- Digital storefront libraries (Steam, Epic, PSN digital, eShop digital, Xbox digital)
- Cloud sync, user accounts, telemetry or SaaS hosting
- macOS and mobile builds
- Live webcam barcode capture (deferred to post-v1.0; v1.0 supports manual UPC/EAN entry, USB HID keyboard style scanners and temporary barcode image upload)

## 3. Technology Stack (100% Open Source, 100% C#)

Every dependency is MIT, Apache-2.0 or Public Domain and compatible with GPL-3.0-or-later. Zero proprietary software or commercial APIs are used.

| Layer | Technology | License | Why |
|---|---|---|---|
| Runtime | .NET 10 LTS (C#) | MIT | Current LTS supported through 2028 |
| UI Framework | Avalonia UI | MIT | True single codebase desktop UI for Windows 11 and Debian Linux |
| MVVM Toolkit | CommunityToolkit.Mvvm | MIT | Source generated observable properties and relay commands |
| Data Access | Entity Framework Core + Microsoft.Data.Sqlite | MIT | Idiomatic enterprise .NET ORM (`DbContext`, Fluent API, LINQ, Migrations) that transfers directly to SQL Server while staying 100% local on SQLite |
| Database | SQLite (WAL mode, plain) | Public Domain | Self contained local database with native `BackupDatabase` API |
| Imaging and Printing | SkiaSharp | MIT | Cover art validation/resizing, barcode image preprocessing and cross-platform PDF generation for printing (already used by Avalonia) |
| Barcode Decoding | ZXing.Net | Apache-2.0 | Pure .NET UPC/EAN decoding from temporary uploaded images |
| Spreadsheet Export/Import | ClosedXML + CsvHelper | MIT / Apache-2.0 | Pure C# `.xlsx` and `.csv` read/write with zero native dependencies |
| DI and Logging | Microsoft.Extensions.DependencyInjection / Logging | MIT | Standard .NET composition root and local only structured logs |
| Testing | xUnit | Apache-2.0 | Unit and in-memory SQLite integration test suite |

Note on avoided libraries: `ImageSharp` (Six Labors Split License) and `QuestPDF` (Community License revenue cap) are explicitly excluded to keep pure GPL-3.0-or-later compliance.

## 4. Solution Architecture

```text
QuietShelf.sln
├── Directory.Build.props
├── .editorconfig
├── src/
│   ├── QuietShelf.Core/        Domain entities, enums, records, validation, interfaces
│   ├── QuietShelf.Data/        EF Core DbContext, entity configs, migrations, SQLite backup/restore
│   ├── QuietShelf.Services/    Consent gate, HTTP providers, barcode, CSV/XLSX, PDF print, update checker
│   └── QuietShelf.App/         Avalonia views, MVVM view models, themes, User Guide, resources
└── tests/
    └── QuietShelf.Tests/       xUnit unit tests and SQLite integration tests
```

Key architectural boundaries:
- `QuietShelf.Core` has zero dependencies on EF Core, Avalonia or HTTP libraries.
- `QuietShelf.Services` owns the single `INetworkConsentGate` implementation. No `HttpClient` can be invoked without passing through the gate.
- `QuietShelf.App` talks only to service interfaces via constructor injection.

## 5. Relational Data Model

Normalized 1-to-many schema separating the physical release (`GameTitle`) from each physical copy owned (`PhysicalCopy`), plus a many-to-many `Tag` join table. This avoids duplicating descriptions, cover art and preservation data when owning multiple copies (such as a Play Copy and a Sealed Copy of the same title) while cleanly demonstrating relational modeling in EF Core.

### Status Enum (`PreservationStatus`)
Matches the 4 state legend across Case Files O-011 and O-013:
- `Yes` (supported or required, depending on field)
- `No` (not supported or not required)
- `Partial` (partial support, optional patch recommended or bundled split)
- `Unknown` (unverified or not yet released)

### `GameTitle` (Physical Release)
- `Id` (int PK)
- `Title` (string, required, indexed)
- `Platform` (enum: `PS4`, `PS5`, `Switch`, `Switch2`, `XboxOne`, `XboxSeriesXS`, indexed)
- `Edition` (string: Standard, Collector's, Steelbook, Limited Run, Fangamer, etc.)
- `RegionRating` (string: ESRB, PEGI, CERO, Asia-English, etc.)
- `Barcode` (string?, indexed, non-unique to allow intentional duplicates with warning)
- `ReleaseDate` (DateOnly?)
- `Description` (string?)
- `CoverArtFileName` (string?, stored in local app data cover art directory)
- `PlayerCount` (string?)
- `SinglePlayer` (`PreservationStatus`)
- `MultiplayerMode` (enum: `None`, `Local`, `Online`, `LocalAndOnline`, `Unknown`)
- `OnlineOnly` (`PreservationStatus`)
- Preservation parity fields:
  - `OfflinePlayable` (`PreservationStatus`: full campaign or single-player offline)
  - `DownloadOrPatchRequired` (`PreservationStatus`: mandatory vs. optional patch/download)
  - `AccountRequired` (`PreservationStatus`: PSN, Nintendo Account or Xbox Account check)
  - `FormatIntegrity` (string?: Disc Build / Multi-Disc Count, Full Game Card vs. Game-Key Card, Smart Delivery Check)
  - `DlcVoucherStatus` (string?: complete on disc/cart, download-only DLC or voucher notes)
  - `TrophyAchievementNotes` (string?: offline earnable notes)
  - `BackwardCompatibilityNotes` (string?: PS4 on PS5 BC, Switch 1/2 dual-version cart notes)
  - `PreservationNotes` (string?: free-text test and caveat notes)
- Verification provenance:
  - `DataSource` (enum: `Manual`, `WebLookup`, `Imported`, `Mixed`)
  - `DoesItPlayChecked` (bool)
  - `LastVerifiedDate` (DateOnly?)
- `CreatedUtc` / `UpdatedUtc`

### `PhysicalCopy` (Owned, Pre-Ordered or Wishlist Copy)
- `Id` (int PK)
- `GameTitleId` (int FK -> `GameTitle.Id`, cascade delete with typed confirmation in UI)
- `OwnershipStatus` (enum: `Owned`, `PreOrdered`, `Wishlist`)
- `CopyPurpose` (string: Play Copy, Sealed Copy, Display Copy, Spare, etc.)
- `MediaRevision` (string?: `v1.00`, `v1.61 reprint`, `v1.000.000`, `rev-000`)
- Completeness (CIB) checkboxes:
  - `HasMedia` (bool: disc or cartridge)
  - `HasCase` (bool)
  - `HasCoverArt` (bool)
  - `HasManual` (bool)
  - `HasInserts` (bool: maps, art books, slipcovers)
- `Condition` (enum: `Sealed`, `Mint`, `Good`, `Fair`, `Loose`)
- `PurchaseDate` (DateOnly?)
- `PurchaseStore` (string?)
- `PricePaidCents` (int?, stored as whole cents, never floating point)
- `PurchaseNotes` (string?)
- `PlayStatus` (enum: `Unplayed`, `Playing`, `Beaten`, `Completed`, `Shelved`)
- `CopyNotes` (string?)
- `CreatedUtc` / `UpdatedUtc`

### `Tag` and `GameCopyTag`
- `Tag`: `Id` (int PK), `Name` (string, unique case insensitive: `Horror`, `Co-op Night`, `Loaned`, etc.)
- Many-to-many link to `PhysicalCopy` so tags can apply per copy (for example `Loaned` on a Play Copy while a Sealed Copy stays untouched).

### `AppSettings` and `UpdateCheckState`
- Stored in local config/SQLite table: theme, row density, visible columns, global network toggle (default OFF), per-source toggles, per-request prompt toggle, duplicate barcode warning toggle and unified update checker state (last check timestamp, cached latest tag, stored verdict at check time).

## 6. User Interface and Interactions

- **Main Collection Grid:** Dense, responsive Avalonia data grid showing one row per `PhysicalCopy` joined with its `GameTitle` (with optional grouping by title). Supports multi-column sorting, filter controls (platform, offline status, download required, account required, ownership status, play status, tags and instant text search), customizable column visibility, adjustable row density and multi-row selection for batch edits.
- **Detail Card View:** Clicking any row opens a dedicated detail panel showing local cover art, description, platform and player flags, barcode, preservation test badges (`Yes`, `No`, `Partial`, `Unknown`), CIB checkboxes, media revision, purchase info, play status, tags and notes. Every field is 100% user editable.
- **Top Toolbar:** Prominent global **Allow Network Lookups** toggle (default OFF), **Add Game / Barcode** button, instant search box, **Import / Export / Print** menu and **User Guide** button.
- **Duplicate Warning:** Entering or decoding a barcode/title that already exists warns the user and offers either "Add as another copy of this title" (linking a new `PhysicalCopy` to the existing `GameTitle`) or "Create separate entry".
- **Cover Art Upload:** File picker or drag and drop local image upload, validated and sanitized via `SkiaSharp` into the app's local cover art directory.
- **Printing:** Generates a formatted PDF via `SkiaSharp` for either the current filtered collection list (respecting visible columns) or an expanded game detail card, then opens the OS print/PDF viewer.
- **Backup and Restore:** One-click local `.zip` bundle containing a WAL safe SQLite snapshot (via `SqliteConnection.BackupDatabase`) plus the cover art folder and a manifest with SHA-256 checksums. Automatic backup runs before migrations and bulk imports.

## 7. Network Optional™ Consent Gate, Open Lookups and Update Checker

- **Consent Gate (`INetworkConsentGate`):** All outbound HTTP calls pass through one service. When the global toggle is OFF, zero outbound requests are made (verified by unit tests and packet/proxy testing). Optional per-request confirmation dialog shows the exact target host and query before sending.
- **Opt-In Open Data Providers:**
  - `IPreservationLookupProvider`: Community preservation lookup (DoesItPlay.org) by title and platform, isolated behind an interface with clear error handling and graceful fallback.
  - `IGameMetadataProvider`: Open community sources (such as Wikidata CC0) only, no proprietary commercial APIs.
  - **Review Before Save:** Web results populate a side by side preview; user edited fields are never overwritten automatically.
- **Unified Update Checker (Shipped in v0.1.0):**
  - Ported faithfully from the Network Optional™ family contract: inform only (never downloads), behind the network consent gate, newest first GitHub releases listing decides newer, verdict stored at check time, suppressed when `latest == running`, `-dev` builds never notify, off page versions disambiguated by semver within the line, async manual check.

## 8. Phased Roadmap

1. **Phase 1: Foundation**
   - Create Forgejo repo (`NetworkOptional/QuietShelf`), `.NET 10` solution structure, `Directory.Build.props`, `.editorconfig`, `LICENSE` (GPL-3.0-or-later), `THIRD_PARTY_NOTICES.md`, `PRIVACY.md`, `CHANGELOG.md` and SVG logo.
   - Implement `QuietShelf.Core` entities/enums, `QuietShelf.Data` EF Core `DbContext` + initial migration + WAL safe backup service, `INetworkConsentGate` and unified update checker with full xUnit coverage.
2. **Phase 2: Core Offline App**
   - Build Avalonia shell with light/dark themes, top toolbar, dense sortable/filterable DataGrid, column chooser, batch edit dialog, clickable detail card, full manual CRUD, copy management, local cover art upload and one-click backup/restore.
3. **Phase 3: Barcode, Import/Export, Print and Opt-In Lookups**
   - Add manual UPC/EAN + temp barcode image decoding (`ZXing.Net` + `SkiaSharp`) with duplicate warnings.
   - Add CSV/XLSX export, spreadsheet import with downloadable template and SkiaSharp PDF printing.
   - Add consent gated DoesItPlay and open metadata lookup providers with review before save merge UI.
4. **Phase 4: Documentation, Verification and Release**
   - Complete in-app User Guide and matching repository Markdown guide.
   - Run packet/proxy verification confirming zero outbound calls when offline, `dotnet list package --vulnerable` audit and cross-platform testing on Windows 11 (`lab-Win11`) and Debian Linux.
   - Build NSIS `setup.exe` and Debian `.deb`, generate `quietshelf_X.Y.Z_SHA256SUMS.txt` and ship the initial release.
