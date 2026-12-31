using CodeGenNew.App.Services;
using CodeGenNew.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CodeGenNew.App.Views;

/// <summary> The grid of a project's global variables. New and Edit close it with <see cref="EditRequested"/> set, because only one ContentDialog can be open: the caller shows the screen of the
/// variable and then this one again, over the same view model. </summary>
public sealed partial class GlobalVariablesDialog : ContentDialog
{
    public GlobalVariablesViewModel ViewModel { get; }

    public bool EditRequested { get; private set; }

    /// <summary> The row to edit, or null for a new variable. </summary>
    public GlobalVariableRowViewModel? Editing { get; private set; }

    public GlobalVariablesDialog(GlobalVariablesViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        ContentDialogUx.Apply(this, primaryAccessKey: "S", closeAccessKey: "C");
    }

    private void Edit(GlobalVariableRowViewModel? row)
    {
        Editing = row;
        EditRequested = true;
        Hide();
    }

    private void OnNewClick(object sender, RoutedEventArgs e) => Edit(null);

    private void OnEditClick(object sender, RoutedEventArgs e) => Edit(ViewModel.Selected);

    private void OnRowDoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { DataContext: GlobalVariableRowViewModel row })
            Edit(row);
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e) => ViewModel.DeleteSelected();

    private void OnSaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) => args.Cancel = !ViewModel.TrySave();
}
