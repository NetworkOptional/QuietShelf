# QuietShelf Proposal

> **Working Title Note:** *QuietShelf* is the current working name following the `Quiet*` app pattern under Network Optional™. Final naming remains open for discussion prior to public repository creation.

## Overview

**QuietShelf** is a local-first, open-source C# desktop application for cataloging physical video game collections and verifying what is actually playable on the disc or cartridge without mandatory internet access, day-one patches or publisher servers. Grounded in the physical-media audits published on *The Captain Dumbass®* (Case Files O-011 and O-013) and the **Network Optional™** software philosophy, it gives collectors and digital-rights advocates an honest, offline-by-default database they fully control. At the same time, it serves as a portfolio project demonstrating modern, cross-platform C# and .NET engineering.

## Platform / Scope

* **Operating Systems (Single Cross-Platform Codebase):**

  * **Windows 11+** (primary target)

  * **Debian-based Linux** (secondary target, built from the same codebase to avoid separate ports and keep both versions as identical as possible)

* **Supported Game Platforms (v1.0):**

  * **PlayStation 4 & newer** (PS4, PS5)

  * **Nintendo Switch & newer** (Switch, Switch 2)

  * **Xbox One & newer** (Xbox One, Xbox Series X|S equivalents)

* **Explicitly Out of Scope (v1.0):**

  * Pre-PS4 / pre-Switch / pre-Xbox One retro platforms

  * Digital-only storefront libraries (Steam, Epic, etc.)

  * Cloud sync, user accounts, telemetry or SaaS hosting

  * macOS and mobile builds (iOS/Android)

## Key Features

1. **Excel-Style Collection Grid & Dashboard:** View the entire collection in a dense, responsive, sortable and filterable data grid mirroring Microsoft Excel. Support multi-column sorting, per-column dropdown filters, instant text search, row selection, customizable column visibility and batch editing across multiple selected rows (such as marking several games as verified or assigning a tag at once).

2. **Clickable Game Detail Card / Page:** Clicking any entry opens a dedicated in-app detail view showing full cover art, description, platform, player count, online-only / single-player / multiplayer flags, barcode/UPC, completeness/condition checks, purchase info and all physical preservation test results and notes.

3. **Full Physical-Media Preservation Tracking (Cross-Platform Parity):** Track the exact criteria from your PlayStation and Switch case files across all three console ecosystems, including offline playability, mandatory downloads/patches, account login requirements, Switch 2 Game-Key Card flags, disc/cart revisions, pre-order status, multi-copy tracking (e.g., play copy vs. sealed copy) and DLC/voucher status.

