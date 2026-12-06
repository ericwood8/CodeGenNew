using CodeGenNew.Core.Api;

namespace CodeGenNew.Core.Quoting;

/// <summary> The Request a Quote button of the desktop apps (<c>QuoteRequestTable</c>): the Details flyout of a product gets a button that opens a form in a dialog. WinUI3 writes the quote through its own database context with the same checks as the API
/// (<see cref="QuoteIntakeWriter.Save"/>), so it needs a quote table of <c>QuoteTables</c>; Uno posts to the API and has no place to draw a bot check box, so a project with <c>QuoteRequestBotCheck</c> gets no button there. </summary>
public sealed record QuoteDesktopPlan(QuoteFormShape Form, QuoteIntakeShape? Intake, string Stack);

public static class QuoteRequestDesktop
{
    public const string ContractName = "IQuoteRequests";
    public const string ServiceName = "QuoteRequestService";
    public const string ClientName = "QuoteRequestClient";
    public const string DialogName = "QuoteRequestDialog";
    public const string ThanksTitle = "Request sent";

    public static QuoteDesktopPlan? For(DatabaseModel database, ProjectSettings project, string stack)
    {
        if (QuoteRequestPlan.For(project) is not { } form)
            return null;
        if (stack == "WinUI3")
            return QuoteIntakePlan.For(database, project) is { } intake ? new QuoteDesktopPlan(form, intake, stack) : null;
        return form.Bot is null ? new QuoteDesktopPlan(form, null, stack) : null;
    }

    /// <summary> The same plan for a template that has only the table it runs for: the database is the one the project remembered. </summary>
    public static QuoteDesktopPlan? For(ProjectSettings project, string stack) => Rate.RatePlan.Remembered(project) is { } database ? For(database, project, stack) : null;

    private const string Usings = """
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

""";

    /// <summary> The contract the dialog calls: the answer is null when the request was kept, else the sentence that says why not. </summary>
    public static string Contract(string ns, string extraUsings) => $$"""
{{Usings}}{{extraUsings}}
namespace {{ns}};

{{QuoteIntakeWriter.BodyRecord}}
/// <summary> Sends a Request a Quote form; the answer is null when it was kept, else the sentence that says why not. </summary>
public interface {{ContractName}}
{
    Task<string?> SendAsync(QuoteRequestBody body);
}

""";

    /// <summary> The service of WinUI3: the quote is written through the database context of the app. </summary>
    public static string Service(QuoteDesktopPlan plan, string ns, string contextType, string extraUsings) => $$"""
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
{{extraUsings}}
namespace {{ns}};

/// <summary> Writes the quote a Request a Quote form asks for, with the checks of the API route: a quote with the status requested, no customer and a line for the product. </summary>
public sealed class {{ServiceName}}({{contextType}} context) : {{ContractName}}
{
    // an empty or blank value is no value; the rest is cut to the column
    private static string? Cut(string? value, int max)
    {
        string? text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text.Length > max ? text[..max] : text;
    }

    public async Task<string?> SendAsync(QuoteRequestBody body)
    {
{{QuoteIntakeWriter.Save(plan.Intake!, "null", "body", desktop: true)}}    }
}

""";

    /// <summary> The client of Uno: the request is posted to the API. </summary>
    public static string Client(QuoteDesktopPlan plan, string ns, string extraUsings) => $$"""
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
{{extraUsings}}
namespace {{ns}};

/// <summary> Posts a Request a Quote form to the API. </summary>
public sealed class {{ClientName}}(HttpClient http) : {{ContractName}}
{
    public async Task<string?> SendAsync(QuoteRequestBody body)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("{{plan.Form.Path}}", body);
            if (response.IsSuccessStatusCode)
                return null;
            try
            {
                var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
                if (answer.TryGetProperty("detail", out var detail) && detail.GetString() is { Length: > 0 } sentence)
                    return sentence;
            }
            catch (JsonException)
            {
            }
            return "{{QuoteRequestWords.FailedText}}";
        }
        catch (HttpRequestException)
        {
            return "{{QuoteRequestWords.FailedText}}";
        }
    }
}

""";

    /// <summary> The dialog both desktop stacks open from the Details flyout: the fields, the same checks as the page and the sentence of a refusal under the fields. </summary>
    public static string Dialog(string ns, string extraUsings) => $$"""
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
{{extraUsings}}
namespace {{ns}};

/// <summary> The Request a Quote dialog of a product: name, company, email, phone, quantity and notes. </summary>
public static class {{DialogName}}
{
    public static async Task ShowAsync(XamlRoot root, {{ContractName}} service, string product, string productKey)
    {
        TextBox Box(string header, bool multiline = false)
        {
            var box = new TextBox { Header = header, AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = multiline ? 80 : 0 };
            AutomationProperties.SetName(box, header);
            return box;
        }
        var name = Box("{{QuoteRequestWords.NameLabel}}");
        var company = Box("{{QuoteRequestWords.CompanyLabel}}");
        var email = Box("{{QuoteRequestWords.EmailLabel}}");
        var phone = Box("{{QuoteRequestWords.PhoneLabel}}");
        var quantity = Box("{{QuoteRequestWords.QuantityLabel}}");
        var note = Box("{{QuoteRequestWords.NoteLabel}}", true);
        var message = new TextBlock { TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetName(message, "{{QuoteRequestWords.Title}} result");
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = product, TextWrapping = TextWrapping.Wrap });
        foreach (var box in new[] { name, company, email, phone, quantity, note })
            panel.Children.Add(box);
        panel.Children.Add(message);
        var dialog = new ContentDialog { XamlRoot = root, Title = "{{QuoteRequestWords.Title}}", Content = new ScrollViewer { Content = panel }, PrimaryButtonText = "{{QuoteRequestWords.Send}}", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary };
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            var deferral = args.GetDeferral();
            try
            {
                message.Text = "";
                string typed = quantity.Text.Trim();
                if (typed.Length > 0 && !Regex.IsMatch(typed, "{{QuoteRequestWords.QuantityPattern}}"))
                {
                    message.Text = "{{QuoteRequestWords.BadQuantity}}";
                    return;
                }
                string? problem = await service.SendAsync(new QuoteRequestBody(name.Text, company.Text, email.Text, phone.Text, product, productKey, typed.Length > 0 ? int.Parse(typed) : null, note.Text, null, null));
                if (problem is not null)
                {
                    message.Text = problem;
                    return;
                }
                args.Cancel = false;
            }
            finally
            {
                deferral.Complete();
            }
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            var thanks = new ContentDialog { XamlRoot = root, Title = "{{ThanksTitle}}", Content = "{{QuoteRequestWords.SentText}}" + email.Text.Trim() + ".", CloseButtonText = "OK" };
            await thanks.ShowAsync();
        }
    }
}

""";

    /// <summary> The button and its click, under the page of a product (eight spaces in); the product is the one whose page was opened last. </summary>
    public static string Controls(string service) => $$"""
        var requestQuote = new Button { Content = "{{QuoteRequestWords.Title}}" };
        requestQuote.Click += async (_, _) =>
        {
            if (picked is null)
            {
                result.Text = "{{Catalog.CatalogDesktopScreens.PickFirst}}";
                return;
            }
            await {{DialogName}}.ShowAsync(XamlRoot, {{service}}, result.Text.Split('\n').FirstOrDefault() ?? "", System.Convert.ToString(picked) ?? "");
        };
        panel.Children.Add(requestQuote);

""";
}
