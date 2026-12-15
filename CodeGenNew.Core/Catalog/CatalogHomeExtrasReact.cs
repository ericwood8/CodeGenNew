using CodeGenNew.Core.Cart;

namespace CodeGenNew.Core.Catalog;

/// <summary> The React parts the extras of the home add (<c>HomeCarousel</c>, <c>HighlightedPicks</c>, <c>HomeQuickOrder</c>): the carousel of a strip, the Highlighted Picks strip of the cart and the product page, and the quick order panel of the home page.
/// They are written into the pages folder beside the pages that use them. </summary>
public static class CatalogHomeExtrasReact
{
    public const string CarouselName = "StripCarousel";
    public const string PicksName = "HighlightedPicks";
    public const string PanelName = "QuickOrderPanel";

    public static string Carousel() => $$"""
import { useState } from 'react';
import type { ReactNode } from 'react';

const size = {{CatalogHomeView.CarouselWindow}};

/** A strip that shows a few tiles at a time, with Previous and Next buttons. */
export function {{CarouselName}}<T>({ label, tiles, render }: { label: string; tiles: T[]; render: (tile: T) => ReactNode }) {
  const [start, setStart] = useState(0);
  return (
    <div className="carousel">
      <button type="button" aria-label={`{{CatalogHomeView.PreviousWord}} ${label}`} disabled={start === 0} onClick={() => setStart(Math.max(0, start - size))}>&lsaquo;</button>
      <ul className="strip">{tiles.slice(start, start + size).map(render)}</ul>
      <button type="button" aria-label={`{{CatalogHomeView.NextWord}} ${label}`} disabled={start + size >= tiles.length} onClick={() => setStart(start + size)}>&rsaquo;</button>
    </div>
  );
}

""";

    public static string CarouselTest() => $$"""
import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { {{CarouselName}} } from '../{{CarouselName}}';

describe('{{CarouselName}}', () => {
  it('shows a few tiles and moves with Next and Previous', () => {
    const tiles = Array.from({ length: {{CatalogHomeView.CarouselWindow + 2}} }, (_, i) => `Tile ${i + 1}`);
    render(<{{CarouselName}} label="Picks" tiles={tiles} render={(tile) => <li key={tile}>{tile}</li>} />);
    expect(screen.getByText('Tile 1')).toBeInTheDocument();
    expect(screen.queryByText('Tile {{CatalogHomeView.CarouselWindow + 1}}')).toBeNull();
    expect(screen.getByLabelText('{{CatalogHomeView.PreviousWord}} Picks')).toBeDisabled();
    fireEvent.click(screen.getByLabelText('{{CatalogHomeView.NextWord}} Picks'));
    expect(screen.getByText('Tile {{CatalogHomeView.CarouselWindow + 1}}')).toBeInTheDocument();
    expect(screen.queryByText('Tile 1')).toBeNull();
    expect(screen.getByLabelText('{{CatalogHomeView.NextWord}} Picks')).toBeDisabled();
    fireEvent.click(screen.getByLabelText('{{CatalogHomeView.PreviousWord}} Picks'));
    expect(screen.getByText('Tile 1')).toBeInTheDocument();
  });
});

""";

