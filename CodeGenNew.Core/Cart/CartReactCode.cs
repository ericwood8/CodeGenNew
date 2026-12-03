namespace CodeGenNew.Core.Cart;

/// <summary> The React files of the cart (TSX_Cart): the api module, the shopping cart page, the "add to cart" bar of the product list and the page's test. </summary>
public static class CartReactCode
{
    private static string Fill(string text, CartScreenPlan plan, string apiFolder = "api") => TemplateText.FillAll(text,
        ("§ROUTE", plan.Route), ("§BUYERS", plan.BuyerRoute), ("§API", apiFolder), ("§TITLE", CartScreens.Title), ("§CUSTOMERWORD", plan.BuyerWord), ("§FIND", CartScreens.FindCustomer), ("§CHOOSE", CartScreens.Choose),
        ("§NUMBER", CartScreens.Number), ("§UNITWORD", CartScreens.Unit), ("§QUANTITY", CartScreens.Quantity), ("§ADDALL", CartScreens.AddAll), ("§ADD", CartScreens.Add), ("§UPDATE", CartScreens.Update), ("§REMOVE", CartScreens.Remove),
        ("§PASTEHINT", CartScreens.PasteHint), ("§PASTEBUTTON", CartScreens.PasteButton), ("§PASTE", CartScreens.Paste), ("§NOTADDED", CartScreens.NotAdded), ("§ORDER", CartScreens.Order), ("§REORDER", CartScreens.Reorder),
        ("§LIST", CartScreens.SavedList), ("§CHECKOUT", CartScreens.Checkout), ("§TOTAL", CartScreens.Total), ("§EMPTY", CartScreens.Empty), ("§AVAILABLE", CartScreens.Available), ("§PRICE", CartScreens.UnitPrice),
        ("§LINETOTAL", CartScreens.LineTotal), ("§DESCRIPTION", CartScreens.Description), ("§ADDED", CartScreens.Added), ("§NOTALL", CartScreens.NotAll), ("§NOCUSTOMER", CartScreens.NoCustomer), ("§NOMATCH", CartWords.NoMatch),
        ("§CLAIMHINT", CartScreens.ClaimHint), ("§CLAIMBUTTON", CartScreens.ClaimButton), ("§SESSION", CartWords.SessionHeader));

