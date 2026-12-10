using static CodeGenNew.Core.TemplateText;
using System.Text;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Desktop;

/// <summary> The sentences of the WinUI3 sign-in, the same as the Uno sign-in page shows. </summary>
public static class DesktopSignInWords
{
    public const string WrongPassword = "The user name or password is not right.";
    public const string TooManyTries = "Too many tries. Wait a minute and try again.";
    public const string Unavailable = "Could not sign in right now.";
}

/// <summary> The C# of the WinUI3 sign-in (<c>Auth</c> with the WinUI3 stack and a user table). The app reads the database itself, so it checks the password against the user table with the hash the API writes
/// (<c>PasswordService</c>), picks the tenant the person works in and gives the context its <c>ITenantScope</c>. The text uses <c>§</c> tokens so the code reads as code. </summary>
public static class DesktopSignInCode
{
    public static string Session(DatabaseModel database, ProjectSettings project, string contextType, string[] usings, string ns)
    {
        var (plan, _) = UserTable.Resolve(database, project);
        if (plan is null)
            return "";
        var tenantTable = TenantPlan.HasDesktopTenants(project) ? TenantPlan.TenantTableOf(database, project) : null;
        var tenantKey = tenantTable is null ? null : TenantPlan.KeyOf(tenantTable);
        var membership = tenantKey is null ? null : TenantPlan.MembershipOf(database, project);
        var userOwned = tenantKey is null ? null : TableShapes.For(plan.Table, project).Tenant;
        bool tenants = tenantKey is not null && (membership is not null || userOwned is not null);
        var active = tenantTable?.IsActiveColumn;

        var held = PermissionTables.Resolve(database, project).Plan;
        string roleExpression = plan.Role == null ? "null"
            : plan.RoleIsFlag ? $"row.Role == true ? {CSharpText.Quote(plan.RoleWhenTrue)} : {CSharpText.Quote(plan.RoleWhenFalse)}"
            : "row.Role";
        if (plan.Admin != null)
            roleExpression = $"row.Admin == true ? {CSharpText.Quote(project.AuthAdminRole)} : ({roleExpression})";
        string ownerExpression = plan.Owner == null ? "null" : plan.Owner.IsNullable ? "row.Owner" : "(int?)row.Owner";

        var o = new StringBuilder();
        foreach (string u in usings)
            o.Append($"using {u};\n");
        o.Append($"using System.Security.Cryptography;\nusing Microsoft.EntityFrameworkCore;\n\nnamespace {ns};\n\n");
        string platform = $"\n{{\n    /// <summary> A platform administrator: the administrator role, working in no tenant. </summary>\n    public bool IsPlatform => TenantId is null && Role == {CSharpText.Quote(project.AuthAdminRole)};\n}}";
        o.Append(FillAll(User, ("§TENANTDOC", tenants ? ", the tenant they work in and their own role (a membership of the tenant may replace the role)" : ""),
            ("§TENANT", (tenants ? ", int? TenantId, string? OwnRole" : "") + (held is null ? "" : ", string[] HeldRoles, string[] Permissions")), ("§BODY", tenants ? platform : ";")));
        o.Append(FillAll(SessionText, ("§HASROLE", held is null ? PlainHasRole : PermissionHasRole)));
        string firstText = FirstPersonMethods(database, project, contextType);
        string tenantLines = "";
        if (tenants)
        {
            string activeJoin = active is null ? "" : $".Where(t => t.{active!.CSharpName()})";
            o.Append(FillAll(Choice));
            string memberText = membership is not null
                ? FillAll(Members, ("§CTX", contextType), ("§U", plan.Table.TableName), ("§UNAME", plan.UserName.CSharpName()),
                    ("§UKEY", plan.Table.PrimaryKeyColumns[0].CSharpName()), ("§M", membership.Table.TableName), ("§MUSER", membership.User.CSharpName()), ("§MTENANT", membership.Tenant.CSharpName()),
                    ("§MROLE", membership.Role is null ? "(string?)null" : $"m.{membership.Role.CSharpName()}"), ("§TT", tenantTable!.TableName), ("§TKEY", tenantKey!.CSharpName()),
                    ("§ACTIVEJOIN", activeJoin), ("§TEXT", TenantPlan.TextExpression(tenantTable!, tenantKey!)),
                    ("§SOFTWHERE", TenantPlan.DeletedFlagOf(tenantTable!) is { } deleted ? $".Where(t => !t.{deleted.CSharpName()})" : ""))
                : "";
            tenantLines = membership is not null ? SignInMember : SignInOwn;
            o.Append(FillAll(Problems));
            o.Append(Fill(SignIn, ("§CTX", contextType), ("§U", plan.Table.TableName), ("§UNAME", plan.UserName.CSharpName()), ("§UHASH", plan.PasswordHash.CSharpName()),
                                ("§UROLE", plan.Role == null ? "(string?)null" : "u." + plan.Role.CSharpName()), ("§UADMIN", plan.Admin == null ? "" : $"                Admin = u.{plan.Admin.CSharpName()},\n"),
                ("§UOWNER", plan.Owner == null ? "(int?)null" : "u." + plan.Owner.CSharpName()), ("§ROLE", roleExpression), ("§OWNER", ownerExpression),
                ("§TENANTLINES", tenantLines), ("§TENANTSELECT", userOwned is null || membership is not null ? "" : FillAll(OwnSelect, ("§UTENANT", userOwned.Column.CSharpName()),
                    ("§ACTIVETEST", active is null ? "" : $" && context.Set<{tenantTable!.TableName}>().IgnoreQueryFilters().Any(t => t.{tenantKey!.CSharpName()} == u.{userOwned.Column.CSharpName()} && t.{active.CSharpName()})"))),
                ("§MEMBERS", memberText), ("§SWITCH", membership is null ? "" : SwitchText), ("§TENANTRESULT", ", tenant, ownRole"), ("§TENANTPARAM", ", int? tenantId = null"), ("§FIRST", firstText)));
        }
        else
        {
            o.Append(FillAll(Problems));
            o.Append(Fill(SignIn, ("§CTX", contextType), ("§U", plan.Table.TableName), ("§UNAME", plan.UserName.CSharpName()), ("§UHASH", plan.PasswordHash.CSharpName()),
                ("§UROLE", plan.Role == null ? "(string?)null" : "u." + plan.Role.CSharpName()), ("§UADMIN", plan.Admin == null ? "" : $"                Admin = u.{plan.Admin.CSharpName()},\n"),
                ("§UOWNER", plan.Owner == null ? "(int?)null" : "u." + plan.Owner.CSharpName()), ("§ROLE", roleExpression), ("§OWNER", ownerExpression),
                ("§TENANTLINES", ""), ("§TENANTSELECT", ""), ("§MEMBERS", ""), ("§SWITCH", ""), ("§TENANTRESULT", ""), ("§TENANTPARAM", ""), ("§FIRST", firstText)));
        }
        string tenantArgument = tenants ? "tenant" : "null";
        return FillAll(o.ToString(),
            ("§HELDLINES", held is null ? "" : $"        var (heldRoles, heldPermissions) = await HeldAsync(context, name, {tenantArgument}, cancellationToken);\n"), ("§HELDRESULT", held is null ? "" : ", heldRoles, heldPermissions"),
            ("§HELDQUERY", held is null ? "" : HeldQuery(held, contextType, plan, project)),
            ("§HELDSWITCH", held is null ? "" : "        var (heldRoles, heldPermissions) = await HeldAsync(context, user.Name, tenantId, cancellationToken);\n"), ("§HELDWITH", held is null ? "" : ", HeldRoles = heldRoles, Permissions = heldPermissions"),
            ("§MINLEN", UserScreenPlan.MinimumPasswordLength.ToString()), ("§TOOSHORT", UserScreenWords.TooShort(UserScreenPlan.MinimumPasswordLength)));
    }

