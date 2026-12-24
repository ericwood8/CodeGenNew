using System.Text;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Desktop;

/// <summary> Phone, email and web address boxes, address blocks and the choices a new row starts with, in a desktop dialog (WinUI3 and Uno). The behaviour is in the generated <c>ContactField</c> and <c>OptionalField</c>
/// classes, attached to ordinary XAML controls so their headers and bindings stay as they are. </summary>
public static class DesktopContact
{
    private const string Prefix = "contact";

    /// <summary> The attribute that makes a text box a phone, email or web address box (a leading space), or empty. </summary>
    public static string KindAttribute(ColumnModel column, ProjectSettings project, string table)
    {
        string? kind = ContactFields.ComponentOf(column, project, table) switch
        {
            ContactFields.Phone => "Phone",
            ContactFields.Email => "Email",
            ContactFields.Url => "Url",
            ContactFields.Zip => "Zip",
            _ => null
        };
        return kind is null ? "" : $" {Prefix}:ContactField.Kind=\"{kind}\"";
    }

    /// <summary> The element name of the generated switch. </summary>
    public const string Switch = Prefix + ":StatusSwitch";

    /// <summary> The namespace declaration a dialog's root element needs (a line break and four spaces in front), or empty when its form uses none of the classes. </summary>
    public static string Xmlns(FormModel form, ProjectSettings project, string viewNamespace)
    {
        string table = form.Table.TableName;
        bool used = form.Columns.Any(c => KindAttribute(c, project, table).Length > 0 || form.Field(c).IsToggleSwitchValue)
            || AddressBlocks.For(form.Columns, project, table).Any(g => g.Parts.Any(p => p.Part == "line2"));
        return used ? $"\n    xmlns:{Prefix}=\"using:{viewNamespace}\"" : "";
    }

    /// <summary> A field that stays behind a button until it is asked for or holds something. </summary>
    public static string Optional(string label, string field) =>
        $"            <StackPanel {Prefix}:OptionalField.Label=\"{System.Security.SecurityElement.Escape(label)}\">\n{field}            </StackPanel>\n";

    /// <summary> The country field of an address, marked so the zip box beside it can find it. </summary>
    public static string Country(string field) =>
        $"            <StackPanel {Prefix}:ContactField.IsCountry=\"True\">\n{field}            </StackPanel>\n";

    /// <summary> The fields of one address under its heading, in a bordered box. </summary>
    public static string Block(string legend, string fields) =>
        "            <Border BorderBrush=\"{ThemeResource ControlStrokeColorDefaultBrush}\" BorderThickness=\"1\" CornerRadius=\"6\" Padding=\"12,8,12,12\">\n"
        + "            <StackPanel Spacing=\"12\">\n"
        + $"            <TextBlock Text=\"{System.Security.SecurityElement.Escape(legend)}\" FontWeight=\"Bold\" />\n"
        + fields
        + "            </StackPanel>\n"
        + "            </Border>\n";

