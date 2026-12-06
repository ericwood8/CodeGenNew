namespace CodeGenNew.Core.Quoting;

/// <summary> The bot check pieces of the Request a Quote form in React, Angular and Blazor (<c>QuoteRequestBotCheck</c>): the box of the service, the script that draws it, and the answer it writes into the form, which is sent with the request.
/// Every method answers an empty text when the project has no bot check, so the form of a project without one is the same as before. </summary>
public static class QuoteBotScreens
{
    /// <summary> The function that loads the service's script once and draws its box into the element; the same text in every front end, typed for TypeScript or plain for the page of Blazor. </summary>
    public static string Loader(BotWidget bot, string siteKey, bool typed)
    {
        string window = typed ? "(window as any)" : "window";
        string box = typed ? "box: HTMLElement" : "box";
        string script = typed ? "let script = document.querySelector<HTMLScriptElement>('script[data-bot]');" : "var script = document.querySelector('script[data-bot]');";
        string api = typed ? "const api = " : "var api = ";
        string render = typed ? "const render = () => {" : "var render = function () {";
        return $$"""
function showBotCheck({{box}}) {
  {{render}} {{api}}{{window}}['{{bot.Global}}']; if (api && !box.getAttribute('data-bot')) { box.setAttribute('data-bot', '1'); api.render(box, { sitekey: '{{siteKey}}' }); } };
  if ({{window}}['{{bot.Global}}']) { render(); return; }
  {{script}}
  if (!script) { script = document.createElement('script'); script.src = '{{bot.Script}}?render=explicit'; script.async = true; script.setAttribute('data-bot', '1'); document.head.appendChild(script); }
  script.addEventListener('load', render);
}
""";
    }

    // React

    public static string ReactHooks(BotWidget? bot) => bot is null ? "useState" : "useEffect, useRef, useState";

    public static string ReactLoader(BotWidget? bot, string siteKey) => bot is null ? "" : "\n/** The bot check of the page: its script is loaded once and draws the box. */\n" + Loader(bot, siteKey, true);

    public static string ReactRefs(BotWidget? bot) => bot is null ? "" : "  const formRef = useRef<HTMLFormElement>(null);\n  const boxRef = useRef<HTMLDivElement>(null);\n\n  useEffect(() => { if (open && boxRef.current) showBotCheck(boxRef.current); }, [open]);\n";

    public static string ReactToken(BotWidget? bot) => bot is null ? ""
        : $"        const token = (formRef.current?.elements.namedItem('{bot.Field}') as HTMLInputElement | null)?.value ?? '';\n        if (!token) {{\n          setMessage('{QuoteIntakeWords.BotMissing}');\n          return;\n        }}\n";

    public static string ReactTokenField(BotWidget? bot) => bot is null ? "" : ", botToken: token";

    public static string ReactFormRef(BotWidget? bot) => bot is null ? "" : "ref={formRef} ";

    public static string ReactBox(BotWidget? bot) => bot is null ? "" : $"      <div ref={{boxRef}} className=\"{bot.Box}\"></div>\n";

    // Angular

    public static string AngularCoreImports(BotWidget? bot) => bot is null ? "ChangeDetectionStrategy, Component, Input, OnInit" : "ChangeDetectionStrategy, Component, ElementRef, Input, OnInit";

    public static string AngularLoader(BotWidget? bot, string siteKey) => bot is null ? "" : "\n/** The bot check of the page: its script is loaded once and draws the box. */\n" + Loader(bot, siteKey, true);

    public static string AngularBox(BotWidget? bot) => bot is null ? "" : $"  <div class=\"{bot.Box}\"></div>\n";

    public static string AngularHost(BotWidget? bot) => bot is null ? "" : ", private host: ElementRef<HTMLElement>";

    public static string AngularShow(BotWidget? bot) => bot is null ? "" : $"\n    setTimeout(() => {{ const box = this.host.nativeElement.querySelector('.{bot.Box}') as HTMLElement | null; if (box) showBotCheck(box); }});";

    public static string AngularToken(BotWidget? bot) => bot is null ? ""
        : $"    const token = (this.host.nativeElement.querySelector('[name=\"{bot.Field}\"]') as HTMLInputElement | null)?.value ?? '';\n    if (!token) {{\n      this.message = '{QuoteIntakeWords.BotMissing}';\n      return;\n    }}\n";

    public static string AngularTokenField(BotWidget? bot) => bot is null ? "" : ", botToken: token";

    // Blazor

    public static string BlazorInject(BotWidget? bot) => bot is null ? "" : "@using Microsoft.JSInterop\n@inject IJSRuntime JS\n";

    public static string BlazorBox(BotWidget? bot) => bot is null ? "" : $"        <div id=\"quote-bot\" class=\"{bot.Box}\"></div>\n";

