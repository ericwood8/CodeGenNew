using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Quoting;

namespace CodeGenNew.Core.Catalog;

/// <summary> The React own screen of a product (<see cref="CatalogViewPlan"/>): a breadcrumb, the fields, the detail text, the documents, a Specifications table, a quantity box with Add to Cart and a Recently Viewed strip. </summary>
public static class CatalogViewReact
{
    public const string UnknownText = "No product has this manufacturer and number.";
    public const string QuantityLabel = "Quantity";
    public const string PriceLabel = "Price";

    private static string JsString(string text) => "'" + text.Replace("\\", "\\\\").Replace("'", "\\'") + "'";
    public const string DocumentsLabel = "Documents and Guides";
    public const string DocumentsHeading = "Documents and Guides";

    private const string Answer = CatalogPageScreens.Answer;

    public const string TestAnswer = "{ product: { id: 1, title: 'Building Wire', code: 'NM-B-14/2', maker: 'SWR', upc: '012345678905', picture: null, detail: 'Solid copper conductor' }, trail: [{ id: 1, name: 'Wire' }, { id: 2, name: 'Building Wire Cable' }], documents: [{ id: 1, name: 'Data sheet', kind: 'Spec Sheet', url: 'https://example.test/nm14.pdf' }, { id: 2, name: 'Bad link', kind: null, url: 'javascript:alert(1)' }], attributes: [{ name: 'Gauge', values: ['14 AWG'] }] }";

    public static string PageName(CatalogViewPlan plan) => ScreenNames.BaseName(plan.Table.TableName) + "ViewPage";

