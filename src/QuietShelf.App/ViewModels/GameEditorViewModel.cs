using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Models;
using QuietShelf.Core.Validation;

namespace QuietShelf.App.ViewModels;

public enum GameEditorMode
{
    AddNew = 1,
    AddCopyToExisting = 2,
    EditExisting = 3
}

/// <summary>
/// MVVM view model for the Add/Edit Game and Add Another Copy dialog, handling validation,
/// barcode checks, duplicate detection and saving normalized GameTitle + PhysicalCopy records.
/// </summary>
public sealed partial class GameEditorViewModel : ObservableObject
{
    private readonly ICatalogService _catalogService;
    private readonly int? _editingCopyId;
    private int? _targetExistingTitleId;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private GamePlatform _platform = GamePlatform.PS5;

    [ObservableProperty]
    private string _edition = "Standard";

    [ObservableProperty]
    private string _regionRating = string.Empty;

    [ObservableProperty]
    private string _barcode = string.Empty;

    [ObservableProperty]
    private string _releaseDateText = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _playerCount = string.Empty;

    [ObservableProperty]
    private PreservationStatus _singlePlayer = PreservationStatus.Yes;

    [ObservableProperty]
    private MultiplayerMode _multiplayerMode = MultiplayerMode.None;

    [ObservableProperty]
    private PreservationStatus _onlineOnly = PreservationStatus.No;

    [ObservableProperty]
    private PreservationStatus _offlinePlayable = PreservationStatus.Unknown;

    [ObservableProperty]
    private PreservationStatus _downloadOrPatchRequired = PreservationStatus.Unknown;

    [ObservableProperty]
    private PreservationStatus _accountRequired = PreservationStatus.Unknown;

    [ObservableProperty]
    private string _formatIntegrity = string.Empty;

    [ObservableProperty]
    private string _dlcVoucherStatus = string.Empty;

    [ObservableProperty]
    private string _trophyAchievementNotes = string.Empty;

    [ObservableProperty]
    private string _backwardCompatibilityNotes = string.Empty;

    [ObservableProperty]
    private string _preservationNotes = string.Empty;

    [ObservableProperty]
    private bool _doesItPlayChecked;

    [ObservableProperty]
    private string _lastVerifiedDateText = string.Empty;

    [ObservableProperty]
    private OwnershipStatus _ownershipStatus = OwnershipStatus.Owned;

    [ObservableProperty]
    private string _copyPurpose = "Play Copy";

    [ObservableProperty]
    private string _mediaRevision = string.Empty;

    [ObservableProperty]
    private bool _hasMedia = true;

    [ObservableProperty]
    private bool _hasCase = true;

    [ObservableProperty]
    private bool _hasCoverArt = true;

    [ObservableProperty]
    private bool _hasManual;

    [ObservableProperty]
    private bool _hasInserts;

    [ObservableProperty]
    private CopyCondition _condition = CopyCondition.Good;

    [ObservableProperty]
    private string _purchaseDateText = string.Empty;

    [ObservableProperty]
    private string _purchaseStore = string.Empty;

    [ObservableProperty]
    private string _pricePaidText = string.Empty;

    [ObservableProperty]
    private string _purchaseNotes = string.Empty;

    [ObservableProperty]
    private PlayStatus _playStatus = PlayStatus.Unplayed;

    [ObservableProperty]
    private string _tagsText = string.Empty;

    [ObservableProperty]
    private string _copyNotes = string.Empty;

    [ObservableProperty]
    private string? _coverArtFileName;

    [ObservableProperty]
    private string _validationError = string.Empty;

    [ObservableProperty]
    private string _barcodeHint = string.Empty;

    [ObservableProperty]
    private DuplicateMatch? _duplicateMatch;

    [ObservableProperty]
    private bool _attachToDuplicateTitle;

    public GameEditorViewModel(ICatalogService catalogService, GameEditorMode mode, CatalogRow? existing = null)
    {
        _catalogService = catalogService;
        Mode = mode;

        if (existing is not null)
        {
            _targetExistingTitleId = existing.GameTitleId;
            if (mode == GameEditorMode.EditExisting)
            {
                _editingCopyId = existing.CopyId;
            }

            PopulateFromExisting(existing, mode);
        }
    }

    public GameEditorMode Mode { get; }

    public int? SavedCopyId { get; private set; }

    public bool IsTitleEditable => Mode != GameEditorMode.AddCopyToExisting && !AttachToDuplicateTitle;

    public bool HasValidationError => !string.IsNullOrEmpty(ValidationError);

    public bool HasDuplicateWarning => DuplicateMatch is not null && Mode == GameEditorMode.AddNew;

    public string DuplicateWarningText => DuplicateMatch is null
        ? string.Empty
        : $"{DuplicateMatch.MatchReason}: \"{DuplicateMatch.Title}\" ({CatalogDisplay.FormatPlatform(DuplicateMatch.Platform)}, {DuplicateMatch.ExistingCopyCount} copy/copies already in catalog).";