    public static string Picks(CatalogHomeView v, string apiVar, string apiFile, string apiFolder) => $$"""
import { useEffect, useState } from 'react';
import { {{apiVar}} } from '../{{apiFolder}}/{{apiFile}}';
{{(v.Carousel ? $"import {{ {CarouselName} }} from './{CarouselName}';\n" : "")}}
type Tile = {{CatalogHomeView.TileOf(v.Availability)}};

/** A picture is shown only when its link is a web address or a path on this site. */
const safeLink = (url: string | null) => (url && /^(https?:\/\/|\/)/i.test(url) ? url : null);

/** The featured products as a strip, for the cart page and the product page. */
export function {{PicksName}}() {
  const [tiles, setTiles] = useState<Tile[]>([]);

  useEffect(() => {
    {{apiVar}}.catalogFeatured().then((answer) => setTiles(answer.products)).catch(() => setTiles([]));
  }, []);

  const tile = (tile: Tile) => (
    <li key={tile.id}>
      {safeLink(tile.picture) && <img src={safeLink(tile.picture)!} alt={tile.title ?? ''} width={{{CodeGenNew.Core.Web.WebSpeed.TilePictureEdge}}} height={{{CodeGenNew.Core.Web.WebSpeed.TilePictureEdge}}} />}
      <a href={{{CatalogHomeReact.TileAddress(v)}}}>{tile.title ?? tile.code}</a>{tile.maker && <span> {tile.maker}</span>}{{(v.Availability ? "{tile.availability && <span> ({tile.availability})</span>}" : "")}}
    </li>
  );

  if (tiles.length === 0) return null;
  return (
    <section aria-label="{{CatalogHomeView.PicksLabel}}">
      <h2>{{CatalogHomeView.PicksLabel}}</h2>
      {{(v.Carousel ? $"<{CarouselName} label=\"{CatalogHomeView.PicksLabel}\" tiles={{tiles}} render={{tile}} />" : "<ul className=\"strip\">{tiles.map(tile)}</ul>")}}
    </section>
  );
}

""";

    public static string PicksTest(CatalogHomeView v, string apiVar, string apiFile, string apiFolder) => $$"""
import { render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { {{apiVar}} } from '../../{{apiFolder}}/{{apiFile}}';
import { {{PicksName}} } from '../{{PicksName}}';

describe('{{PicksName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('shows the featured products under its heading', async () => {
    vi.spyOn({{apiVar}}, 'catalogFeatured').mockResolvedValue({{v.TestFeaturedOf()}} as never);
    render(<{{PicksName}} />);
    expect(await screen.findByText('Romex 12-2')).toBeInTheDocument();
    expect(screen.getByLabelText('{{CatalogHomeView.PicksLabel}}')).toBeInTheDocument();
  });

  it('shows nothing when the home cannot be read', async () => {
    vi.spyOn({{apiVar}}, 'catalogFeatured').mockRejectedValue(new Error('down'));
    const { container } = render(<{{PicksName}} />);
    await Promise.resolve();
    expect(container.querySelector('section')).toBeNull();
  });
});

""";

    public const string StripsName = "PageStrips";

    /// <summary> The named strips of the home (<c>HomeStrips</c>) as a block of the cart page and the product page. </summary>
    public static string Strips(CatalogHomeView v, string apiVar, string apiFile, string apiFolder) => $$"""
import { useEffect, useState } from 'react';
import { {{apiVar}} } from '../{{apiFolder}}/{{apiFile}}';
{{(v.Carousel ? $"import {{ {CarouselName} }} from './{CarouselName}';\n" : "")}}
type Tile = {{CatalogHomeView.TileOf(v.Availability)}};

/** A picture is shown only when its link is a web address or a path on this site. */
const safeLink = (url: string | null) => (url && /^(https?:\/\/|\/)/i.test(url) ? url : null);

/** The strips of the home, named by HomeStrips, under the page that shows them. */
export function {{StripsName}}() {
  const [strips, setStrips] = useState<{ name: string; products: Tile[] }[]>([]);

  useEffect(() => {
    {{apiVar}}.catalogFeatured().then((answer) => setStrips(answer.strips)).catch(() => setStrips([]));
  }, []);

  const tile = (tile: Tile) => (
    <li key={tile.id}>
      {safeLink(tile.picture) && <img src={safeLink(tile.picture)!} alt={tile.title ?? ''} width={{{CodeGenNew.Core.Web.WebSpeed.TilePictureEdge}}} height={{{CodeGenNew.Core.Web.WebSpeed.TilePictureEdge}}} />}
      <a href={{{CatalogHomeReact.TileAddress(v)}}}>{tile.title ?? tile.code}</a>{tile.maker && <span> {tile.maker}</span>}{{(v.Availability ? "{tile.availability && <span> ({tile.availability})</span>}" : "")}}
    </li>
  );

  return (
    <>
      {strips.filter((strip) => strip.products.length > 0).map((strip) => (
        <section key={strip.name} aria-label={strip.name}>
          <h2>{strip.name}</h2>
          {{(v.Carousel ? $"<{CarouselName} label={{strip.name}} tiles={{strip.products}} render={{tile}} />" : "<ul className=\"strip\">{strip.products.map(tile)}</ul>")}}
        </section>
      ))}
    </>
  );
}

""";

