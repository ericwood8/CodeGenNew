namespace CodeGenNew.Core.Web;

/// <summary> What makes a generated web front end load fast, written once so every web stack (React now; Angular, Blazor and the others later) says the same thing
/// (<c>WebSpeed</c> project setting, on unless <c>WebSpeed=false</c>; Specs item 1). Nothing here is stack-specific: the React text lives in <see cref="ReactWebSpeed"/>. </summary>
public static class WebSpeed
{
    /// <summary> <c>Cache-Control</c> of the build's hashed files (a changed file has a new name, so the old one never goes stale): a year, never asked about again. </summary>
    public const string HashedFileCacheControl = "public, max-age=31536000, immutable";

    /// <summary> <c>Cache-Control</c> of the entry page (it names the current hashed files): the browser asks every time and gets a 304 when nothing changed. </summary>
    public const string EntryPageCacheControl = "no-cache";

    /// <summary> The text types a server compresses: the page, the scripts and styles, and the API's JSON lists (text/html is always compressed once compression is on). </summary>
    public static readonly IReadOnlyList<string> CompressibleTypes =
    [
        "application/javascript", "text/javascript", "text/css", "application/json", "image/svg+xml", "text/plain", "application/xml"
    ];

    /// <summary> The types as nginx's <c>gzip_types</c> wants them. </summary>
    public static string GzipTypes => string.Join(' ', CompressibleTypes);

    /// <summary> A response smaller than this is sent as it is: compressing it costs more than it saves. </summary>
    public const int CompressMinimumBytes = 1024;

    /// <summary> The styles that paint the empty page before the first script has run: no white flash, and the page already has the height and the font the app will use, so nothing
    /// moves when the app appears. These are the same values as the app's own style sheet. </summary>
    public const string CriticalCss = "html{color-scheme:light dark}body{margin:0;font-family:system-ui,sans-serif}#root{min-height:100vh}";

    /// <summary> How long a front end keeps the answer to a read before it asks the API again, and the most answers it keeps. A write clears them all at once, so a person never sees a list
    /// that their own change has made old; a change by someone else shows after at most this long. </summary>
    public const int ReadKeptSeconds = 10;
    public const int ReadKeptMaximum = 200;

    /// <summary> The routes whose answer changes without a write by this person (a count, a status, the flags, the sign-in): a front end always asks the API for these. A path matches when it
    /// holds one of the names as a whole segment (a front end with a sign-in adds auth). </summary>
    public static readonly IReadOnlyList<string> NeverKeptRoutes = ["dashboard", "features", "subscription", "cart", "usage", "tokens", "sessions", "stats", "health"];

    /// <summary> The rows a grid shows as a placeholder while its first page is on the way, so the page does not grow when the rows arrive. </summary>
    public const int PlaceholderRows = 8;

    /// <summary> The height of a placeholder row (about one real row, buttons included) and of a picture's box, in the units the style sheet uses. </summary>
    public const string PlaceholderRowHeight = "2.6rem";

    /// <summary> The side of the square a product or tile picture is given before it loads (width and height attributes), so the text beside it does not move. </summary>
    public const int TilePictureEdge = 64;
    public const int ProductPictureEdge = 320;

    /// <summary> The smallest height of the strip of dashboard cards above a grid, kept while the cards load. </summary>
    public const string DashboardCardsMinHeight = "6rem";

    /// <summary> Whether the project asks for the speed features (<c>WebSpeed</c>, on unless it says false). </summary>
    public static bool Enabled(ProjectSettings project) => project.WebSpeed;

    /// <summary> The C# that turns on response compression in an ASP.NET API (Brotli and gzip, for the text types above). A bearer-token API puts no secret into a response body that
    /// a caller did not ask for, so compressing over HTTPS is safe (the BREACH attack needs a secret reflected next to attacker-chosen text). </summary>
    public static string ApiCompressionServices(string indent = "") =>
        $"{indent}builder.Services.AddResponseCompression(options => options.EnableForHttps = true);";

