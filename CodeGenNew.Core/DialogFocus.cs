namespace CodeGenNew.Core;

/// <summary> Puts the cursor in the first box of an edit dialog the person can type in (WinUI3 and Uno): a ContentDialog gives the focus to its default button, so the dialog looks for the first
/// enabled, visible box that is not read-only once it has opened. </summary>
public static class DialogFocus
{
    /// <summary> Appended to the constructor's <c>Loaded</c> line. </summary>
    public const string OpenedLine = " Opened += async (_, _) => { await System.Threading.Tasks.Task.Delay(200); FocusFirstField(); };";

    /// <summary> The method (four spaces in) that finds the first box and focuses it, after a blank line. </summary>
    public const string Method = """

    // The cursor starts in the first box the person can type in, not on the Save button.
    private void FocusFirstField()
    {
        static bool IsBox(Microsoft.UI.Xaml.Controls.Control control) => control is Microsoft.UI.Xaml.Controls.TextBox { IsReadOnly: false } or Microsoft.UI.Xaml.Controls.ComboBox or Microsoft.UI.Xaml.Controls.NumberBox
            or Microsoft.UI.Xaml.Controls.CalendarDatePicker or Microsoft.UI.Xaml.Controls.CheckBox or Microsoft.UI.Xaml.Controls.PasswordBox;
        Microsoft.UI.Xaml.Controls.Control? Find(Microsoft.UI.Xaml.DependencyObject parent)
        {
            for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is Microsoft.UI.Xaml.UIElement { Visibility: Microsoft.UI.Xaml.Visibility.Collapsed })
                    continue;
                if (child is Microsoft.UI.Xaml.Controls.Control { IsEnabled: true } control && IsBox(control))
                    return control;
                if (Find(child) is { } inner)
                    return inner;
            }
            return null;
        }
        // a person who has already started in a box keeps it
        if (XamlRoot is not null && Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(XamlRoot) is Microsoft.UI.Xaml.Controls.Control { } current && IsBox(current))
            return;
        Find(this)?.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
    }

""";
}
