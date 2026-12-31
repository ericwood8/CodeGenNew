using CodeGenNew.App.Services;
using CodeGenNew.App.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace CodeGenNew.App.Views;

/// <summary> The screen of one global variable; OK keeps it open until what was typed can be used. </summary>
public sealed partial class GlobalVariableDetailDialog : ContentDialog
{
    public GlobalVariableDetailViewModel ViewModel { get; }

    public GlobalVariableDetailDialog(GlobalVariableDetailViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        ContentDialogUx.Apply(this, primaryAccessKey: "O", closeAccessKey: "C");
    }

    private void OnOkClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) => args.Cancel = !ViewModel.TryAccept();
}