    /// <summary> Whether the sign-in offers to create the first administrator when the user table is empty: the table's required columns can all be given a value (<see cref="FirstPersonPlan"/>), and a tenant
    /// is not a column of the person's own row (a membership row ties the first person to a tenant instead). </summary>
    public static bool OffersFirstPerson(DatabaseModel database, ProjectSettings project)
    {
        var (plan, _) = UserTable.Resolve(database, project);
        if (plan is null || FirstPersonPlan.For(plan, project).Plan is null)
            return false;
        bool ownTenant = TenantPlan.HasDesktopTenants(project) && TenantPlan.TenantTableOf(database, project) is not null
            && TenantPlan.MembershipOf(database, project) is null && TableShapes.For(plan.Table, project).Tenant is not null;
        return !ownTenant;
    }

    /// <summary> The methods that tell whether the user table is empty and add its first person, the administrator, with the tenant they work in when a membership table says so; empty when there is no
    /// first person offer (<see cref="OffersFirstPerson"/>). <paramref name="contextType"/> is the type of the context they take; <paramref name="hashCall"/> names the method that hashes a password. </summary>
    public static string FirstPersonMethods(DatabaseModel database, ProjectSettings project, string contextType, string hashCall = "Hash")
    {
        var (plan, _) = UserTable.Resolve(database, project);
        if (plan is null || FirstPersonPlan.For(plan, project).Plan is not { } first)
            return "";
        var tenantTable = project.TenantTable is not null ? TenantPlan.TenantTableOf(database, project) : null;
        var tenantKey = tenantTable is null ? null : TenantPlan.KeyOf(tenantTable);
        var membership = tenantKey is null ? null : TenantPlan.MembershipOf(database, project);
        if (tenantKey is not null && membership is null && TableShapes.For(plan.Table, project).Tenant is not null)
            return "";
        string tenantPart = tenantTable is null || tenantKey is null || membership is null ? "" : Fill(FirstMember, ("§TT", tenantTable.TableName), ("§TKEY", tenantKey.CSharpName()),
            ("§ACTIVEJOIN", ActiveWhere(tenantTable.IsActiveColumn)), ("§SOFTWHERE", TenantPlan.DeletedFlagOf(tenantTable) is { } deleted ? $".Where(t => !t.{deleted.CSharpName()})" : ""),
            ("§M", membership.Table.TableName), ("§MUSER", membership.User.CSharpName()), ("§MTENANT", membership.Tenant.CSharpName()),
            ("§MROLEASSIGN", membership.Role is null ? "" : $", {membership.Role.CSharpName()} = {CSharpText.Quote(project.AuthAdminRole)}"),
            ("§NEWTENANT", tenantTable is null || tenantKey is null || FirstPersonPlan.ForTenant(tenantTable).Plan is not { } firstTenant ? "" : Fill(NewTenant, ("§TT", tenantTable.TableName),
                ("§TKEY", tenantKey.CSharpName()), ("§TINIT", firstTenant.Initializer("                ")), ("§TNAME", CSharpText.Quote(FirstTenantName)))));
        // a person who is there without a password gets the password and the administrator's flags of the new row
        var adminColumns = new[] { plan.PasswordHash, plan.Admin, plan.Role }.OfType<ColumnModel>().ToList();
        string grant = string.Concat(first.Values.Where(v => adminColumns.Contains(v.Column)).Select(v => $"            person.{v.Property} = {v.Expression};\n"));
        return FillAll(FirstPerson, ("§CTX", contextType), ("§U", plan.Table.TableName), ("§INIT", first.Initializer("                ")), ("§UKEY", plan.Table.PrimaryKeyColumns[0].CSharpName()),
            ("§UNAME", plan.UserName.CSharpName()), ("§UHASH", plan.PasswordHash.CSharpName()), ("§GRANT", grant),
            ("§FIRSTTENANT", tenantPart)).Replace("Hash(password)", hashCall + "(password)");
    }

