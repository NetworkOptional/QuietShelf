using CommunityToolkit.Mvvm.ComponentModel;

namespace QuietShelf.App.ViewModels;

public sealed partial class ConfirmActionViewModel : ObservableObject
{
    [ObservableProperty]
    private string _typedInput = string.Empty;

    public ConfirmActionViewModel(string title, string message, string expectedPhrase, string confirmButtonText)
    {
        Title = title;
        Message = message;
        ExpectedPhrase = expectedPhrase;
        ConfirmButtonText = confirmButtonText;
    }

    public string Title { get; }

    public string Message { get; }

    public string ExpectedPhrase { get; }

    public string ConfirmButtonText { get; }

    public string PromptHint => $"Type \"{ExpectedPhrase}\" to confirm:";

    public bool CanConfirm => string.Equals(TypedInput.Trim(), ExpectedPhrase, StringComparison.Ordinal);

    public string ConfirmTooltip => CanConfirm
        ? "Proceed with this action."
        : $"Type \"{ExpectedPhrase}\" exactly to enable confirmation.";

    partial void OnTypedInputChanged(string value)
    {
        OnPropertyChanged(nameof(CanConfirm));
        OnPropertyChanged(nameof(ConfirmTooltip));
    }
}
