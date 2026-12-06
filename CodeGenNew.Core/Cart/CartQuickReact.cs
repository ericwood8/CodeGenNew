namespace CodeGenNew.Core.Cart;

/// <summary> The React quick order page (<c>QuickOrderPage=true</c>): a list kept in the browser, one Add to Cart. </summary>
public static class CartQuickReact
{
    public static string Page(CartScreenPlan plan, string apiFolder) => CartReactCode.Fill(CartReactCode.Parts(Words(PageText), plan), plan, apiFolder);

    public static string Test(CartScreenPlan plan, string apiFolder) => CartReactCode.Fill(CartReactCode.Parts(Words(TestText), plan), plan, apiFolder);

    // the words of the page are the same in every front end
    internal static string Words(string text)
    {
        foreach (var (token, word) in new[]
        {
            ("§QTITLE", CartScreens.QuickTitle), ("§QADDTOCART", CartScreens.QuickAddToCart), ("§QSUMMARY", CartScreens.QuickSummary), ("§QSELECT", CartScreens.QuickSelect), ("§QADDLINE", CartScreens.QuickAddLine),
            ("§QBULK", CartScreens.QuickBulk), ("§QVIEWCART", CartScreens.QuickViewCart), ("§QCALL", CartScreens.QuickCall), ("§QHELD", CartScreens.QuickHeld), ("§QPATH", CartScreens.Path), ("§QADDED", CartScreens.Added), ("§MANY", CartWords.ManyMatches), ("§QTEMPLATE", CartScreens.QuickTemplate), ("§QUPLOAD", CartScreens.QuickUpload),
        })
            text = text.Replace(token, word);
        return text;
    }

