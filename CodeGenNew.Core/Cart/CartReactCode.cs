namespace CodeGenNew.Core.Cart;

/// <summary> The React files of the cart (TSX_Cart): the api module, the shopping cart page, the "add to cart" bar of the product list and the page's test. </summary>
public static class CartReactCode
{
    internal static string Fill(string text, CartScreenPlan plan, string apiFolder = "api") => TemplateText.FillAll(text,
        ("§ROUTE", plan.Route), ("§BUYERS", plan.BuyerRoute), ("§API", apiFolder), ("§TITLE", CartScreens.Title), ("§CUSTOMERWORD", plan.BuyerWord), ("§FIND", CartScreens.FindCustomer), ("§CHOOSE", CartScreens.Choose),
        ("§NUMBER", CartScreens.Number), ("§UNITWORD", CartScreens.Unit), ("§QUANTITY", CartScreens.Quantity), ("§ADDALL", CartScreens.AddAll), ("§ADD", CartScreens.Add), ("§UPDATE", CartScreens.Update), ("§REMOVE", CartScreens.Remove),
        ("§PASTEHINT", CartScreens.PasteHint), ("§PASTEBUTTON", CartScreens.PasteButton), ("§PASTE", CartScreens.Paste), ("§NOTADDED", CartScreens.NotAdded), ("§ORDER", CartScreens.Order), ("§REORDER", CartScreens.Reorder),
        ("§LIST", CartScreens.SavedList), ("§CHECKOUT", CartScreens.Checkout), ("§TOTAL", CartScreens.Total), ("§EMPTY", CartScreens.Empty), ("§AVAILABLE", CartScreens.Available), ("§PRICE", CartScreens.UnitPrice),
        ("§LINETOTAL", CartScreens.LineTotal), ("§DESCRIPTION", CartScreens.Description), ("§ADDED", CartScreens.Added), ("§NOTALL", CartScreens.NotAll), ("§NOCUSTOMER", CartScreens.NoCustomer), ("§NOMATCH", CartWords.NoMatch),
        ("§CLAIMHINT", CartScreens.ClaimHint), ("§CLAIMBUTTON", CartScreens.ClaimButton), ("§SESSION", CartWords.SessionHeader), ("§NOTEWORD", CartScreens.NoteWord), ("§NOTESAVE", CartScreens.NoteSave),
        ("§REMOVEALL", CartScreens.RemoveAll), ("§SAVELATER", CartScreens.SaveLater), ("§SORTBY", CartScreens.SortBy), ("§SORTADDED", CartScreens.SortAdded), ("§SORTPRODUCT", CartScreens.SortProduct),
        ("§COUNTLINES", CartScreens.CountLines), ("§COUNTQUANTITY", CartScreens.CountQuantity), ("§VIEWCART", CartScreens.QuickViewCart), ("§CARTPATH", CartScreens.Path), ("§COUNTKEY", CartScreens.CountKey), ("§HEADERCART", CartScreens.HeaderCart));

    // the text of a block only a project with orders (or saved lists) has
    internal static string Parts(string text, CartScreenPlan plan)
    {
        string Block(string source, string name, bool keep)
        {
            string open = "«" + name + "\n", close = "»" + name + "\n";
            while (source.IndexOf(open, StringComparison.Ordinal) is var from and >= 0)
            {
                int to = source.IndexOf(close, from, StringComparison.Ordinal);
                string inside = source[(from + open.Length)..to];
                source = source[..from] + (keep ? inside : "") + source[(to + close.Length)..];
            }
            return source;
        }
        text = text.Replace("\r\n", "\n");
        foreach (var (name, keep) in new[]
        {
            ("NOEXCEL", !plan.HasExcel), ("NOUNITS", !plan.HasUnits), ("UNITS", plan.HasUnits), ("NOVISITORS", !plan.HasVisitors), ("ORDERS", plan.HasOrders), ("NEEDS", plan.HasNeeds), ("LISTS", plan.HasLists), ("PERSON", plan.HasPerson), ("STAFF", !plan.HasPerson),
            ("VISITORS", plan.HasVisitors), ("NOCUSTOM", !plan.HasCustom), ("CUSTOM", plan.HasCustom), ("NONOTE", !plan.HasNote), ("NOTE", plan.HasNote), ("PICKS", plan.HasPicks), ("STRIPS", plan.HasPageStrips),("NOAVAIL", !plan.HasAvailability), ("AVAIL", plan.HasAvailability), ("ACTIONS", plan.HasActions), ("SAVE", plan.HasSave), ("EXCEL", plan.HasExcel),
        })
            text = Block(text, name, keep);
        return text;
    }

    public static string Api(CartScreenPlan plan)
    {
        string text = Fill(Parts(ApiText.Replace("§CHOICETYPES", plan.HasChoiceTypes ? "export interface CartChoice { product: number; number: string; description: string; manufacturer: string | null }\n\n" : "").Replace("§CHOICEFIELD", plan.HasChoiceTypes ? "; choices?: CartChoice[]" : ""), plan), plan);
        return plan.HasActions ? text.Replace("{ downloadFile, lookupQuery, request, uploadFile }", "{ downloadFile, lookupQuery, request as send, uploadFile }").Replace("{ lookupQuery, request }", "{ lookupQuery, request as send }") : text;
    }