    /// <summary> The generated <c>ContactField</c> class, the same text for WinUI3 and Uno. </summary>
    public static string ContactClass(string viewNamespace) => $$"""
        using System.Text.RegularExpressions;
        using Microsoft.UI.Xaml;
        using Microsoft.UI.Xaml.Controls;
        using Microsoft.UI.Xaml.Input;

        namespace {{viewNamespace}};

        public enum ContactKind { None, Phone, Email, Url, Zip }

        /// <summary> Makes a TextBox a phone, email, web address or zip code box: the matching keyboard, the value tidied as it is typed or left, and under the box a link that calls, writes or opens it. </summary>
        public static class ContactField
        {
            private static readonly Dictionary<string, string> Typos = new()
            {
                ["gmial.com"] = "gmail.com", ["gmai.com"] = "gmail.com", ["gmail.con"] = "gmail.com", ["gnail.com"] = "gmail.com", ["yaho.com"] = "yahoo.com", ["yahoo.con"] = "yahoo.com",
                ["outlok.com"] = "outlook.com", ["outlook.con"] = "outlook.com", ["hotmial.com"] = "hotmail.com", ["hotmail.con"] = "hotmail.com", ["iclod.com"] = "icloud.com"
            };

            public static readonly DependencyProperty KindProperty =
                DependencyProperty.RegisterAttached("Kind", typeof(ContactKind), typeof(ContactField), new PropertyMetadata(ContactKind.None, OnKindChanged));

            // zip codes are digits and hyphens here (blank is the default country); elsewhere a postal code may hold letters
            private static readonly string[] DigitCountries = [{{AddressBlocks.DigitZipCountryItems('"')}}];

            /// <summary> Marks the panel that holds the country field of an address. </summary>
            public static readonly DependencyProperty IsCountryProperty =
                DependencyProperty.RegisterAttached("IsCountry", typeof(bool), typeof(ContactField), new PropertyMetadata(false));

            public static bool GetIsCountry(FrameworkElement panel) => (bool)panel.GetValue(IsCountryProperty);

            public static void SetIsCountry(FrameworkElement panel, bool value) => panel.SetValue(IsCountryProperty, value);

            public static ContactKind GetKind(TextBox box) => (ContactKind)box.GetValue(KindProperty);

            public static void SetKind(TextBox box, ContactKind value) => box.SetValue(KindProperty, value);

            private static void OnKindChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
            {
                if (target is not TextBox box || args.NewValue is not ContactKind kind || kind == ContactKind.None)
                    return;
                var scope = new InputScope();
                scope.Names.Add(new InputScopeName(kind == ContactKind.Zip ? InputScopeNameValue.Number : kind == ContactKind.Phone ? InputScopeNameValue.TelephoneNumber : kind == ContactKind.Email ? InputScopeNameValue.EmailSmtpAddress : InputScopeNameValue.Url));
                box.InputScope = scope;
                box.IsSpellCheckEnabled = false;
                if (string.IsNullOrEmpty(box.PlaceholderText))
                    box.PlaceholderText = kind == ContactKind.Zip ? "12345" : kind == ContactKind.Phone ? "(555) 555-0100" : kind == ContactKind.Email ? "name@example.com" : "https://example.com";

                string entered = "", last = box.Text;
                int length = 0;
                box.GotFocus += (_, _) =>
                {
                    entered = box.Text;
                    if (kind != ContactKind.Zip)
                        return;
                    bool digits = TakesDigits(box);
                    var keys = new InputScope();
                    keys.Names.Add(new InputScopeName(digits ? InputScopeNameValue.Number : InputScopeNameValue.Default));
                    box.InputScope = keys;
                    box.PlaceholderText = digits ? "12345" : "";
                };
                box.TextChanged += (_, _) =>
                {
                    bool typed = box.FocusState != FocusState.Unfocused && box.Text.Length > length;
                    length = box.Text.Length;
                    // a stored value with letters is left alone until it is cleared
                    if (kind == ContactKind.Zip && box.FocusState != FocusState.Unfocused && TakesDigits(box) && !IsZip(box.Text) && IsZip(last))
                        Put(box, Regex.Replace(box.Text, "[^0-9-]", ""));
                    last = box.Text;
                    if (kind == ContactKind.Phone && typed && box.SelectionStart == box.Text.Length)
                        Put(box, FormatPhone(box.Text));
                    Describe(box, kind);
                };
                // the attached property is set while the XAML loads, so this runs before the binding takes the text on LostFocus
                box.LostFocus += (_, _) =>
                {
                    if (box.IsReadOnly)
                        return;
                    if (kind == ContactKind.Email)
                    {
                        string[] parts = box.Text.Trim().Split('@');
                        Put(box, parts.Length == 2 ? parts[0] + "@" + parts[1].ToLowerInvariant() : box.Text.Trim());
                    }
                    else if (kind != ContactKind.Zip && box.Text != entered)   // a value nobody touched is left as stored; a pasted one is tidied here
                        Put(box, kind == ContactKind.Phone ? FormatPhone(box.Text) : WithScheme(box.Text));
                };
            }

            private static bool IsZip(string text) => Regex.IsMatch(text, "^[0-9-]*$");

            // Whether the country chosen in the same address takes digits only. An address without a country does.
            private static bool TakesDigits(TextBox box)
            {
                FrameworkElement block = box;
                while (block.Parent is FrameworkElement parent && parent is not Border)
                    block = parent;
                string country = block.Parent is Border ? CountryText(block, false) ?? "" : "";
                return DigitCountries.Contains(country.Replace(".", "").Trim().ToLowerInvariant());
            }

            private static string? CountryText(object element, bool inCountry)
            {
                inCountry |= element is FrameworkElement marked && GetIsCountry(marked);
                switch (element)
                {
                    case TextBox text when inCountry:
                        return text.Text;
                    case AutoSuggestBox suggest when inCountry:
                        return suggest.Text;
                    case ComboBox list when inCountry:
                        object? item = list.SelectedItem;
                        return item is null || list.DisplayMemberPath.Length == 0 ? item?.ToString() : item.GetType().GetProperty(list.DisplayMemberPath)?.GetValue(item)?.ToString();
                    case Panel panel:
                        return panel.Children.Select(child => CountryText(child, inCountry)).FirstOrDefault(found => found is not null);
                    default:
                        return null;
                }
            }

            private static void Put(TextBox box, string text)
            {
                if (text == box.Text || (box.MaxLength > 0 && text.Length > box.MaxLength))
                    return;
                box.Text = text;
                box.SelectionStart = text.Length;
            }

            /// <summary> (972) 555-1234 while a North American number is typed; a number that starts with + or has more than ten digits is left as typed. </summary>
            public static string FormatPhone(string text)
            {
                if (!Regex.IsMatch(text, @"^[0-9\s().-]*$"))
                    return text;
                string digits = Regex.Replace(text, "[^0-9]", "");
                if (digits.Length is > 10 or < 4 || digits.StartsWith('1'))
                    return text;
                string area = $"({digits[..3]}) {digits[3..Math.Min(6, digits.Length)]}";
                return digits.Length > 6 ? $"{area}-{digits[6..]}" : area;
            }

            /// <summary> https:// in front of a bare domain; other text is left as typed. </summary>
            public static string WithScheme(string value)
            {
                string text = value.Trim();
                return Regex.IsMatch(text, @"^[^\s/:@]+\.[a-z]{2,}(:[0-9]+)?([/?#]\S*)?$", RegexOptions.IgnoreCase) ? "https://" + text : text;
            }

            /// <summary> The address with its likely typo in the domain put right, or null when it looks fine. </summary>
            public static string? SuggestEmail(string value)
            {
                int at = value.LastIndexOf('@');
                return at > 0 && Typos.TryGetValue(value[(at + 1)..].ToLowerInvariant(), out var domain) ? value[..(at + 1)] + domain : null;
            }

            private static void Describe(TextBox box, ContactKind kind)
            {
                if (kind == ContactKind.Zip)
                    return;
                string text = box.Text;
                string? link = kind switch
                {
                    ContactKind.Phone => text.Count(char.IsDigit) >= 7 ? "tel:" + Regex.Replace(text, "[^0-9+]", "") : null,
                    ContactKind.Email => text.Contains('@') ? "mailto:" + text : null,
                    _ => Regex.IsMatch(text, @"^https?://\S+$", RegexOptions.IgnoreCase) ? text : null
                };
                var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                if (link is not null && Uri.TryCreate(link, UriKind.Absolute, out var uri))
                {
                    line.Children.Add(new FontIcon { Glyph = kind == ContactKind.Phone ? "\uE717" : kind == ContactKind.Email ? "\uE715" : "\uE774", FontSize = 14, Opacity = 0.6 });
                    line.Children.Add(new HyperlinkButton { Content = kind == ContactKind.Phone ? "Call" : kind == ContactKind.Email ? "Write" : "Open", NavigateUri = uri, Padding = new Thickness(0) });
                }
                if (kind == ContactKind.Email && SuggestEmail(text) is { } suggestion)
                {
                    var fix = new HyperlinkButton { Content = $"Did you mean {suggestion}?", Padding = new Thickness(0) };
                    fix.Click += (_, _) =>
                    {
                        box.Focus(FocusState.Programmatic);
                        box.Text = suggestion;
                    };
                    line.Children.Add(fix);
                }
                box.Description = line.Children.Count > 0 ? line : null;
            }
        }

        """;