    /// <summary> The C# file that makes the API's reads revalidate: a JSON answer to a GET under /api gets a weak ETag (a hash of the body), <c>Cache-Control: private, no-cache</c> and <c>Vary: Authorization</c>,
    /// and a request that already holds that version gets <c>304 Not Modified</c> with no body. The browser does the rest by itself: it keeps the answer, asks again each time and sends nothing new when
    /// nothing changed. It is private (a shared cache never keeps it), and it varies with the signed-in person, so one person's rows are never shown to another. Files, CSV and other answers that are
    /// not JSON pass straight through, unbuffered. Every web stack that talks to the generated API gets it. </summary>
    public static string ConditionalGetFile(string apiNamespace) =>
        $$"""
        using System.Security.Cryptography;

        namespace {{apiNamespace}};

        /// <summary> Lets a browser or an app ask "has this changed?" instead of downloading a list again (WebSpeed=false leaves it out): a JSON answer to a GET under /api carries a weak ETag, and a request that
        /// already holds that version gets 304 with no body. The answer is private to the signed-in person (Cache-Control: private, no-cache; Vary: Authorization). Other answers pass straight through. </summary>
        public static class ConditionalGet
        {
            public static WebApplication UseConditionalGet(this WebApplication app)
            {
                app.Use(async (context, next) =>
                {
                    if (!HttpMethods.IsGet(context.Request.Method) || !context.Request.Path.StartsWithSegments("/api"))
                    {
                        await next();
                        return;
                    }

                    var original = context.Response.Body;
                    var body = new RevalidatedBody(context, original);
                    context.Response.Body = body;
                    try
                    {
                        await next();
                        await body.CompleteAsync();
                    }
                    finally
                    {
                        context.Response.Body = original;
                    }
                });
                return app;
            }

            /// <summary> Holds a JSON answer until it is complete, then sends it with its ETag, or sends 304; any other answer is written through as it comes. </summary>
            private sealed class RevalidatedBody(HttpContext context, Stream inner) : Stream
            {
                private readonly MemoryStream _held = new();
                private bool? _holding;

                private bool Holding => _holding ??= context.Response.StatusCode == StatusCodes.Status200OK
                    && context.Response.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true
                    && !context.Response.Headers.ContainsKey("Content-Disposition");

                public async Task CompleteAsync()
                {
                    if (_holding != true)
                        return;

                    var response = context.Response;
                    string tag = "W/\"" + Convert.ToBase64String(SHA256.HashData(_held.GetBuffer().AsSpan(0, (int)_held.Length)), 0, 12) + "\"";
                    response.Headers.ETag = tag;
                    response.Headers.CacheControl = "private, no-cache";
                    response.Headers.Append("Vary", "Authorization");

                    if (string.Join(",", context.Request.Headers.IfNoneMatch.ToArray()).Contains(tag, StringComparison.Ordinal))
                    {
                        response.StatusCode = StatusCodes.Status304NotModified;
                        response.ContentType = null;
                        response.ContentLength = null;
                        return;
                    }

                    response.ContentLength = _held.Length;
                    await inner.WriteAsync(_held.GetBuffer().AsMemory(0, (int)_held.Length), context.RequestAborted);
                }

                public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
                {
                    if (!Holding)
                        return inner.WriteAsync(buffer, cancellationToken);
                    _held.Write(buffer.Span);
                    return ValueTask.CompletedTask;
                }

                public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

                public override void Write(byte[] buffer, int offset, int count)
                {
                    if (Holding)
                        _held.Write(buffer, offset, count);
                    else
                        inner.Write(buffer, offset, count);
                }

                public override Task FlushAsync(CancellationToken cancellationToken) => _holding == true ? Task.CompletedTask : inner.FlushAsync(cancellationToken);
                public override void Flush() { if (_holding != true) inner.Flush(); }
                public override bool CanRead => false;
                public override bool CanSeek => false;
                public override bool CanWrite => true;
                public override long Length => throw new NotSupportedException();
                public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
                public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
                public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
                public override void SetLength(long value) => throw new NotSupportedException();
            }
        }
        """;}