    public static string BlazorCode(BotWidget? bot, string siteKey)
    {
        if (bot is null)
            return "";
        string loader = BlazorLoaderLiteral(Loader(bot, siteKey, false));
        return $$"""
    private bool CheckDrawn;

    private const string BotLoader =
        {{loader}};

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (IsOpen && !CheckDrawn)
        {
            CheckDrawn = true;
            await JS.InvokeVoidAsync("eval", "(" + BotLoader + ")(document.getElementById('quote-bot'))");
        }
    }

""";
    }

    /// <summary> The text as C# string pieces joined with +, one for each line (a raw string literal is not read the same way inside a razor code block). </summary>
    private static string BlazorLoaderLiteral(string text) =>
        string.Join(" +\n        ", text.TrimEnd('\n').Split('\n').Select(line => "\"" + line.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\\n\""));

    public static string BlazorToken(BotWidget? bot) => bot is null ? ""
        : $"                string token = await JS.InvokeAsync<string?>(\"eval\", \"document.querySelector('[name=\\\"{bot.Field}\\\"]')?.value ?? ''\") ?? \"\";\n                if (token.Length == 0)\n                {{\n                    Message = \"{QuoteIntakeWords.BotMissing}\";\n                    return;\n                }}\n";

    public static string BlazorTokenField(BotWidget? bot) => bot is null ? "" : ", [\"botToken\"] = token";

    // the tests of the three forms: the answer of the service is put where the service's script would put it

    public static string ReactTestToken(BotWidget? bot) => bot is null ? ""
        : $"    const check = document.createElement('input');\n    check.name = '{bot.Field}';\n    check.value = 'good';\n    screen.getByRole('form').appendChild(check);\n";

    public static string ReactTestField(BotWidget? bot) => bot is null ? "" : ", botToken: 'good'";

    public static string ReactTestMissing(BotWidget? bot) => bot is null ? ""
        : $"\n  it('asks for the check before it posts', () => {{\n    const send = vi.spyOn({QuoteRequestScreens.ReactApiName}, 'send').mockResolvedValue(undefined);\n    render(<{QuoteRequestScreens.ReactName} product=\"Wire\" productKey={{1}} />);\n    fireEvent.click(screen.getByRole('button', {{ name: '{QuoteRequestWords.Title}' }}));\n    fill('{QuoteRequestWords.NameLabel}', 'Ann Lee');\n    fill('{QuoteRequestWords.EmailLabel}', 'ann@example.test');\n    fireEvent.click(screen.getByRole('button', {{ name: '{QuoteRequestWords.Send}' }}));\n    expect(screen.getByRole('alert')).toHaveTextContent('{QuoteIntakeWords.BotMissing}');\n    expect(send).not.toHaveBeenCalled();\n  }});\n";

    public static string AngularSpecToken(BotWidget? bot) => bot is null ? ""
        : $"    const check = document.createElement('input');\n    check.name = '{bot.Field}';\n    check.value = 'good';\n    (fixture.nativeElement as HTMLElement).appendChild(check);\n";

    public static string AngularSpecField(BotWidget? bot) => bot is null ? "" : ", botToken: 'good'";

    public static string AngularSpecMissing(BotWidget? bot, string path) => bot is null ? ""
        : $"\n  it('asks for the check before it posts', async () => {{\n    const fixture = await create();\n    const http = TestBed.inject(HttpTestingController);\n    const form = fixture.componentInstance;\n    form.form.name = 'Ann Lee';\n    form.form.email = 'ann@example.test';\n    form.send();\n    expect(form.message).toBe('{QuoteIntakeWords.BotMissing}');\n    http.expectNone('{path}');\n  }});\n";

    public static string BlazorTestSetup(BotWidget? bot) => bot is null ? ""
        : $"        JSInterop.Setup<string?>(\"eval\", call => call.Arguments.Count > 0 && call.Arguments[0]?.ToString()?.Contains(\"{bot.Field}\") == true).SetResult(\"good\");\n";

    public static string BlazorTestField(BotWidget? bot) => bot is null ? "" : "\n        StringAssert.Contains(posted.Body, \"\\\"botToken\\\":\\\"good\\\"\");";

    public static string BlazorTestMissing(BotWidget? bot) => bot is null ? ""
        : $"\n    [TestMethod]\n    public void Asks_for_the_check_before_it_posts()\n    {{\n        var form = Render<{QuoteRequestScreens.BlazorClass}>(p => p.Add(x => x.Product, \"Wire\").Add(x => x.ProductKey, \"1\"));\n        form.Find(\"button\").Click();\n        Fill(form, \"Ann Lee\", \"ann@example.test\");\n        form.Find(\"form\").Submit();\n        form.WaitForAssertion(() => StringAssert.Contains(form.Markup, \"{QuoteIntakeWords.BotMissing}\"));\n        Assert.IsFalse(Api.Requests.Any(r => r.Method == HttpMethod.Post));\n    }}\n";
}
