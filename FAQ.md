# QuietShelf FAQ

## General

### What is QuietShelf?
QuietShelf is a local-first, open source desktop application built in C# and .NET 10 for cataloging a 100% physical console video game collection and documenting whether each disc or cartridge remains playable without mandatory internet access, downloads or publisher servers.

### Why was QuietShelf created?
QuietShelf grew out of the physical media preservation Case Files on The Captain Dumbass® ([Case File O-011: What's Really on the Disc](https://thecaptaindumbass.com/rights/whats-really-on-the-disc-my-playstation-collection-tested/) and [Case File O-013: What's Really on the Cartridge](https://thecaptaindumbass.com/rights/whats-really-on-the-cartridge-my-switch-collection-tested/)). Before a single line of code was written, QuietShelf went through over one month (approximately 4 to 6 weeks) of requirements planning and schema design by Dennis Ayotte. It is also built end-to-end in C# and .NET 10 LTS to demonstrate modern cross-platform .NET desktop and Entity Framework Core engineering.

### Does QuietShelf track digital games?
No. QuietShelf is intentionally built for 100% physical media (optical discs and cartridges) across PS4, PS5, Nintendo Switch, Switch 2, Xbox One and Xbox Series X|S.

### What license does QuietShelf use?
QuietShelf is licensed under the GNU General Public License v3.0 or later (`GPL-3.0-or-later`). Every dependency is open source and GPL-3.0-compatible (MIT, Apache-2.0 or Public Domain), with zero proprietary software or commercial API keys required.

## Privacy and Offline Operation

### Does QuietShelf connect to the internet?
No, not by default. On a fresh install, network access is turned off. QuietShelf has no accounts, no telemetry, no analytics, no listening ports and no developer server.

### What happens if I click Lookup Online or Check for Updates while offline?
QuietShelf opens a consent prompt explaining the request and asking whether you want to turn on **Network Allowed**. If you approve, it enables network lookups and runs your request immediately, remembering your preference in your local SQLite database until you turn it off again. If you decline, zero network traffic is sent.

### Does the update checker download or install updates automatically?
No. QuietShelf uses the Network Optional™ inform-only update checker. It checks public GitHub releases only when you allow network access, tells you if a newer version exists and never downloads or executes anything.

### Does online lookup send my collection to a server?
No. Lookups are strictly per-game and manual. When you click **Lookup Online (Review)** inside the game editor, QuietShelf only queries the single barcode or title you are editing (via UPCitemdb, DoesItPlay.org and Wikipedia/Wikidata over HTTPS) and shows every proposed field in a review dialog before saving. Existing fields you already edited are unchecked by default so your notes are never overwritten automatically.

### Can I use a handheld USB or Bluetooth barcode scanner?
Yes. Any plug-and-play USB or Bluetooth HID 1D barcode scanner works out of the box on Linux and Windows with zero drivers. Press **Ctrl+B** (**File -> Scan Barcode (USB Scanner)...**) and pull the trigger to validate the UPC/EAN and jump straight into **Add Game** pre-filled with that barcode, or scan directly into the Barcode field inside **Add / Edit Game**. You can also type barcodes manually or click **Scan Image...** to decode a temporary local photo (never saved).

### Why did barcode lookup stop returning results during rapid scanning?
QuietShelf uses UPCitemdb's free keyless trial endpoint so you never need an account or commercial API key. That public endpoint allows roughly 6 barcode lookups per minute in a burst. Normal manual cataloging rarely hits this limit, and if you scan several games back to back and get rate-limited, wait about a minute or type the game title directly and click **Lookup Online (Review)** to query DoesItPlay.org and Wikipedia without needing UPCitemdb.

## Data, Backups and Security

### Where are my catalog and cover art stored?
Everything is stored locally on your machine in a plain SQLite database (WAL mode) alongside a local `covers/` folder containing resized, sanitized PNG images.
- **Windows:** `%LOCALAPPDATA%\com.networkoptional.quietshelf\`
- **Linux:** `~/.local/share/com.networkoptional.quietshelf/`

### How do backups and restores work?
**File -> Backup Database** creates a `.qsbackup` ZIP archive using SQLite's native online backup API (`BackupDatabase`), plus your local cover art and a SHA-256 integrity manifest. **File -> Restore Backup** verifies every file checksum, rejects tampered or unsafe archive paths and requires typed confirmation before replacing your active catalog.

### How does QuietShelf protect against injection and untrusted files?
- **SQL injection:** All database queries use Entity Framework Core parameterized LINQ queries with zero string-concatenated SQL.
- **Spreadsheet formula injection:** CSV and Excel (`.xlsx`) exports sanitize cells that start with `=`, `+`, `-`, `@` or control whitespace so opening an export in Excel or LibreOffice cannot execute formulas.
- **Archive path traversal (Zip Slip):** Backup restore validates that every entry resolves strictly inside the target directory and matches its SHA-256 manifest before extraction.
- **Image and barcode handling:** Uploaded or downloaded cover art is decoded, resized and re-encoded locally via `SkiaSharp` as a fresh PNG. Temporary barcode photos decoded with `ZXing.Net` are never saved.
- **Network safety:** All optional outbound calls pass through `INetworkConsentGate`, require `https://`, disable automatic redirects and enforce strict timeouts.

## Usage

### How do I track both a Sealed copy and an opened Play Copy of the same game?
QuietShelf uses a normalized `GameTitle` to `PhysicalCopy` database model. Select any game in the grid and click **+ Add Copy** (or **Edit -> Add Another Copy**). Both copies share the game's title, platform, barcode and preservation baseline while each copy keeps its own condition, CIB checklist, media revision, purchase store, price paid, play status and tags.

### Why are there multiple color themes and text sizes?
Use the top-right selectors or the **View** menu to switch between 8 original themes (`System`, `Light`, `Dark`, `CRT Amber`, `Arcade Midnight`, `Cartridge Slate`, `Forest Shelf` and `Crimson Collector`), 3 text sizes (`Small`, `Medium`, `Large`) and 3 row densities (`Compact`, `Normal`, `Comfortable`). All preferences and custom column widths are saved locally in SQLite.

### Why does Windows ship a `setup.exe` instead of an `.msi`?
QuietShelf follows the Network Optional™ packaging standard: a clean per-user Windows NSIS `setup.exe` (no admin rights required, no MSI) and a Debian `.deb` package for Debian, Ubuntu and Pop!_OS.