    private static string ActiveWhere(ColumnModel? active) => active is null ? "" : $".Where(t => t.{active.CSharpName()})";

    /// <summary> The sign-in view. <paramref name="dropdown"/>: the person picks the tenant by name (a membership table is named); a person whose tenant is a column of their own row has no choice to make. </summary>
    public static string LoginXaml(string viewNamespace, bool dropdown, bool first) =>
        FillAll(LoginXamlText, ("§NS", viewNamespace), ("§FIRSTBOXES", first ? FirstXaml : ""), ("§CONFIRMBOX", first ? ConfirmXaml : ""),
            ("§TENANTBOX", dropdown ? $"            <ComboBox x:Name=\"TenantBox\" Header=\"{TenantWords.SignInLabel}\" DisplayMemberPath=\"Name\" HorizontalAlignment=\"Stretch\" />\n            <TextBlock Text=\"{TenantWords.SignInHint}\" Style=\"{{ThemeResource CaptionTextBlockStyle}}\" Opacity=\"0.7\" TextWrapping=\"Wrap\" />\n" : ""));

    public static string LoginCode(string viewNamespace, string servicesNamespace, string contextType, bool tenants, bool dropdown, bool first) =>
        FillAll(LoginCodeText, ("§NS", viewNamespace), ("§SERVICES", servicesNamespace), ("§CTX", contextType),
            ("§FIRSTLOAD", first ? FillAll(FirstLoad, ("§CTX", contextType), ("§HIDETENANT", dropdown ? "\n        TenantBox.Visibility = Visibility.Collapsed;" : "")) : ""),
            ("§FIRSTSAVE", first ? FirstSave : ""), ("§FIRSTFIELDS", first ? "\n    private bool _first;" : ""),
            ("§TENANTARG", dropdown ? ", (TenantBox.SelectedItem as SignInTenant)?.Id" : ""),
            ("§TENANTLOAD", dropdown ? FillAll(TenantLoad, ("§CTX", contextType)) : ""),
            ("§LOADED", "\n        Loaded += async (_, _) =>\n        {\n            await ShowSetupAsync();" + (dropdown ? "\n            await LoadTenantsAsync();" : "") + (first ? "\n            await ShowFirstPersonOfferAsync();\n            await ShowSetupAsync();" : "") + "\n        };"),
            ("§FIRSTFLAG", first ? "_first" : "false"), ("§NOPEOPLECODE", Api.DatabaseCheckWriter.NoPeople),
            ("§NOTMEMBER", tenants ? $"                SignInProblem.NotMember => \"{TenantWords.SignInRefused}\",\n" : ""),
            ("§TOOMANY", DesktopSignInWords.TooManyTries), ("§WRONG", DesktopSignInWords.WrongPassword), ("§UNAVAILABLE", DesktopSignInWords.Unavailable));

