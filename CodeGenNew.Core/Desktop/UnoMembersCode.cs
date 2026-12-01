using static CodeGenNew.Core.TemplateText;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Desktop;

/// <summary> The members page of the Uno app (<c>TenantMembershipShape</c> with the sign-in): the same page as the WinUI3 one (<see cref="DesktopMembersCode"/>), reading and changing the memberships over the API routes
/// <c>/api/auth/members</c> instead of the database. The page is in the menu for administrators. </summary>
public static class UnoMembersCode
{
    public static string Code(string viewNamespace, string servicesNamespace, bool hasRole, bool plans = false) => FillAll(CodeText, ("§PLANCHECK", plans ? FillAll(PlanCheckText, ("§FALLBACK", SubscriptionFeature.PausedFallback)) : ""), ("§NS", viewNamespace), ("§SERVICES", servicesNamespace),
        ("§ROLEEDIT", hasRole ? FillAll(RoleEditText, RoleTokens) : ""), ("§ROLEBODY", hasRole ? ", role = newRole" : ""), ("§ROLEBOX", hasRole ? FillAll(RoleBoxText, RoleTokens) : ""), ("§ROLEPANEL", hasRole ? ", roleBox" : ""),
        ("§ROLEREAD", hasRole ? "\n        string newRole = roleBox.Text.Trim();" : ""),
        ("§MEMBERSPATH", PeopleWords.MembersPath), ("§CANDIDATESPATH", PeopleWords.CandidatesPath), ("§TENANTSPATH", Tenant.TenantWords.SignInListPath), ("§NOTENANTTYPE", Tenant.TenantWords.NoTenantType), ("§TENANTQUERY", PeopleWords.TenantQuery), ("§NOBODY", MemberWords.NobodyToAdd), ("§ADMINS", PeopleWords.MembersAdminsOnlyDetail),
        ("§EXISTS", PeopleWords.MemberExistsDetail), ("§SELF", PeopleWords.MemberSelfDetail), ("§PERSONLABEL", MemberWords.PersonLabel), ("§ROLELABEL", MemberWords.RoleLabel), ("§ROLEHINT", MemberWords.RoleHint),
        ("§CONFLICT", HttpStatus.Conflict.ToString()), ("§FORBIDDEN", HttpStatus.Forbidden.ToString()));

    private static readonly (string Token, string Value)[] RoleTokens =
    [
        ("§ROLELABEL", MemberWords.RoleLabel), ("§ROLEHINT", MemberWords.RoleHint), ("§MEMBERSPATH", PeopleWords.MembersPath)
    ];

    // a 402: the subscription is paused or the plan allows no more seats; the API says which
    private const string PlanCheckText = """

            if ((int)response.StatusCode == 402)
            {
                Show(await ApiSupport.ProblemDetailAsync(response) ?? "§FALLBACK");
                return;
            }
""";

    private const string RoleBoxText = "\n        var roleBox = new TextBox { Header = \"§ROLELABEL\", PlaceholderText = \"§ROLEHINT\" };";

    private const string RoleEditText = """

    private async void OnEditRoleClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not int personId)
            return;
        var row = Rows.FirstOrDefault(r => r.PersonId == personId);
        var box = new TextBox { Header = "§ROLELABEL", Text = row?.Role ?? "", PlaceholderText = "§ROLEHINT" };
        var dialog = new ContentDialog
        {
            Title = "Edit role",
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
            Content = new StackPanel { Spacing = 12, MinWidth = 320, Children = { box } }
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        try
        {
            var response = await _api.Http.PutAsJsonAsync(Of($"§MEMBERSPATH/{personId}"), new { role = box.Text.Trim() });
            response.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException ex)
        {
            Show(ex.Message);
            return;
        }
        await LoadAsync();
    }
""";

