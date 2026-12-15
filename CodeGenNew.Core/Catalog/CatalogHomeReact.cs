namespace CodeGenNew.Core.Catalog;

/// <summary> The React pieces of the home of the shop (<see cref="CatalogHomeView"/>): the Products menu of the shell, the home page with its strips and the manufacturers page. A link opens the product list at an address it reads (<c>?category=</c>, <c>?find=</c>). </summary>
public static class CatalogHomeReact
{
    public const string MenuName = "StorefrontMenu";
    public const string HomeName = "StorefrontHomePage";
    public const string ManufacturersName = "StorefrontManufacturersPage";

    private static string Tile(CatalogHomeView v) => CatalogHomeView.TileOf(v.Availability);

    /// <summary> The expression that is the address of a tile: its product page, or the list searched for its catalog number. </summary>
    public static string TileAddress(CatalogHomeView v, string tile = "tile")
    {
        if (v.View is { } view)
        {
            string basePath = $"/{view.Route}/{CatalogViewPlan.Segment}";
            return view.ByNumber
                ? $"{tile}.maker && {tile}.code ? `{basePath}/${{encodeURIComponent({tile}.maker)}}/${{encodeURIComponent({tile}.code)}}` : `{basePath}/${{{tile}.id}}`"
                : $"`{basePath}/${{{tile}.id}}`";
        }
        return $"`{v.ListAddress}?find=${{encodeURIComponent({tile}.code ?? {tile}.title ?? '')}}`";
    }

    private static string ImportApi(string apiVar, string apiFile, string apiFolder) => $"import {{ {apiVar} }} from '../{apiFolder}/{apiFile}';";

    public static string Menu(CatalogHomeView v, string apiVar, string apiFile, string apiFolder)
    {
        string list = v.ListAddress;
        return $$"""
import { useEffect, useState } from 'react';
{{ImportApi(apiVar, apiFile, apiFolder)}}

type MenuAnswer = {{CatalogHomeView.MenuAnswer}};

/** The Products menu: the top categories, each with the categories under it and a View All link to the list of the category. */
export function {{MenuName}}() {
  const [entries, setEntries] = useState<MenuAnswer['categories']>([]);
  const [open, setOpen] = useState(false);

  useEffect(() => {
    {{apiVar}}.catalogMenu().then((found) => setEntries(found.categories)).catch(() => setEntries([]));
  }, []);

  if (entries.length === 0) return null;
  return (
    <div className="storefront-menu">
      <button type="button" aria-expanded={open} onClick={() => setOpen(!open)}>{{CatalogHomeView.MenuLabel}}</button>
      {open && (
        <ul aria-label="{{CatalogHomeView.MenuLabel}} menu">
          {entries.map((entry) => (
            <li key={entry.id}>
              <a href={`{{list}}?category=${entry.id}`}>{entry.name} ({entry.count})</a>
              <ul>
                {entry.children.map((child) => <li key={child.id}><a href={`{{list}}?category=${child.id}`}>{child.name} ({child.count})</a></li>)}
                <li><a href={`{{list}}?category=${entry.id}`} aria-label={`{{CatalogHomeView.ViewAllCaption}} ${entry.name}`}>{{CatalogHomeView.ViewAllCaption}}</a></li>
              </ul>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

""";
    }

    public static string MenuTest(CatalogHomeView v, string apiVar, string apiFile, string apiFolder) => $$"""
import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
{{ImportApi(apiVar, apiFile, "../" + apiFolder)}}
import { {{MenuName}} } from '../{{MenuName}}';

describe('{{MenuName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('opens the two levels and links View All to the list of the category', async () => {
    vi.spyOn({{apiVar}}, 'catalogMenu').mockResolvedValue({{CatalogHomeView.TestMenu}} as never);
    render(<{{MenuName}} />);
    fireEvent.click(await screen.findByText('{{CatalogHomeView.MenuLabel}}'));
    expect(screen.getByText('Steel Conduit (2)').closest('a')).toHaveAttribute('href', '{{v.ListAddress}}?category=6');
    expect(screen.getByLabelText('{{CatalogHomeView.ViewAllCaption}} Conduit')).toHaveAttribute('href', '{{v.ListAddress}}?category=2');
  });

  it('shows nothing when the menu cannot be read', async () => {
    vi.spyOn({{apiVar}}, 'catalogMenu').mockRejectedValue(new Error('down'));
    const { container } = render(<{{MenuName}} />);
    await Promise.resolve();
    expect(container).toBeEmptyDOMElement();
  });
});

""";