    private const string User = """
/// <summary> Who is signed in: the name, the role and the owner id the user table gives§TENANTDOC. </summary>
public sealed record SignedInUser(string Name, string? Role, int? OwnerId§TENANT)§BODY


""";

    private const string SessionText = """
/// <summary> The person signed in to the app. The screens ask for their role: the menu lists the screens the role may read and the buttons that write show to the roles that may write (ReadRoles and WriteRoles). </summary>
public static class DesktopSession
{
    public static SignedInUser? User { get; set; }

§HASROLE
}


""";

    /// <summary> The roles of the person and the permissions those roles hold (PermissionTables), in the tenant they work in: the same reading as the API's sign-in. </summary>
    private static string HeldQuery(PermissionTablesPlan held, string contextType, UserTableShape user, ProjectSettings project)
    {
        string Set(TableModel table, ColumnModel? tenantColumn) => $"context.Set<{table.TableName}>(){(tenantColumn is null ? "" : ".IgnoreQueryFilters()")}.AsNoTracking()";
        string InTenant(string alias, ColumnModel? tenantColumn) => tenantColumn is null ? "" : tenantColumn.IsNullable
            ? $" && ({alias}.{tenantColumn.CSharpName()} == tenantId || {alias}.{tenantColumn.CSharpName()} == null)" : $" && {alias}.{tenantColumn.CSharpName()} == tenantId";
        string roleJoin = held.RoleTenant is null ? "" : $" join r in {Set(held.Role, held.RoleTenant)} on ur.{held.UserRoleRole.CSharpName()} equals r.{held.RoleKey.CSharpName()}";
        string tests = $"ur.{held.UserRoleUser.CSharpName()} == key{InTenant("ur", held.UserRoleTenant)}{InTenant("r", held.RoleTenant)}";
        string noTenant = held.PerTenant ? "        if (tenantId is null)\n            return ([], []);\n" : "";
        return $$"""

    /// <summary> The names of the roles the person holds and of the permissions those roles hold{{(held.PerTenant ? " in the tenant" : "")}}; read at sign-in and at a switch of tenant. </summary>
    public static async Task<(string[] Roles, string[] Permissions)> HeldAsync({{contextType}} context, string userName, int? tenantId, CancellationToken cancellationToken = default)
    {
        var key = await context.Set<{{user.Table.TableName}}>().IgnoreQueryFilters().AsNoTracking().Where(u => u.{{user.UserName.CSharpName()}} == userName).Select(u => (int?)u.{{held.UserKey.CSharpName()}}).FirstOrDefaultAsync(cancellationToken);
        if (key is null)
            return ([], []);
{{noTenant}}        var roles = await (from ur in {{Set(held.UserRole, held.UserRoleTenant)}} join r in {{Set(held.Role, held.RoleTenant)}} on ur.{{held.UserRoleRole.CSharpName()}} equals r.{{held.RoleKey.CSharpName()}}
                           where {{tests}} select r.{{held.RoleName.CSharpName()}}).Distinct().ToListAsync(cancellationToken);
        var permissions = await (from ur in {{Set(held.UserRole, held.UserRoleTenant)}}{{roleJoin}} join rp in {{Set(held.RolePermission, null)}} on ur.{{held.UserRoleRole.CSharpName()}} equals rp.{{held.RolePermissionRole.CSharpName()}}
                          join p in {{Set(held.Permission, null)}} on rp.{{held.RolePermissionPermission.CSharpName()}} equals p.{{held.PermissionKey.CSharpName()}}
                          where {{tests}} select p.{{held.PermissionName.CSharpName()}}).Distinct().ToListAsync(cancellationToken);
        return (roles.Where(r => !string.IsNullOrEmpty(r)).Select(r => r!).ToArray(), permissions.Where(p => !string.IsNullOrEmpty(p)).Select(p => p!).ToArray());
    }
""";
    }