    /// <summary> The generated <c>OptionalField</c> class, the same text for WinUI3 and Uno. </summary>
    public static string OptionalClass(string viewNamespace) => $$"""
        using Microsoft.UI.Xaml;
        using Microsoft.UI.Xaml.Controls;

        namespace {{viewNamespace}};

        /// <summary> A panel whose text box stays behind an "+ Add" button while it is empty (the second line of an address). </summary>
        public static class OptionalField
        {
            public static readonly DependencyProperty LabelProperty =
                DependencyProperty.RegisterAttached("Label", typeof(string), typeof(OptionalField), new PropertyMetadata(null, OnLabelChanged));

            public static string GetLabel(Panel panel) => (string)panel.GetValue(LabelProperty);

            public static void SetLabel(Panel panel, string value) => panel.SetValue(LabelProperty, value);

            private static void OnLabelChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
            {
                if (target is Panel panel)
                    panel.Loaded += OnLoaded;
            }

            private static void OnLoaded(object sender, RoutedEventArgs args)
            {
                var panel = (Panel)sender;
                panel.Loaded -= OnLoaded;
                if (Find(panel) is not { } box || box.Text.Length > 0)
                    return;
                var hidden = panel.Children.Select(c => (Element: c, c.Visibility)).ToList();
                var button = new HyperlinkButton { Content = "+ Add " + GetLabel(panel), Padding = new Thickness(0) };
                bool open = false;
                void Show()
                {
                    if (open)
                        return;
                    open = true;
                    foreach (var (element, visibility) in hidden)
                        element.Visibility = visibility;
                    panel.Children.Remove(button);
                }
                foreach (var (element, _) in hidden)
                    element.Visibility = Visibility.Collapsed;
                panel.Children.Add(button);
                button.Click += (_, _) =>
                {
                    Show();
                    box.UpdateLayout();
                    box.Focus(FocusState.Programmatic);
                };
                box.TextChanged += (_, _) => { if (box.Text.Length > 0) Show(); };   // a value that arrives after the dialog opened
            }

            private static TextBox? Find(object element) => element switch
            {
                TextBox box => box,
                ContentControl content => content.Content is { } inner ? Find(inner) : null,
                Panel panel => panel.Children.Select(Find).FirstOrDefault(b => b is not null),
                _ => null
            };
        }

        """;