    private const string PageText = """
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { cartProblem, rememberCustomer, rememberedCustomer, shoppingCartApi } from '../§API/shoppingCartApi';
import type { Cart, CartChoice } from '../§API/shoppingCartApi';
«STRIPS
import { PageStrips } from './PageStrips';
»STRIPS

interface QuickRow { id: number; number: string; quantity: string; reason?: string; choices?: CartChoice[] }

const storeKey = 'quickOrderRows';

function stored(): QuickRow[] {
  try { return JSON.parse(localStorage.getItem(storeKey) ?? '[]') as QuickRow[]; } catch { return []; }
}

/** One line each: a number, then a tab, a comma, a semicolon, a space or an x, then a quantity. A line with no quantity keeps an empty one, which the cart refuses with its reason. */
export function parseQuickLines(text: string): { number: string; quantity: string }[] {
  return text.split('\n').map((raw) => raw.trim()).filter((line) => line.length > 0).map((line) => {
    const found = /^(.*?)[\s,;]+x?\s*(\d+(?:\.\d+)?)$/i.exec(line);
    return found && found[1].trim() ? { number: found[1].trim(), quantity: found[2] } : { number: line, quantity: '' };
  });
}

export function QuickOrderPage() {
  const [customers, setCustomers] = useState<{ id: number; name: string }[]>([]);
  const [customer, setCustomer] = useState<number | null>(rememberedCustomer);
  const [cart, setCart] = useState<Cart | null>(null);
  const [rows, setRows] = useState<QuickRow[]>(stored);
  const [number, setNumber] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [text, setText] = useState('');
  const [message, setMessage] = useState('');
  const [added, setAdded] = useState<Cart['lines']>([]);

  useEffect(() => {
    try { localStorage.setItem(storeKey, JSON.stringify(rows)); } catch { /* storage unavailable: the list is not kept */ }
  }, [rows]);

  useEffect(() => {
    shoppingCartApi.customers('').then((found) => { setCustomers(found); setCustomer(rememberedCustomer()); }, (error) => setMessage(cartProblem(error)));
  }, []);

  useEffect(() => {
    setCart(null);
    if (!customer) return;
    let current = true;
    shoppingCartApi.open(customer).then((opened) => { if (current) setCart(opened); }, (error) => { if (current) setMessage(cartProblem(error)); });
    return () => { current = false; };
  }, [customer]);

  const choose = (value: string) => {
    const next = Number(value) || null;
    setMessage('');
    setCustomer(next);
    rememberCustomer(next);
  };

  const append = (found: { number: string; quantity: string }[]) =>
    setRows((current) => {
      let id = Math.max(0, ...current.map((r) => r.id));
      return [...current, ...found.map((f) => ({ ...f, id: ++id }))];
    });

  const totalQuantity = rows.reduce((sum, r) => sum + (Number(r.quantity) || 0), 0);

  // one request: the lines the cart took leave the list, the others stay with their reason (and candidates)
  const send = async () => {
    setMessage('');
    try {
      const result = await shoppingCartApi.quickOrder(cart!.id, rows.map((r) => `${r.number}\t${r.quantity}`).join('\n'));
      const failed = new Map(result.unmatched.map((u) => [u.line, u]));
      setRows(rows.flatMap((r, index) => { const u = failed.get(index + 1); return u ? [{ ...r, reason: u.reason, choices: u.choices }] : []; }));
      setCart(result.cart);
      setAdded(result.cart.lines);
    } catch (error) {
      setMessage(cartProblem(error));
    }
  };

«EXCEL
  // the filled workbook is read like the paste box: its lines go straight to the cart, and what the cart refused is said
  const upload = async (file: File | undefined) => {
    if (!file || !cart) return;
    setMessage('');
    try {
      const result = await shoppingCartApi.uploadOrder(cart.id, file);
      setCart(result.cart);
      setAdded(result.cart.lines);
      if (result.unmatched.length > 0) setMessage(result.unmatched.map((u) => `${u.line}. ${u.text}: ${u.reason}`).join(' '));
    } catch (error) {
      setMessage(cartProblem(error));
    }
  };

»EXCEL
  const select = async (row: QuickRow, product: number) => {
    setMessage('');
    try {
      const next = await shoppingCartApi.set(cart!.id, product, Number(row.quantity));
      setCart(next);
      setAdded(next.lines);
      setRows(rows.filter((r) => r.id !== row.id));
    } catch (error) {
      setMessage(cartProblem(error));
    }
  };

  return (
    <section>
      <h1>§QTITLE</h1>
      <p>
        <label>§CUSTOMERWORD{' '}
          <select value={customer ?? ''} onChange={(e) => choose(e.target.value)}>
            <option value="">§CHOOSE</option>
            {customers.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </label>
      </p>
      {message && <p role="alert" className="error">{message}</p>}
      <p>
        <label>§NUMBER <input value={number} onChange={(e) => setNumber(e.target.value)} /></label>{' '}
        <label>§QUANTITY <input type="number" min="0" value={quantity} onChange={(e) => setQuantity(e.target.value)} /></label>{' '}
        <button type="button" disabled={!number.trim()} onClick={() => { append([{ number: number.trim(), quantity }]); setNumber(''); }}>§QADDLINE</button>
      </p>
      <fieldset>
        <legend>§QBULK</legend>
        <textarea aria-label="§QBULK" rows={5} cols={50} placeholder="§PASTEHINT" value={text} onChange={(e) => setText(e.target.value)} />
        <br />
        <button type="button" disabled={!text.trim()} onClick={() => { append(parseQuickLines(text)); setText(''); }}>§PASTEBUTTON</button>
      </fieldset>
«EXCEL
      <p>
        <button type="button" onClick={() => void shoppingCartApi.downloadTemplate().catch((error) => setMessage(cartProblem(error)))}>§QTEMPLATE</button>{' '}
        <label>§QUPLOAD <input type="file" accept=".xlsx" aria-label="§QUPLOAD" disabled={!cart} onChange={(e) => { void upload(e.target.files?.[0]); e.target.value = ''; }} /></label>
      </p>
»EXCEL
      <p role="status">{rows.length} §QSUMMARY: {totalQuantity}</p>
      {rows.length > 0 && (
        <table>
          <thead>
            <tr><th>§NUMBER</th><th>§QUANTITY</th><th /><th /></tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.id}>
                <td>{row.number}</td>
                <td>
                  <input type="number" min="0" aria-label={`§QUANTITY ${row.number}`} value={row.quantity}
                    onChange={(e) => setRows(rows.map((r) => (r.id === row.id ? { ...r, quantity: e.target.value } : r)))} />
                </td>
                <td>
                  {row.reason && <span role="status">{row.reason}</span>}
                  {row.choices && row.choices.length > 0 && (
                    <ul aria-label="§QHELD">
                      {row.choices.map((c) => (
                        <li key={c.product}>
                          {c.manufacturer ? `${c.manufacturer} ` : ''}{c.number} {c.description}{' '}
                          <button type="button" onClick={() => select(row, c.product)}>§QSELECT</button>
                        </li>
                      ))}
                    </ul>
                  )}
                </td>
                <td><button type="button" onClick={() => setRows(rows.filter((r) => r.id !== row.id))}>§REMOVE</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <p>
        <button type="button" disabled={!cart || rows.length === 0} onClick={send}>§QADDTOCART</button>{' '}
        <Link to="/§QPATH">§QVIEWCART</Link>
      </p>
      {added.length > 0 && (
        <table>
          <caption>§QADDED</caption>
          <thead>
            <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§AVAILABLE</th></tr>
          </thead>
          <tbody>
            {added.map((line, index) => (
              <tr key={index}>
                <td>{line.number}</td>
                <td>{line.description}</td>
                <td>{line.quantity}</td>
«NOAVAIL
                <td>{line.available ?? '§QCALL'}</td>
»NOAVAIL
«AVAIL
                <td>{line.availability ?? '§QCALL'}</td>
»AVAIL
              </tr>
            ))}
          </tbody>
        </table>
      )}
«STRIPS
      <PageStrips />
»STRIPS
    </section>
  );
}
""";

