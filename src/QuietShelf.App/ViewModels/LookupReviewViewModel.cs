using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.App.ViewModels;

/// <summary>
/// Represents one proposed field change from an online lookup, defaulting to unchecked when the user already entered a value.
/// </summary>
public sealed partial class LookupFieldProposal : ObservableObject
{
    public LookupFieldProposal(
        string fieldKey,
        string fieldLabel,
        string currentValue,
        string proposedValue,
        string sourceName,
        bool isCurrentEmpty)
    {
        FieldKey = fieldKey;
        FieldLabel = fieldLabel;
        CurrentValue = string.IsNullOrWhiteSpace(currentValue) ? "(empty)" : currentValue;
        ProposedValue = proposedValue;
        SourceName = sourceName;
        // Never overwrite user-edited fields by default: only pre-check empty/Unknown fields.
        _applyField = isCurrentEmpty;
    }

    public string FieldKey { get; }

    public string FieldLabel { get; }

    public string CurrentValue { get; }

    public string ProposedValue { get; }

    public string SourceName { get; }

    [ObservableProperty]
    private bool _applyField;
}

/// <summary>
/// Coordinates side-by-side review of UPCitemdb, DoesItPlay and Wikipedia lookup results before applying approved fields.
/// </summary>
public sealed class LookupReviewViewModel
{
    public LookupReviewViewModel(
        string titleQuery,
        PreservationLookupResult? preservation,
        GameMetadataLookupResult? metadata,
        GameEditorViewModel editor)
    {
        HeaderText = $"Review Online Lookup Results for \"{titleQuery}\"";
        PreservationResult = preservation;
        MetadataResult = metadata;

        var sources = new List<string>();
        if (metadata is not null)
        {
            sources.Add(metadata.SourceName);
            AddMetadataProposals(metadata, editor);
        }

        if (preservation is not null)
        {
            sources.Add(preservation.SourceName);
            AddPreservationProposals(preservation, editor);
        }

        Uri? coverUrl = metadata?.CoverImageUrl ?? preservation?.CoverImageUrl;
        if (coverUrl is not null)
        {
            ProposedCoverImageUrl = coverUrl;
            Proposals.Add(new LookupFieldProposal(
                "CoverArtImage",
                "Cover Art Image (import locally as sanitized PNG)",
                string.IsNullOrWhiteSpace(editor.CoverArtFileName) ? "(none)" : editor.CoverArtFileName,
                coverUrl.ToString(),
                metadata?.CoverImageUrl is not null ? metadata.SourceName : preservation!.SourceName,
                string.IsNullOrWhiteSpace(editor.CoverArtFileName)));
        }

        SummaryText = Proposals.Count == 0
            ? "No matching records were returned from the enabled open sources."
            : $"Sources checked: {string.Join(", ", sources)}. Existing user values are unchecked by default so nothing is overwritten without your approval.";
    }

    public string HeaderText { get; }

    public string SummaryText { get; }

    public PreservationLookupResult? PreservationResult { get; }

    public GameMetadataLookupResult? MetadataResult { get; }

    public Uri? ProposedCoverImageUrl { get; }

    public Uri? ApprovedCoverImageUrl =>
        Proposals.Any(p => p.FieldKey == "CoverArtImage" && p.ApplyField) ? ProposedCoverImageUrl : null;

    public ObservableCollection<LookupFieldProposal> Proposals { get; } = [];

    public bool HasProposals => Proposals.Count > 0;