    public static string StripsTest(CatalogHomeView v, string apiVar, string apiFile, string apiFolder) => $$"""
import { render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { {{apiVar}} } from '../../{{apiFolder}}/{{apiFile}}';
import { {{StripsName}} } from '../{{StripsName}}';

describe('{{StripsName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('shows the named strips of the home', async () => {
    vi.spyOn({{apiVar}}, 'catalogFeatured').mockResolvedValue({{v.TestFeaturedOf()}} as never);
    render(<{{StripsName}} />);
    expect(await screen.findByText('Romex 12-2')).toBeInTheDocument();
    expect(screen.getByLabelText('{{v.FirstStripLabel}}')).toBeInTheDocument();
  });

  it('shows nothing when the home cannot be read', async () => {
    vi.spyOn({{apiVar}}, 'catalogFeatured').mockRejectedValue(new Error('down'));
    const { container } = render(<{{StripsName}} />);
    await Promise.resolve();
    expect(container.querySelector('section')).toBeNull();
  });
});

""";

    /// <summary> The quick order panel; with availability on the home, each line says whether its product is in stock, from the product list the shop already answers. </summary>
    public static string Panel(CatalogHomeView? v = null, string apiVar = "", string apiFile = "", string apiFolder = "")
    {
        bool says = v is { Availability: true };
        return $$"""
import { {{(says ? "useEffect, " : "")}}useState } from 'react';
import { Link } from 'react-router-dom';
{{(says ? $"import {{ {apiVar} }} from '../{apiFolder}/{apiFile}';\n" : "")}}
interface QuickRow { id: number; number: string; quantity: string }

const storeKey = 'quickOrderRows';

function stored(): QuickRow[] {
  try { return JSON.parse(localStorage.getItem(storeKey) ?? '[]') as QuickRow[]; } catch { return []; }
}

/** The quick order of the home page: an add box that writes to the list of the quick order page, which the link opens. */
export function {{PanelName}}() {
  const [rows, setRows] = useState<QuickRow[]>(stored);
  const [number, setNumber] = useState('');
  const [quantity, setQuantity] = useState('1');{{(says ? SaysState(apiVar) : "")}}

  const keep = (next: QuickRow[]) => {
    setRows(next);
    try { localStorage.setItem(storeKey, JSON.stringify(next)); } catch { /* storage unavailable: the list is not kept */ }
  };

  const add = () => {
    if (!number.trim()) return;
    keep([...rows, { id: Math.max(0, ...rows.map((r) => r.id)) + 1, number: number.trim(), quantity }]);
    setNumber('');
    setQuantity('1');
  };

  return (
    <section aria-label="{{CatalogHomeView.PanelLabel}}">
      <h2>{{CatalogHomeView.PanelLabel}}</h2>
      <p>
        <label>{{CatalogHomeView.PanelNumber}} <input value={number} onChange={(e) => setNumber(e.target.value)} /></label>{' '}
        <label>{{CatalogHomeView.PanelQuantity}} <input type="number" min="0" value={quantity} onChange={(e) => setQuantity(e.target.value)} /></label>{' '}
        <button type="button" disabled={!number.trim()} onClick={add}>{{CatalogHomeView.PanelAdd}}</button>
      </p>
      <ul>
        {rows.map((row) => (
          <li key={row.id}>{row.number} x {row.quantity}{{(says ? "{answers[row.number.toLowerCase()] && <span> ({answers[row.number.toLowerCase()]})</span>}" : "")}} <button type="button" aria-label={`{{CatalogHomeView.PanelRemove}} ${row.number}`} onClick={() => keep(rows.filter((r) => r.id !== row.id))}>{{CatalogHomeView.PanelRemove}}</button></li>
        ))}
      </ul>
      <p><Link to="/{{CartScreens.QuickPath}}">{{CatalogHomeView.AdvancedLabel}}</Link></p>
    </section>
  );
}

""";
    }

