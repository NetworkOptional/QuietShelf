using Microsoft.EntityFrameworkCore;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Models;
using QuietShelf.Data;

namespace QuietShelf.Services.Catalog;

/// <summary>
/// Implements catalog queries, multi-copy CRUD, duplicate checks, tag normalization and transactional batch updates
/// through IDbContextFactory so every operation uses a short-lived DbContext.
/// </summary>
public sealed class CatalogService(IDbContextFactory<QuietShelfDbContext> dbFactory) : ICatalogService
{
    public async Task<IReadOnlyList<CatalogRow>> GetAllRowsAsync(CancellationToken cancellationToken = default)
    {
        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        List<PhysicalCopy> copies = await db.PhysicalCopies
            .AsNoTracking()
            .Include(c => c.GameTitle)
            .Include(c => c.Tags)
            .OrderBy(c => c.GameTitle!.Title)
            .ThenBy(c => c.GameTitle!.Platform)
            .ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return copies.Select(ToCatalogRow).ToList();
    }

    public async Task<CatalogRow?> GetRowByCopyIdAsync(int copyId, CancellationToken cancellationToken = default)
    {
        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        PhysicalCopy? copy = await db.PhysicalCopies
            .AsNoTracking()
            .Include(c => c.GameTitle)
            .Include(c => c.Tags)
            .SingleOrDefaultAsync(c => c.Id == copyId, cancellationToken);

        return copy is null ? null : ToCatalogRow(copy);
    }

    public async Task<IReadOnlyList<DuplicateMatch>> FindPotentialDuplicatesAsync(
        string? barcode,
        string? title,
        GamePlatform platform,
        int? excludeTitleId = null,
        CancellationToken cancellationToken = default)
    {
        string normalizedBarcode = (barcode ?? string.Empty).Trim();
        string normalizedTitle = (title ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(normalizedBarcode) && string.IsNullOrEmpty(normalizedTitle))
        {
            return [];
        }

        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        IQueryable<GameTitle> query = db.GameTitles
            .AsNoTracking()
            .Include(g => g.Copies);

        if (excludeTitleId.HasValue)
        {
            query = query.Where(g => g.Id != excludeTitleId.Value);
        }

        List<GameTitle> candidates = await query
            .Where(g =>
                (!string.IsNullOrEmpty(normalizedBarcode) && g.Barcode == normalizedBarcode) ||
                (!string.IsNullOrEmpty(normalizedTitle) && g.Platform == platform && g.Title == normalizedTitle))
            .ToListAsync(cancellationToken);

        var matches = new List<DuplicateMatch>(candidates.Count);
        foreach (GameTitle g in candidates)
        {
            bool barcodeHit = !string.IsNullOrEmpty(normalizedBarcode) &&
                              string.Equals(g.Barcode, normalizedBarcode, StringComparison.Ordinal);
            bool titleHit = !string.IsNullOrEmpty(normalizedTitle) &&
                            g.Platform == platform &&
                            string.Equals(g.Title, normalizedTitle, StringComparison.OrdinalIgnoreCase);

            string reason = (barcodeHit, titleHit) switch
            {
                (true, true) => "Barcode and title match",
                (true, false) => "Barcode matches an existing title",
                _ => "Title and platform already exist"
            };

            matches.Add(new DuplicateMatch(g.Id, g.Title, g.Platform, g.Barcode, g.Copies.Count, reason));
        }

        return matches;
    }

    public async Task<int> CreateGameWithCopyAsync(
        GameTitle title,
        PhysicalCopy copy,
        IEnumerable<string> tagNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(copy);
        ArgumentNullException.ThrowIfNull(tagNames);

        if (string.IsNullOrWhiteSpace(title.Title))
        {
            throw new ArgumentException("Game title is required.", nameof(title));
        }

        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        title.Title = title.Title.Trim();
        title.Edition = string.IsNullOrWhiteSpace(title.Edition) ? "Standard" : title.Edition.Trim();
        title.Barcode = string.IsNullOrWhiteSpace(title.Barcode) ? null : title.Barcode.Trim();
        title.CreatedUtc = now;
        title.UpdatedUtc = now;

        copy.CopyPurpose = string.IsNullOrWhiteSpace(copy.CopyPurpose) ? "Play Copy" : copy.CopyPurpose.Trim();
        copy.CreatedUtc = now;
        copy.UpdatedUtc = now;
        copy.Tags = await ResolveOrCreateTagsAsync(db, tagNames, cancellationToken);

        title.Copies.Clear();
        title.Copies.Add(copy);

        db.GameTitles.Add(title);
        await db.SaveChangesAsync(cancellationToken);
        return copy.Id;
    }

