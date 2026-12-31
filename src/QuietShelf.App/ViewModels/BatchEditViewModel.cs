using CommunityToolkit.Mvvm.ComponentModel;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Models;

namespace QuietShelf.App.ViewModels;

/// <summary>
/// MVVM view model for applying optional ownership, condition, play status or tag updates across multiple selected copies.
/// </summary>
public sealed partial class BatchEditViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _applyOwnership;

    [ObservableProperty]
    private OwnershipStatus _ownershipStatus = OwnershipStatus.Owned;

    [ObservableProperty]
    private bool _applyPlayStatus;

    [ObservableProperty]
    private PlayStatus _playStatus = PlayStatus.Unplayed;

    [ObservableProperty]
    private bool _applyCondition;

    [ObservableProperty]
    private CopyCondition _condition = CopyCondition.Good;

    [ObservableProperty]
    private bool _applyOfflinePlayable;

    [ObservableProperty]
    private PreservationStatus _offlinePlayable = PreservationStatus.Yes;

    [ObservableProperty]
    private bool _applyDownloadRequired;

    [ObservableProperty]
    private PreservationStatus _downloadOrPatchRequired = PreservationStatus.No;

    [ObservableProperty]
    private bool _applyAccountRequired;

    [ObservableProperty]
    private PreservationStatus _accountRequired = PreservationStatus.No;

    [ObservableProperty]
    private bool _applyDoesItPlayChecked;

    [ObservableProperty]
    private bool _doesItPlayChecked = true;

    [ObservableProperty]
    private string _addTagName = string.Empty;

    [ObservableProperty]
    private string _removeTagName = string.Empty;

    public BatchEditViewModel(int selectedCount)
    {
        SelectedCount = selectedCount;
    }

    public int SelectedCount { get; }

    public string HeaderText => $"Apply changes to {SelectedCount} selected copies";

    public IReadOnlyList<OwnershipStatus> OwnershipOptions { get; } = Enum.GetValues<OwnershipStatus>();

    public IReadOnlyList<PlayStatus> PlayStatusOptions { get; } = Enum.GetValues<PlayStatus>();

    public IReadOnlyList<CopyCondition> ConditionOptions { get; } = Enum.GetValues<CopyCondition>();

    public IReadOnlyList<PreservationStatus> PreservationOptions { get; } = Enum.GetValues<PreservationStatus>();

    public BatchCopyUpdate BuildUpdate()
    {
        return new BatchCopyUpdate(
            OwnershipStatus: ApplyOwnership ? OwnershipStatus : null,
            PlayStatus: ApplyPlayStatus ? PlayStatus : null,
            Condition: ApplyCondition ? Condition : null,
            OfflinePlayable: ApplyOfflinePlayable ? OfflinePlayable : null,
            DownloadOrPatchRequired: ApplyDownloadRequired ? DownloadOrPatchRequired : null,
            AccountRequired: ApplyAccountRequired ? AccountRequired : null,
            DoesItPlayChecked: ApplyDoesItPlayChecked ? DoesItPlayChecked : null,
            AddTagName: string.IsNullOrWhiteSpace(AddTagName) ? null : AddTagName.Trim(),
            RemoveTagName: string.IsNullOrWhiteSpace(RemoveTagName) ? null : RemoveTagName.Trim());
    }
}