    private static string SaysState(string apiVar) => $$"""

  const [answers, setAnswers] = useState<Record<string, string>>({});

  useEffect(() => {
    rows.filter((row) => answers[row.number.toLowerCase()] === undefined).forEach((row) => {
      const key = row.number.toLowerCase();
      const keepAnswer = (text: string) => setAnswers((now) => ({ ...now, [key]: text }));
      {{apiVar}}.catalogNarrow(row.number, [], 1, [])
        .then((page) => keepAnswer(((page.items as { code: string | null; availability?: string | null }[]).find((item) => (item.code ?? '').toLowerCase() === key)?.availability) ?? ''))
        .catch(() => keepAnswer(''));
    });
  }, [rows]);
""";

    private static string SaysTest(string apiVar) => $$"""

  it('says whether the product of a line is in stock', async () => {
    vi.spyOn({{apiVar}}, 'catalogNarrow').mockResolvedValue({ items: [{ code: 'NM-B-12/2', availability: 'In Stock' }, { code: 'NM-B-12/22', availability: 'Call for Availability' }] } as never);
    render(<MemoryRouter><{{PanelName}} /></MemoryRouter>);
    fireEvent.change(screen.getByLabelText('{{CatalogHomeView.PanelNumber}}'), { target: { value: 'nm-b-12/2' } });
    fireEvent.click(screen.getByRole('button', { name: '{{CatalogHomeView.PanelAdd}}' }));
    expect(await screen.findByText('(In Stock)')).toBeInTheDocument();
    expect(screen.queryByText('(Call for Availability)')).toBeNull();
  });

""";

    public static string PanelTest(CatalogHomeView? v = null, string apiVar = "", string apiFile = "", string apiFolder = "")
    {
        bool says = v is { Availability: true };
        return PanelTestText(says, apiVar, apiFile, apiFolder);
    }

    private static string PanelTestText(bool says, string apiVar, string apiFile, string apiFolder) => $$"""
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it{{(says ? ", vi" : "")}} } from 'vitest';
{{(says ? $"import {{ {apiVar} }} from '../../{apiFolder}/{apiFile}';\n" : "")}}import { {{PanelName}} } from '../{{PanelName}}';

describe('{{PanelName}}', () => {
  afterEach(() => { localStorage.clear();{{(says ? " vi.restoreAllMocks();" : "")}} });
{{(says ? SaysTest(apiVar) : "")}}
  it('adds a line to the list of the quick order page and removes it again', () => {
    render(<MemoryRouter><{{PanelName}} /></MemoryRouter>);
    fireEvent.change(screen.getByLabelText('{{CatalogHomeView.PanelNumber}}'), { target: { value: 'NM-B-12/2' } });
    fireEvent.change(screen.getByLabelText('{{CatalogHomeView.PanelQuantity}}'), { target: { value: '3' } });
    fireEvent.click(screen.getByRole('button', { name: '{{CatalogHomeView.PanelAdd}}' }));
    expect(screen.getByText('NM-B-12/2 x 3')).toBeInTheDocument();
    expect(JSON.parse(localStorage.getItem('quickOrderRows')!)).toMatchObject([{ number: 'NM-B-12/2', quantity: '3' }]);
    fireEvent.click(screen.getByLabelText('{{CatalogHomeView.PanelRemove}} NM-B-12/2'));
    expect(screen.queryByText('NM-B-12/2 x 3')).toBeNull();
  });

  it('links to the quick order page', () => {
    render(<MemoryRouter><{{PanelName}} /></MemoryRouter>);
    expect(screen.getByText('{{CatalogHomeView.AdvancedLabel}}').closest('a')).toHaveAttribute('href', '/{{CartScreens.QuickPath}}');
  });
});

""";
}
