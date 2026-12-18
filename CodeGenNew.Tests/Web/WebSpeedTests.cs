using CodeGenNew.Core;
using CodeGenNew.Core.Web;
using CodeGenNew.TemplateEngine;

namespace CodeGenNew.Tests.Web;

/// <summary> Specs item 1 (website speed), React: each page is a chunk loaded when its route is first opened, a menu link starts loading it when the pointer or keyboard reaches it,
/// the index page paints its first styles inline, the API compresses its answers and the container's server caches the build's hashed files. WebSpeed=false gives the old output. </summary>
[TestClass]
public class WebSpeedTests
{
    private static readonly (string, string) Off = ("WebSpeed", "false");

    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Acme")));

    private static async Task<string> Run(string template, object model, params (string, string)[] values)
    {
        var project = Project(values);
        var result = model switch
        {
            DatabaseModel database => await Repo.Cache.RunAsync(Repo.Template(template), database, project),
            TableModel table => await Repo.Cache.RunAsync(Repo.Template(template), table, project),
            _ => await Repo.Cache.RunAsync(Repo.Template(template), project)
        };
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        return result.GeneratedText!.ReplaceLineEndings("\n");
    }

    private static DatabaseModel Database() => new() { DatabaseName = "Acme", SchemaName = "dbo", Tables = [Sample.Holiday(), Sample.NaturalKey()] };

    [TestMethod]
    public void The_setting_is_on_unless_it_says_false()
    {
        Assert.IsTrue(Project().WebSpeed);
        Assert.IsTrue(Project(("WebSpeed", "true")).WebSpeed);
        Assert.IsFalse(Project(Off).WebSpeed);
        Assert.IsFalse(Project(("WebSpeed", "No")).WebSpeed);
        Assert.IsFalse(Project(("WebSpeed", "0")).WebSpeed);
    }

    [TestMethod]
    public async Task Every_page_of_the_screens_is_a_lazy_chunk_with_a_loader_and_no_eager_import()
    {
        string screens = await Run("TSX_Screens_v1.tt", Database());

        Expect.Contains(screens, "import { lazy } from 'react';");
        Expect.Contains(screens, "const loadHolidayPage = () => import('./pages/HolidayPage').then((m) => ({ default: m.HolidayPage }));");
        Expect.Contains(screens, "const HolidayPage = lazy(loadHolidayPage);");
        Expect.Contains(screens, "const AboutPage = lazy(loadAboutPage);");
        Expect.Contains(screens, "element: <HolidayPage />, load: loadHolidayPage },");
        Expect.DoesNotContain(screens, "import { HolidayPage }");
        Expect.DoesNotContain(screens, "import { AboutPage }");
    }

    [TestMethod]
    public async Task With_WebSpeed_false_the_pages_are_imported_as_before()
    {
        string screens = await Run("TSX_Screens_v1.tt", Database(), Off);

        Expect.Contains(screens, "import { HolidayPage } from './pages/HolidayPage';");
        Expect.Contains(screens, "{ path: 'holiday', label: 'Holiday', element: <HolidayPage /> },");
        Expect.DoesNotContain(screens, "lazy");
        Expect.DoesNotContain(screens, "load:");
    }

    [TestMethod]
    public async Task The_shell_waits_for_a_chunk_behind_one_Suspense_and_a_menu_link_loads_its_page_on_hover_focus_and_touch()
    {
        foreach (var values in new (string, string)[][] { [], [("Auth", "true"), ("AuthProvider", "Local")] })
        {
            string shell = await Run("TSX_EssentialShell_v1.tt", new object(), values);

            Expect.Contains(shell, "Suspense");
            Expect.Contains(shell, "<Suspense fallback={<div className=\"route-loading\"");
            Expect.Contains(shell, "</Suspense>");
            Expect.Contains(shell, "const warm = (screen: object) =>");
            Expect.Contains(shell, "onMouseEnter={() => warm(s)} onFocus={() => warm(s)} onTouchStart={() => warm(s)}");
            Expect.Contains(shell, "<style>" + WebSpeed.CriticalCss + "</style>");
            Expect.Contains(shell, "vite:preloadError");

            string plain = await Run("TSX_EssentialShell_v1.tt", new object(), [.. values, Off]);
            Expect.DoesNotContain(plain, "Suspense");
            Expect.DoesNotContain(plain, "warm");
            Expect.DoesNotContain(plain, "<style>");
            Expect.DoesNotContain(plain, "preloadError");
        }
    }