    public static string Page(CartScreenPlan plan, string apiFolder) => Fill(Parts(PageText.Replace("§LINES", plan.HasActions ? "sortedLines" : "cart.lines"), plan), plan, apiFolder);

    public static string Bar(CartScreenPlan plan, string apiFolder) => Fill(Parts(BarText, plan), plan, apiFolder);

    public static string Test(CartScreenPlan plan, string apiFolder) => Fill(Parts(TestText, plan), plan, apiFolder);

    /// <summary> The link to the cart in the top bar, with the count the last read cart left in the browser (<c>CartLineActions</c>). </summary>
    public static string Badge(CartScreenPlan plan, string apiFolder) => Fill(BadgeText, plan, apiFolder);

    public static string BadgeTest(CartScreenPlan plan, string apiFolder) => Fill(BadgeTestText, plan, apiFolder);

    private const string BadgeText = """
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { rememberedCartCount } from '../§API/shoppingCartApi';

/** In the top bar: the link to the cart, with how many lines the cart last read holds. */
export function CartBadge() {
  const [count, setCount] = useState(rememberedCartCount);

  useEffect(() => {
    const read = () => setCount(rememberedCartCount());
    window.addEventListener('§COUNTKEY', read);
    window.addEventListener('storage', read);
    return () => { window.removeEventListener('§COUNTKEY', read); window.removeEventListener('storage', read); };
  }, []);

  return <Link to="/§CARTPATH" className="cart-badge" aria-label="cart in header">§HEADERCART{count ? ` (${count.lines})` : ''}</Link>;
}
""";

    private const string BadgeTestText = """
import { act, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it } from 'vitest';
import { rememberCartCount } from '../../§API/shoppingCartApi';
import { CartBadge } from '../CartBadge';

describe('CartBadge', () => {
  afterEach(() => { localStorage.clear(); });

  it('links to the cart and shows the lines of the last cart read', () => {
    render(<MemoryRouter><CartBadge /></MemoryRouter>);
    expect(screen.getByLabelText('cart in header')).toHaveAttribute('href', '/§CARTPATH');
    expect(screen.getByLabelText('cart in header')).toHaveTextContent(/^§HEADERCART$/);
    act(() => rememberCartCount({ lines: 3, quantity: 8 }));
    expect(screen.getByLabelText('cart in header')).toHaveTextContent('§HEADERCART (3)');
    act(() => rememberCartCount(null));
    expect(screen.getByLabelText('cart in header')).toHaveTextContent(/^§HEADERCART$/);
  });
});
""";

