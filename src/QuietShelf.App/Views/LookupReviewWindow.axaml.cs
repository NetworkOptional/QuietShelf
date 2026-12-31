using Avalonia.Controls;
using Avalonia.Interactivity;
using QuietShelf.App.ViewModels;

namespace QuietShelf.App.Views;

/// <summary>
/// Modal dialog allowing the user to approve or uncheck individual online lookup proposals before saving.
/// </summary>
public sealed partial class LookupReviewWindow : Window
{
    public LookupReviewWindow()
    {
        InitializeComponent();
    }

    private void OnSelectAllClicked(object? sender, RoutedEventArgs e)
    {
        SetAllProposals(true);
    }

    private void OnSelectNoneClicked(object? sender, RoutedEventArgs e)
    {
        SetAllProposals(false);
    }

    private void SetAllProposals(bool apply)
    {
        if (DataContext is not LookupReviewViewModel vm)
        {
            return;
        }

        foreach (LookupFieldProposal proposal in vm.Proposals)
        {
            proposal.ApplyField = apply;
        }
    }

    private void OnApplyClicked(object? sender, RoutedEventArgs e)
    {
        Close(true);
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