    [TestMethod]
    public async Task The_nginx_file_compresses_and_caches_with_the_shared_values_and_WebSpeed_false_leaves_both_out()
    {
        string docker = await Run("TSX_EssentialDocker_v1.tt", new object());

        Expect.Contains(docker, "gzip on;");
        Expect.Contains(docker, "gzip_types " + WebSpeed.GzipTypes + ";");
        Expect.Contains(docker, "add_header Cache-Control \"" + WebSpeed.HashedFileCacheControl + "\";");
        Expect.Contains(docker, "add_header Cache-Control \"" + WebSpeed.EntryPageCacheControl + "\";");

        string plain = await Run("TSX_EssentialDocker_v1.tt", new object(), Off);
        Expect.DoesNotContain(plain, "gzip");
        Expect.DoesNotContain(plain, "Cache-Control");
        Expect.Contains(plain, "location /api/");
    }

    [TestMethod]
    public async Task The_API_compresses_its_answers_unless_the_production_profile_already_does_or_WebSpeed_is_false()
    {
        string program = await Run("API_EssentialProgram_v1.tt", new object());
        Expect.Contains(program, "builder.Services.AddResponseCompression(options => options.EnableForHttps = true);");
        Expect.Contains(program, "app.UseResponseCompression();");

        string production = await Run("API_EssentialProgram_v1.tt", new object(), ("ApiProduction", "true"));
        Assert.AreEqual(1, production.Split("AddResponseCompression(").Length - 1, "the profile registers it once");
        Expect.DoesNotContain(production, "options.EnableForHttps");

        string plain = await Run("API_EssentialProgram_v1.tt", new object(), Off);
        Expect.DoesNotContain(plain, "AddResponseCompression");
        Expect.DoesNotContain(plain, "UseResponseCompression");
    }

    [TestMethod]
    public void The_React_text_is_what_the_templates_write()
    {
        CollectionAssert.AreEqual(
            new[]
            {
                "const loadOrdersPage = () => import('./pages/OrdersPage').then((m) => ({ default: m.OrdersPage }));",
                "const OrdersPage = lazy(loadOrdersPage);"
            },
            ReactWebSpeed.LazyPage("OrdersPage", "pages").ToList());
        Assert.AreEqual(", load: loadOrdersPage", ReactWebSpeed.LoaderOf("OrdersPage"));
        Expect.Contains(ReactWebSpeed.PreloadErrorHandler(), "window.location.reload();");
    }

    [TestMethod]
    public async Task The_request_helper_keeps_reads_a_few_seconds_joins_equal_reads_and_forgets_everything_on_a_write()
    {
        string client = await Run("TSX_EssentialSupport_v1.tt", new object());

        Expect.Contains(client, "async function send(path: string, init?: RequestInit): Promise<string> {");
        Expect.Contains(client, "const READ_KEPT_MS = " + WebSpeed.ReadKeptSeconds * 1000 + ";");
        Expect.Contains(client, "export function clearRequestCache(): void {");
        Expect.Contains(client, "try { text = await send(path, init); } finally { clearRequestCache(); }");
        Expect.Contains(client, "const NEVER_KEPT = /\\/(dashboard|features|subscription|cart|usage|tokens|sessions|stats|health)(\\/|\\?|$)/;");
        Expect.Contains(client, "const key = path;");
        Expect.DoesNotContain(client, "getToken");

        string signedIn = await Run("TSX_EssentialSupport_v1.tt", new object(), ("Auth", "true"), ("AuthProvider", "Local"));
        Expect.Contains(signedIn, "const NEVER_KEPT = /\\/(auth|dashboard|");
        Expect.Contains(signedIn, "const key = (getToken() ?? '') + ' ' + path;");   // one person's answers are never given to another

        string plain = await Run("TSX_EssentialSupport_v1.tt", new object(), Off);
        Expect.Contains(plain, "export async function request<T>(path: string, init?: RequestInit): Promise<T> {");
        Expect.DoesNotContain(plain, "clearRequestCache");
        Expect.DoesNotContain(plain, "SkeletonRows");
    }