    private const string ApiText = """
«EXCEL
import { downloadFile, lookupQuery, request, uploadFile } from './client';
»EXCEL
«NOEXCEL
import { lookupQuery, request } from './client';
»NOEXCEL

// The cart routes. Every route that fills the cart sets a product's quantity, so a request sent twice changes nothing.
const apiUrl = '§ROUTE';

export interface CartLine {
«NOCUSTOM
  product: number;
»NOCUSTOM
«CUSTOM
  product: number | null;
  custom?: { line: number; name: string; manufacturer: string | null; note: string | null; image: string | null } | null;
»CUSTOM
  number: string;
  description: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
  available: number | null;
«AVAIL
  availability?: string | null;
»AVAIL
«NOTE
  note?: string | null;
»NOTE
«UNITS
  unit?: string | null;
  unitQuantity?: number | null;
  packPrice?: number | null;
»UNITS
}

export interface Cart {
  id: number;
  customer: number;
  status: string;
  currency: string | null;
  total: number;
  lines: CartLine[];
}

§CHOICETYPESexport interface CartUnmatched { line: number; text: string; reason: string§CHOICEFIELD }

export interface CartResult { cart: Cart; unmatched: CartUnmatched[] }

export interface CartChoices {
  orders: { id: number; number?: string | null; placedOn: string | null; total: number | null }[];
  lists: { id: number; name: string; lines: number }[];
}

«NEEDS
/** What the buyer chooses on the cart before checkout (the ship method): the chosen key and the keys to choose from. */
export interface CartNeed { field: string; label: string; value: number | null; options: { id: number; name: string }[] }

»NEEDS
const opening = new Map<number, Promise<Cart>>();

export const shoppingCartApi = {
«STAFF
  customers: (search: string) => request<{ id: number; name: string }[]>(`§BUYERS/lookup${lookupQuery({ search, take: 100 })}`),
»STAFF
«PERSON
  // a person who is a customer is offered that customer only, already chosen
  customers: async (search: string) => {
    const own = await request<{ customer: number | null }>(`${apiUrl}/mine`);
    if (own.customer) rememberCustomer(own.customer);
    return request<{ id: number; name: string }[]>(`§BUYERS/lookup${lookupQuery(own.customer ? { ids: [own.customer] } : { search, take: 100 })}`);
  },
»PERSON
  // two calls for one customer at once (a page drawn twice) share one request, so one cart is made
  open: (customer: number) => {
    let pending = opening.get(customer);
    if (!pending) {
      pending = request<Cart>(`${apiUrl}/open?customer=${customer}`, { method: 'POST' }).finally(() => opening.delete(customer));
      opening.set(customer, pending);
    }
    return pending;
  },
  view: (cart: number) => request<Cart>(`${apiUrl}/${cart}/view`),
«NOUNITS
  set: (cart: number, product: number, quantity: number) => request<Cart>(`${apiUrl}/${cart}/products/${product}`, { method: 'PUT', body: JSON.stringify({ quantity }) }),
»NOUNITS
«UNITS
  // a unit the product has (its code) says the quantity is in that unit
  set: (cart: number, product: number, quantity: number, unit?: string | null) => request<Cart>(`${apiUrl}/${cart}/products/${product}`, { method: 'PUT', body: JSON.stringify({ quantity, unit }) }),
»UNITS
  remove: (cart: number, product: number) => request<Cart>(`${apiUrl}/${cart}/products/${product}`, { method: 'DELETE' }),
«NOTE
  // the buyer's note on a line; an empty note clears it
  setNote: (cart: number, product: number, note: string) => request<Cart>(`${apiUrl}/${cart}/products/${product}/note`, { method: 'PUT', body: JSON.stringify({ note }) }),
»NOTE
  quickOrder: (cart: number, text: string) => request<CartResult>(`${apiUrl}/${cart}/quick-order`, { method: 'POST', body: JSON.stringify({ text }) }),
«ACTIONS
  // Remove All empties an open cart; the count is how many lines and how much quantity it holds
  removeAll: (cart: number) => request<Cart>(`${apiUrl}/${cart}/products`, { method: 'DELETE' }),
  count: (cart: number) => request<{ lines: number; quantity: number }>(`${apiUrl}/${cart}/count`),
»ACTIONS
«SAVE
  // moves a line into the buyer's saved list
  saveForLater: (cart: number, product: number) => request<Cart>(`${apiUrl}/${cart}/products/${product}/save-for-later`, { method: 'POST' }),
»SAVE
«EXCEL
  // the workbook to fill in, and the filled one, read like the paste box
  downloadTemplate: () => downloadFile(`${apiUrl}/quick-order/template`, 'quick-order.xlsx'),
  uploadOrder: (cart: number, file: File) => uploadFile<CartResult>(`${apiUrl}/${cart}/quick-order/upload`, file),
»EXCEL
«CUSTOM
  // a line the buyer named, with no product: its details and quantity, or removal
  setCustom: (cart: number, line: number, body: { name?: string; manufacturer?: string; note?: string; image?: string; quantity?: number }) => request<Cart>(`${apiUrl}/${cart}/custom/${line}`, { method: 'PUT', body: JSON.stringify(body) }),
  removeCustom: (cart: number, line: number) => request<Cart>(`${apiUrl}/${cart}/custom/${line}`, { method: 'DELETE' }),
»CUSTOM
  choices: (customer: number) => request<CartChoices>(`${apiUrl}/choices?customer=${customer}`),
«ORDERS
  reorder: (cart: number, order: number) => request<CartResult>(`${apiUrl}/${cart}/reorder?order=${order}`, { method: 'POST' }),
  checkout: (cart: number) => request<{ order: number; number?: string | null }>(`${apiUrl}/${cart}/checkout`, { method: 'POST' }),
»ORDERS
«NEEDS
  needs: (cart: number) => request<CartNeed[]>(`${apiUrl}/${cart}/needs`),
  setNeed: (cart: number, field: string, value: number | null) => request<CartNeed[]>(`${apiUrl}/${cart}/needs`, { method: 'PUT', body: JSON.stringify({ field, value }) }),
»NEEDS
«LISTS
  addList: (cart: number, list: number) => request<CartResult>(`${apiUrl}/${cart}/add-list?list=${list}`, { method: 'POST' }),
»LISTS
};

/** The sentence of a refusal: the API's problem detail, else the error's text. */
export function cartProblem(error: unknown): string {
  const text = error instanceof Error ? error.message : String(error);
  try {
    const body = JSON.parse(text) as { detail?: string; title?: string };
    return body.detail ?? body.title ?? text;
  } catch {
    return text;
  }
}

// the customer last worked with, shared by the cart page and the bar of the product list
export function rememberedCustomer(): number | null {
  try { return Number(localStorage.getItem('cartCustomer')) || null; } catch { return null; }
}

export function rememberCustomer(customer: number | null) {
  try { localStorage.setItem('cartCustomer', String(customer ?? '')); } catch { /* storage unavailable: the choice is not remembered */ }
}
«ACTIONS

// ---- the count the header shows: every answer that holds a customer's cart sets it, in the browser's storage so a new page load still has it ----
export interface CartCount { lines: number; quantity: number }

const countKey = '§COUNTKEY';

export function rememberedCartCount(): CartCount | null {
  try { return JSON.parse(localStorage.getItem(countKey) ?? 'null') as CartCount | null; } catch { return null; }
}

export function rememberCartCount(count: CartCount | null) {
  try { if (count) localStorage.setItem(countKey, JSON.stringify(count)); else localStorage.removeItem(countKey); } catch { /* storage unavailable: the header shows no count */ }
  window.dispatchEvent(new Event(countKey));
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const answer = await send<T>(path, init);
  const cart = (answer as { cart?: Cart } | null)?.cart ?? (answer as Cart | null);
  if (cart && Array.isArray(cart.lines) && 'customer' in cart) rememberCartCount({ lines: cart.lines.length, quantity: cart.lines.reduce((sum, line) => sum + line.quantity, 0) });
  return answer;
}
»ACTIONS

«VISITORS
// ---- the cart of a visitor who has not signed in, kept by its session key ----
export interface Offered { product: number; number: string; description: string; price: number | null; priceText?: string | null }

export interface Visit { id: number; session: string }

// a visitor's cart has no line without a product (a custom line comes from a pasted quick order), so the key is always a number
export type VisitCart = Omit<Cart, 'customer' | 'lines'> & { lines: (Omit<CartLine, 'product'> & { product: number })[] };

const keyed = (visit: Visit) => ({ '§SESSION': visit.session });

export const visitorApi = {
  catalog: (search: string) => request<Offered[]>(`${apiUrl}/catalog${search ? `?search=${encodeURIComponent(search)}` : ''}`),
  open: () => request<{ session: string; cart: VisitCart }>(`${apiUrl}/open-anonymous`, { method: 'POST' }),
  view: (visit: Visit) => request<VisitCart>(`${apiUrl}/${visit.id}/view`, { headers: keyed(visit) }),
«NOUNITS
  set: (visit: Visit, product: number, quantity: number) => request<VisitCart>(`${apiUrl}/${visit.id}/products/${product}`, { method: 'PUT', body: JSON.stringify({ quantity }), headers: keyed(visit) }),
»NOUNITS
«UNITS
  set: (visit: Visit, product: number, quantity: number, unit?: string | null) => request<VisitCart>(`${apiUrl}/${visit.id}/products/${product}`, { method: 'PUT', body: JSON.stringify({ quantity, unit }), headers: keyed(visit) }),
»UNITS
  remove: (visit: Visit, product: number) => request<VisitCart>(`${apiUrl}/${visit.id}/products/${product}`, { method: 'DELETE', headers: keyed(visit) }),
  claim: (visit: Visit, customer: number) => request<CartResult>(`${apiUrl}/${visit.id}/claim?customer=${customer}`, { method: 'POST', headers: keyed(visit) }),
};

export function rememberedVisit(): Visit | null {
  try { return JSON.parse(localStorage.getItem('cartVisit') ?? 'null') as Visit | null; } catch { return null; }
}

export function rememberVisit(visit: Visit | null) {
  try {
    if (visit) localStorage.setItem('cartVisit', JSON.stringify(visit));
    else localStorage.removeItem('cartVisit');
  } catch { /* storage unavailable: the visit lasts as long as the page */ }
}

»VISITORS
// the quantity the bar was last given, which the button of a product row adds
export function rememberedQuantity(): number {
  try { return Number(localStorage.getItem('cartQuantity')) || 1; } catch { return 1; }
}

export function rememberQuantity(quantity: string) {
  try { localStorage.setItem('cartQuantity', quantity); } catch { /* storage unavailable: one is added */ }
}
«UNITS

// the unit the bar was last given, which the button of a product row adds in
export function rememberedUnit(): string | undefined {
  try { return localStorage.getItem('cartUnit') || undefined; } catch { return undefined; }
}

export function rememberUnit(unit: string) {
  try { localStorage.setItem('cartUnit', unit.trim()); } catch { /* storage unavailable: the base unit is added */ }
}
»UNITS

""";

