# AGENTS.md

Guidance for anyone working on QuietShelf, whether a person or a coding assistant. Read this before changing code.

## Project

QuietShelf is a standalone, local first physical video game catalog and preservation desktop app for Windows 11 and Debian based Linux. It runs entirely on the local machine with no external server. It catalogs 100% physical media (discs and cartridges) and tracks offline playability, mandatory downloads, account requirements and collector metadata aligned with Case Files O-011 and O-013 on The Captain Dumbass®.

- Author and maintainer: Dennis Ayotte <dennis@networkoptional.com>
- License: GPL-3.0-or-later
- Package name: `quietshelf`, app ID `com.networkoptional.quietshelf`
- Stack: C# on .NET 10 LTS, Avalonia UI (MVVM with CommunityToolkit.Mvvm), Entity Framework Core with SQLite

## Ground rules

- Everything in the stack must be open source and GPL-3.0-or-later compatible. Never add proprietary libraries or commercial APIs.
- Build as much of the app as possible in pure, idiomatic C# and .NET. No JavaScript, no embedded webview and no external runtime sidecars.
- Open no listening port. All network access is disabled by default and gated behind a single explicit consent interface (`INetworkConsentGate`).
- Ask before every outbound or destructive action. Never assume the user agrees.
- Never auto-overwrite user edited fields during an opt-in web lookup. Always show a review before save screen.
- Personal collection files, real purchase receipts and private spreadsheets never go in a repository. Tests and samples use invented data only.
- No spaces in filenames anywhere in the repository.
- Validate and sanitize uploaded image files (cover art and temporary barcode images). Delete temporary barcode images immediately after decoding. Never execute or trust external file paths.

## UI rules

- A button with nothing to do is disabled, grayed out and has a tooltip that says why.
- State is color coded: green for verified or yes, amber for caveats or action needed, red for failures or no, neutral gray for unknown.
- Destructive actions need typed confirmation.
- Long running work shows an amber status banner with a spinner.
- Every change must look right in both light and dark themes.
- Include in-app links to the GitHub repository and the Network Optional™ project homepage (`networkoptional.com`).

## Writing rules

These apply to docs, UI text, commit messages, changelog entries and package metadata.

- No em dashes or en dashes. Use commas, colons or separate sentences.
- No Oxford commas: write "A, B and C".
- American spelling: color, labeled, gray.
- Plain words and short sentences. User facing text says what will happen and why.
- Dennis Ayotte is the author of all docs, commits and metadata. Commits name no assistant or tool.
- Use `Network Optional™` (exact two word spaced mark with ™) and `The Captain Dumbass®` where referenced in public copy.
- When mentioning QuietShelf publicly (README, FAQ, website copy or posts), note that the project went through over a month (4 to 6 weeks) of requirements planning and proposal work before code began.

## Solution layout

| Project | Purpose |
|---|---|
| `QuietShelf.Core` | Domain entities (`GameTitle`, `PhysicalCopy`, `Tag`), enums, records, validation and service interfaces |
| `QuietShelf.Data` | EF Core `DbContext`, Fluent API `IEntityTypeConfiguration<T>` mappings, migrations and WAL safe SQLite backup/restore |
| `QuietShelf.Services` | Consent gated `HttpClient`, opt-in preservation/metadata lookup providers, barcode image decoding, CSV/XLSX import and export, SkiaSharp PDF printing and unified update checker |
| `QuietShelf.App` | Avalonia UI desktop application, MVVM view models (`CommunityToolkit.Mvvm`), themes, dialogs and in-app User Guide |
| `QuietShelf.Tests` | xUnit unit and in-memory SQLite integration tests |

## Unified update checker

QuietShelf ships with the Network Optional™ inform-only update checker from its first release:

- Inform only: never downloads or installs an update automatically.
- Behind the explicit network consent gate (default OFF).
- Queries the newest first GitHub releases listing for `NetworkOptional/QuietShelf`.
- Positions in the newest first release listing decide whether a release is newer. Store the verdict at check time and never re-derive it from cache.
- Suppress the cached verdict when `latest == running` version.
- `-dev` builds never notify.
- Off page versions are disambiguated by semantic versioning within the line.
- Manual "Check for Updates" runs asynchronously so the UI never freezes.

## Database

SQLite in WAL mode via Entity Framework Core (`Microsoft.EntityFrameworkCore.Sqlite`).

- Never edit a migration that has shipped. Always add a new migration.
- Trigger an automatic local backup before applying schema migrations or running a bulk spreadsheet import.
- Back up the database using SQLite's native backup API (`SqliteConnection.BackupDatabase`), never by copying raw WAL files.
- Refuse to open a database whose schema is newer than the running app understands.

## C# engineering standards

- Target `.NET 10` LTS with `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
- Use `async`/`await` with `CancellationToken` propagation throughout I/O and network paths.
- Keep `Directory.Build.props` and `.editorconfig` at the solution root.
- Run `dotnet list package --vulnerable` as part of CI and security checks. Fix every finding in code where a fix exists.

## A test must be able to fail

Reintroduce the bug and watch the test fail before trusting it. Catch the specific error a refusal should raise, never any error.

## Releases

Semantic versioning. Versions below `1.0.0` are pre-releases and carry the pre-release note in the app, README, release notes and website card. `1.0.0` is the first stable release.

- Canonical source lives on Forgejo (`NetworkOptional/QuietShelf`). GitHub (`NetworkOptional/QuietShelf`) is synced as a public mirror via `scripts/publish-public.sh` with allowlist verification.
- Every release gets a version bump and an annotated `vX.Y.Z` tag pushed and confirmed on the remote.
- Windows installer is per-user NSIS `setup.exe` only (never MSI).
- Linux package is a Debian `.deb` (`quietshelf_X.Y.Z_amd64.deb`).
- Release checksum file uses the versioned product name `quietshelf_X.Y.Z_SHA256SUMS.txt` (never bare `SHA256SUMS`).
- Recapture screenshots only when a build changes the visible UI. Public screenshots use invented sample data only.