    private const string PlainHasRole = "    public static bool HasRole(IEnumerable<string> roles) => User?.Role is { } role && roles.Contains(role);";

    private const string PermissionHasRole = "    /// <summary> Whether the person's role, or a role they hold (PermissionTables), is one of <paramref name=\"roles\"/>; an entry <c>@name</c> asks for a permission those roles hold. </summary>\n"
        + "    public static bool HasRole(IEnumerable<string> roles) => User is { } user && roles.Any(r => r.StartsWith('@') ? user.Permissions.Contains(r[1..]) : r == user.Role || user.HeldRoles.Contains(r));";

    private const string Choice = """
/// <summary> A tenant the person belongs to: the name to show and the role they have in it (null: their own role stays). </summary>
public sealed record TenantChoice(int Id, string Text, string? Role);

/// <summary> One entry of the sign-in's tenant drop-down: the key to sign in to (null: the person's first tenant) and the name to show. </summary>
public sealed record SignInTenant(int? Id, string Name);

""";

    private const string Problems = """
public enum SignInProblem { WrongPassword, TooManyTries, NotMember }

/// <summary> A sign-in that was refused; <see cref="Problem"/> says why. </summary>
public class SignInException(SignInProblem problem) : Exception($"The sign-in was refused: {problem}.")
{
    public SignInProblem Problem => problem;
}

""";

    private const string SignIn = """
/// <summary> Checks a person's password against the user table and works out the tenant they work in. The hash is the one the API writes (<c>pbkdf2-sha256$iterations$salt$hash</c>). </summary>
public static class DesktopSignIn
{
    public const int MaxFailures = 5;
    private static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(1);
    private static readonly Dictionary<string, List<DateTime>> Failures = [];

    public static bool Verify(string password, string stored)
    {
        string[] parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2-sha256" || !int.TryParse(parts[1], out int iterations) || iterations < 1)
            return false;
        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expected = Convert.FromBase64String(parts[3]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public const int MinimumPasswordLength = §MINLEN;
    public const string PasswordTooShort = "§TOOSHORT";

    /// <summary> The hash <see cref="Verify"/> checks, the way the API's <c>set-password</c> writes it. </summary>
    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 600_000, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2-sha256$600000${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    private static bool TooMany(string key)
    {
        lock (Failures)
        {
            if (!Failures.TryGetValue(key, out var times))
                return false;
            times.RemoveAll(t => DateTime.UtcNow - t > FailureWindow);
            return times.Count >= MaxFailures;
        }
    }

    private static void Fail(string key)
    {
        lock (Failures)
        {
            if (!Failures.TryGetValue(key, out var times))
                Failures[key] = times = [];
            times.Add(DateTime.UtcNow);
        }
    }

    /// <summary> Forgets the wrong passwords counted so far, so the next sign-in starts clean (the tests of the app use it). </summary>
    public static void ForgetFailures()
    {
        lock (Failures)
            Failures.Clear();
    }

    /// <summary> Signs a person in; a refused sign-in throws <see cref="SignInException"/>. The user table is read without its query filters: nobody works in a tenant yet. </summary>
    public static async Task<SignedInUser> SignInAsync(§CTX context, string userName, string password§TENANTPARAM, CancellationToken cancellationToken = default)
    {
        string name = userName.Trim();
        string key = name.ToLowerInvariant();
        if (TooMany(key))
            throw new SignInException(SignInProblem.TooManyTries);
        var row = await context.Set<§U>().IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.§UNAME == name && u.§UHASH != null && u.§UHASH != "")
            .Select(u => new
            {
                Name = u.§UNAME,
                Hash = u.§UHASH,
                Role = §UROLE,
§UADMIN§TENANTSELECT                Owner = §UOWNER
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null || !Verify(password, row.Hash!))
        {
            Fail(key);
            throw new SignInException(SignInProblem.WrongPassword);
        }
        lock (Failures)
            Failures.Remove(key);
        string? role = §ROLE;
        int? owner = §OWNER;
§TENANTLINES§HELDLINES        return new SignedInUser(row.Name!, role, owner§TENANTRESULT§HELDRESULT);
    }
§MEMBERS§SWITCH§HELDQUERY§FIRST}

""";