    // the text of a block only a project with orders (or saved lists) has
    private static string Parts(string text, CartScreenPlan plan)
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
        return Block(Block(Block(Block(Block(Block(Block(Block(text, "NOUNITS", !plan.HasUnits), "UNITS", plan.HasUnits), "NOVISITORS", !plan.HasVisitors), "ORDERS", plan.HasOrders), "LISTS", plan.HasLists), "PERSON", plan.HasPerson), "STAFF", !plan.HasPerson), "VISITORS", plan.HasVisitors);
    }

    public static string Api(CartScreenPlan plan) => Fill(Parts(ApiText, plan), plan);

    public static string Page(CartScreenPlan plan, string apiFolder) => Fill(Parts(PageText, plan), plan, apiFolder);

    public static string Bar(CartScreenPlan plan, string apiFolder) => Fill(Parts(BarText, plan), plan, apiFolder);

    public static string Test(CartScreenPlan plan, string apiFolder) => Fill(Parts(TestText, plan), plan, apiFolder);

    private const string ApiText = """
import { lookupQuery, request } from './client';

// The cart routes. Every route that fills the cart sets a product's quantity, so a request sent twice changes nothing.
const apiUrl = '§ROUTE';

export interface CartLine {
  product: number;
  number: string;
  description: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
  available: number | null;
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

export interface CartUnmatched { line: number; text: string; reason: string }

export interface CartResult { cart: Cart; unmatched: CartUnmatched[] }

export interface CartChoices {
  orders: { id: number; placedOn: string | null; total: number | null }[];
  lists: { id: number; name: string; lines: number }[];
}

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
  open: (customer: number) => request<Cart>(`${apiUrl}/open?customer=${customer}`, { method: 'POST' }),
  view: (cart: number) => request<Cart>(`${apiUrl}/${cart}/view`),
«NOUNITS
  set: (cart: number, product: number, quantity: number) => request<Cart>(`${apiUrl}/${cart}/products/${product}`, { method: 'PUT', body: JSON.stringify({ quantity }) }),
»NOUNITS
«UNITS
  // a unit the product has (its code) says the quantity is in that unit
  set: (cart: number, product: number, quantity: number, unit?: string | null) => request<Cart>(`${apiUrl}/${cart}/products/${product}`, { method: 'PUT', body: JSON.stringify({ quantity, unit }) }),
»UNITS
  remove: (cart: number, product: number) => request<Cart>(`${apiUrl}/${cart}/products/${product}`, { method: 'DELETE' }),
  quickOrder: (cart: number, text: string) => request<CartResult>(`${apiUrl}/${cart}/quick-order`, { method: 'POST', body: JSON.stringify({ text }) }),
  choices: (customer: number) => request<CartChoices>(`${apiUrl}/choices?customer=${customer}`),
«ORDERS
  reorder: (cart: number, order: number) => request<CartResult>(`${apiUrl}/${cart}/reorder?order=${order}`, { method: 'POST' }),
  checkout: (cart: number) => request<{ order: number }>(`${apiUrl}/${cart}/checkout`, { method: 'POST' }),
»ORDERS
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

«VISITORS
// ---- the cart of a visitor who has not signed in, kept by its session key ----
export interface Offered { product: number; number: string; description: string; price: number | null; priceText?: string | null }

export interface Visit { id: number; session: string }

export type VisitCart = Omit<Cart, 'customer'>;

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

const money = (value: number) => value.toFixed(2);

export function ShoppingCartPage() {
  const [search, setSearch] = useState('');
  const [customers, setCustomers] = useState<{ id: number; name: string }[]>([]);
  const [customer, setCustomer] = useState<number | null>(rememberedCustomer);
  const [cart, setCart] = useState<Cart | null>(null);
  const [choices, setChoices] = useState<CartChoices>({ orders: [], lists: [] });
  const [quantities, setQuantities] = useState<Record<number, string>>({});
  const [number, setNumber] = useState('');
  const [quantity, setQuantity] = useState('1');
«UNITS
  const [unit, setUnit] = useState('');
»UNITS
  const [text, setText] = useState('');
  const [unmatched, setUnmatched] = useState<CartUnmatched[]>([]);
  const [message, setMessage] = useState('');
«ORDERS
  const [order, setOrder] = useState('');
»ORDERS
«LISTS
  const [list, setList] = useState('');
»LISTS

  const show = (next: Cart) => { setCart(next); setQuantities({}); };
«VISITORS
  const [visit, setVisit] = useState(rememberedVisit);
»VISITORS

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
          {cart.lines.length === 0 ? <p>§EMPTY</p> : (
            <table>
              <thead>
                <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th>§AVAILABLE</th><th /></tr>
              </thead>
              <tbody>
                {cart.lines.map((line) => (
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
                    <td>{line.available ?? ''}</td>
                    <td>
«NOUNITS
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.set(cart.id, line.product, Number(quantities[line.product] ?? line.quantity))))}>§UPDATE</button>{' '}
»NOUNITS
«UNITS
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.set(cart.id, line.product, Number(quantities[line.product] ?? (line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity)), line.unit ?? undefined)))}>§UPDATE</button>{' '}
»UNITS
                      <button type="button" onClick={() => act(async () => show(await shoppingCartApi.remove(cart.id, line.product)))}>§REMOVE</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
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
                {choices.orders.map((o) => <option key={o.id} value={o.id}>{o.id}{o.placedOn ? ` (${o.placedOn.slice(0, 10)})` : ''}{o.total != null ? `: ${money(o.total)}` : ''}</option>)}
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
«ORDERS
          <button type="button" disabled={cart.lines.length === 0} onClick={() => act(async () => {
            const placed = await shoppingCartApi.checkout(cart.id);
            const [opened, found] = await Promise.all([shoppingCartApi.open(cart.customer), shoppingCartApi.choices(cart.customer)]);
            show(opened);
            setChoices(found);
            setUnmatched([]);
            setMessage(`Order ${placed.order} was placed.`);
          })}>§CHECKOUT</button>
»ORDERS
        </>
      )}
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

  return <><button type="button" onClick={() => void add()}>§ADD</button>{message && <span role="status"> {message}</span>}</>;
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
