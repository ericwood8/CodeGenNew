namespace CodeGenNew.Core.Trees;

/// <summary> The check of a tree and the write that follows it are two steps, so two requests at the same moment could each pass and together make a loop. Each API lets the writes of a tree table take turns.
/// The turn is held in the memory of one process: several instances of an API do not share it. </summary>
public static class TreeGate
{
    /// <summary> The ASP.NET helper; <c>Hold</c> is called once per tree table with its route. </summary>
    public const string CSharp = """
        /// <summary> The writes under a tree table's route take turns, so a check is not overtaken by another save before its own save is done (in this process). </summary>
        public static class TreeGate
        {
            public static void Hold(WebApplication app, string route)
            {
                var gate = new SemaphoreSlim(1, 1);
                app.Use(async (context, next) =>
                {
                    string method = context.Request.Method;
                    if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || !context.Request.Path.StartsWithSegments(route, StringComparison.OrdinalIgnoreCase))
                    {
                        await next();
                        return;
                    }
                    await gate.WaitAsync(context.RequestAborted);
                    try { await next(); }
                    finally { gate.Release(); }
                });
            }
        }


        """;

    /// <summary> The Python dependency of the table's router, written before the router. </summary>
    public const string Python = """"
        import asyncio

        from fastapi import Depends, Request

        TREE_TURN = asyncio.Lock()


        async def tree_gate(request: Request):
            """The writes of the tree take turns, so a check is not overtaken by another save before its own save is done (in this process)."""
            if request.method in ("GET", "HEAD", "OPTIONS"):
                yield
                return
            async with TREE_TURN:
                yield


        """";

    public const string PythonRouter = "router = APIRouter(dependencies=[Depends(tree_gate)])";

    /// <summary> The Rust middleware of the table's router. </summary>
    public const string Rust = """
        static TREE_TURN: tokio::sync::Mutex<()> = tokio::sync::Mutex::const_new(());

        /// The writes of the tree take turns, so a check is not overtaken by another save before its own save is done (in this process).
        async fn tree_gate(request: axum::extract::Request, next: axum::middleware::Next) -> axum::response::Response {
            if request.method().is_safe() {
                return next.run(request).await;
            }
            let _turn = TREE_TURN.lock().await;
            next.run(request).await
        }

        """;

    public const string RustLayer = "        .route_layer(axum::middleware::from_fn(tree_gate))";
}