    public string WindowTitle => Mode switch
    {
        GameEditorMode.EditExisting => $"Edit Game: {Title}",
        GameEditorMode.AddCopyToExisting => $"Add Another Copy: {Title}",
        _ => "Add Physical Game"
    };

    public IReadOnlyList<GamePlatform> PlatformOptions { get; } = Enum.GetValues<GamePlatform>();

    public IReadOnlyList<PreservationStatus> PreservationOptions { get; } = Enum.GetValues<PreservationStatus>();

    public IReadOnlyList<MultiplayerMode> MultiplayerOptions { get; } = Enum.GetValues<MultiplayerMode>();

    public IReadOnlyList<OwnershipStatus> OwnershipOptions { get; } = Enum.GetValues<OwnershipStatus>();

    public IReadOnlyList<CopyCondition> ConditionOptions { get; } = Enum.GetValues<CopyCondition>();

    public IReadOnlyList<PlayStatus> PlayStatusOptions { get; } = Enum.GetValues<PlayStatus>();

    partial void OnValidationErrorChanged(string value)
    {
        OnPropertyChanged(nameof(HasValidationError));
    }

    partial void OnDuplicateMatchChanged(DuplicateMatch? value)
    {
        OnPropertyChanged(nameof(HasDuplicateWarning));
        OnPropertyChanged(nameof(DuplicateWarningText));
    }

    partial void OnAttachToDuplicateTitleChanged(bool value)
    {
        OnPropertyChanged(nameof(IsTitleEditable));
    }

