# Changelog

All notable changes to QuietShelf are documented in this file.

The format follows Semantic Versioning. Versions below 1.0.0 are pre-releases.

## [Unreleased]

### Added
- Multi-project .NET 10 LTS solution (`QuietShelf.Core`, `QuietShelf.Data`, `QuietShelf.Services`, `QuietShelf.App` and `QuietShelf.Tests`).
- Relational EF Core + SQLite data model (`GameTitle`, `PhysicalCopy`, `Tag` and `AppSettings`) aligned with Case Files O-011 and O-013.
- WAL safe SQLite backup and restore service with SHA-256 manifest verification and schema version guard.
- Single network consent gate (`INetworkConsentGate`) with outbound access disabled by default.
- Unified Network Optional™ inform-only update checker with atomic `update.json` state storage.
- Avalonia UI desktop shell with light/dark theme support and MVVM dependency injection.
- Full Phase 2 physical collection grid with search, multi-filter bar, sortable columns, column chooser, row density and light/dark theme selector.
- Clickable game detail card with local cover art upload/sanitization (`SkiaSharp`), preservation status badges, CIB completeness and purchase details.
- Manual CRUD editor supporting multiple physical copies per title, UPC/EAN validation, duplicate warnings with attach-to-title option, multi-row batch editing, typed confirmation for destructive actions and backup/restore UI.
- Phase 3 temporary barcode image decoding (`ZXing.Net` + `SkiaSharp`), CSV/JSON/XLSX export and import with spreadsheet formula sanitization, printable preservation PDF reports, consent-gated online lookup (DoesItPlay.org and Wikidata CC0) with review-before-save and offline User Guide.