    [TestMethod]
    public async Task The_support_files_write_the_placeholder_rows_and_clear_the_cache_between_tests()
    {
        string support = await Run("TSX_EssentialSupport_v1.tt", new object());

        Expect.Contains(support, "@@@FILE src/components/SkeletonRows.tsx@@@");
        Expect.Contains(support, "export function SkeletonRows({ columns, rows = " + WebSpeed.PlaceholderRows + " }");
        Expect.Contains(support, "beforeEach(() => clearRequestCache());");

        string styles = await Run("TSX_EssentialStyles_v1.tt", new object());
        Expect.Contains(styles, ".skeleton-row td { height: " + WebSpeed.PlaceholderRowHeight + ";");
        Expect.Contains(styles, "prefers-reduced-motion");
    }

    [TestMethod]
    public async Task A_grid_shows_placeholder_rows_until_its_first_page_has_arrived()
    {
        string page = await Run("TSX_Page_v1.tt", Sample.Holiday());
        Expect.Contains(page, "import { SkeletonRows } from '../components/SkeletonRows';");
        Expect.Contains(page, "{!loaded && <SkeletonRows columns={");
        Assert.IsLessThan(page.IndexOf("shownRows.map(", StringComparison.Ordinal), page.IndexOf("{!loaded && <SkeletonRows", StringComparison.Ordinal), "the placeholders come before the rows");

        string plain = await Run("TSX_Page_v1.tt", Sample.Holiday(), Off);
        Expect.DoesNotContain(plain, "SkeletonRows");
    }

    [TestMethod]
    public async Task The_API_answers_a_repeated_read_with_304_and_the_file_is_left_out_with_WebSpeed_false()
    {
        string program = await Run("API_EssentialProgram_v1.tt", new object());
        Expect.Contains(program, "@@@FILE ConditionalGet.cs@@@");
        Expect.Contains(program, "public static WebApplication UseConditionalGet(this WebApplication app)");
        Expect.Contains(program, "Cache-Control: private, no-cache");
        Expect.Contains(program, "app.UseConditionalGet();");
        Assert.IsLessThan(program.IndexOf("app.UseCors();", StringComparison.Ordinal), program.IndexOf("app.UseConditionalGet();", StringComparison.Ordinal));

        string plain = await Run("API_EssentialProgram_v1.tt", new object(), Off);
        Expect.DoesNotContain(plain, "ConditionalGet");
    }

    [TestMethod]
    public void The_conditional_get_file_compares_the_version_a_caller_holds_and_streams_anything_that_is_not_JSON()
    {
        string file = WebSpeed.ConditionalGetFile("Acme.Api.Apis");

        Expect.Contains(file, "namespace Acme.Api.Apis;");
        Expect.Contains(file, "response.Headers.CacheControl = \"private, no-cache\";");
        Expect.Contains(file, "response.Headers.Append(\"Vary\", \"Authorization\");");
        Expect.Contains(file, "response.StatusCode = StatusCodes.Status304NotModified;");
        Expect.Contains(file, "StartsWith(\"application/json\"");
        Expect.Contains(file, "!context.Response.Headers.ContainsKey(\"Content-Disposition\")");
        Expect.Contains(file, "context.Request.Path.StartsWithSegments(\"/api\")");
    }
}