    private const string TestText = """
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { shoppingCartApi } from '../../§API/shoppingCartApi';
import type { Cart } from '../../§API/shoppingCartApi';
import { QuickOrderPage, parseQuickLines } from '../QuickOrderPage';

const cart = (quantity: number): Cart => ({ id: 7, customer: 1, status: 'open', currency: 'USD', total: quantity * 2, lines: [{ product: 3, number: 'A-1', description: 'Wire', quantity, unitPrice: 2, lineTotal: quantity * 2, available: null }] });

async function open() {
  vi.spyOn(shoppingCartApi, 'customers').mockResolvedValue([{ id: 1, name: 'Ace' }]);
  vi.spyOn(shoppingCartApi, 'open').mockResolvedValue({ ...cart(0), lines: [] });
  localStorage.setItem('cartCustomer', '1');
  render(<MemoryRouter><QuickOrderPage /></MemoryRouter>);
  await screen.findByText('Ace');
  await waitFor(() => expect(shoppingCartApi.open).toHaveBeenCalled());
}

describe('QuickOrderPage', () => {
  afterEach(() => { vi.restoreAllMocks(); localStorage.clear(); });

  it('reads a number and a quantity split by a comma, a semicolon, a space or an x', () => {
    expect(parseQuickLines('A-1, 5\nB-2;3\nC-3 4\nD-4 x 6\n\nE-5')).toEqual([
      { number: 'A-1', quantity: '5' }, { number: 'B-2', quantity: '3' }, { number: 'C-3', quantity: '4' }, { number: 'D-4', quantity: '6' }, { number: 'E-5', quantity: '' },
    ]);
  });

  it('keeps the list in the browser and sends it with one Add to Cart', async () => {
    const quick = vi.spyOn(shoppingCartApi, 'quickOrder').mockResolvedValue({ cart: cart(5), unmatched: [] });
    await open();
    fireEvent.change(screen.getByLabelText('§QBULK'), { target: { value: 'A-1, 5\nB-2, 2' } });
    fireEvent.click(screen.getByText('§PASTEBUTTON'));
    expect(await screen.findByText('2 §QSUMMARY: 7')).toBeInTheDocument();
    expect(quick).not.toHaveBeenCalled();
    fireEvent.click(screen.getByText('§QADDTOCART'));
    await waitFor(() => expect(quick).toHaveBeenCalledWith(7, 'A-1\t5\nB-2\t2'));
    expect(await screen.findByText('Wire')).toBeInTheDocument();
    expect(screen.getByText('§QCALL')).toBeInTheDocument();
    expect(screen.getByText('0 §QSUMMARY: 0')).toBeInTheDocument();
  });

  it('keeps a line the cart refused, and a pick of its candidates sets that product', async () => {
    vi.spyOn(shoppingCartApi, 'quickOrder').mockResolvedValue({
      cart: { ...cart(0), lines: [] },
      unmatched: [{ line: 1, text: 'TWIN', reason: 'More than one product has this number.', choices: [{ product: 5, number: 'TWIN', description: 'Twin one', manufacturer: 'ACME' }, { product: 6, number: 'TWIN', description: 'Twin two', manufacturer: null }] }],
    });
    const set = vi.spyOn(shoppingCartApi, 'set').mockResolvedValue(cart(2));
    await open();
    fireEvent.change(screen.getByLabelText('§NUMBER'), { target: { value: 'TWIN' } });
    fireEvent.change(screen.getByLabelText('§QUANTITY'), { target: { value: '2' } });
    fireEvent.click(screen.getByText('§QADDLINE'));
    fireEvent.click(screen.getByText('§QADDTOCART'));
    expect(await screen.findByText('More than one product has this number.')).toBeInTheDocument();
    fireEvent.click(screen.getAllByText('§QSELECT')[0]);
    await waitFor(() => expect(set).toHaveBeenCalledWith(7, 5, 2));
    expect(await screen.findByText('0 §QSUMMARY: 0')).toBeInTheDocument();
  });
});
""";
}