    private const string CodeText = """
using System.Collections.ObjectModel;
using System.Net.Http.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using §SERVICES;

namespace §NS;

/// <summary> One member of the signed-in tenant: the key and the sign-in name of the person, the text that names them and their role in the tenant. </summary>
public sealed class MemberRow
{
    public MemberRow(int personId, string login, string person, string? role)
    {
        PersonId = personId;
        Login = login;
        Person = person;
        Role = role;
    }

    public int PersonId { get; set; }
    public string Login { get; set; }
    public string Person { get; set; }
    public string? Role { get; set; }
}

/// <summary> A person who is not yet a member of the signed-in tenant. </summary>
public sealed record MemberCandidate(int Id, string Name);

/// <summary> A tenant a platform administrator may manage. </summary>
public sealed record ManagedTenant(int Id, string Name);

// A plain Page: the menu shows it to administrators. Add member, Edit role and Remove call the members routes of the API.
public sealed partial class MembersPage : Page
{
    private readonly ApiClients _api;

    public ObservableCollection<MemberRow> Rows { get; } = [];

    // the tenant a platform administrator (who works in none) manages; null for a tenant's administrator
    private int? _tenant;

    private string Of(string path) => _tenant is int tenant ? $"{path}?§TENANTQUERY={tenant}" : path;

    private async void OnTenantChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TenantBox.SelectedItem is ManagedTenant picked && picked.Id != _tenant)
        {
            _tenant = picked.Id;
            await LoadAsync();
        }
    }

    public MembersPage(ApiClients api)
    {
        _api = api;
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        Problem.IsOpen = false;
        Rows.Clear();
        try
        {
            var response = await _api.Http.GetAsync(Of("§MEMBERSPATH"));
            // a platform administrator works in no tenant: pick the one to manage
            if (_tenant is null && !response.IsSuccessStatusCode && (await response.Content.ReadAsStringAsync()).Contains("§NOTENANTTYPE"))
            {
                var tenants = await _api.Http.GetFromJsonAsync<List<ManagedTenant>>("§TENANTSPATH") ?? [];
                if (tenants.Count > 0)
                {
                    _tenant = tenants[0].Id;
                    TenantBox.ItemsSource = tenants;
                    TenantBox.SelectedIndex = 0;
                    TenantBox.Visibility = Visibility.Visible;
                    response = await _api.Http.GetAsync(Of("§MEMBERSPATH"));
                }
            }
            response.EnsureSuccessStatusCode();
            var members = await response.Content.ReadFromJsonAsync<List<MemberRow>>() ?? [];
            foreach (var member in members)
                Rows.Add(member);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException)
        {
            Show("§ADMINS");
        }
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void OnAddClick(object sender, RoutedEventArgs e)
    {
        List<MemberCandidate> candidates;
        try
        {
            candidates = await _api.Http.GetFromJsonAsync<List<MemberCandidate>>(Of("§CANDIDATESPATH")) ?? [];
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException)
        {
            Show("§ADMINS");
            return;
        }
        if (candidates.Count == 0)
        {
            Show("§NOBODY");
            return;
        }
        var picker = new ComboBox { Header = "§PERSONLABEL", ItemsSource = candidates, DisplayMemberPath = "Name", SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };§ROLEBOX
        var dialog = new ContentDialog
        {
            Title = "Add member",
            PrimaryButtonText = "Add",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
            Content = new StackPanel { Spacing = 12, MinWidth = 320, Children = { picker§ROLEPANEL } }
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || picker.SelectedItem is not MemberCandidate chosen)
            return;§ROLEREAD
        try
        {
            var response = await _api.Http.PostAsJsonAsync(Of("§MEMBERSPATH"), new { personId = chosen.Id§ROLEBODY });
            if ((int)response.StatusCode == §CONFLICT)
            {
                Show("§EXISTS");
                return;
            }§PLANCHECK
            response.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException ex)
        {
            Show(ex.Message);
            return;
        }
        await LoadAsync();
    }
§ROLEEDIT
    private async void OnRemoveClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not int personId)
            return;
        try
        {
            var response = await _api.Http.DeleteAsync(Of($"§MEMBERSPATH/{personId}"));
            if ((int)response.StatusCode == §FORBIDDEN)
            {
                Show("§SELF");
                return;
            }
            response.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException ex)
        {
            Show(ex.Message);
            return;
        }
        await LoadAsync();
    }

    private void Show(string message)
    {
        Problem.Message = message;
        Problem.IsOpen = true;
    }
}
""";
}