    public static string Home(CatalogHomeView v, string apiVar, string apiFile, string apiFolder)
    {
        var h = v.Home;
        var strips = new List<string>();
        string List(string label, string tiles) => v.Carousel ? $"<{CatalogHomeExtrasReact.CarouselName} label=\"{label}\" tiles={{{tiles}}} render={{tile}} />" : $"<ul className=\"strip\">{{{tiles}.map(tile)}}</ul>";
        if (h.FeaturedCategory is not null)
            strips.Add($"      {{answer.categories.length > 0 && <section aria-label=\"{CatalogHomeView.CategoriesLabel}\"><h2>{CatalogHomeView.CategoriesLabel}</h2><ul className=\"strip\">{{answer.categories.map((category) => <li key={{category.id}}><a href={{`{v.ListAddress}?category=${{category.id}}`}}>{{category.name}}</a></li>)}}</ul></section>}}");
        if (h.FeaturedProduct is not null && !h.HasNamed)
            strips.Add($"      {{answer.products.length > 0 && <section aria-label=\"{CatalogHomeView.FeaturedLabel}\"><h2>{CatalogHomeView.FeaturedLabel}</h2>{List(CatalogHomeView.FeaturedLabel, "answer.products")}</section>}}");
        if (h.HasNamed)
            strips.Add("      {answer.strips.map((strip) => strip.products.length > 0 && <section key={strip.name} aria-label={strip.name}><h2>{strip.name}</h2>" + (v.Carousel ? "<StripCarousel label={strip.name} tiles={strip.products} render={tile} />" : "<ul className=\"strip\">{strip.products.map(tile)}</ul>") + "</section>)}");
        if (h.Popular is not null && !h.HasNamed)
            strips.Add($"      {{answer.popular.length > 0 && <section aria-label=\"{CatalogHomeView.PopularLabel}\"><h2>{CatalogHomeView.PopularLabel}</h2>{List(CatalogHomeView.PopularLabel, "answer.popular")}</section>}}");
        string manufacturers = v.Manufacturers ? $"      <p><a href=\"/{CatalogHomeView.ManufacturersPath}\">{CatalogHomeView.ManufacturersLabel}</a></p>\n" : "";
        return $$"""
import { useEffect, useState } from 'react';
{{ImportApi(apiVar, apiFile, apiFolder)}}
{{(v.Carousel ? $"import {{ {CatalogHomeExtrasReact.CarouselName} }} from './{CatalogHomeExtrasReact.CarouselName}';\n" : "")}}{{(v.QuickPanel ? $"import {{ {CatalogHomeExtrasReact.PanelName} }} from './{CatalogHomeExtrasReact.PanelName}';\n" : "")}}
type Featured = {{CatalogHomeView.FeaturedOf(v.Availability, h.HasNamed)}};
type Tile = {{CatalogHomeView.TileOf(v.Availability)}};

/** A picture is shown only when its link is a web address or a path on this site. */
const safeLink = (url: string | null) => (url && /^(https?:\/\/|\/)/i.test(url) ? url : null);

/** The home of the shop: the strips of featured and popular products and the featured categories. */
export function {{HomeName}}() {
  const [answer, setAnswer] = useState<Featured | null>(null);
  const [message, setMessage] = useState('');

  useEffect(() => {
    {{apiVar}}.catalogFeatured().then(setAnswer).catch(() => setMessage('{{CatalogHomeView.FailedText}}'));
  }, []);

  const tile = (tile: Tile) => (
    <li key={tile.id}>
      {safeLink(tile.picture) && <img src={safeLink(tile.picture)!} alt={tile.title ?? ''} width={{{CodeGenNew.Core.Web.WebSpeed.TilePictureEdge}}} height={{{CodeGenNew.Core.Web.WebSpeed.TilePictureEdge}}} />}
      <a href={{{TileAddress(v)}}}>{tile.title ?? tile.code}</a>{tile.maker && <span> {tile.maker}</span>}{{(v.Availability ? "{tile.availability && <span> ({tile.availability})</span>}" : "")}}
    </li>
  );

  return (
    <section aria-label="{{CatalogHomeView.HomeLabel}}">
      <h1>{{CatalogHomeView.HomeLabel}}</h1>
      {message && <p role="alert">{message}</p>}
{{(v.QuickPanel ? $"      <{CatalogHomeExtrasReact.PanelName} />\n" : "")}}{{manufacturers}}      {answer && <>
{{string.Join("\n", strips)}}
      </>}
    </section>
  );
}

""";
    }

    private static string Mount(CatalogHomeView v) => v.QuickPanel ? $"<MemoryRouter><{HomeName} /></MemoryRouter>" : $"<{HomeName} />";