    private void AddPreservationProposals(PreservationLookupResult result, GameEditorViewModel editor)
    {
        if (result.OfflinePlayable != PreservationStatus.Unknown)
        {
            Proposals.Add(new LookupFieldProposal(
                "OfflinePlayable",
                "Offline Playable",
                editor.OfflinePlayable.ToString(),
                result.OfflinePlayable.ToString(),
                result.SourceName,
                editor.OfflinePlayable == PreservationStatus.Unknown));
        }

        if (result.DownloadOrPatchRequired != PreservationStatus.Unknown)
        {
            Proposals.Add(new LookupFieldProposal(
                "DownloadOrPatchRequired",
                "Download / Patch Required",
                editor.DownloadOrPatchRequired.ToString(),
                result.DownloadOrPatchRequired.ToString(),
                result.SourceName,
                editor.DownloadOrPatchRequired == PreservationStatus.Unknown));
        }

        if (result.AccountRequired != PreservationStatus.Unknown)
        {
            Proposals.Add(new LookupFieldProposal(
                "AccountRequired",
                "Account Required",
                editor.AccountRequired.ToString(),
                result.AccountRequired.ToString(),
                result.SourceName,
                editor.AccountRequired == PreservationStatus.Unknown));
        }

        if (!string.IsNullOrWhiteSpace(result.RegionRating))
        {
            Proposals.Add(new LookupFieldProposal(
                "RegionRating",
                "Region / Rating",
                editor.RegionRating,
                result.RegionRating.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.RegionRating)));
        }

