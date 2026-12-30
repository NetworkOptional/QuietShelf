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