    private const string Members = """

    /// <summary> The names for the sign-in's drop-down: the tenants that are not switched off and not marked deleted, by name, after the blank entry that means the person's first tenant. The query filters are ignored: at sign-in there is no tenant yet. </summary>
    public static async Task<List<SignInTenant>> SignInTenantsAsync(§CTX context, CancellationToken cancellationToken = default)
    {
        var rows = await context.Set<§TT>().IgnoreQueryFilters().AsNoTracking()§ACTIVEJOIN§SOFTWHERE
            .Select(t => new { Id = t.§TKEY, Text = §TEXT }).ToListAsync(cancellationToken);
        var list = rows.OrderBy(x => x.Text, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Id).Select(x => new SignInTenant(x.Id, x.Text)).ToList();
        list.Insert(0, new SignInTenant(null, ""));
        return list;
    }

    /// <summary> The active tenants the person belongs to, by tenant id. The query filters are ignored: at sign-in there is no tenant yet. </summary>
    public static async Task<List<TenantChoice>> TenantsAsync(§CTX context, string userName, CancellationToken cancellationToken = default)
    {
        string name = userName.Trim();
        var person = await context.Set<§U>().IgnoreQueryFilters().AsNoTracking().Where(u => u.§UNAME == name).Select(u => (int?)u.§UKEY).FirstOrDefaultAsync(cancellationToken);
        if (person is null)
            return [];
        var rows = await context.Set<§M>().IgnoreQueryFilters().AsNoTracking().Where(m => m.§MUSER == person)
            .Join(context.Set<§TT>().IgnoreQueryFilters().AsNoTracking()§ACTIVEJOIN, m => m.§MTENANT, t => t.§TKEY, (m, t) => new { Tenant = t.§TKEY, Text = §TEXT, Role = §MROLE })
            .OrderBy(x => x.Tenant).ToListAsync(cancellationToken);
        return rows.Select(x => new TenantChoice(x.Tenant, x.Text, x.Role)).ToList();
    }

""";

    private const string SwitchText = """

    /// <summary> The person in another tenant of theirs; null when they are not a member of it (or it is switched off). </summary>
    public static async Task<SignedInUser?> SwitchAsync(§CTX context, SignedInUser user, int tenantId, CancellationToken cancellationToken = default)
    {
        var members = await TenantsAsync(context, user.Name, cancellationToken);
        if (members.FirstOrDefault(m => m.Id == tenantId) is not { } chosen)
            return null;
§HELDSWITCH        return user with { TenantId = chosen.Id, Role = chosen.Role ?? user.OwnRole§HELDWITH };
    }

""";

    private const string SignInMember = """
        string? ownRole = role;
        var members = await TenantsAsync(context, name, cancellationToken);
        int? tenant = null;
        if (members.Count == 0)
        {
            if (tenantId is not null)
                throw new SignInException(SignInProblem.NotMember);
        }
        else
        {
            var chosen = tenantId is { } wanted ? members.FirstOrDefault(m => m.Id == wanted) : members[0];
            if (chosen is null)
                throw new SignInException(SignInProblem.NotMember);
            tenant = chosen.Id;
            role = chosen.Role ?? role;
        }

""";

    private const string OwnSelect = """
                Tenant = (int?)u.§UTENANT,
                TenantOn = true§ACTIVETEST,

""";

    private const string SignInOwn = """
        string? ownRole = role;
        int? tenant = row.Tenant;
        if ((tenant is not null && !row.TenantOn) || (tenantId is not null && tenantId != tenant))
            throw new SignInException(SignInProblem.NotMember);

""";

