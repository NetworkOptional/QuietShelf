# QuietShelf

**Physical Game Preservation Catalog**

QuietShelf is a local-first, open source desktop application built in C# and .NET 10 for cataloging a 100% physical console video game collection and documenting whether each optical disc or cartridge remains playable without mandatory internet access, downloads or publisher servers.

Part of the **Network Optional™** software suite by Dennis Ayotte.

## Background and Planning

QuietShelf grew directly out of the physical media preservation investigations published on **The Captain Dumbass®**:

- [Case File O-011: What's Really on the Disc (PlayStation Collection Tested)](https://thecaptaindumbass.com/rights/whats-really-on-the-disc-my-playstation-collection-tested/)
- [Case File O-013: What's Really on the Cartridge (Switch Collection Tested)](https://thecaptaindumbass.com/rights/whats-really-on-the-cartridge-my-switch-collection-tested/)

Before a single line of code was written, QuietShelf went through over one month (4 to 6 weeks) of requirements planning, threat modeling and relational schema design.

## Key Features

- **100% Physical Media Focus:** Tracks physical optical discs and cartridges across PS4, PS5, Nintendo Switch, Nintendo Switch 2, Xbox One and Xbox Series X|S, organized with alphabetical console-family tabs (**All**, **Nintendo**, **PlayStation**, **Xbox**).
- **Preservation Verification Fields:** Records Offline Playable, Download or Patch Required, Account Required, Online-Only status, Format Integrity (such as Full 64 GB Game Card vs Game-Key Card), Region / Rating, Player Count, Multiplayer Mode, DLC or Voucher Status, Backward Compatibility Notes, Trophy or Achievement Notes, Last Verified Date and personal preservation notes.
- **Normalized Multi-Copy Model:** Separates `GameTitle` from `PhysicalCopy` so a collector can track an opened Play Copy beside a Sealed Copy or alternate print revision under the same title, each with its own condition, CIB completeness checkboxes (Media, Case, Manual, Inserts, Art), purchase store, price paid, play status and tags.
- **Offline by Default (`INetworkConsentGate`):** Fresh installs start with network access turned off. Zero accounts, zero telemetry, zero analytics, zero listening ports and zero developer servers.
- **Consent-Gated Optional Lookups with Review:** Enter a UPC/EAN manually, scan with a USB HID barcode scanner or decode a temporary local barcode image (`ZXing.Net` + `SkiaSharp`, photo never saved). When allowed by the user, **Lookup Online (Review)** queries UPCitemdb, DoesItPlay.org and Wikipedia/Wikidata over HTTPS (automatic redirects disabled) and presents every proposed field and retail box art image in a review dialog before saving. Existing user-entered values default to unchecked so personal notes are never overwritten automatically.
- **Inform-Only Update Checker:** Implements the Network Optional™ inform-only release checker. It notifies the user when a newer version exists on GitHub releases and never downloads or installs binaries automatically.
- **Local Sanitized Cover Art:** Uploaded or approved cover images are decoded, resized and re-encoded locally as clean PNG files via `SkiaSharp` with path-traversal protection and automatic cleanup of unreferenced files.
- **WAL-Safe Backups and Verified Restores:** Exports and restores `.qsbackup` ZIP archives using SQLite's native online backup API, SHA-256 integrity manifests, Zip Slip path-traversal blocking and typed confirmation before destructive restores.
- **CSV, JSON, Excel and Printable PDF:** Supports CSV, JSON and `.xlsx` import and export with OWASP spreadsheet formula-injection sanitization, plus landscape printable PDF preservation reports rendered locally via `SkiaSharp`.
- **Desktop Polish:** Native Windows-style menu bar (`File`, `Edit`, `View`, `Tools`, `Help`), right-click grid context menu, keyboard shortcuts (`Ctrl+N`, `Ctrl+B`, `Ctrl+F`, `Delete`, `F1`, `Alt+F4`), 8 themes (including 5 original collector palettes), 3 selectable text sizes, 3 row densities, dynamic resizable columns persisted in SQLite and offline in-app User Guide and FAQ dialogs.

## Coming in Next Release (v0.2.0 - In Testing)

The following additions are merged on `main` and currently in testing prior to tagging and publishing the `v0.2.0` release:

- **Dedicated USB / Bluetooth HID Barcode Scanner Workflow (`Ctrl+B`):** Auto-focused **File -> Scan Barcode (USB Scanner)...** prompt that validates 8/12/13-digit UPC/EAN check digits on `Enter` and opens **Add Game** pre-filled, plus `Enter`-key handling directly inside the Add/Edit Game Barcode field. *(Physical handheld scanner hardware testing is pending before release.)*
- **Scoped Clear Catalog Actions (`Edit -> Clear Catalog`):** Adds **Clear All Games**, **Clear All Nintendo**, **Clear All PlayStation** and **Clear All Xbox** with live copy counts, disabled-when-empty tooltips, typed confirmations (`DELETE ALL`, `DELETE NINTENDO`, `DELETE PLAYSTATION`, `DELETE XBOX`), orphaned cover/tag cleanup and preserved app settings.

## Screenshots

All screenshots below use the public 36-game retail barcode demo catalog (`samples/demo-catalog-36-barcodes.json`).

### Main Catalog (Arcade Midnight Theme)
![QuietShelf Main Catalog in Arcade Midnight Theme](docs/screenshots/01-main-catalog-arcade-midnight.png)

### Nintendo Tab and Switch 2 Game-Key Card Tracking
![QuietShelf Nintendo Tab with Switch 2 Game-Key Card Preservation Badges](docs/screenshots/02-nintendo-tab-switch2-preservation.png)

### PlayStation Tab (Light Theme)
![QuietShelf PlayStation Tab in Light Theme](docs/screenshots/03-playstation-cartridge-slate-light.png)

### Game Editor, Barcode Validation and Online Lookup
![QuietShelf Add and Edit Game Dialog](docs/screenshots/04-game-editor-dialog.png)

### Offline In-App User Guide
![QuietShelf Offline User Guide](docs/screenshots/05-user-guide-cards.png)

### Built-In Color Themes
QuietShelf ships with 8 persisted themes (`System` plus 7 distinct light, dark and original collector palettes):

| Theme | Preview |
| --- | --- |
| **Light** | ![Light Theme](docs/screenshots/themes/theme-light.png) |
| **Dark** | ![Dark Theme](docs/screenshots/themes/theme-dark.png) |
| **CRT Amber** | ![CRT Amber Theme](docs/screenshots/themes/theme-crt-amber.png) |
| **Arcade Midnight** | ![Arcade Midnight Theme](docs/screenshots/01-main-catalog-arcade-midnight.png) |
| **Cartridge Slate** | ![Cartridge Slate Theme](docs/screenshots/themes/theme-cartridge-slate.png) |
| **Forest Shelf** | ![Forest Shelf Theme](docs/screenshots/themes/theme-forest-shelf.png) |
| **Crimson Collector** | ![Crimson Collector Theme](docs/screenshots/themes/theme-crimson-collector.png) |

## Trying the 36-Game Sample Catalog

QuietShelf includes a public 36-game retail barcode demo catalog (`samples/demo-catalog-36-barcodes.json`) covering 6 verified North American releases across each of the 6 supported platforms (including Switch 2 full 64 GB game cards, Game-Key Card edge cases and PS5 disc-build notes):

1. Launch QuietShelf and select **File -> Import Catalog (CSV / JSON / Excel)...**.
2. Choose `samples/demo-catalog-36-barcodes.json` to load all 36 sample games into your local SQLite database.
3. To pull additional metadata, retail box art, Wikipedia summaries and DoesItPlay.org preservation details for any entry:
   - Double-click a game row (or click **Edit** on the right-hand detail card).
   - Click **Lookup Online (Review)** (if **Network Allowed** is off, approve the consent prompt once).
   - Review the proposed fields, click **Select All** (or check individual fields you want to update) and click **Apply Selected Fields**.
   - Click **Save** to store the updated details and local sanitized PNG cover art.

## Architecture and C# / .NET 10 Stack

QuietShelf is structured as a clean multi-project .NET 10 solution showcasing modern C# desktop engineering:

| Project | Responsibility |
| --- | --- |
| `src/QuietShelf.Core` | Domain entities (`GameTitle`, `PhysicalCopy`, `Tag`, `AppSettings`), enums, service interfaces, UPC/EAN validation and SemVer parsing |
| `src/QuietShelf.Data` | Entity Framework Core `QuietShelfDbContext`, Fluent API `IEntityTypeConfiguration<T>` mappings, SQLite WAL migrations and WAL-safe `SqliteBackupService` |
| `src/QuietShelf.Services` | `NetworkConsentGate`, `CatalogService`, `CoverArtService`, `BarcodeImageDecoder`, `CatalogTransferService`, `CatalogPdfService`, `DoesItPlayLookupProvider`, `WikidataMetadataProvider` and `UpdateCheckerService` |
| `src/QuietShelf.App` | Cross-platform Avalonia UI 12 desktop frontend with `Microsoft.Extensions.DependencyInjection`, `CommunityToolkit.Mvvm` and dynamic resource theming |
| `tests/QuietShelf.Tests` | 55 automated xUnit tests covering relational persistence, backups, consent gate, barcode decoding, CSV/JSON/XLSX/PDF, mocked lookups, UI preference persistence and security/injection hardening |

## Building and Testing from Source

Prerequisites: **.NET 10 SDK** (`net10.0`).

```bash
# Build the full solution (0 warnings, 0 errors)
dotnet build QuietShelf.slnx

# Run all automated xUnit tests
dotnet test QuietShelf.slnx

# Check NuGet dependencies for known vulnerabilities
dotnet list QuietShelf.slnx package --vulnerable --include-transitive

# Launch the desktop application
dotnet run --project src/QuietShelf.App
```

## Packaging

- **Debian / Ubuntu / Pop!_OS (`.deb`):**
  ```bash
  ./packaging/linux/build-deb.sh
  ```
  Outputs `dist/quietshelf_<version>_amd64.deb`.

- **Windows 11 Per-User Installer (`setup.exe` via NSIS):**
  ```powershell
  .\packaging\windows\build-windows-installer.ps1
  ```
  Outputs `dist\QuietShelf-<version>-setup.exe` (per-user install into `%LOCALAPPDATA%\Programs\QuietShelf`, never MSI).

## Documentation

- [Frequently Asked Questions (FAQ)](FAQ.md)
- [Privacy Policy](PRIVACY.md)
- [Changelog](CHANGELOG.md)
- [Third-Party Notices](THIRD_PARTY_NOTICES.md)

## License

Copyright (C) 2026 Dennis Ayotte.

QuietShelf is free software licensed under the **GNU General Public License v3.0 or later** (`GPL-3.0-or-later`). See [LICENSE](LICENSE) for full details.