    private const string PageText = """
import { useEffect, useState } from 'react';
«VISITORS
import { cartProblem, rememberCustomer, rememberVisit, rememberedCustomer, rememberedVisit, shoppingCartApi, visitorApi } from '../§API/shoppingCartApi';
»VISITORS
«NOVISITORS
import { cartProblem, rememberCustomer, rememberedCustomer, shoppingCartApi } from '../§API/shoppingCartApi';
»NOVISITORS
import type { Cart, CartChoices, CartResult, CartUnmatched } from '../§API/shoppingCartApi';
«NEEDS
import type { CartNeed } from '../§API/shoppingCartApi';
»NEEDS
«PICKS
import { HighlightedPicks } from './HighlightedPicks';
»PICKS
«STRIPS
import { PageStrips } from './PageStrips';
»STRIPS
«CUSTOM
import type { CartLine } from '../§API/shoppingCartApi';
»CUSTOM

const money = (value: number) => value.toFixed(2);

export function ShoppingCartPage() {
  const [search, setSearch] = useState('');
  const [customers, setCustomers] = useState<{ id: number; name: string }[]>([]);
  const [customer, setCustomer] = useState<number | null>(rememberedCustomer);
  const [cart, setCart] = useState<Cart | null>(null);
  const [choices, setChoices] = useState<CartChoices>({ orders: [], lists: [] });
«NEEDS
  const [needs, setNeeds] = useState<CartNeed[]>([]);
»NEEDS
  const [quantities, setQuantities] = useState<Record<number, string>>({});
«NOTE
  const [notes, setNotes] = useState<Record<number, string>>({});
»NOTE
  const [number, setNumber] = useState('');
  const [quantity, setQuantity] = useState('1');
«UNITS
  const [unit, setUnit] = useState('');
»UNITS
  const [text, setText] = useState('');
  const [unmatched, setUnmatched] = useState<CartUnmatched[]>([]);
  const [message, setMessage] = useState('');
«ACTIONS
  const [sort, setSort] = useState<'added' | 'product'>('added');
  const [count, setCount] = useState<{ lines: number; quantity: number } | null>(null);
»ACTIONS
«ORDERS
  const [order, setOrder] = useState('');
»ORDERS
«LISTS
  const [list, setList] = useState('');
»LISTS

«NONOTE
  const show = (next: Cart) => { setCart(next); setQuantities({}); };
»NONOTE
«NOTE
  const show = (next: Cart) => { setCart(next); setQuantities({}); setNotes({}); };
»NOTE
«VISITORS
  const [visit, setVisit] = useState(rememberedVisit);
»VISITORS

«ACTIONS
  // the count of the cart, read again whenever the cart changes
  useEffect(() => {
    if (cart) shoppingCartApi.count(cart.id).then(setCount, () => undefined);
    else setCount(null);
  }, [cart]);

  const sortedLines = cart ? (sort === 'product' ? [...cart.lines].sort((a, b) => a.number.localeCompare(b.number) || a.description.localeCompare(b.description)) : cart.lines) : [];

»ACTIONS
  // every action says what went wrong, and a refused checkout reads the cart again (its prices may have changed)
  const act = async (work: () => Promise<void>) => {
    setMessage('');
    try {
      await work();
    } catch (error) {
      setMessage(cartProblem(error));
      if (cart) shoppingCartApi.view(cart.id).then(show, () => undefined);
    }
  };

  useEffect(() => {
«STAFF
    shoppingCartApi.customers(search).then(setCustomers, (error) => setMessage(cartProblem(error)));
»STAFF
«PERSON
    shoppingCartApi.customers(search).then((found) => { setCustomers(found); setCustomer(rememberedCustomer()); }, (error) => setMessage(cartProblem(error)));
»PERSON
  }, [search]);

«NEEDS
  // the choices the order needs (the ship method), read again for each cart
  useEffect(() => {
    if (!cart) { setNeeds([]); return; }
    let current = true;
    shoppingCartApi.needs(cart.id).then((found) => { if (current) setNeeds(found); }, () => undefined);
    return () => { current = false; };
  }, [cart?.id]);

»NEEDS
  useEffect(() => {
    setCart(null);
    setUnmatched([]);
    setChoices({ orders: [], lists: [] });
    if (!customer) return;
    let current = true;
    Promise.all([shoppingCartApi.open(customer), shoppingCartApi.choices(customer)]).then(
      ([opened, found]) => { if (current) { show(opened); setChoices(found); } },
      (error) => { if (current) setMessage(cartProblem(error)); },
    );
    return () => { current = false; };
  }, [customer]);

  const choose = (value: string) => {
    const next = Number(value) || null;
    setMessage('');
    setCustomer(next);
    rememberCustomer(next);
  };

  const filled = (result: CartResult) => { show(result.cart); setUnmatched(result.unmatched); };

«VISITORS
  // the cart filled before signing in goes to the chosen customer; one that is gone is forgotten
  const takeVisit = () => act(async () => {
    try {
      filled(await visitorApi.claim(visit!, customer!));
    } catch (error) {
      if ((error as { status?: number }).status !== 404) throw error;
      setMessage(cartProblem(error));
    }
    rememberVisit(null);
    setVisit(null);
  });

»VISITORS
  const addNumber = () => act(async () => {
«NOUNITS
    const result = await shoppingCartApi.quickOrder(cart!.id, `${number}\t${quantity}`);
»NOUNITS
«UNITS
    const result = await shoppingCartApi.quickOrder(cart!.id, `${number}\t${quantity}${unit.trim() ? ` ${unit.trim()}` : ''}`);
»UNITS
    filled(result);
    if (result.unmatched.length === 0) setNumber('');
  });

  return (
    <section>
      <h1>§TITLE</h1>
      <p>
        <label>§FIND <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} /></label>{' '}
        <label>§CUSTOMERWORD{' '}
          <select value={customer ?? ''} onChange={(e) => choose(e.target.value)}>
            <option value="">§CHOOSE</option>
            {customers.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </label>
      </p>
      {message && <p role="alert" className="error">{message}</p>}
«VISITORS
      {visit && cart && <p role="status">§CLAIMHINT <button type="button" onClick={takeVisit}>§CLAIMBUTTON</button></p>}
»VISITORS
      {cart && (
        <>
«ACTIONS
          <p role="status" aria-label="cart count">{count ? `${count.lines} §COUNTLINES, §COUNTQUANTITY ${count.quantity}` : ''}</p>
          {cart.lines.length > 0 && (
            <p>
              <label>§SORTBY{' '}
                <select aria-label="§SORTBY" value={sort} onChange={(e) => setSort(e.target.value as 'added' | 'product')}>
                  <option value="added">§SORTADDED</option>
                  <option value="product">§SORTPRODUCT</option>
                </select>
              </label>{' '}
              <button type="button" onClick={() => act(async () => show(await shoppingCartApi.removeAll(cart.id)))}>§REMOVEALL</button>
            </p>
          )}
»ACTIONS
          {cart.lines.length === 0 ? <p>§EMPTY</p> : (
            <table>
              <thead>
«NONOTE
                <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th>§AVAILABLE</th><th /></tr>
»NONOTE
«NOTE
                <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th>§AVAILABLE</th><th>§NOTEWORD</th><th /></tr>
»NOTE
              </thead>
              <tbody>
«NOCUSTOM
                {§LINES.map((line) => (
»NOCUSTOM
«CUSTOM
                {§LINES.filter((line): line is CartLine & { product: number } => line.product !== null).map((line) => (
»CUSTOM
                  <tr key={line.product}>
                    <td>{line.number}</td>
                    <td>{line.description}</td>
                    <td>
«NOUNITS
                      <input type="number" min="0" aria-label={`§QUANTITY ${line.number}`} value={quantities[line.product] ?? String(line.quantity)}
                        onChange={(e) => setQuantities({ ...quantities, [line.product]: e.target.value })} />
»NOUNITS
«UNITS
                      <input type="number" min="0" aria-label={`§QUANTITY ${line.number}`} value={quantities[line.product] ?? String(line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity)}
                        onChange={(e) => setQuantities({ ...quantities, [line.product]: e.target.value })} />
                      {line.unit && <span title={`${line.quantity}`}> {line.unit}</span>}
»UNITS
                    </td>
                    <td>{money(line.unitPrice)}</td>
                    <td>{money(line.lineTotal)}</td>
«NOAVAIL
                    <td>{line.available ?? ''}</td>
»NOAVAIL
«AVAIL
                    <td>{line.availability ?? ''}</td>
»AVAIL
«NOTE
                    <td>
                      <input type="text" aria-label={`§NOTEWORD ${line.number}`} value={notes[line.product] ?? line.note ?? ''}
                        onChange={(e) => setNotes({ ...notes, [line.product]: e.target.value })} />{' '}
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.setNote(cart.id, line.product, notes[line.product] ?? line.note ?? '')))}>§NOTESAVE</button>
                    </td>
»NOTE
                    <td>
«NOUNITS
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.set(cart.id, line.product, Number(quantities[line.product] ?? line.quantity))))}>§UPDATE</button>{' '}
»NOUNITS
«UNITS
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.set(cart.id, line.product, Number(quantities[line.product] ?? (line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity)), line.unit ?? undefined)))}>§UPDATE</button>{' '}
»UNITS
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.remove(cart.id, line.product)))}>§REMOVE</button>
«SAVE
                      {' '}<button type="button" onClick={() => act(async () => { show(await shoppingCartApi.saveForLater(cart.id, line.product)); setChoices(await shoppingCartApi.choices(cart.customer)); })}>§SAVELATER</button>
»SAVE
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
«CUSTOM
          {cart.lines.some((line) => line.custom) && (
            <table>
              <tbody>
                {cart.lines.filter((line) => line.custom).map((line) => (
                  <tr key={`custom-${line.custom!.line}`}>
                    <td>{line.custom!.name}</td>
                    <td>{line.custom!.manufacturer}</td>
                    <td>{line.custom!.note}</td>
                    <td>
                      <input type="number" min="0" aria-label={`§QUANTITY ${line.custom!.name}`} value={quantities[-line.custom!.line] ?? String(line.quantity)}
                        onChange={(e) => setQuantities({ ...quantities, [-line.custom!.line]: e.target.value })} />
                    </td>
                    <td>
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.setCustom(cart.id, line.custom!.line, { quantity: Number(quantities[-line.custom!.line] ?? line.quantity) })))}>§UPDATE</button>{' '}
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.removeCustom(cart.id, line.custom!.line)))}>§REMOVE</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
»CUSTOM
          <p><strong>§TOTAL: {money(cart.total)}{cart.currency ? ` ${cart.currency}` : ''}</strong></p>
          <p>
            <label>§NUMBER <input value={number} onChange={(e) => setNumber(e.target.value)} /></label>{' '}
            <label>§QUANTITY <input type="number" min="0" value={quantity} onChange={(e) => setQuantity(e.target.value)} /></label>{' '}
«UNITS
            <label>§UNITWORD <input value={unit} size={6} onChange={(e) => setUnit(e.target.value)} /></label>{' '}
»UNITS
            <button type="button" disabled={!number.trim()} onClick={addNumber}>§ADD</button>
          </p>
          <fieldset>
            <legend>§PASTE</legend>
            <textarea aria-label="§PASTE" rows={6} cols={50} placeholder="§PASTEHINT" value={text} onChange={(e) => setText(e.target.value)} />
            <br />
            <button type="button" disabled={!text.trim()} onClick={() => act(async () => filled(await shoppingCartApi.quickOrder(cart.id, text)))}>§PASTEBUTTON</button>
          </fieldset>
          {unmatched.length > 0 && (
            <div role="status">
              <strong>§NOTADDED</strong>
              <ul>{unmatched.map((u) => <li key={u.line}>{u.line}. {u.text}: {u.reason}</li>)}</ul>
            </div>
          )}
«ORDERS
          <p>
            <label>§ORDER{' '}
              <select value={order} onChange={(e) => setOrder(e.target.value)}>
                <option value="" />
                {choices.orders.map((o) => <option key={o.id} value={o.id}>{o.number ?? o.id}{o.placedOn ? ` (${o.placedOn.includes('T00:00:00') ? o.placedOn.slice(0, 10) : new Date(o.placedOn.replace('Z', '') + 'Z').toLocaleDateString('en-CA')})` : ''}{o.total != null ? `: ${money(o.total)}` : ''}</option>)}
              </select>
            </label>{' '}
            <button type="button" disabled={!order} onClick={() => act(async () => filled(await shoppingCartApi.reorder(cart.id, Number(order))))}>§REORDER</button>
          </p>
»ORDERS
«LISTS
          <p>
            <label>§LIST{' '}
              <select value={list} onChange={(e) => setList(e.target.value)}>
                <option value="" />
                {choices.lists.map((l) => <option key={l.id} value={l.id}>{l.name} ({l.lines})</option>)}
              </select>
            </label>{' '}
            <button type="button" disabled={!list} onClick={() => act(async () => filled(await shoppingCartApi.addList(cart.id, Number(list))))}>§ADDALL</button>
          </p>
»LISTS
«NEEDS
          {needs.map((need) => (
            <p key={need.field}>
              <label>{need.label}{' '}
                <select value={need.value ?? ''} onChange={(e) => act(async () => setNeeds(await shoppingCartApi.setNeed(cart.id, need.field, e.target.value === '' ? null : Number(e.target.value))))}>
                  <option value="" />
                  {need.options.map((o) => <option key={o.id} value={o.id}>{o.name}</option>)}
                </select>
              </label>
            </p>
          ))}
»NEEDS
«ORDERS
          <button type="button" disabled={cart.lines.length === 0} onClick={() => act(async () => {
            const placed = await shoppingCartApi.checkout(cart.id);
            const [opened, found] = await Promise.all([shoppingCartApi.open(cart.customer), shoppingCartApi.choices(cart.customer)]);
            show(opened);
            setChoices(found);
            setUnmatched([]);
            setMessage(`Order ${placed.number ?? placed.order} was placed.`);
          })}>§CHECKOUT</button>
»ORDERS
        </>
      )}
«PICKS
      <HighlightedPicks />
»PICKS
«STRIPS
      <PageStrips />
»STRIPS
    </section>
  );
}
""";

