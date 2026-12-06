using CodeGenNew.Core.Api;
using CodeGenNew.Core.Desktop;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Tenant;
using CodeGenNew.Core.Usage;
using CodeGenNew.Core.Junction;
using CodeGenNew.Core.Approval;





namespace CodeGenNew.Core.Web;

/// <summary> One link of the Blazor menu: where it goes, the words on it and the roles that may see it (none: every signed-in person, or everyone without sign-in). </summary>
public sealed record BlazorMenuEntry(string Route, string Label, IReadOnlyList<string> Roles, string? Feature = null);

/// <summary> The links of the Blazor menu in menu order, so the menu BLZ_Screens writes and the menu test BLZ_TestMenu writes read one list: the dashboard, the REST screens, the OData screens that take no
/// REST screen's place, then a page for each junction table. </summary>
public static class BlazorMenu
{
    public static List<BlazorMenuEntry> Entries(DatabaseModel database, ProjectSettings project)
    {
        var screens = database.ScreenTables(project, "Blazor");
        var odataScreens = ODataPlan.BlazorScreenTables(database, project);
        var entries = ScreenMenu.For(project, screens, odataScreens, JunctionPlan.Tables(database, project), ApprovalScreens.For(database, project).Count > 0)
            .Select(m => new BlazorMenuEntry(m.Kind switch
            {
                ScreenMenuKind.Dashboard => "dashboard",
                ScreenMenuKind.Approvals => "approvals",
                ScreenMenuKind.Screen => ScreenNames.Route(m.Table!.TableName),
                ScreenMenuKind.Junction => JunctionPlan.Route(m.Table!.TableName),
                _ => AngularNames.ODataRoute(m.Table!.TableName)
            }, m.Label, m.Roles, m.Kind == ScreenMenuKind.Screen ? FeatureScreens.FlagOf(project, m.Table!.TableName) : null))
            .ToList();
        // StorefrontHome: the home page and the manufacturers page come first, so the start page is the home
        if (Catalog.CatalogHomeView.For(screens, project) is { } home)
        {
            if (home.Manufacturers)
                entries.Insert(0, new BlazorMenuEntry(Catalog.CatalogHomeView.ManufacturersPath, Catalog.CatalogHomeView.ManufacturersLabel, ScreenMenu.RolesOf(project, home.Table)));
            if (home.HasHome)
                entries.Insert(0, new BlazorMenuEntry(Catalog.CatalogHomeView.HomePath, Catalog.CatalogHomeView.HomeLabel, ScreenMenu.RolesOf(project, home.Table)));
        }
        // CartTable: the shopping cart (BLZ_Cart)
        if (Cart.CartScreens.For(database, project) is not null)
            entries.Add(new BlazorMenuEntry(Cart.CartScreens.Path, Cart.CartScreens.Title, []));
        if (Cart.CartScreens.For(database, project) is { HasQuickPage: true })
            entries.Add(new BlazorMenuEntry(Cart.CartScreens.QuickPath, Cart.CartScreens.QuickTitle, []));
        if (Cart.OrderTrackPlan.For(database, project) is not null)
            entries.Add(new BlazorMenuEntry(Cart.OrderTrackScreens.Path, Cart.OrderTrackScreens.Title, []));
        if (Cart.AccessRequestPlan.For(database, project) is not null)
            entries.Add(new BlazorMenuEntry(Cart.AccessRequestScreens.Path, Cart.AccessRequestScreens.Title, []));
        if (Cart.ContactPlan.For(database, project) is not null)
            entries.Add(new BlazorMenuEntry(Cart.ContactScreens.Path, Cart.ContactScreens.Title, []));
        // administrators say who works in the tenant (BLZ_People)
        if (project.Auth && PeoplePlan.For(database, project) is { HasMembers: true })
            entries.Add(new BlazorMenuEntry("members", MemberWords.Menu, [project.AuthAdminRole]));
        // administrators see the plan, the status and the limits of their tenant (BLZ_Subscription)
        if (SubscriptionFeature.HasPage(database, project))
            entries.Add(new BlazorMenuEntry("subscription", SubscriptionScreenWords.Menu, [project.AuthAdminRole]));
        // administrators switch the flags of their tenant (BLZ_Features)
        if (FeatureScreens.HasPage(database, project))
            entries.Add(new BlazorMenuEntry("features", FeatureScreenWords.Menu, [project.AuthAdminRole]));
        // administrators see the sessions and tokens (BLZ_Tokens)
        foreach (var page in TokenScreens.Pages(database, project))
            entries.Add(new BlazorMenuEntry(page.Path, page.Label, [project.AuthAdminRole]));
        // administrators see the usage of their tenant (BLZ_Usage)
        foreach (var page in UsageScreens.Pages(database, project))
            entries.Add(new BlazorMenuEntry(page.Path, page.Label, [project.AuthAdminRole]));
        return entries;
    }
}