    public async Task<int> AddCopyToExistingTitleAsync(
        int gameTitleId,
        PhysicalCopy copy,
        IEnumerable<string> tagNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(copy);
        ArgumentNullException.ThrowIfNull(tagNames);

        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        GameTitle title = await db.GameTitles.SingleOrDefaultAsync(g => g.Id == gameTitleId, cancellationToken)
            ?? throw new KeyNotFoundException($"GameTitle {gameTitleId} was not found.");

        DateTimeOffset now = DateTimeOffset.UtcNow;
        copy.GameTitleId = title.Id;
        copy.CopyPurpose = string.IsNullOrWhiteSpace(copy.CopyPurpose) ? "Play Copy" : copy.CopyPurpose.Trim();
        copy.CreatedUtc = now;
        copy.UpdatedUtc = now;
        copy.Tags = await ResolveOrCreateTagsAsync(db, tagNames, cancellationToken);

        db.PhysicalCopies.Add(copy);
        await db.SaveChangesAsync(cancellationToken);
        return copy.Id;
    }

    public async Task UpdateTitleAndCopyAsync(
        GameTitle updatedTitle,
        PhysicalCopy updatedCopy,
        IEnumerable<string> tagNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updatedTitle);
        ArgumentNullException.ThrowIfNull(updatedCopy);
        ArgumentNullException.ThrowIfNull(tagNames);

        if (string.IsNullOrWhiteSpace(updatedTitle.Title))
        {
            throw new ArgumentException("Game title is required.", nameof(updatedTitle));
        }

        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        PhysicalCopy copy = await db.PhysicalCopies
            .Include(c => c.GameTitle)
            .Include(c => c.Tags)
            .SingleOrDefaultAsync(c => c.Id == updatedCopy.Id, cancellationToken)
            ?? throw new KeyNotFoundException($"PhysicalCopy {updatedCopy.Id} was not found.");

        GameTitle title = copy.GameTitle
            ?? throw new InvalidOperationException($"PhysicalCopy {updatedCopy.Id} is missing its parent GameTitle.");

        DateTimeOffset now = DateTimeOffset.UtcNow;

        title.Title = updatedTitle.Title.Trim();
        title.Platform = updatedTitle.Platform;
        title.Edition = string.IsNullOrWhiteSpace(updatedTitle.Edition) ? "Standard" : updatedTitle.Edition.Trim();
        title.RegionRating = NormalizeOptional(updatedTitle.RegionRating);
        title.Barcode = NormalizeOptional(updatedTitle.Barcode);
        title.ReleaseDate = updatedTitle.ReleaseDate;
        title.Description = NormalizeOptional(updatedTitle.Description);
        title.CoverArtFileName = NormalizeOptional(updatedTitle.CoverArtFileName);
        title.PlayerCount = NormalizeOptional(updatedTitle.PlayerCount);
        title.SinglePlayer = updatedTitle.SinglePlayer;
        title.MultiplayerMode = updatedTitle.MultiplayerMode;
        title.OnlineOnly = updatedTitle.OnlineOnly;
        title.OfflinePlayable = updatedTitle.OfflinePlayable;
        title.DownloadOrPatchRequired = updatedTitle.DownloadOrPatchRequired;
        title.AccountRequired = updatedTitle.AccountRequired;
        title.FormatIntegrity = NormalizeOptional(updatedTitle.FormatIntegrity);
        title.DlcVoucherStatus = NormalizeOptional(updatedTitle.DlcVoucherStatus);
        title.TrophyAchievementNotes = NormalizeOptional(updatedTitle.TrophyAchievementNotes);
        title.BackwardCompatibilityNotes = NormalizeOptional(updatedTitle.BackwardCompatibilityNotes);
        title.PreservationNotes = NormalizeOptional(updatedTitle.PreservationNotes);
        title.DataSource = updatedTitle.DataSource;
        title.DoesItPlayChecked = updatedTitle.DoesItPlayChecked;
        title.LastVerifiedDate = updatedTitle.LastVerifiedDate;
        title.UpdatedUtc = now;

        copy.OwnershipStatus = updatedCopy.OwnershipStatus;
        copy.CopyPurpose = string.IsNullOrWhiteSpace(updatedCopy.CopyPurpose) ? "Play Copy" : updatedCopy.CopyPurpose.Trim();
        copy.MediaRevision = NormalizeOptional(updatedCopy.MediaRevision);
        copy.HasMedia = updatedCopy.HasMedia;
        copy.HasCase = updatedCopy.HasCase;
        copy.HasCoverArt = updatedCopy.HasCoverArt;
        copy.HasManual = updatedCopy.HasManual;
        copy.HasInserts = updatedCopy.HasInserts;
        copy.Condition = updatedCopy.Condition;
        copy.PurchaseDate = updatedCopy.PurchaseDate;
        copy.PurchaseStore = NormalizeOptional(updatedCopy.PurchaseStore);
        copy.PricePaidCents = updatedCopy.PricePaidCents;
        copy.PurchaseNotes = NormalizeOptional(updatedCopy.PurchaseNotes);
        copy.PlayStatus = updatedCopy.PlayStatus;
        copy.CopyNotes = NormalizeOptional(updatedCopy.CopyNotes);
        copy.UpdatedUtc = now;