    public static string Page(CatalogViewPlan plan, string apiVar, string apiFile, string apiFolder)
    {
        string viewed = $"recentlyViewed:/{plan.Route}";
        var o = new List<string>
        {
            "import { useEffect, useState } from 'react';",
            "import { useParams } from 'react-router-dom';",
            $"import {{ {apiVar} }} from '../{apiFolder}/{apiFile}';",
        };
        if (plan.Price is { } price)
            o.Add($"import {{ {price.ApiVar} }} from '../{apiFolder}/{price.ApiFile}';");
        if (plan.Cart)
        {
            o.Add("import { AddToCartButton } from './AddToCartBar';");
            o.Add($"import {{ rememberQuantity, rememberedQuantity }} from '../{apiFolder}/shoppingCartApi';");
        }
        if (plan.QuotePath is not null)
            o.Add($"import {{ {QuoteRequestScreens.ReactName} }} from './{QuoteRequestScreens.ReactName}';");
        if (plan.Picks)
            o.Add("import { HighlightedPicks } from './HighlightedPicks';");
        if (plan.PageStrips)
            o.Add($"import {{ {CatalogHomeExtrasReact.StripsName} }} from './{CatalogHomeExtrasReact.StripsName}';");
        o.Add("");
        o.Add($"type ViewAnswer = {Answer};");
        o.Add("");
        o.Add($"const viewedKey = '{viewed}';");
        o.Add("");
        o.Add("const readViewed = (): { id: number | string; label: string }[] => { try { return JSON.parse(window.localStorage.getItem(viewedKey) ?? '[]'); } catch { return []; } };");
        o.Add("");
        o.Add("/** A link to a document is shown only when it is a web address or a path on this site. */");
        o.Add("const safeLink = (url: string | null) => (url && /^(https?:\\/\\/|\\/)/i.test(url) ? url : null);");
        o.Add("");
        o.Add(plan.ByNumber ? $"/** The page of a product at /{plan.Route}/{CatalogViewPlan.Segment}/<manufacturer>/<catalog number>. */" : $"/** The page of a product at /{plan.Route}/{CatalogViewPlan.Segment}/<key>. */");
        o.Add($"export function {PageName(plan)}() {{");
        o.Add(plan.ByNumber ? "  const { manufacturer, '*': number } = useParams();" : "  const { id } = useParams();");
        o.Add("  const [answer, setAnswer] = useState<ViewAnswer | null>(null);");
        o.Add("  const [message, setMessage] = useState('');");
        o.Add("  const [recentlyViewed, setRecentlyViewed] = useState(readViewed);");
        if (plan.Price is not null)
            o.Add("  const [price, setPrice] = useState('');");
        if (plan.Cart)
            o.Add("  const [quantity, setQuantity] = useState(() => String(rememberedQuantity()));");
        o.Add("");
        o.Add($"  const open = (key: number | string) => {apiVar}.catalogPage(key).then((found) => {{");
        o.Add("    setAnswer(found);");
        o.Add("    setMessage('');");
        o.Add("    const label = [found.product.code, found.product.title].filter(Boolean).join(' - ');");
        o.Add("    const next = [{ id: key, label }, ...readViewed().filter((entry) => entry.id !== key)].slice(0, 8);");
        o.Add("    setRecentlyViewed(next);");
        o.Add("    try { window.localStorage.setItem(viewedKey, JSON.stringify(next)); } catch { /* storage is not available */ }");
        o.Add($"  }}).catch(() => setMessage('{CatalogPageScreens.FailedText}'));");
        o.Add("");
        o.Add("  useEffect(() => {");
        if (plan.ByNumber)
        {
            o.Add("    if (manufacturer && number) {");
            o.Add($"      {apiVar}.{ManufacturerNumberScreens.Method}(number, manufacturer).then((rows) => {{");
            o.Add("        const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();");
            o.Add($"        const found = rows.find((row) => same(row.{plan.MakerJson}, manufacturer) && same(row.{plan.NumberJson}, number)) ?? (rows.length === 1 ? rows[0] : undefined);");
            o.Add($"        if (!found) {{ setMessage('{UnknownText}'); return; }}");
            o.Add($"        void open(found.{plan.KeyJson}!);");
            o.Add($"      }}).catch(() => setMessage('{CatalogPageScreens.FailedText}'));");
            o.Add("    } else if (manufacturer) {");
            o.Add("      void open(manufacturer);");
            o.Add("    }");
            o.Add("  }, [manufacturer, number]);");
        }
        else
        {
            o.Add("    if (id) void open(id);");
            o.Add("  }, [id]);");
        }
        o.Add("");
        if (plan.Price is { } cost)
        {
            o.Add($"  useEffect(() => {{");
            o.Add("    if (!answer) return;");
            o.Add($"    {cost.ApiVar}.priceOn(String(answer.product.id), '{cost.Currency}', {(plan.Cart ? "quantity || '1'" : "'1'")}).then((row) => setPrice(`${{row.{cost.PriceJson}}} {cost.Currency}`)).catch(() => setPrice({JsString(cost.Text)}));");
            o.Add(plan.Cart ? "  }, [answer, quantity]);" : "  }, [answer]);");
            o.Add("");
        }
        o.Add("  return (");
        o.Add($"    <section aria-label=\"{CatalogPageScreens.PageLabel}\">");
        o.Add("      {message && <p role=\"alert\">{message}</p>}");
        o.Add("      {answer && (");
        o.Add("        <article>");
        o.Add($"          <nav aria-label=\"{CatalogPageScreens.BreadcrumbLabel}\">{{answer.trail.map((step) => step.name).join(' / ')}}</nav>");
        o.Add("          <h2>{answer.product.title}</h2>");
        o.Add("          {answer.product.picture && <img src={answer.product.picture} alt={answer.product.title ?? ''} width={" + CodeGenNew.Core.Web.WebSpeed.ProductPictureEdge + "} height={" + CodeGenNew.Core.Web.WebSpeed.ProductPictureEdge + "} style={{ maxWidth: '100%', height: 'auto' }} />}");
        o.Add("          <dl>");
        o.Add($"            {{answer.product.maker && <><dt>{CatalogPageScreens.ManufacturerLabel}</dt><dd>{{answer.product.maker}}</dd></>}}");
        o.Add($"            {{answer.product.code && <><dt>{CatalogPageScreens.CodeLabel}</dt><dd>{{answer.product.code}}</dd></>}}");
        o.Add($"            {{answer.product.upc && <><dt>{CatalogPageScreens.UpcLabel}</dt><dd>{{answer.product.upc}}</dd></>}}");
        o.Add("          </dl>");
        o.Add("          {answer.product.detail && <p>{answer.product.detail}</p>}");
        if (plan.Price is not null)
            o.Add($"          <p role=\"status\" aria-label=\"{PriceLabel}\">{{price}}</p>");
        if (plan.Cart)
        {
            o.Add("          <p>");
            o.Add($"            <label>{QuantityLabel} <input type=\"number\" min=\"1\" value={{quantity}} onChange={{(event) => {{ setQuantity(event.target.value); rememberQuantity(event.target.value); }}}} /></label>{{' '}}");
            o.Add($"            <AddToCartButton product={{Number(answer.product.id)}} />");
            o.Add("          </p>");
        }
        if (plan.QuotePath is not null)
            o.Add($"          <{QuoteRequestScreens.ReactName} key={{String(answer.product.id)}} product={{[answer.product.code, answer.product.title].filter(Boolean).join(' - ')}} productKey={{answer.product.id}} />");
        o.Add("          {answer.documents.length > 0 && (");
        o.Add($"            <section aria-label=\"{DocumentsLabel}\">");
        o.Add($"              <h3>{DocumentsHeading}</h3>");
        o.Add("              <ul>");
        o.Add("                {answer.documents.map((document) => <li key={document.id}>{safeLink(document.url) ? <a href={safeLink(document.url)!} target=\"_blank\" rel=\"noreferrer\">{[document.kind, document.name].filter(Boolean).join(': ')}</a> : [document.kind, document.name].filter(Boolean).join(': ')}</li>)}");
        o.Add("              </ul>");
        o.Add("            </section>");
        o.Add("          )}");
        o.Add("          {answer.attributes.length > 0 && (");
        o.Add($"            <table aria-label=\"{CatalogPageScreens.SpecificationsLabel}\">");
        o.Add("              <tbody>");
        o.Add("                {answer.attributes.map((spec) => <tr key={spec.name}><th scope=\"row\">{spec.name}</th><td>{spec.values.join(', ')}</td></tr>)}");
        o.Add("              </tbody>");
        o.Add("            </table>");
        o.Add("          )}");
        o.Add("        </article>");
        o.Add("      )}");
        o.Add("      {recentlyViewed.length > 0 && (");
        o.Add($"        <section aria-label=\"{CatalogPageScreens.RecentlyViewedLabel}\">");
        o.Add($"          <h3>{CatalogPageScreens.RecentlyViewedLabel}</h3>");
        o.Add("          <ul>");
        o.Add("            {recentlyViewed.map((entry) => <li key={entry.id}><button type=\"button\" onClick={() => void open(entry.id)}>{entry.label}</button></li>)}");
        o.Add("          </ul>");
        o.Add("        </section>");
        o.Add("      )}");
        if (plan.Picks)
            o.Add("      <HighlightedPicks />");
        if (plan.PageStrips)
            o.Add($"      <{CatalogHomeExtrasReact.StripsName} />");
        o.Add("    </section>");
        o.Add("  );");
        o.Add("}");
        return string.Join("\n", o) + "\n";
    }

