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
        foreach (var values in new (string, string)[][] { [], [("Auth", "true")] })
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
}
