using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Models;

namespace QuietShelf.Services.Transfer;

/// <summary>
/// Exports and imports catalog records across CSV, JSON and Excel (.xlsx) with atomic writes
/// and OWASP spreadsheet formula-injection sanitization.
/// </summary>
public sealed class CatalogTransferService(ICatalogService catalogService) : ICatalogTransferService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public async Task ExportCsvAsync(
        IReadOnlyList<CatalogRow> rows,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        List<CatalogTransferRecord> records = rows.Select(r => SanitizeForSpreadsheet(ToRecord(r))).ToList();
        string tempPath = destinationPath + ".tmp";

        await using (var writer = new StreamWriter(tempPath))
        await using (var csv = new CsvWriter(writer, new CsvConfiguration(CultureInfo.InvariantCulture)))
        {
            await csv.WriteRecordsAsync(records, cancellationToken);
        }

        File.Move(tempPath, destinationPath, overwrite: true);
    }

    public async Task ExportJsonAsync(
        IReadOnlyList<CatalogRow> rows,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        List<CatalogTransferRecord> records = rows.Select(ToRecord).ToList();
        string tempPath = destinationPath + ".tmp";

        await using (FileStream stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, records, JsonOptions, cancellationToken);
        }

        File.Move(tempPath, destinationPath, overwrite: true);
    }

    public Task ExportXlsxAsync(
        IReadOnlyList<CatalogRow> rows,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        cancellationToken.ThrowIfCancellationRequested();

        List<CatalogTransferRecord> records = rows.Select(r => SanitizeForSpreadsheet(ToRecord(r))).ToList();
        string tempPath = destinationPath + ".tmp";

        using (var workbook = new XLWorkbook())
        {
            IXLWorksheet ws = workbook.Worksheets.Add("QuietShelf Catalog");
            string[] headers =
            [
                "Title", "Platform", "Edition", "RegionRating", "Barcode", "ReleaseDate",
                "OfflinePlayable", "DownloadOrPatchRequired", "AccountRequired", "OnlineOnly",
                "SinglePlayer", "MultiplayerMode", "FormatIntegrity", "DlcVoucherStatus",
                "DoesItPlayChecked", "LastVerifiedDate", "OwnershipStatus", "CopyPurpose",
                "MediaRevision", "HasMedia", "HasCase", "HasCoverArt", "HasManual", "HasInserts",
                "Condition", "PlayStatus", "PurchaseDate", "PurchaseStore", "PricePaidCents",
                "Tags", "PlayerCount", "Description", "TrophyAchievementNotes",
                "BackwardCompatibilityNotes", "PreservationNotes", "CopyNotes"
            ];

            for (int col = 0; col < headers.Length; col++)
            {
                ws.Cell(1, col + 1).Value = headers[col];
                ws.Cell(1, col + 1).Style.Font.Bold = true;
            }

            for (int rowIndex = 0; rowIndex < records.Count; rowIndex++)
            {
                CatalogTransferRecord rec = records[rowIndex];
                int r = rowIndex + 2;
                ws.Cell(r, 1).Value = rec.Title;
                ws.Cell(r, 2).Value = rec.Platform;
                ws.Cell(r, 3).Value = rec.Edition;
                ws.Cell(r, 4).Value = rec.RegionRating ?? string.Empty;
                ws.Cell(r, 5).Value = rec.Barcode ?? string.Empty;
                ws.Cell(r, 6).Value = rec.ReleaseDate ?? string.Empty;
                ws.Cell(r, 7).Value = rec.OfflinePlayable;
                ws.Cell(r, 8).Value = rec.DownloadOrPatchRequired;
                ws.Cell(r, 9).Value = rec.AccountRequired;
                ws.Cell(r, 10).Value = rec.OnlineOnly;
                ws.Cell(r, 11).Value = rec.SinglePlayer;
                ws.Cell(r, 12).Value = rec.MultiplayerMode;
                ws.Cell(r, 13).Value = rec.FormatIntegrity ?? string.Empty;
                ws.Cell(r, 14).Value = rec.DlcVoucherStatus ?? string.Empty;
                ws.Cell(r, 15).Value = rec.DoesItPlayChecked;
                ws.Cell(r, 16).Value = rec.LastVerifiedDate ?? string.Empty;
                ws.Cell(r, 17).Value = rec.OwnershipStatus;
                ws.Cell(r, 18).Value = rec.CopyPurpose;
                ws.Cell(r, 19).Value = rec.MediaRevision ?? string.Empty;
                ws.Cell(r, 20).Value = rec.HasMedia;
                ws.Cell(r, 21).Value = rec.HasCase;
                ws.Cell(r, 22).Value = rec.HasCoverArt;
                ws.Cell(r, 23).Value = rec.HasManual;
                ws.Cell(r, 24).Value = rec.HasInserts;
                ws.Cell(r, 25).Value = rec.Condition;
                ws.Cell(r, 26).Value = rec.PlayStatus;
                ws.Cell(r, 27).Value = rec.PurchaseDate ?? string.Empty;
                ws.Cell(r, 28).Value = rec.PurchaseStore ?? string.Empty;
                ws.Cell(r, 29).Value = rec.PricePaidCents.HasValue ? rec.PricePaidCents.Value : Blank.Value;
                ws.Cell(r, 30).Value = rec.Tags ?? string.Empty;
                ws.Cell(r, 31).Value = rec.PlayerCount ?? string.Empty;
                ws.Cell(r, 32).Value = rec.Description ?? string.Empty;
                ws.Cell(r, 33).Value = rec.TrophyAchievementNotes ?? string.Empty;
                ws.Cell(r, 34).Value = rec.BackwardCompatibilityNotes ?? string.Empty;
                ws.Cell(r, 35).Value = rec.PreservationNotes ?? string.Empty;
                ws.Cell(r, 36).Value = rec.CopyNotes ?? string.Empty;
            }

            ws.SheetView.FreezeRows(1);
            ws.Columns().AdjustToContents(1, 50);
            using FileStream fs = File.Create(tempPath);
            workbook.SaveAs(fs);
        }

        File.Move(tempPath, destinationPath, overwrite: true);
        return Task.CompletedTask;
    }

    public async Task<CatalogImportSummary> ImportCsvAsync(
        string sourcePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HeaderValidated = null,
            MissingFieldFound = null,
            PrepareHeaderForMatch = args => args.Header.Trim()
        };

        var records = new List<CatalogTransferRecord>();
        using (var reader = new StreamReader(sourcePath))
        using (var csv = new CsvReader(reader, config))
        {
            await foreach (CatalogTransferRecord rec in csv.GetRecordsAsync<CatalogTransferRecord>(cancellationToken))
            {
                records.Add(rec);
            }
        }

        return await ImportRecordsAsync(records, cancellationToken);
    }

    public async Task<CatalogImportSummary> ImportJsonAsync(
        string sourcePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

        await using FileStream stream = File.OpenRead(sourcePath);
        List<CatalogTransferRecord>? records = await JsonSerializer.DeserializeAsync<List<CatalogTransferRecord>>(
            stream,
            JsonOptions,
            cancellationToken);

        return await ImportRecordsAsync(records ?? [], cancellationToken);
    }

    public async Task<CatalogImportSummary> ImportXlsxAsync(
        string sourcePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

        var records = new List<CatalogTransferRecord>();
        using (var workbook = new XLWorkbook(sourcePath))
        {
            IXLWorksheet ws = workbook.Worksheets.First();
            IXLRow? headerRow = ws.FirstRowUsed();
            if (headerRow is null)
            {
                return new CatalogImportSummary(0, 0, ["Worksheet is empty."]);
            }

            var columnMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (IXLCell cell in headerRow.CellsUsed())
            {
                string header = cell.GetString().Trim();
                if (!string.IsNullOrEmpty(header))
                {
                    columnMap[header] = cell.Address.ColumnNumber;
                }
            }

            int lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
            for (int r = headerRow.RowNumber() + 1; r <= lastRow; r++)
            {
                string GetText(string name)
                {
                    return columnMap.TryGetValue(name, out int col)
                        ? ws.Cell(r, col).GetString().Trim()
                        : string.Empty;
                }

                bool GetBool(string name, bool fallback)
                {
                    if (!columnMap.TryGetValue(name, out int col))
                    {
                        return fallback;
                    }

                    string raw = ws.Cell(r, col).GetString().Trim();
                    return bool.TryParse(raw, out bool val) ? val : fallback;
                }

                int? GetNullableInt(string name)
                {
                    if (!columnMap.TryGetValue(name, out int col))
                    {
                        return null;
                    }

                    string raw = ws.Cell(r, col).GetString().Trim();
                    return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int val) ? val : null;
                }

                string title = GetText("Title");
                if (string.IsNullOrWhiteSpace(title))
                {
                    continue;
                }

                records.Add(new CatalogTransferRecord
                {
                    Title = title,
                    Platform = GetText("Platform"),
                    Edition = string.IsNullOrWhiteSpace(GetText("Edition")) ? "Standard" : GetText("Edition"),
                    RegionRating = EmptyToNull(GetText("RegionRating")),
                    Barcode = EmptyToNull(GetText("Barcode")),
                    ReleaseDate = EmptyToNull(GetText("ReleaseDate")),
                    OfflinePlayable = GetText("OfflinePlayable"),
                    DownloadOrPatchRequired = GetText("DownloadOrPatchRequired"),
                    AccountRequired = GetText("AccountRequired"),
                    OnlineOnly = GetText("OnlineOnly"),
                    SinglePlayer = GetText("SinglePlayer"),
                    MultiplayerMode = GetText("MultiplayerMode"),
                    FormatIntegrity = EmptyToNull(GetText("FormatIntegrity")),
                    DlcVoucherStatus = EmptyToNull(GetText("DlcVoucherStatus")),
                    DoesItPlayChecked = GetBool("DoesItPlayChecked", false),
                    LastVerifiedDate = EmptyToNull(GetText("LastVerifiedDate")),
                    OwnershipStatus = GetText("OwnershipStatus"),
                    CopyPurpose = string.IsNullOrWhiteSpace(GetText("CopyPurpose")) ? "Play Copy" : GetText("CopyPurpose"),
                    MediaRevision = EmptyToNull(GetText("MediaRevision")),
                    HasMedia = GetBool("HasMedia", true),
                    HasCase = GetBool("HasCase", true),
                    HasCoverArt = GetBool("HasCoverArt", true),
                    HasManual = GetBool("HasManual", false),
                    HasInserts = GetBool("HasInserts", false),
                    Condition = GetText("Condition"),
                    PlayStatus = GetText("PlayStatus"),
                    PurchaseDate = EmptyToNull(GetText("PurchaseDate")),
                    PurchaseStore = EmptyToNull(GetText("PurchaseStore")),
                    PricePaidCents = GetNullableInt("PricePaidCents"),
                    Tags = EmptyToNull(GetText("Tags")),
                    PlayerCount = EmptyToNull(GetText("PlayerCount")),
                    Description = EmptyToNull(GetText("Description")),
                    TrophyAchievementNotes = EmptyToNull(GetText("TrophyAchievementNotes")),
                    BackwardCompatibilityNotes = EmptyToNull(GetText("BackwardCompatibilityNotes")),
                    PreservationNotes = EmptyToNull(GetText("PreservationNotes")),
                    CopyNotes = EmptyToNull(GetText("CopyNotes"))
                });
            }
        }

        return await ImportRecordsAsync(records, cancellationToken);
    }

    private async Task<CatalogImportSummary> ImportRecordsAsync(
        List<CatalogTransferRecord> records,
        CancellationToken cancellationToken)
    {
        int imported = 0;
        int skipped = 0;
        var warnings = new List<string>();

        for (int i = 0; i < records.Count; i++)
        {
            CatalogTransferRecord rec = records[i];
            if (string.IsNullOrWhiteSpace(rec.Title))
            {
                skipped++;
                warnings.Add($"Row {i + 1}: skipped because Title is empty.");
                continue;
            }

            GamePlatform platform = ParseEnum(rec.Platform, GamePlatform.PS5);
            var title = new GameTitle
            {
                Title = UnescapeLeadingQuote(rec.Title).Trim(),
                Platform = platform,
                Edition = string.IsNullOrWhiteSpace(rec.Edition) ? "Standard" : UnescapeLeadingQuote(rec.Edition).Trim(),
                RegionRating = CleanOptional(rec.RegionRating),
                Barcode = CleanOptional(rec.Barcode),
                ReleaseDate = ParseDate(rec.ReleaseDate),
                Description = CleanOptional(rec.Description),
                PlayerCount = CleanOptional(rec.PlayerCount),
                SinglePlayer = ParseEnum(rec.SinglePlayer, PreservationStatus.Unknown),
                MultiplayerMode = ParseEnum(rec.MultiplayerMode, MultiplayerMode.Unknown),
                OnlineOnly = ParseEnum(rec.OnlineOnly, PreservationStatus.Unknown),
                OfflinePlayable = ParseEnum(rec.OfflinePlayable, PreservationStatus.Unknown),
                DownloadOrPatchRequired = ParseEnum(rec.DownloadOrPatchRequired, PreservationStatus.Unknown),
                AccountRequired = ParseEnum(rec.AccountRequired, PreservationStatus.Unknown),
                FormatIntegrity = CleanOptional(rec.FormatIntegrity),
                DlcVoucherStatus = CleanOptional(rec.DlcVoucherStatus),
                TrophyAchievementNotes = CleanOptional(rec.TrophyAchievementNotes),
                BackwardCompatibilityNotes = CleanOptional(rec.BackwardCompatibilityNotes),
                PreservationNotes = CleanOptional(rec.PreservationNotes),
                DoesItPlayChecked = rec.DoesItPlayChecked,
                LastVerifiedDate = ParseDate(rec.LastVerifiedDate),
                DataSource = DataSourceType.Imported
            };

            var copy = new PhysicalCopy
            {
                OwnershipStatus = ParseEnum(rec.OwnershipStatus, OwnershipStatus.Owned),
                CopyPurpose = string.IsNullOrWhiteSpace(rec.CopyPurpose) ? "Play Copy" : UnescapeLeadingQuote(rec.CopyPurpose).Trim(),
                MediaRevision = CleanOptional(rec.MediaRevision),
                HasMedia = rec.HasMedia,
                HasCase = rec.HasCase,
                HasCoverArt = rec.HasCoverArt,
                HasManual = rec.HasManual,
                HasInserts = rec.HasInserts,
                Condition = ParseEnum(rec.Condition, CopyCondition.Good),
                PurchaseDate = ParseDate(rec.PurchaseDate),
                PurchaseStore = CleanOptional(rec.PurchaseStore),
                PricePaidCents = rec.PricePaidCents is >= 0 ? rec.PricePaidCents : null,
                PlayStatus = ParseEnum(rec.PlayStatus, PlayStatus.Unplayed),
                CopyNotes = CleanOptional(rec.CopyNotes)
            };

            string[] tags = string.IsNullOrWhiteSpace(rec.Tags)
                ? []
                : rec.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            await catalogService.CreateGameWithCopyAsync(title, copy, tags, cancellationToken);
            imported++;
        }

        return new CatalogImportSummary(imported, skipped, warnings);
    }

    private static CatalogTransferRecord ToRecord(CatalogRow row)
    {
        return new CatalogTransferRecord
        {
            Title = row.Title,
            Platform = row.Platform.ToString(),
            Edition = row.Edition,
            RegionRating = row.RegionRating,
            Barcode = row.Barcode,
            ReleaseDate = row.ReleaseDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Description = row.Description,
            PlayerCount = row.PlayerCount,
            SinglePlayer = row.SinglePlayer.ToString(),
            MultiplayerMode = row.MultiplayerMode.ToString(),
            OnlineOnly = row.OnlineOnly.ToString(),
            OfflinePlayable = row.OfflinePlayable.ToString(),
            DownloadOrPatchRequired = row.DownloadOrPatchRequired.ToString(),
            AccountRequired = row.AccountRequired.ToString(),
            FormatIntegrity = row.FormatIntegrity,
            DlcVoucherStatus = row.DlcVoucherStatus,
            TrophyAchievementNotes = row.TrophyAchievementNotes,
            BackwardCompatibilityNotes = row.BackwardCompatibilityNotes,
            PreservationNotes = row.PreservationNotes,
            DoesItPlayChecked = row.DoesItPlayChecked,
            LastVerifiedDate = row.LastVerifiedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            OwnershipStatus = row.OwnershipStatus.ToString(),
            CopyPurpose = row.CopyPurpose,
            MediaRevision = row.MediaRevision,
            HasMedia = row.HasMedia,
            HasCase = row.HasCase,
            HasCoverArt = row.HasCoverArt,
            HasManual = row.HasManual,
            HasInserts = row.HasInserts,
            Condition = row.Condition.ToString(),
            PurchaseDate = row.PurchaseDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PurchaseStore = row.PurchaseStore,
            PricePaidCents = row.PricePaidCents,
            PlayStatus = row.PlayStatus.ToString(),
            CopyNotes = row.CopyNotes,
            Tags = row.Tags.Count > 0 ? string.Join(", ", row.Tags) : null
        };
    }

    private static CatalogTransferRecord SanitizeForSpreadsheet(CatalogTransferRecord rec)
    {
        rec.Title = EscapeFormula(rec.Title) ?? string.Empty;
        rec.Edition = EscapeFormula(rec.Edition) ?? "Standard";
        rec.RegionRating = EscapeFormula(rec.RegionRating);
        rec.Description = EscapeFormula(rec.Description);
        rec.FormatIntegrity = EscapeFormula(rec.FormatIntegrity);
        rec.DlcVoucherStatus = EscapeFormula(rec.DlcVoucherStatus);
        rec.TrophyAchievementNotes = EscapeFormula(rec.TrophyAchievementNotes);
        rec.BackwardCompatibilityNotes = EscapeFormula(rec.BackwardCompatibilityNotes);
        rec.PreservationNotes = EscapeFormula(rec.PreservationNotes);
        rec.CopyPurpose = EscapeFormula(rec.CopyPurpose) ?? "Play Copy";
        rec.MediaRevision = EscapeFormula(rec.MediaRevision);
        rec.PurchaseStore = EscapeFormula(rec.PurchaseStore);
        rec.CopyNotes = EscapeFormula(rec.CopyNotes);
        rec.Tags = EscapeFormula(rec.Tags);
        return rec;
    }

    public static string? EscapeFormula(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        char first = value[0];
        if (first is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n')
        {
            return "'" + value;
        }

        string trimmed = value.TrimStart();
        if (trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@')
        {
            return "'" + value;
        }

        return value;
    }

    private static string UnescapeLeadingQuote(string value)
    {
        if (value.Length >= 2 && value[0] == '\'')
        {
            char second = value[1];
            string afterQuote = value[1..].TrimStart();
            if (second is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n' ||
                (afterQuote.Length > 0 && afterQuote[0] is '=' or '+' or '-' or '@'))
            {
                return value[1..];
            }
        }

        return value;
    }

    private static string? CleanOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return UnescapeLeadingQuote(value.Trim());
    }

    private static string? EmptyToNull(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static TEnum ParseEnum<TEnum>(string? raw, TEnum fallback) where TEnum : struct, Enum
    {
        if (!string.IsNullOrWhiteSpace(raw) && Enum.TryParse(raw.Trim(), ignoreCase: true, out TEnum parsed))
        {
            return parsed;
        }

        return fallback;
    }

    private static DateOnly? ParseDate(string? raw)
    {
        if (!string.IsNullOrWhiteSpace(raw) &&
            DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
        {
            return date;
        }

        return null;
    }
}