    public static string Test(CatalogViewPlan plan, string apiVar, string apiFile, string apiFolder)
    {
        string page = PageName(plan);
        string path = plan.ByNumber ? $"/{plan.Route}/{CatalogViewPlan.Segment}/SWR/NM-B-14%2F2" : $"/{plan.Route}/{CatalogViewPlan.Segment}/1";
        string route = plan.ByNumber ? $"/{plan.Route}/{CatalogViewPlan.Segment}/:manufacturer/*" : $"/{plan.Route}/{CatalogViewPlan.Segment}/:id";
        var o = new List<string>
        {
            "import { render, screen } from '@testing-library/react';",
            "import { MemoryRouter, Route, Routes } from 'react-router-dom';",
            "import { afterEach, describe, expect, it, vi } from 'vitest';",
            $"import {{ {apiVar} }} from '../../{apiFolder}/{apiFile}';",
            $"import {{ {page} }} from '../{page}';",
            "",
            $"describe('{page}', () => {{",
            "  afterEach(() => { vi.restoreAllMocks(); window.localStorage.clear(); });",
            "",
            "  it('shows the page of the product the address names', async () => {",
            $"    const opened = vi.spyOn({apiVar}, 'catalogPage').mockResolvedValue({TestAnswer} as never);",
        };
        if (plan.Price is { } imp)
            o.Insert(5, $"import {{ {imp.ApiVar} }} from '../../{apiFolder}/{imp.ApiFile}';");
        if (plan.ByNumber)
            o.Add($"    vi.spyOn({apiVar}, '{ManufacturerNumberScreens.Method}').mockResolvedValue([{{ {plan.KeyJson}: 1, {plan.MakerJson}: 'SWR', {plan.NumberJson}: 'NM-B-14/2' }}] as never);");
        if (plan.Price is { } testPrice)
            o.Add($"    vi.spyOn({testPrice.ApiVar}, 'priceOn').mockResolvedValue({{ {testPrice.PriceJson}: 4.5 }} as never);");
        o.Add($"    render(<MemoryRouter initialEntries={{['{path}']}}><Routes><Route path=\"{route}\" element={{<{page} />}} /></Routes></MemoryRouter>);");
        o.Add($"    expect(await screen.findByText('{CatalogPageScreens.TestDetail}')).toBeInTheDocument();");
        o.Add(plan.ByNumber ? "    expect(opened).toHaveBeenCalledWith(1);" : "    expect(opened).toHaveBeenCalledWith('1');");
        o.Add($"    expect(screen.getByText('{CatalogPageScreens.TestValue}')).toBeInTheDocument();");
        o.Add($"    expect(screen.getByLabelText('{CatalogPageScreens.BreadcrumbLabel}')).toHaveTextContent('{CatalogPageScreens.TestTrail}');");
        o.Add("    expect(screen.getByText('Spec Sheet: Data sheet').closest('a')).toHaveAttribute('href', 'https://example.test/nm14.pdf');");
        o.Add("    expect(screen.getByText('Bad link').closest('a')).toBeNull();");
        o.Add($"    expect(screen.getByLabelText('{CatalogPageScreens.RecentlyViewedLabel}')).toBeInTheDocument();");
        if (plan.Cart)
            o.Add($"    expect(screen.getByLabelText('{QuantityLabel}')).toBeInTheDocument();");
        if (plan.QuotePath is not null)
            o.Add($"    expect(screen.getByRole('button', {{ name: '{QuoteRequestWords.Title}' }})).toBeInTheDocument();");
        if (plan.Price is { } shown)
            o.Add($"    expect(await screen.findByText('4.5 {shown.Currency}')).toBeInTheDocument();");
        o.Add("  });");
        if (plan.ByNumber)
        {
            o.Add("");
            o.Add("  it('says so when no product has the manufacturer and number', async () => {");
            o.Add($"    vi.spyOn({apiVar}, '{ManufacturerNumberScreens.Method}').mockResolvedValue([]);");
            o.Add($"    render(<MemoryRouter initialEntries={{['/{plan.Route}/{CatalogViewPlan.Segment}/SWR/NOPE']}}><Routes><Route path=\"{route}\" element={{<{page} />}} /></Routes></MemoryRouter>);");
            o.Add($"    expect(await screen.findByText('{UnknownText}')).toBeInTheDocument();");
            o.Add("  });");
        }
        o.Add("});");
        return string.Join("\n", o) + "\n";
    }
}