    public static string HomeTest(CatalogHomeView v, string apiVar, string apiFile, string apiFolder)
    {
        var h = v.Home;
        var checks = new List<string>();
        if (h.FeaturedCategory is not null)
            checks.Add($"    expect(screen.getByText('Conduit').closest('a')).toHaveAttribute('href', '{v.ListAddress}?category=2');");
        if (h.FeaturedProduct is not null || h.HasNamed)
            checks.Add($"    expect(screen.getByLabelText('{v.FirstStripLabel}')).toHaveTextContent('Romex 12-2');");
        if (h.Popular is not null && !h.HasNamed)
            checks.Add($"    expect(screen.getByLabelText('{CatalogHomeView.PopularLabel}')).toHaveTextContent('EMT 3/4');");
        string address = v.View is { ByNumber: true } view ? $"/{view.Route}/{CatalogViewPlan.Segment}/Southwire/NM-B-12%2F2" : v.View is { } plain ? $"/{plain.Route}/{CatalogViewPlan.Segment}/2" : $"{v.ListAddress}?find=NM-B-12%2F2";
        if (h.FeaturedProduct is not null || h.HasNamed)
            checks.Add($"    expect(screen.getByText('Romex 12-2').closest('a')).toHaveAttribute('href', '{address}');");
        return $$"""
import { render, screen } from '@testing-library/react';
{{(v.QuickPanel ? "import { MemoryRouter } from 'react-router-dom';\n" : "")}}import { afterEach, describe, expect, it, vi } from 'vitest';
{{ImportApi(apiVar, apiFile, "../" + apiFolder)}}
import { {{HomeName}} } from '../{{HomeName}}';

describe('{{HomeName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('shows the strips and links each tile to its product', async () => {
    vi.spyOn({{apiVar}}, 'catalogFeatured').mockResolvedValue({{v.TestFeaturedOf()}} as never);
    render({{Mount(v)}});
    expect(await screen.findByText('Romex 12-2')).toBeInTheDocument();
{{string.Join("\n", checks)}}
  });

  it('says so when the home cannot be read', async () => {
    vi.spyOn({{apiVar}}, 'catalogFeatured').mockRejectedValue(new Error('down'));
    render({{Mount(v)}});
    expect(await screen.findByText('{{CatalogHomeView.FailedText}}')).toBeInTheDocument();
  });
});

""";
    }

    
public static string Manufacturers(CatalogHomeView v, string apiVar, string apiFile, string apiFolder) => $$"""
import { useEffect, useState } from 'react';
{{ImportApi(apiVar, apiFile, apiFolder)}}

type Makers = {{CatalogHomeView.MakersAnswer}};

/** The manufacturers from A to Z: a letter bar, a search box and a link from each name to the products of the manufacturer. */
export function {{ManufacturersName}}() {
  const [answer, setAnswer] = useState<Makers>({ letters: [], items: [] });
  const [letter, setLetter] = useState('');
  const [text, setText] = useState('');
  const [message, setMessage] = useState('');

  useEffect(() => {
    {{apiVar}}.catalogManufacturers(text.trim(), letter).then((found) => { setAnswer(found); setMessage(''); }).catch(() => setMessage('{{CatalogHomeView.FailedText}}'));
  }, [text, letter]);

  return (
    <section aria-label="{{CatalogHomeView.ManufacturersLabel}}">
      <h1>{{CatalogHomeView.ManufacturersLabel}}</h1>
      <input type="search" aria-label="{{CatalogHomeView.SearchLabel}}" placeholder="{{CatalogHomeView.SearchLabel}}" value={text} onChange={(event) => setText(event.target.value)} />
      <nav aria-label="{{CatalogHomeView.LettersLabel}}">
        <button type="button" aria-pressed={letter === ''} onClick={() => setLetter('')}>{{CatalogHomeView.AllLetters}}</button>
        {answer.letters.map((each) => <button type="button" key={each} aria-pressed={letter === each} onClick={() => setLetter(each)}>{each}</button>)}
      </nav>
      {message && <p role="alert">{message}</p>}
      {!message && answer.items.length === 0 && <p>{{CatalogHomeView.NoneText}}</p>}
      <ul>
        {answer.items.map((maker) => <li key={maker.name}><a href={`{{v.MakerAddress}}${encodeURIComponent(maker.name)}`}>{maker.name}</a> ({maker.count})</li>)}
      </ul>
    </section>
  );
}

""";

    public static string ManufacturersTest(CatalogHomeView v, string apiVar, string apiFile, string apiFolder) => $$"""
import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
{{ImportApi(apiVar, apiFile, "../" + apiFolder)}}
import { {{ManufacturersName}} } from '../{{ManufacturersName}}';

describe('{{ManufacturersName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('lists the manufacturers, links each to its products and asks for a letter', async () => {
    const read = vi.spyOn({{apiVar}}, 'catalogManufacturers').mockResolvedValue({{CatalogHomeView.TestMakers}} as never);
    render(<{{ManufacturersName}} />);
    expect(await screen.findByText('Southwire')).toHaveAttribute('href', '{{v.MakerAddress}}Southwire');
    fireEvent.click(screen.getByRole('button', { name: 'A' }));
    expect(read).toHaveBeenLastCalledWith('', 'A');
  });

  it('asks for the text typed in the search box', async () => {
    const read = vi.spyOn({{apiVar}}, 'catalogManufacturers').mockResolvedValue({{CatalogHomeView.TestMakers}} as never);
    render(<{{ManufacturersName}} />);
    fireEvent.change(await screen.findByLabelText('{{CatalogHomeView.SearchLabel}}'), { target: { value: 'tube' } });
    expect(read).toHaveBeenLastCalledWith('tube', '');
  });
});

""";
}