    private const string FirstPerson = """

    /// <summary> Whether nobody can sign in yet: no person of the user table has a password, so the sign-in offers to create the first administrator. The query filters are ignored: nobody works in a tenant yet. </summary>
    public static async Task<bool> NoPeopleAsync(§CTX context, CancellationToken cancellationToken = default) =>
        !await context.Set<§U>().IgnoreQueryFilters().AnyAsync(u => u.§UHASH != null && u.§UHASH != "", cancellationToken);

    /// <summary> Makes the first administrator while nobody can sign in; false when someone already can. A person of that name who has no password yet is given one, anyone else is a new row.
    /// With tenants the person joins the first active tenant as its administrator, and when the tenant table is empty a first tenant is made. </summary>
    public static async Task<bool> CreateFirstAsync(§CTX context, string userName, string password, CancellationToken cancellationToken = default)
    {
        if (!await NoPeopleAsync(context, cancellationToken))
            return false;
        string name = userName.Trim();
        var person = await context.Set<§U>().IgnoreQueryFilters().FirstOrDefaultAsync(u => u.§UNAME == name, cancellationToken);
        if (person is null)
        {
            person = new §U
            {
§INIT
            };
            context.Set<§U>().Add(person);
        }
        else
        {
§GRANT        }
        await context.SaveChangesAsync(cancellationToken);
§FIRSTTENANT        return true;
    }

""";

    private const string FirstMember = """
        var first = await context.Set<§TT>().IgnoreQueryFilters().AsNoTracking()§ACTIVEJOIN§SOFTWHERE
            .OrderBy(t => t.§TKEY).Select(t => (int?)t.§TKEY).FirstOrDefaultAsync(cancellationToken);
§NEWTENANT        if (first is { } tenant && !await context.Set<§M>().IgnoreQueryFilters().AnyAsync(m => m.§MUSER == person.§UKEY && m.§MTENANT == tenant, cancellationToken))
        {
            context.Set<§M>().Add(new §M { §MUSER = person.§UKEY, §MTENANT = tenant§MROLEASSIGN });
            await context.SaveChangesAsync(cancellationToken);
        }

""";

    /// <summary> The name of the tenant made with the first administrator when the database has none. </summary>
    public const string FirstTenantName = "Main";

    private const string NewTenant = """
        if (first is null && !await context.Set<§TT>().IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            // no tenant at all yet: the first one is made with the first administrator (tenants that are all switched off are left to an administrator)
            string tenantName = §TNAME;
            var made = new §TT
            {
§TINIT
            };
            context.Set<§TT>().Add(made);
            await context.SaveChangesAsync(cancellationToken);
            first = made.§TKEY;
        }

""";

    private const string TenantLoad = """

    // the names are read when the view is shown; when they cannot be read the drop-down holds only the blank entry, so a person with one tenant can still sign in
    private async Task LoadTenantsAsync()
    {
        try
        {
            using var context = new §CTX();
            TenantBox.ItemsSource = await DesktopSignIn.SignInTenantsAsync(context);
        }
        catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException or System.IO.InvalidDataException)
        {
            TenantBox.ItemsSource = new List<SignInTenant> { new(null, "") };
        }
        TenantBox.SelectedIndex = 0;
    }
""";

    private const string LoginXamlText = """
<UserControl
    x:Class="§NS.LoginView"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

    <Grid Background="{ThemeResource ApplicationPageBackgroundThemeBrush}">
        <StackPanel Width="320" HorizontalAlignment="Center" VerticalAlignment="Center" Spacing="12">
            <TextBlock x:Name="TitleText" Text="Sign in" Style="{ThemeResource TitleTextBlockStyle}" />
§FIRSTBOXES            <InfoBar x:Name="Setup" Severity="Warning" IsOpen="False" IsClosable="False" />
            <InfoBar x:Name="Problem" Severity="Error" IsOpen="False" IsClosable="False" />
            <TextBox x:Name="UserNameBox" Header="User name" />
            <PasswordBox x:Name="PasswordBoxField" Header="Password" KeyDown="OnPasswordKeyDown" />
§CONFIRMBOX§TENANTBOX            <Button x:Name="SignInButton" Content="Sign in" Style="{ThemeResource AccentButtonStyle}" Click="OnSignInClick" />
        </StackPanel>
    </Grid>
</UserControl>
""";