        copy.Tags.Clear();
        foreach (Tag tag in await ResolveOrCreateTagsAsync(db, tagNames, cancellationToken))
        {
            copy.Tags.Add(tag);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> BatchUpdateCopiesAsync(
        IReadOnlyList<int> copyIds,
        BatchCopyUpdate update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(copyIds);
        ArgumentNullException.ThrowIfNull(update);

        if (copyIds.Count == 0)
        {
            return 0;
        }

        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        List<PhysicalCopy> copies = await db.PhysicalCopies
            .Include(c => c.GameTitle)
            .Include(c => c.Tags)
            .Where(c => copyIds.Contains(c.Id))
            .ToListAsync(cancellationToken);

        Tag? tagToAdd = null;
        if (!string.IsNullOrWhiteSpace(update.AddTagName))
        {
            List<Tag> resolved = await ResolveOrCreateTagsAsync(db, [update.AddTagName], cancellationToken);
            tagToAdd = resolved.FirstOrDefault();
        }

        string? removeTagNormalized = NormalizeOptional(update.RemoveTagName);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (PhysicalCopy copy in copies)
        {
            if (update.OwnershipStatus.HasValue) { copy.OwnershipStatus = update.OwnershipStatus.Value; }
            if (update.PlayStatus.HasValue) { copy.PlayStatus = update.PlayStatus.Value; }
            if (update.Condition.HasValue) { copy.Condition = update.Condition.Value; }

            if (copy.GameTitle is not null)
            {
                bool titleChanged = false;
                if (update.OfflinePlayable.HasValue) { copy.GameTitle.OfflinePlayable = update.OfflinePlayable.Value; titleChanged = true; }
                if (update.DownloadOrPatchRequired.HasValue) { copy.GameTitle.DownloadOrPatchRequired = update.DownloadOrPatchRequired.Value; titleChanged = true; }
                if (update.AccountRequired.HasValue) { copy.GameTitle.AccountRequired = update.AccountRequired.Value; titleChanged = true; }
                if (update.DoesItPlayChecked.HasValue) { copy.GameTitle.DoesItPlayChecked = update.DoesItPlayChecked.Value; titleChanged = true; }
                if (titleChanged) { copy.GameTitle.UpdatedUtc = now; }
            }

            if (tagToAdd is not null && copy.Tags.All(t => !string.Equals(t.Name, tagToAdd.Name, StringComparison.OrdinalIgnoreCase)))
            {
                copy.Tags.Add(tagToAdd);
            }

            if (removeTagNormalized is not null)
            {
                Tag? existing = copy.Tags.FirstOrDefault(t => string.Equals(t.Name, removeTagNormalized, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    copy.Tags.Remove(existing);
                }
            }

            copy.UpdatedUtc = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return copies.Count;
    }

    public async Task DeleteCopyAsync(int copyId, CancellationToken cancellationToken = default)
    {
        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        PhysicalCopy? copy = await db.PhysicalCopies
            .Include(c => c.GameTitle)
            .ThenInclude(g => g!.Copies)
            .SingleOrDefaultAsync(c => c.Id == copyId, cancellationToken);

        if (copy is null)
        {
            return;
        }

        if (copy.GameTitle is not null && copy.GameTitle.Copies.Count <= 1)
        {
            db.GameTitles.Remove(copy.GameTitle);
        }
        else
        {
            db.PhysicalCopies.Remove(copy);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CatalogClearResult> ClearCatalogAsync(
        CatalogClearScope scope,
        CancellationToken cancellationToken = default)
    {
        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        IQueryable<GameTitle> titleQuery = db.GameTitles.Include(g => g.Copies);
        titleQuery = scope switch
        {
            CatalogClearScope.Nintendo => titleQuery.Where(g => g.Platform == GamePlatform.Switch || g.Platform == GamePlatform.Switch2),
            CatalogClearScope.PlayStation => titleQuery.Where(g => g.Platform == GamePlatform.PS4 || g.Platform == GamePlatform.PS5),
            CatalogClearScope.Xbox => titleQuery.Where(g => g.Platform == GamePlatform.XboxOne || g.Platform == GamePlatform.XboxSeriesXS),
            _ => titleQuery
        };

        List<GameTitle> titlesToDelete = await titleQuery.ToListAsync(cancellationToken);
        if (titlesToDelete.Count == 0)
        {
            return new CatalogClearResult(0, 0, []);
        }

        int deletedTitles = titlesToDelete.Count;
        int deletedCopies = titlesToDelete.Sum(g => g.Copies.Count);
        HashSet<string> candidateCovers = titlesToDelete
            .Select(g => g.CoverArtFileName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        db.GameTitles.RemoveRange(titlesToDelete);
        await db.SaveChangesAsync(cancellationToken);

        List<Tag> unusedTags = await db.Tags
            .Where(t => !t.Copies.Any())
            .ToListAsync(cancellationToken);
        if (unusedTags.Count > 0)
        {
            db.Tags.RemoveRange(unusedTags);
            await db.SaveChangesAsync(cancellationToken);
        }

        List<string> orphanedCovers = [];
        if (candidateCovers.Count > 0)
        {
            HashSet<string> remainingCovers = (await db.GameTitles
                .AsNoTracking()
                .Where(g => g.CoverArtFileName != null)
                .Select(g => g.CoverArtFileName!)
                .ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            orphanedCovers = candidateCovers
                .Where(name => !remainingCovers.Contains(name))
                .ToList();
        }

        return new CatalogClearResult(deletedCopies, deletedTitles, orphanedCovers);
    }

    public async Task<IReadOnlyList<string>> GetAllTagNamesAsync(CancellationToken cancellationToken = default)
    {
        await using QuietShelfDbContext db = await dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Tags
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    private static async Task<List<Tag>> ResolveOrCreateTagsAsync(
        QuietShelfDbContext db,
        IEnumerable<string> rawTagNames,
        CancellationToken cancellationToken)
    {
        List<string> cleaned = rawTagNames
            .Select(t => t.Trim())
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (cleaned.Count == 0)
        {
            return [];
        }

        List<Tag> existing = await db.Tags
            .Where(t => cleaned.Contains(t.Name))
            .ToListAsync(cancellationToken);

        var result = new List<Tag>(cleaned.Count);
        foreach (string name in cleaned)
        {
            Tag? found = existing.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (found is not null)
            {
                result.Add(found);
            }
            else
            {
                var created = new Tag { Name = name };
                db.Tags.Add(created);
                result.Add(created);
            }
        }

        return result;
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static CatalogRow ToCatalogRow(PhysicalCopy copy)
    {
        GameTitle title = copy.GameTitle
            ?? throw new InvalidOperationException($"PhysicalCopy {copy.Id} has no GameTitle loaded.");

        return new CatalogRow(
            CopyId: copy.Id,
            GameTitleId: title.Id,
            Title: title.Title,
            Platform: title.Platform,
            Edition: title.Edition,
            RegionRating: title.RegionRating,
            Barcode: title.Barcode,
            ReleaseDate: title.ReleaseDate,
            Description: title.Description,
            CoverArtFileName: title.CoverArtFileName,
            PlayerCount: title.PlayerCount,
            SinglePlayer: title.SinglePlayer,
            MultiplayerMode: title.MultiplayerMode,
            OnlineOnly: title.OnlineOnly,
            OfflinePlayable: title.OfflinePlayable,
            DownloadOrPatchRequired: title.DownloadOrPatchRequired,
            AccountRequired: title.AccountRequired,
            FormatIntegrity: title.FormatIntegrity,
            DlcVoucherStatus: title.DlcVoucherStatus,
            TrophyAchievementNotes: title.TrophyAchievementNotes,
            BackwardCompatibilityNotes: title.BackwardCompatibilityNotes,
            PreservationNotes: title.PreservationNotes,
            DataSource: title.DataSource,
            DoesItPlayChecked: title.DoesItPlayChecked,
            LastVerifiedDate: title.LastVerifiedDate,
            OwnershipStatus: copy.OwnershipStatus,
            CopyPurpose: copy.CopyPurpose,
            MediaRevision: copy.MediaRevision,
            HasMedia: copy.HasMedia,
            HasCase: copy.HasCase,
            HasCoverArt: copy.HasCoverArt,
            HasManual: copy.HasManual,
            HasInserts: copy.HasInserts,
            Condition: copy.Condition,
            PurchaseDate: copy.PurchaseDate,
            PurchaseStore: copy.PurchaseStore,
            PricePaidCents: copy.PricePaidCents,
            PurchaseNotes: copy.PurchaseNotes,
            PlayStatus: copy.PlayStatus,
            CopyNotes: copy.CopyNotes,
            Tags: copy.Tags.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(t => t.Name).ToList());
    }
}