    private const string BarText = """
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { cartProblem, rememberCustomer, rememberQuantity, rememberedCustomer, rememberedQuantity, shoppingCartApi } from '../§API/shoppingCartApi';
«UNITS
import { rememberUnit, rememberedUnit } from '../§API/shoppingCartApi';
»UNITS

/** On a product row: puts the product, in the quantity the bar was last given, in the chosen customer's open cart. */
export function AddToCartButton({ product }: { product: number }) {
  const [message, setMessage] = useState('');

  const add = async () => {
    const customer = rememberedCustomer();
    if (!customer) { setMessage('§NOCUSTOMER'); return; }
    try {
      const cart = await shoppingCartApi.open(customer);
«NOUNITS
      await shoppingCartApi.set(cart.id, product, rememberedQuantity());
»NOUNITS
«UNITS
      await shoppingCartApi.set(cart.id, product, rememberedQuantity(), rememberedUnit());
»UNITS
      setMessage('§ADDED');
    } catch (error) {
      setMessage(cartProblem(error));
    }
  };

  return <><button type="button" onClick={() => void add()}>§ADD</button>{message && <span role="status"> {message}</span>}
«ACTIONS
    {message === '§ADDED' && <> <Link to="/§CARTPATH">§VIEWCART</Link></>}
»ACTIONS
  </>;
}
«LISTS

/** On a saved list row: puts every product of the list in the open cart of the list's customer. */
export function AddListToCartButton({ list, customer }: { list: number; customer: number }) {
  const [message, setMessage] = useState('');

  const add = async () => {
    try {
      const cart = await shoppingCartApi.open(customer);
      const result = await shoppingCartApi.addList(cart.id, list);
      rememberCustomer(customer);
      setMessage(result.unmatched.length === 0 ? '§ADDED' : `${result.unmatched.length} §NOTALL: ${result.unmatched[0].reason}`);
    } catch (error) {
      setMessage(cartProblem(error));
    }
  };

  return <><button type="button" onClick={() => void add()}>§ADDALL</button>{message && <span role="status"> {message}</span>}</>;
}
»LISTS

/** Above the product list: puts an item, by its number, in a customer's open cart. */
export function AddToCartBar() {
  const [customers, setCustomers] = useState<{ id: number; name: string }[]>([]);
  const [customer, setCustomer] = useState<number | null>(rememberedCustomer);
  const [number, setNumber] = useState('');
  const [quantity, setQuantity] = useState(() => String(rememberedQuantity()));
«UNITS
  const [unit, setUnit] = useState(() => rememberedUnit() ?? '');
»UNITS
  const [message, setMessage] = useState('');

  useEffect(() => {
«STAFF
    shoppingCartApi.customers('').then(setCustomers, (error) => setMessage(cartProblem(error)));
»STAFF
«PERSON
    shoppingCartApi.customers('').then((found) => { setCustomers(found); setCustomer(rememberedCustomer()); }, (error) => setMessage(cartProblem(error)));
»PERSON
  }, []);

  const add = async () => {
    setMessage('');
    try {
      const cart = await shoppingCartApi.open(customer!);
«NOUNITS
      const result = await shoppingCartApi.quickOrder(cart.id, `${number}\t${quantity}`);
»NOUNITS
«UNITS
      const result = await shoppingCartApi.quickOrder(cart.id, `${number}\t${quantity}${unit.trim() ? ` ${unit.trim()}` : ''}`);
»UNITS
      setMessage(result.unmatched.length > 0 ? result.unmatched[0].reason : '§ADDED');
      if (result.unmatched.length === 0) setNumber('');
    } catch (error) {
      setMessage(cartProblem(error));
    }
  };

  return (
    <p className="add-to-cart">
      <label>§CUSTOMERWORD{' '}
        <select value={customer ?? ''} onChange={(e) => { const next = Number(e.target.value) || null; setCustomer(next); rememberCustomer(next); }}>
          <option value="">§CHOOSE</option>
          {customers.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
        </select>
      </label>{' '}
      <label>§NUMBER <input value={number} onChange={(e) => setNumber(e.target.value)} /></label>{' '}
      <label>§QUANTITY <input type="number" min="0" value={quantity} onChange={(e) => { setQuantity(e.target.value); rememberQuantity(e.target.value); }} /></label>{' '}
«UNITS
      <label>§UNITWORD <input value={unit} size={6} onChange={(e) => { setUnit(e.target.value); rememberUnit(e.target.value); }} /></label>{' '}
»UNITS
      <button type="button" disabled={!customer || !number.trim()} onClick={add}>§ADD</button>{' '}
      <Link to="/shopping-cart">§TITLE</Link>
      {message && <span role="status"> {message}</span>}
    </p>
  );
}
""";