    partial void OnBarcodeChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            BarcodeHint = string.Empty;
            return;
        }

        BarcodeValidationResult result = BarcodeValidator.Validate(value);
        BarcodeHint = result.IsValid
            ? $"Valid {result.Format}: {result.Normalized}"
            : result.Error ?? "Invalid barcode.";
    }

    [RelayCommand]
    public async Task CheckDuplicatesAsync()
    {
        if (Mode != GameEditorMode.AddNew)
        {
            return;
        }

        string? normalizedBarcode = null;
        if (!string.IsNullOrWhiteSpace(Barcode))
        {
            BarcodeValidationResult check = BarcodeValidator.Validate(Barcode);
            normalizedBarcode = check.IsValid ? check.Normalized : Barcode.Trim();
        }

        IReadOnlyList<DuplicateMatch> matches = await _catalogService.FindPotentialDuplicatesAsync(
            normalizedBarcode,
            Title,
            Platform);

        DuplicateMatch = matches.Count > 0 ? matches[0] : null;
        if (DuplicateMatch is null)
        {
            AttachToDuplicateTitle = false;
        }
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        ValidationError = string.Empty;

        if (string.IsNullOrWhiteSpace(Title))
        {
            ValidationError = "Title is required.";
            return false;
        }

        string? normalizedBarcode = null;
        if (!string.IsNullOrWhiteSpace(Barcode))
        {
            BarcodeValidationResult check = BarcodeValidator.Validate(Barcode);
            if (!check.IsValid)
            {
                ValidationError = check.Error ?? "Barcode is invalid.";
                return false;
            }

            normalizedBarcode = check.Normalized;
        }

        if (!TryParseOptionalDate(ReleaseDateText, "Release Date", out DateOnly? releaseDate) ||
            !TryParseOptionalDate(LastVerifiedDateText, "Last Verified Date", out DateOnly? verifiedDate) ||
            !TryParseOptionalDate(PurchaseDateText, "Purchase Date", out DateOnly? purchaseDate))
        {
            return false;
        }

        if (!CatalogDisplay.TryParsePriceToCents(PricePaidText, out int? priceCents))
        {
            ValidationError = "Price Paid must be a valid non-negative dollar amount (for example 59.99).";
            return false;
        }

        IEnumerable<string> tags = TagsText
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var copy = new PhysicalCopy
        {
            Id = _editingCopyId ?? 0,
            OwnershipStatus = OwnershipStatus,
            CopyPurpose = string.IsNullOrWhiteSpace(CopyPurpose) ? "Play Copy" : CopyPurpose.Trim(),
            MediaRevision = MediaRevision,
            HasMedia = HasMedia,
            HasCase = HasCase,
            HasCoverArt = HasCoverArt,
            HasManual = HasManual,
            HasInserts = HasInserts,
            Condition = Condition,
            PurchaseDate = purchaseDate,
            PurchaseStore = PurchaseStore,
            PricePaidCents = priceCents,
            PurchaseNotes = PurchaseNotes,
            PlayStatus = PlayStatus,
            CopyNotes = CopyNotes
        };

        if (Mode == GameEditorMode.AddCopyToExisting && _targetExistingTitleId.HasValue)
        {
            SavedCopyId = await _catalogService.AddCopyToExistingTitleAsync(
                _targetExistingTitleId.Value,
                copy,
                tags,
                cancellationToken);
            return true;
        }

        if (Mode == GameEditorMode.AddNew && AttachToDuplicateTitle && DuplicateMatch is not null)
        {
            SavedCopyId = await _catalogService.AddCopyToExistingTitleAsync(
                DuplicateMatch.GameTitleId,
                copy,
                tags,
                cancellationToken);
            return true;
        }

        var gameTitle = new GameTitle
        {
            Id = _targetExistingTitleId ?? 0,
            Title = Title.Trim(),
            Platform = Platform,
            Edition = string.IsNullOrWhiteSpace(Edition) ? "Standard" : Edition.Trim(),
            RegionRating = RegionRating,
            Barcode = normalizedBarcode,
            ReleaseDate = releaseDate,
            Description = Description,
            CoverArtFileName = CoverArtFileName,
            PlayerCount = PlayerCount,
            SinglePlayer = SinglePlayer,
            MultiplayerMode = MultiplayerMode,
            OnlineOnly = OnlineOnly,
            OfflinePlayable = OfflinePlayable,
            DownloadOrPatchRequired = DownloadOrPatchRequired,
            AccountRequired = AccountRequired,
            FormatIntegrity = FormatIntegrity,
            DlcVoucherStatus = DlcVoucherStatus,
            TrophyAchievementNotes = TrophyAchievementNotes,
            BackwardCompatibilityNotes = BackwardCompatibilityNotes,
            PreservationNotes = PreservationNotes,
            DoesItPlayChecked = DoesItPlayChecked,
            LastVerifiedDate = verifiedDate
        };

        if (Mode == GameEditorMode.EditExisting)
        {
            await _catalogService.UpdateTitleAndCopyAsync(gameTitle, copy, tags, cancellationToken);
            SavedCopyId = copy.Id;
            return true;
        }

        SavedCopyId = await _catalogService.CreateGameWithCopyAsync(gameTitle, copy, tags, cancellationToken);
        return true;
    }

    private void PopulateFromExisting(CatalogRow existing, GameEditorMode mode)
    {
        Title = existing.Title;
        Platform = existing.Platform;
        Edition = existing.Edition;
        RegionRating = existing.RegionRating ?? string.Empty;
        Barcode = existing.Barcode ?? string.Empty;
        ReleaseDateText = existing.ReleaseDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
        Description = existing.Description ?? string.Empty;
        CoverArtFileName = existing.CoverArtFileName;
        PlayerCount = existing.PlayerCount ?? string.Empty;
        SinglePlayer = existing.SinglePlayer;
        MultiplayerMode = existing.MultiplayerMode;
        OnlineOnly = existing.OnlineOnly;
        OfflinePlayable = existing.OfflinePlayable;
        DownloadOrPatchRequired = existing.DownloadOrPatchRequired;
        AccountRequired = existing.AccountRequired;
        FormatIntegrity = existing.FormatIntegrity ?? string.Empty;
        DlcVoucherStatus = existing.DlcVoucherStatus ?? string.Empty;
        TrophyAchievementNotes = existing.TrophyAchievementNotes ?? string.Empty;
        BackwardCompatibilityNotes = existing.BackwardCompatibilityNotes ?? string.Empty;
        PreservationNotes = existing.PreservationNotes ?? string.Empty;
        DoesItPlayChecked = existing.DoesItPlayChecked;
        LastVerifiedDateText = existing.LastVerifiedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

        if (mode == GameEditorMode.EditExisting)
        {
            OwnershipStatus = existing.OwnershipStatus;
            CopyPurpose = existing.CopyPurpose;
            MediaRevision = existing.MediaRevision ?? string.Empty;
            HasMedia = existing.HasMedia;
            HasCase = existing.HasCase;
            HasCoverArt = existing.HasCoverArt;
            HasManual = existing.HasManual;
            HasInserts = existing.HasInserts;
            Condition = existing.Condition;
            PurchaseDateText = existing.PurchaseDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
            PurchaseStore = existing.PurchaseStore ?? string.Empty;
            PricePaidText = existing.PricePaidCents.HasValue
                ? (existing.PricePaidCents.Value / 100m).ToString("F2", CultureInfo.InvariantCulture)
                : string.Empty;
            PurchaseNotes = existing.PurchaseNotes ?? string.Empty;
            PlayStatus = existing.PlayStatus;
            TagsText = existing.TagsText;
            CopyNotes = existing.CopyNotes ?? string.Empty;
        }
        else
        {
            CopyPurpose = "Sealed Copy";
            Condition = CopyCondition.Sealed;
        }
    }

    private bool TryParseOptionalDate(string text, string fieldName, out DateOnly? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed))
        {
            result = parsed;
            return true;
        }

        ValidationError = $"{fieldName} must use YYYY-MM-DD format.";
        return false;
    }
}
