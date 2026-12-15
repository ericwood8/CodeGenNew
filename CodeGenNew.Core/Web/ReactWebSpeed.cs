using System.Text;

namespace CodeGenNew.Core.Web;

/// <summary> The React text of the speed features (<see cref="WebSpeed"/>): a page loaded when its route is first opened, and started loading when the pointer or the keyboard reaches
/// its menu link. The templates call these so the text is one place and the tests can check it. </summary>
public static class ReactWebSpeed
{
    /// <summary> The two lines that make a page a separate chunk: <c>load&lt;Page&gt;</c> (what a prefetch calls) and the lazy component of the same name as the page. </summary>
    public static IEnumerable<string> LazyPage(string page, string pagesFolder)
    {
        yield return $"const load{page} = () => import('./{pagesFolder}/{page}').then((m) => ({{ default: m.{page} }}));";
        yield return $"const {page} = lazy(load{page});";
    }

    /// <summary> The ordinary import of a page, for a project that turns the speed features off. </summary>
    public static string EagerImport(string page, string pagesFolder) => $"import {{ {page} }} from './{pagesFolder}/{page}';";

    /// <summary> The screen entry's loader, which <c>App.tsx</c> calls to start loading the page before it is opened. </summary>
    public static string LoaderOf(string page) => $", load: load{page}";

    /// <summary> What <c>App.tsx</c> shows while a page's chunk arrives: it keeps the page's height, so the menu and top bar do not jump. </summary>
    public const string FallbackElement = "<div className=\"route-loading\" role=\"status\" aria-busy=\"true\" aria-label=\"Loading\" />";

    /// <summary> The App.tsx helper and handlers: the chunk of a screen starts loading when the pointer, a touch or the keyboard reaches its link, so the click finds it loaded. Asking again is free
    /// (the browser keeps the module), and a failed load is ignored here: the click then tries again and shows the real error. </summary>
    public static string PrefetchHelper() =>
        "// the chunk of a screen starts loading when the pointer, a touch or the keyboard reaches its menu link; asking again costs nothing\n" +
        "const loadOf = (screen: object): (() => Promise<unknown>) | undefined => (screen as { load?: () => Promise<unknown> }).load;\n" +
        "const warm = (screen: object) => { loadOf(screen)?.()?.catch(() => undefined); };\n";

    /// <summary> The NavLink attributes that call <c>warm</c>. </summary>
    public const string PrefetchAttributes = "onMouseEnter={() => warm(s)} onFocus={() => warm(s)} onTouchStart={() => warm(s)}";

    /// <summary> main.tsx: after a new deployment the old page may ask for a chunk that no longer exists; the page then loads again once (the session flag stops a loop). </summary>
    public static string PreloadErrorHandler()
    {
        var sb = new StringBuilder();
        sb.Append("// a new deployment replaces the hashed chunks: a page that is still open and asks for an old one reloads once to get the new files\n");
        sb.Append("window.addEventListener('vite:preloadError', () => {\n");
        sb.Append("  try {\n");
        sb.Append("    if (Date.now() - Number(sessionStorage.getItem('chunkReload') ?? 0) < 10000) return;\n");
        sb.Append("    sessionStorage.setItem('chunkReload', String(Date.now()));\n");
        sb.Append("  } catch { /* storage unavailable: reload anyway */ }\n");
        sb.Append("  window.location.reload();\n");
        sb.Append("});\n");
        return sb.ToString();
    }
}