        if (!string.IsNullOrWhiteSpace(result.PlayerCount))
        {
            Proposals.Add(new LookupFieldProposal(
                "PlayerCount",
                "Player Count",
                editor.PlayerCount,
                result.PlayerCount.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.PlayerCount)));
        }

        if (result.MultiplayerMode.HasValue && result.MultiplayerMode.Value != editor.MultiplayerMode)
        {
            Proposals.Add(new LookupFieldProposal(
                "MultiplayerMode",
                "Multiplayer Mode",
                editor.MultiplayerMode.ToString(),
                result.MultiplayerMode.Value.ToString(),
                result.SourceName,
                editor.MultiplayerMode is MultiplayerMode.Unknown or MultiplayerMode.None));
        }

        if (!string.IsNullOrWhiteSpace(result.MediaRevision))
        {
            Proposals.Add(new LookupFieldProposal(
                "MediaRevision",
                "Media Revision",
                editor.MediaRevision,
                result.MediaRevision.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.MediaRevision)));
        }

        if (!string.IsNullOrWhiteSpace(result.DlcVoucherStatus))
        {
            Proposals.Add(new LookupFieldProposal(
                "DlcVoucherStatus",
                "DLC / Voucher Status",
                editor.DlcVoucherStatus,
                result.DlcVoucherStatus.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.DlcVoucherStatus)));
        }

        if (!string.IsNullOrWhiteSpace(result.TrophyAchievementNotes))
        {
            Proposals.Add(new LookupFieldProposal(
                "TrophyAchievementNotes",
                "Trophy / Achievement Notes",
                editor.TrophyAchievementNotes,
                result.TrophyAchievementNotes.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.TrophyAchievementNotes)));
        }

        if (!string.IsNullOrWhiteSpace(result.BackwardCompatibilityNotes))
        {
            Proposals.Add(new LookupFieldProposal(
                "BackwardCompatibilityNotes",
                "Backward Compatibility Notes",
                editor.BackwardCompatibilityNotes,
                result.BackwardCompatibilityNotes.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.BackwardCompatibilityNotes)));
        }

        if (result.LastVerifiedDate.HasValue)
        {
            string dateText = result.LastVerifiedDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Proposals.Add(new LookupFieldProposal(
                "LastVerifiedDate",
                "Last Verified Date",
                editor.LastVerifiedDateText,
                dateText,
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.LastVerifiedDateText)));
        }

        if (!string.IsNullOrWhiteSpace(result.Notes))
        {
            Proposals.Add(new LookupFieldProposal(
                "PreservationNotes",
                "Preservation Notes",
                editor.PreservationNotes,
                result.Notes.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.PreservationNotes)));
        }

        Proposals.Add(new LookupFieldProposal(
            "DoesItPlayChecked",
            "Cross-checked on DoesItPlay.org",
            editor.DoesItPlayChecked ? "Yes" : "No",
            "Yes",
            result.SourceName,
            !editor.DoesItPlayChecked));
    }

    private void AddMetadataProposals(GameMetadataLookupResult result, GameEditorViewModel editor)
    {
        if (!string.IsNullOrWhiteSpace(result.Title) &&
            !string.Equals(result.Title.Trim(), editor.Title.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            Proposals.Add(new LookupFieldProposal(
                "Title",
                "Title",
                editor.Title,
                result.Title.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.Title)));
        }

        if (result.Platform.HasValue && result.Platform.Value != editor.Platform)
        {
            Proposals.Add(new LookupFieldProposal(
                "Platform",
                "Platform",
                editor.Platform.ToString(),
                result.Platform.Value.ToString(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.Title)));
        }

        if (!string.IsNullOrWhiteSpace(result.Edition) &&
            !string.Equals(result.Edition.Trim(), editor.Edition.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            Proposals.Add(new LookupFieldProposal(
                "Edition",
                "Edition",
                editor.Edition,
                result.Edition.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.Edition) ||
                string.Equals(editor.Edition.Trim(), "Standard", StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(result.Description))
        {
            Proposals.Add(new LookupFieldProposal(
                "Description",
                "Description",
                editor.Description,
                result.Description.Trim(),
                result.SourceName,
                string.IsNullOrWhiteSpace(editor.Description)));
        }
    }

    public int ApplyApprovedTo(GameEditorViewModel editor)
    {
        int applied = 0;
        foreach (LookupFieldProposal p in Proposals.Where(x => x.ApplyField))
        {
            switch (p.FieldKey)
            {
                case "OfflinePlayable" when PreservationResult is not null:
                    editor.OfflinePlayable = PreservationResult.OfflinePlayable;
                    applied++;
                    break;
                case "DownloadOrPatchRequired" when PreservationResult is not null:
                    editor.DownloadOrPatchRequired = PreservationResult.DownloadOrPatchRequired;
                    applied++;
                    break;
                case "AccountRequired" when PreservationResult is not null:
                    editor.AccountRequired = PreservationResult.AccountRequired;
                    applied++;
                    break;
                case "RegionRating" when PreservationResult?.RegionRating is not null:
                    editor.RegionRating = PreservationResult.RegionRating.Trim();
                    applied++;
                    break;
                case "PlayerCount" when PreservationResult?.PlayerCount is not null:
                    editor.PlayerCount = PreservationResult.PlayerCount.Trim();
                    applied++;
                    break;
                case "MultiplayerMode" when PreservationResult?.MultiplayerMode is not null:
                    editor.MultiplayerMode = PreservationResult.MultiplayerMode.Value;
                    applied++;
                    break;
                case "MediaRevision" when PreservationResult?.MediaRevision is not null:
                    editor.MediaRevision = PreservationResult.MediaRevision.Trim();
                    applied++;
                    break;
                case "DlcVoucherStatus" when PreservationResult?.DlcVoucherStatus is not null:
                    editor.DlcVoucherStatus = PreservationResult.DlcVoucherStatus.Trim();
                    applied++;
                    break;
                case "TrophyAchievementNotes" when PreservationResult?.TrophyAchievementNotes is not null:
                    editor.TrophyAchievementNotes = PreservationResult.TrophyAchievementNotes.Trim();
                    applied++;
                    break;
                case "BackwardCompatibilityNotes" when PreservationResult?.BackwardCompatibilityNotes is not null:
                    editor.BackwardCompatibilityNotes = PreservationResult.BackwardCompatibilityNotes.Trim();
                    applied++;
                    break;
                case "LastVerifiedDate" when PreservationResult?.LastVerifiedDate is not null:
                    editor.LastVerifiedDateText = PreservationResult.LastVerifiedDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    applied++;
                    break;
                case "PreservationNotes" when PreservationResult?.Notes is not null:
                    editor.PreservationNotes = PreservationResult.Notes.Trim();
                    applied++;
                    break;
                case "DoesItPlayChecked":
                    editor.DoesItPlayChecked = true;
                    applied++;
                    break;
                case "Title" when MetadataResult?.Title is not null:
                    editor.Title = MetadataResult.Title.Trim();
                    applied++;
                    break;
                case "Platform" when MetadataResult?.Platform is not null:
                    editor.Platform = MetadataResult.Platform.Value;
                    applied++;
                    break;
                case "Edition" when MetadataResult?.Edition is not null:
                    editor.Edition = MetadataResult.Edition.Trim();
                    applied++;
                    break;
                case "Description" when MetadataResult?.Description is not null:
                    editor.Description = MetadataResult.Description.Trim();
                    applied++;
                    break;
            }
        }

        return applied;
    }
}