    /// <summary> The generated <c>StatusSwitch</c> class, the same text for WinUI3 and Uno. </summary>
    public static string SwitchClass(string viewNamespace) => $$"""
        using Microsoft.UI;
        using Microsoft.UI.Xaml;
        using Microsoft.UI.Xaml.Automation;
        using Microsoft.UI.Xaml.Controls;
        using Microsoft.UI.Xaml.Controls.Primitives;
        using Microsoft.UI.Xaml.Media;

        namespace {{viewNamespace}};

        /// <summary> A yes/no switch with a mark in its knob: blue when on and grey when off; with <see cref="ActiveColors"/> green with a check when on and red with a cross when off. </summary>
        public sealed class StatusSwitch : ToggleButton
        {
            private static readonly SolidColorBrush Blue = Brush(0x25, 0x63, 0xEB), Green = Brush(0x2E, 0x9B, 0x2E), Red = Brush(0xD9, 0x41, 0x41), Grey = Brush(0x8A, 0x8A, 0x8A), White = Brush(0xFF, 0xFF, 0xFF);

            private readonly TextBlock _header = new() { Visibility = Visibility.Collapsed };
            private readonly Border _track = new() { Width = 44, Height = 24, CornerRadius = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Left };
            private readonly Border _knob = new() { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = White, Margin = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Left };
            private readonly TextBlock _mark = new() { FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

            public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(
                nameof(Header), typeof(string), typeof(StatusSwitch), new PropertyMetadata("", (d, _) => ((StatusSwitch)d).Draw()));

            public static readonly DependencyProperty ActiveColorsProperty = DependencyProperty.Register(
                nameof(ActiveColors), typeof(bool), typeof(StatusSwitch), new PropertyMetadata(false, (d, _) => ((StatusSwitch)d).Draw()));

            public string Header
            {
                get => (string)GetValue(HeaderProperty);
                set => SetValue(HeaderProperty, value);
            }

            public bool ActiveColors
            {
                get => (bool)GetValue(ActiveColorsProperty);
                set => SetValue(ActiveColorsProperty, value);
            }

            public StatusSwitch()
            {
                // the button's own face stays clear in every state: only the track and knob show
                var clear = new SolidColorBrush(Colors.Transparent);
                foreach (var part in new[] { "Background", "BorderBrush" })
                    foreach (var state in new[] { "", "PointerOver", "Pressed", "Disabled", "Checked", "CheckedPointerOver", "CheckedPressed", "CheckedDisabled" })
                        Resources[$"ToggleButton{part}{state}"] = clear;
                // the label keeps the ordinary text color; the button would turn it white when checked
                if (Application.Current.Resources.TryGetValue("TextFillColorPrimaryBrush", out var ink))
                    foreach (var state in new[] { "", "PointerOver", "Pressed", "Checked", "CheckedPointerOver", "CheckedPressed" })
                        Resources[$"ToggleButtonForeground{state}"] = ink;
                Padding = new Thickness(0);
                BorderThickness = new Thickness(0);
                MinWidth = 0;
                HorizontalAlignment = HorizontalAlignment.Left;
                _knob.Child = _mark;
                _track.Child = _knob;
                var panel = new StackPanel { Spacing = 4 };
                panel.Children.Add(_header);
                panel.Children.Add(_track);
                Content = panel;
                RegisterPropertyChangedCallback(IsCheckedProperty, (_, _) => Draw());
                IsEnabledChanged += (_, _) => Draw();
                Draw();
            }

            private void Draw()
            {
                bool on = IsChecked == true;
                _header.Text = Header;
                _header.Visibility = string.IsNullOrEmpty(Header) ? Visibility.Collapsed : Visibility.Visible;
                AutomationProperties.SetName(this, Header);
                var color = ActiveColors ? (on ? Green : Red) : (on ? Blue : Grey);
                _track.Background = color;
                _knob.Margin = new Thickness(on ? 22 : 2, 2, 2, 2);
                _mark.Text = on ? "\u2713" : ActiveColors ? "\u2715" : "";
                _mark.Foreground = color;
                Opacity = IsEnabled ? 1 : 0.5;
            }

            private static SolidColorBrush Brush(byte r, byte g, byte b) => new(Windows.UI.Color.FromArgb(0xFF, r, g, b));
        }

        /// <summary> A cell's text; "Active" and "Inactive" show as a green and a red pill. </summary>
        public sealed class StatusCell : Grid
        {
            private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush Green = Brush(0xFF, 0x2E, 0x9B, 0x2E), Red = Brush(0xFF, 0xD9, 0x41, 0x41), GreenFill = Brush(0x22, 0x2E, 0x9B, 0x2E), RedFill = Brush(0x22, 0xD9, 0x41, 0x41);

            private readonly TextBlock _text = new();

            public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
                nameof(Text), typeof(string), typeof(StatusCell), new PropertyMetadata("", (d, _) => ((StatusCell)d).Show()));

            public string Text
            {
                get => (string)GetValue(TextProperty);
                set => SetValue(TextProperty, value);
            }

            private readonly Border _box = new();

            public StatusCell()
            {
                _box.Child = _text;
                Children.Add(_box);
            }

            private void Show()
            {
                _text.Text = Text ?? "";
                bool pill = Text is "Active" or "Inactive", on = Text == "Active";
                _box.HorizontalAlignment = pill ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
                _box.BorderThickness = new Thickness(pill ? 1 : 0);
                _box.Padding = pill ? new Thickness(10, 1, 10, 2) : new Thickness(0);
                _box.CornerRadius = new CornerRadius(pill ? 11 : 0);
                _box.BorderBrush = pill ? (on ? Green : Red) : null;
                _box.Background = pill ? (on ? GreenFill : RedFill) : null;
                _text.FontWeight = pill ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal;
                if (pill)
                    _text.Foreground = on ? Green : Red;
                else
                    _text.ClearValue(TextBlock.ForegroundProperty);
            }

            private static Microsoft.UI.Xaml.Media.SolidColorBrush Brush(byte a, byte r, byte g, byte b) => new(Windows.UI.Color.FromArgb(a, r, g, b));
        }

        """;

    /// <summary> The lines after a drop-down's options are filled that start a new row on the named entry (eight spaces in). </summary>
    public static string PickLines(FormModel form, IReadOnlyList<ColumnModel> columns, string options)
    {
        var o = new StringBuilder();
        foreach (var pick in form.AddPicks.Where(p => columns.Contains(p.Column)))
        {
            string chosen = "picked" + pick.Column.Name;
            o.Append($"        if (_editing is null && {options}.FirstOrDefault(o => o.Text == \"{CSharpText.Escape(pick.Name)}\") is {{ }} {chosen})\n")
             .Append($"            {pick.Column.Name} = {chosen}.Id;\n");
        }
        return o.ToString();
    }
}
