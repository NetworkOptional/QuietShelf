# Changelog

All notable changes to QuietShelf are documented in this file.

The format follows Semantic Versioning. Versions below 1.0.0 are pre-releases.

## [0.2.0] - Unreleased

Note: Physical USB/Bluetooth HID barcode scanner hardware testing is pending before tagging and releasing `v0.2.0`.

### Added
- Dedicated USB and Bluetooth HID barcode scanner workflow via **File -> Scan Barcode (USB Scanner)...** (`Ctrl+B`), featuring an auto-focused scan prompt that validates 8/12/13-digit UPC/EAN check digits on `Enter` and opens **Add Game** pre-filled with the scanned barcode, plus `Enter`-key handling directly inside the Add/Edit Game Barcode field so handheld scanners validate and check duplicates cleanly without prematurely submitting the form.
- Scoped **Edit -> Clear Catalog** actions (**Clear All Games**, **Clear All Nintendo**, **Clear All PlayStation** and **Clear All Xbox**) with live copy counts, disabled-when-empty states with tooltips, typed confirmation (`DELETE ALL`, `DELETE NINTENDO`, `DELETE PLAYSTATION`, `DELETE XBOX`), orphaned title/tag/cover cleanup and preserved app settings.
- Expanded automated xUnit coverage for all four `ClearCatalogAsync` scopes (including orphaned cover art cleanup, unused tag cleanup and preserved app settings).

## [0.1.0] - 2026-12-30

Initial pre-release of QuietShelf by Dennis Ayotte, following over one month (4 to 6 weeks) of requirements planning and relational schema design.

### Added
- Multi-project .NET 10 LTS solution (`QuietShelf.Core`, `QuietShelf.Data`, `QuietShelf.Services`, `QuietShelf.App` and `QuietShelf.Tests`) with high-level C# XML documentation comments across all layers.
- Relational EF Core + SQLite data model (`GameTitle`, `PhysicalCopy`, `Tag` and `AppSettings`) aligned with Case Files O-011 and O-013.
- WAL-safe SQLite backup and restore service (`.qsbackup`) with SHA-256 manifest verification, Zip Slip path-traversal blocking and schema version guard.
- Single network consent gate (`INetworkConsentGate`) with outbound access disabled by default, HTTPS-only enforcement, disabled automatic redirects and persisted user opt-in.
- Unified Network Optional™ inform-only update checker with atomic `update.json` state storage.
- Cross-platform Avalonia UI 12 desktop frontend with native Windows-style menu bar (`File`, `Edit`, `View`, `Tools`, `Help`), right-click grid context menu, keyboard shortcuts (`Ctrl+N`, `Ctrl+F`, `Delete`, `F1`, `Alt+F4`) and alphabetical console-family tabs (**All**, **Nintendo**, **PlayStation**, **Xbox**) with live counts.
- 8 persisted themes (`System`, `Light`, `Dark`, `CRT Amber`, `Arcade Midnight`, `Cartridge Slate`, `Forest Shelf` and `Crimson Collector`), 3 text sizes (`Small`, `Medium`, `Large`), 3 row densities (`Compact`, `Normal`, `Comfortable`) and dynamic resizable columns persisted in SQLite.
- Styled game detail sub-cards with local cover art upload/sanitization (`SkiaSharp`), preservation status badges, CIB completeness and purchase details.
- Manual CRUD editor supporting multiple physical copies per title, UPC/EAN check-digit validation, duplicate warnings with attach-to-title option, multi-row batch editing, typed confirmation for destructive actions and themed error dialogs.
- Temporary barcode image decoding (`ZXing.Net` + `SkiaSharp`, photo never saved), CSV/JSON/XLSX import and export with OWASP spreadsheet formula-injection sanitization and printable landscape PDF preservation reports.
- Consent-gated online lookup (UPCitemdb, DoesItPlay.org with Xbox Smart Delivery `seriesx`/`xseriesone` matching and Wikipedia/Wikidata) with side-by-side review, Select All/Select None controls and retail box art priority.
- Offline in-app User Guide, FAQ and About QuietShelf dialogs (with Case File O-011 and O-013 links), `README.md`, `FAQ.md`, 36-game retail barcode demo catalog (`samples/demo-catalog-36-barcodes.json`) and public screenshots.
- Debian `.deb` packaging script (`packaging/linux/build-deb.sh`), Windows per-user NSIS `setup.exe` packaging (`packaging/windows/quietshelf.nsi`) and Forgejo CI workflow (`.forgejo/workflows/ci.yml`).
- 55 automated xUnit tests covering relational persistence, backups, security and injection hardening, mocked online lookups, UI preference persistence and demo catalog import.