    private const string LoginCodeText = """
using §SERVICES;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace §NS;

/// <summary> The sign-in the main window shows until someone signs in; <c>signedIn</c> is called with the person. </summary>
public sealed partial class LoginView : UserControl
{
    private readonly Action<SignedInUser> _signedIn;§FIRSTFIELDS

    public LoginView(Action<SignedInUser> signedIn)
    {
        _signedIn = signedIn;
        InitializeComponent();§LOADED
    }
§TENANTLOAD
    private async void OnSignInClick(object sender, RoutedEventArgs e) => await SignInAsync();

    private async void OnPasswordKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
            await SignInAsync();
    }

    private async Task SignInAsync()
    {
        SignInButton.IsEnabled = false;
        Problem.IsOpen = false;
        try
        {
            using var context = new §CTX();
§FIRSTSAVE            var user = await DesktopSignIn.SignInAsync(context, UserNameBox.Text, PasswordBoxField.Password§TENANTARG);
            _signedIn(user);
        }
        catch (SignInException ex)
        {
            Show(ex.Problem switch
            {
                SignInProblem.TooManyTries => "§TOOMANY",
§NOTMEMBER                _ => "§WRONG"
            });
            await ShowSetupAsync();
        }
        catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException or System.IO.InvalidDataException)
        {
            Show("§UNAVAILABLE");
            await ShowSetupAsync();
        }
        finally
        {
            SignInButton.IsEnabled = true;
        }
    }

    private void Show(string message)
    {
        Problem.Message = message;
        Problem.IsOpen = true;
        PasswordBoxField.Password = "";
    }

    // the database check (DatabaseCheck.cs), run when the view opens and after a sign-in fails, so the view says why instead of only "not right"
    private async Task ShowSetupAsync()
    {
        var report = await DatabaseCheck.RunAsync();
        string? problem = DatabaseCheck.Problem(report);
        bool show = problem is not null && !(§FIRSTFLAG && report.Problem == "§NOPEOPLECODE");
        Setup.Message = show ? problem : "";
        Setup.IsOpen = show;
    }
§FIRSTLOAD}
""";

    private const string FirstXaml = $$"""
            <TextBlock x:Name="FirstHint" Text="{{UserScreenWords.FirstPersonHint}}" Visibility="Collapsed" Style="{ThemeResource CaptionTextBlockStyle}" Opacity="0.7" TextWrapping="Wrap" />

""";

    private const string ConfirmXaml = $$"""
            <PasswordBox x:Name="ConfirmBox" Header="{{UserScreenWords.ConfirmLabel}}" Visibility="Collapsed" KeyDown="OnPasswordKeyDown" />

""";

    private const string FirstLoad = $$"""

    // an empty user table has nobody to sign in: the sign-in turns into the creation of the first administrator
    private async Task ShowFirstPersonOfferAsync()
    {
        try
        {
            using var context = new §CTX();
            if (!await DesktopSignIn.NoPeopleAsync(context))
                return;
        }
        catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException or System.IO.InvalidDataException)
        {
            return;
        }
        _first = true;
        TitleText.Text = "{{UserScreenWords.FirstPersonTitle}}";
        FirstHint.Visibility = Visibility.Visible;
        ConfirmBox.Visibility = Visibility.Visible;§HIDETENANT
        SignInButton.Content = "{{UserScreenWords.FirstPersonButton}}";
    }

    // false when the typed values are not good enough; the reason is shown
    private bool CheckFirstPerson()
    {
        if (string.IsNullOrWhiteSpace(UserNameBox.Text))
            Show("{{UserScreenWords.UserNameRequired}}");
        else if (PasswordBoxField.Password.Length < DesktopSignIn.MinimumPasswordLength)
            Show(DesktopSignIn.PasswordTooShort);
        else if (PasswordBoxField.Password != ConfirmBox.Password)
            Show("{{UserScreenWords.PasswordsDiffer}}");
        else
            return true;
        ConfirmBox.Password = "";
        return false;
    }
""";

    private const string FirstSave = $$"""
            if (_first)
            {
                if (!CheckFirstPerson())
                    return;
                if (!await DesktopSignIn.CreateFirstAsync(context, UserNameBox.Text, PasswordBoxField.Password))
                {
                    _first = false;
                    TitleText.Text = "Sign in";
                    FirstHint.Visibility = Visibility.Collapsed;
                    ConfirmBox.Visibility = Visibility.Collapsed;
                    SignInButton.Content = "Sign in";
                    Show("{{UserScreenWords.FirstPersonTaken}}");
                    return;
                }
            }
""";
}