4. **Flexible Barcode Input, Duplicate Warnings & Opt-In Web DB Lookup:** Look up titles by barcode using manual UPC/EAN entry (primary), laptop webcam scanning or uploading a temporary barcode image (with USB HID barcode scanner support included if straightforward or queued as a future enhancement). Warn users when a barcode or title already exists while still allowing intentional duplicates (like keeping one play copy and one sealed copy). Queries public databases such as [doesitplay.org](https://www.doesitplay.org) and public game metadata sources for cover art, descriptions, player counts and preservation status, showing a review-before-save screen before writing anything.

5. **100% User-Editable Records & Local Cover Art Upload:** Every field in the local database can be manually added, edited or overridden to fix inaccurate web data. Users can upload or replace cover art from local image files at any time.

6. **Network Optional™ Privacy Controls, Backups & Offline Documentation:** Zero telemetry, zero accounts and zero background calls. All network features require explicit user permission and are governed by a prominent global on/off toggle. Includes one-click local backup and restore (bundling the SQLite database and cover images together), a built-in **User Guide** inside the app and a matching Markdown guide in the GitHub repository.

## Data Model (Aligned with O-011 & O-013)

Status indicators follow the 4-state legend used across your published case files:

* `Yes` (supported / required, depending on column)

* `No` (not supported / not required)

* `Partial / Caveat` (partial support, optional patch recommended or bundled split)

* `Unknown` (unverified or not yet released)

### Core Catalog & Identification Fields

* Internal ID

* Title

* Platform (PS4, PS5, Switch, Switch 2, Xbox One, Xbox Series X|S)

* Release Date

* Edition (Standard, Collector's, Steelbook, Limited Run, Fangamer, PlayStation Hits, etc.)

* Region / Rating Code (ESRB, PEGI, CERO, Asia-English, etc.)

* Barcode (UPC / EAN)

* Description

* Local Cover Art Path (user-uploadable)

* Player Count

* Single-Player (Yes / No)

* Multiplayer / Co-Op (Yes / No / Local / Online)

* Online-Only Flag (Yes / No)

### Physical Preservation & Platform-Parity Fields

| Concept | PlayStation (O-011) | Nintendo Switch (O-013) | Xbox (Equivalent) | 
| ----- | ----- | ----- | ----- | 
| **Offline Playable** | Offline (full campaign) | Offline (full single-player) | Offline (full single-player) | 
| **Download / Patch** | Patch Needed (mandatory vs. optional) | Download Required | Mandatory Download / Patch Needed | 
| **Account Requirement** | PSN Needed (single-player) | Nintendo Acct Needed | Xbox Account / Online Check Needed | 
| **Format Integrity** | Disc Build / Multi-Disc Count | Full Game Card vs. Game-Key Card | Disc Build / Smart Delivery Check | 
| **Notes** | Free-text test & caveat notes | Free-text test & caveat notes | Free-text test & caveat notes | 

### Collector, Condition & Extra Preservation Fields

* **Ownership & Pre-Order Status:** Owned, Pre-ordered (not yet released / unverified) or Wishlist / Hunting

* **Copy Tracking:** Copy Count & Purpose (e.g., *Play Copy* vs. *Sealed Copy*, supporting dual-copy collections like your 12 Zelda titles)

* **Completeness & Condition (CIB):** Checkboxes for disc or cartridge, case, cover art, manual and inserts (maps, art books, slipcovers), plus overall condition (Sealed, Mint, Good, Fair or Loose)

* **Purchase & Value Info:** Date purchased, store or seller, price paid and optional notes for warranty or receipt reference

* **Play Status & Personal Tags:** Unplayed, Playing, Beaten, Completed (100% or Platinum) or Shelved, plus custom user tags (such as `Horror`, `Co-op Night` or `Loaned`)

* **Media Revision / Build Version:** Disc or cartridge revision notes (e.g., `v1.00`, `v1.61 reprint`, `v1.000.000`, `rev-000`)

* **DLC & Voucher Status:** Complete on disc/cart, download-only DLC or voucher code notes

* **Trophy / Achievement Feasibility:** Offline-earnable notes (e.g., unobtainable platinum unpatched)

* **Backward Compatibility Notes:** Cross-gen playback behavior (e.g., PS4 disc on PS5 BC, Switch 1/2 dual-version carts)

* **Source & Verification Date:** Manual entry vs. Web lookup, DoesItPlay cross-check and last tested date

## User Interface Design

* **Color Scheme:** Clean, high-contrast palette inspired by *Network Optional™* and *The Captain Dumbass®*: light/dark mode aware, readable typography and minimal visual clutter.

* **Layout:**

  * Top toolbar with global **Allow Network Lookups** toggle, **Add Game / Barcode** trigger, search bar and **User Guide** button.

  * Main workspace featuring an Excel-style **DataGrid** with sortable headers, column filters, multi-row selection for batch edits and status badges (`Yes`, `No`, `Partial`, `Unknown`).

  * Slide-over or dedicated **Detail Card View** when clicking any row, displaying cover art alongside metadata, condition/purchase details and preservation test fields.

* **Interactions & Accessibility:** Keyboard shortcuts for quick navigation and data entry, adjustable font or row sizing for large collections, right-click/inline edit actions, drag-and-drop or file-picker image upload for cover art and a confirmation dialog before any outbound web request.

## Settings and Options

* **Network & Privacy:**

  * Global **Allow Network Lookups** toggle (default: OFF or prompt-before-call).

  * Per-source toggles (e.g., DoesItPlay lookup, cover art/metadata lookup).

  * Per-request permission prompt option.

* **Display & Accessibility:**

  * Column chooser (show/hide metadata, preservation, condition and collector columns).

  * Theme selector (System / Light / Dark).

  * Font and grid row density sizing.

* **Barcode Input:**

  * Preferred default input mode (Manual Entry, Webcam, Temp Image Upload or USB HID Scanner if enabled).

  * Duplicate barcode warning toggle (warn while still allowing intentional duplicates).

* **Data & Backups:**

  * Local SQLite database path display.

  * One-click local backup and restore bundling the database and cover art images together.

  * Automatic backup before schema updates or bulk spreadsheet imports.

  * Export to CSV, JSON or Excel (`.xlsx`).

## Use Cases

1. **Pre-Purchase Verification (Game-Key Card / Outlaws Check):** Before buying a new Switch 2 or PS5 release, the user saves it to their Wishlist or scans the barcode with network lookups enabled, checks the DoesItPlay status and offline/patch flags and immediately sees whether the game is genuinely on the media or requires a mandatory download.

2. **Auditing & Updating an Existing Shelf:** A collector imports or manually enters their existing library, marks dual copies (one play, one sealed), logs disc revisions (`v1.61` reprint vs. `v1.00`), checks off manuals and foldout maps for CIB tracking, records purchase details and overrides inaccurate scraped cover art with a clean local scan.

3. **100% Offline Reference:** On a laptop with no Wi-Fi (or with the global network toggle disabled), the user filters their collection to *"Offline: Yes"* and *"Account Required: No"* or uses custom tags and play status to decide what to play next without relying on publisher servers.

## Technical / Compliance Considerations

* **Tech Stack (100% C# Where Possible):**

  * **Runtime:** C# / .NET (LTS)

  * **UI Framework:** **Avalonia UI** (MVVM), chosen specifically to keep Windows 11+ and Debian Linux builds as identical as possible from one codebase with no separate port.

  * **Local Storage:** **SQLite** via EF Core (or Dapper) plus a dedicated local directory for cover art images.

  * **Barcode Decoding:** Cross-platform .NET barcode decoding library for webcam frames and temporary uploaded images (temporary images deleted immediately after decoding).

  * **Network Layer:** Single `HttpClient` service wrapped behind a mandatory permission/consent gate interface.

  * **Testing:** xUnit unit tests for barcode parsing, duplicate detection, status rules, backup/restore, export logic and offline-mode enforcement.

* **Privacy & Security:**

  * Zero telemetry, zero analytics and zero account requirements.

  * Validate and sanitize uploaded image files (cover art and temporary barcode images). Never execute or trust external file paths.

  * Never auto-overwrite user-edited database fields during a web lookup.

* **Open-Source & Legal Statements:**

  * Standard open-source `LICENSE` file in the GitHub repo.

  * `THIRD_PARTY_NOTICES.md` covering all NuGet packages and public data sources.

  * Clear trademark non-affiliation disclaimer (Nintendo, Sony/PlayStation, Microsoft/Xbox).

  * Plain-language **Privacy Statement** matching your existing `Quiet*` app pattern.

  * Data-source attribution for DoesItPlay and any public metadata APIs used.

## Development Considerations

* **Public Data Source Stability:** DoesItPlay and public game metadata sites may change HTML/API formats or rate-limit requests. All scrapers/connectors should be isolated behind interfaces with clear error handling and caching so manual entry always works.

* **Webcam Access on Linux & Windows:** Test camera permissions and frame capture early on both Windows 11 and Debian Linux to avoid platform-specific regressions.

* **USB Scanner Convenience:** Because most USB HID barcode scanners behave like keyboards, manual UPC input may support basic scanners naturally. Keep deeper scanner integration optional unless testing proves it is trivial.

* **Safe Migrations & Backups:** Always trigger an automatic local backup before applying SQLite schema updates or running a bulk spreadsheet import so users can recover cleanly if anything goes wrong.

* **Dual Documentation:** Keep the in-app User Guide and the GitHub repository Markdown guide synchronized as features stabilize.

* **SVG Branding:** Ship the application logo in clean vector SVG format (with derived `.ico` / `.png` assets only where OS installers require them).

## Phased Roadmap

1. **Phase 1: Foundation.** Set up GitHub repo, `.NET` + Avalonia solution structure, SQLite schema with all O-011/O-013/Xbox, CIB, purchase and tag fields, consent-gate interface, legal/license boilerplate and SVG logo.

2. **Phase 2: Core Offline App.** Build the Excel-style DataGrid (sort, filter, search, column toggles, batch edits, keyboard shortcuts, row sizing), clickable detail card, full manual CRUD editing, themes, backup/restore and local cover art upload.

3. **Phase 3: Barcode & Opt-In Web Lookups.** Implement manual barcode entry, duplicate warnings, webcam scanning, temp barcode image upload, DoesItPlay + metadata connectors, review-before-save merge screen and global network toggle.

4. **Phase 4: Docs, Testing & Cross-Platform Release.** Complete the in-app User Guide and GitHub documentation, CSV/Excel import and export tools, printing support, packet/proxy verification confirming zero outbound calls in offline mode, Debian Linux build parity and v1.0 release.

## Other Considerations

* **CSV and Excel Export:** Allow users to export their full collection (or currently filtered view) to a `.csv` or Excel (`.xlsx`) file for backups, sharing or offline spreadsheet work.

* **Printing Support:** Provide the ability to print either the main collection list (respecting active filters and visible columns) or an individual game card when the game file is expanded.

* **Spreadsheet Import & Formatting Guidance:** Allow users who already maintain a collection in a spreadsheet to import high-level data such as Game Name, Platform and Description. Include clear formatting guidance (plus a downloadable template CSV/XLSX) in the in-app User Guide and GitHub repo showing expected column headers, date formats and how values map into QuietShelf fields.

## Conclusion

**QuietShelf** turns your physical-media ownership research into a practical, open-source C# application that respects users by default: local-only storage, opt-in network queries and full control over every field. By building on a single cross-platform Avalonia UI and SQLite codebase, it delivers an identical experience on Windows 11+ and Debian Linux while clearly demonstrating your C# engineering skills in a real-world portfolio project.