    private const string TestText = """
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { shoppingCartApi } from '../../§API/shoppingCartApi';
import type { Cart } from '../../§API/shoppingCartApi';
import { ShoppingCartPage } from '../ShoppingCartPage';

const cart = (quantity: number): Cart => ({ id: 7, customer: 1, status: 'open', currency: 'USD', total: quantity * 2, lines: [{ product: 3, number: 'A-1', description: 'Wire', quantity, unitPrice: 2, lineTotal: quantity * 2, available: null }] });

async function open() {
  vi.spyOn(shoppingCartApi, 'customers').mockResolvedValue([{ id: 1, name: 'Ace' }]);
  vi.spyOn(shoppingCartApi, 'open').mockResolvedValue(cart(5));
  vi.spyOn(shoppingCartApi, 'choices').mockResolvedValue({ orders: [], lists: [] });
  render(<ShoppingCartPage />);
  await screen.findByText('Ace');
  fireEvent.change(screen.getByLabelText('§CUSTOMERWORD'), { target: { value: '1' } });
  await screen.findByText('A-1');
}

describe('ShoppingCartPage', () => {
  afterEach(() => { vi.restoreAllMocks(); localStorage.clear(); });

  it('shows the lines of the chosen customer and sets a new quantity', async () => {
    const set = vi.spyOn(shoppingCartApi, 'set').mockResolvedValue(cart(8));
    await open();
    fireEvent.change(screen.getByLabelText('§QUANTITY A-1'), { target: { value: '8' } });
    fireEvent.click(screen.getByText('§UPDATE'));
«NOUNITS
    await waitFor(() => expect(set).toHaveBeenCalledWith(7, 3, 8));
»NOUNITS
«UNITS
    await waitFor(() => expect(set).toHaveBeenCalledWith(7, 3, 8, undefined));
»UNITS
    expect(await screen.findByText('§TOTAL: 16.00 USD')).toBeInTheDocument();
  });

  it('says which pasted lines were not added, and why', async () => {
    vi.spyOn(shoppingCartApi, 'quickOrder').mockResolvedValue({ cart: cart(5), unmatched: [{ line: 2, text: 'NOPE,1', reason: '§NOMATCH' }] });
    await open();
    fireEvent.change(screen.getByLabelText('§PASTE'), { target: { value: 'A-1,5\nNOPE,1' } });
    fireEvent.click(screen.getByText('§PASTEBUTTON'));
    expect(await screen.findByText('2. NOPE,1: §NOMATCH')).toBeInTheDocument();
  });

  it('writes the sentence of a refusal', async () => {
    vi.spyOn(shoppingCartApi, 'set').mockRejectedValue(new Error('{"detail":"The quantity must be greater than zero."}'));
    vi.spyOn(shoppingCartApi, 'view').mockResolvedValue(cart(5));
    await open();
    fireEvent.click(screen.getByText('§UPDATE'));
    expect(await screen.findByRole('alert')).toHaveTextContent('The quantity must be greater than zero.');
  });
});
""";
}
