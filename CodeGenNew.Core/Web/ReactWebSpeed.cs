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

    /// <summary> What client.ts holds for the read cache (improvement 6): the answer to a GET is kept for <see cref="WebSpeed.ReadKeptSeconds"/>, the same GET asked twice at once is one call, any write clears
    /// everything (so a person never sees a list that their own change made old), and a sign-in is part of the key (one person's answers are never given to another). The answer is kept as text and read again for
    /// each caller, so a page that changes the rows it was given changes nothing for the next page. <paramref name="auth"/> adds the token to the key. </summary>
    public static string ReadCache(bool auth)
    {
        string who = auth ? "(getToken() ?? '') + ' ' + " : "";
        string never = string.Join("|", auth ? WebSpeed.NeverKeptRoutes.Prepend("auth") : WebSpeed.NeverKeptRoutes);
        return $$"""
            // WebSpeed: the answer to a read is kept for a few seconds, the same read asked twice at once is one call, and any write clears everything
            const READ_KEPT_MS = {{WebSpeed.ReadKeptSeconds * 1000}};
            const READ_KEPT_MAX = {{WebSpeed.ReadKeptMaximum}};
            const NEVER_KEPT = /\/({{never}})(\/|\?|$)/;   // answers that change without a write by this person: a count, a status, the flags, the sign-in
            const kept = new Map<string, { at: number; text: string }>();
            const asked = new Map<string, Promise<string>>();
            let generation = 0;

            /** Forget every kept answer (a write calls this; so can a screen after a change the API made by itself). */
            export function clearRequestCache(): void {
              generation++;
              kept.clear();
              asked.clear();
            }

            export async function request<T>(path: string, init?: RequestInit): Promise<T> {
              const method = (init?.method ?? 'GET').toUpperCase();
              let text: string;
              if (method !== 'GET') {
                try { text = await send(path, init); } finally { clearRequestCache(); }
              } else if (NEVER_KEPT.test(path)) {
                text = await send(path, init);
              } else {
                const key = {{who}}path;
                const hit = kept.get(key);
                if (hit && Date.now() - hit.at < READ_KEPT_MS) {
                  text = hit.text;
                } else {
                  let call = asked.get(key);
                  if (!call) {
                    const started = generation;
                    const own: Promise<string> = send(path, init).then((value) => {
                      if (started === generation) {
                        kept.set(key, { at: Date.now(), text: value });
                        if (kept.size > READ_KEPT_MAX) kept.delete(kept.keys().next().value!);
                      }
                      return value;
                    }).finally(() => { if (asked.get(key) === own) asked.delete(key); });
                    asked.set(key, own);
                    call = own;
                  }
                  text = await call;
                }
              }
              return (text ? JSON.parse(text) : undefined) as T;
            }
            """;
    }

    /// <summary> src/components/SkeletonRows.tsx: what a grid shows in place of its rows while its first page is on the way. The rows have the height of real ones, so the page does not grow when the data arrives. </summary>
    public static string SkeletonRowsComponent() =>
        $$"""
        // What a grid shows in place of its rows while its first page is on the way (WebSpeed): rows as high as real ones, so the page does not grow when the data arrives.
        export function SkeletonRows({ columns, rows = {{WebSpeed.PlaceholderRows}} }: { columns: number; rows?: number }) {
          return (
            <>
              {Array.from({ length: rows }, (_, index) => (
                <tr key={index} className="skeleton-row" aria-hidden="true">
                  <td colSpan={columns}><span className="skeleton-bar" /></td>
                </tr>
              ))}
            </>
          );
        }
        """;

    /// <summary> The grid's placeholder rows, written inside its <c>tbody</c> until the first page has arrived (<c>loaded</c> is the page's own flag). </summary>
    public static string SkeletonRowsElement(int columns) => $"{{!loaded && <SkeletonRows columns={{{columns}}} />}}";

    /// <summary> The lines of the style sheet for the placeholders, the loading box of a route and the reserved heights. </summary>
    public static string StyleRules() =>
        $$"""
        .skeleton-row td { height: {{WebSpeed.PlaceholderRowHeight}}; padding: 0 8px; }
        .skeleton-bar { display: block; height: 0.9rem; border-radius: 4px; background: #8882; animation: skeleton-pulse 1.2s ease-in-out infinite; }
        @keyframes skeleton-pulse { 50% { opacity: 0.45; } }
        @media (prefers-reduced-motion: reduce) { .skeleton-bar { animation: none; } }
        .dashboard-strip { min-height: {{WebSpeed.DashboardCardsMinHeight}}; }
        """;
}
