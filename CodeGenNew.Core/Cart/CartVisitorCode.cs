namespace CodeGenNew.Core.Cart;

/// <summary> The signed-out shop page of the web front ends (<c>CartAnonymous</c>): search the products, fill a cart kept by its session key and sign in to check out. The cart page then offers to take that cart. </summary>
public static class CartVisitorCode
{
    // the text of a block only a cart with units (or without) has
    private static string Block(string source, string name, bool keep)
    {
        string open = "«" + name + "\n", close = "»" + name + "\n";
        while (source.IndexOf(open, StringComparison.Ordinal) is var from and >= 0)
        {
            int to = source.IndexOf(close, from, StringComparison.Ordinal);
            source = source[..from] + (keep ? source[(from + open.Length)..to] : "") + source[(to + close.Length)..];
        }
        return source;
    }

    private static string Fill(string text, CartScreenPlan plan, params (string Token, string Value)[] more) =>
        TemplateText.FillAll(Block(Block(text.Replace("\r\n", "\n"), "NOUNITS", !plan.HasUnits), "UNITS", plan.HasUnits), [
            ("§UNITWORD", CartScreens.Unit), ("§ROUTE", plan.Route), ("§SHOPTITLE", CartScreens.ShopTitle), ("§SEARCH", CartScreens.ShopSearch), ("§NOPRODUCTS", CartScreens.ShopNone), ("§SIGNIN", plan.HasActions ? CartScreens.LogInToProceed : CartScreens.ShopSignIn), ("§TITLE", CartScreens.Title),
            ("§NUMBER", CartScreens.Number), ("§DESCRIPTION", CartScreens.Description), ("§QUANTITY", CartScreens.Quantity), ("§PRICE", CartScreens.UnitPrice), ("§LINETOTAL", CartScreens.LineTotal),
            ("§UPDATE", CartScreens.Update), ("§REMOVE", CartScreens.Remove), ("§TOTAL", CartScreens.Total), ("§EMPTY", CartScreens.Empty), ("§ADD", CartScreens.Add), .. more]);

    public static string ReactPage(CartScreenPlan plan, string apiFolder) => Fill(ReactPageText, plan, ("§API", apiFolder));

    public static string ReactTest(CartScreenPlan plan, string apiFolder) => Fill(ReactTestText, plan, ("§API", apiFolder));

    public static string AngularComponent(CartScreenPlan plan, string servicesPath) => Fill(AngularText, plan, ("§SERVICES", servicesPath));

    public static string AngularSpec(CartScreenPlan plan, string servicesPath) => Fill(AngularSpecText, plan, ("§SERVICES", servicesPath), ("§URL", plan.Route.TrimStart('/')));

    /// <summary> With custom lines a cart line's product is nullable (a visitor's cart has none without a product, so the key reads as 0 then). </summary>
    public static string BlazorPage(CartScreenPlan plan, string ns) =>
        Fill(plan.HasCustom ? BlazorText.Replace("line.Product", "line.Product.GetValueOrDefault()") : BlazorText, plan, ("§NS", ns));

    public static string BlazorTest(CartScreenPlan plan, string ns) => Fill(BlazorTestText, plan, ("§NS", ns));

    private const string BlazorTestText = """"
using Bunit;
using §NS.Pages;
using §NS.Services;

namespace §NS.Tests;

[TestClass]
public class ShopPageTests : PageTestContext
{
    [TestMethod]
    public void Opens_a_cart_for_the_first_product_added()
    {
        ShoppingCartClient.Visit = null;
        Api.Answer("/catalog", "[ { \"product\": 3, \"number\": \"A-1\", \"description\": \"Wire\", \"price\": 2 } ]");
        Api.AnswerWrite(HttpMethod.Post, "/open-anonymous", "{ \"session\": \"key\", \"cart\": { \"id\": 9, \"status\": \"open\", \"currency\": \"USD\", \"total\": 0, \"lines\": [] } }");
        Api.AnswerWrite(HttpMethod.Put, "/products/3", "{ \"id\": 9, \"status\": \"open\", \"currency\": \"USD\", \"total\": 4, \"lines\": [] }");
        var page = Render<ShopPage>();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "A-1"));
        page.Find("tbody button").Click();
        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Put && r.Path.EndsWith("/9/products/3"))));
        Assert.AreEqual("key", ShoppingCartClient.Visit?.Session);
        ShoppingCartClient.Visit = null;
    }

    [TestMethod]
    public void Shows_the_text_in_place_of_a_hidden_price_and_adds_nothing()
    {
        ShoppingCartClient.Visit = null;
        Api.Answer("/catalog", "[ { \"product\": 3, \"number\": \"A-1\", \"description\": \"Wire\", \"price\": null, \"priceText\": \"Call for price\" } ]");
        var page = Render<ShopPage>();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Call for price"));
        Assert.IsTrue(page.Find("tbody button").HasAttribute("disabled"));
    }
}
"""";

    private const string ReactPageText = """
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { cartProblem, rememberVisit, rememberedVisit, visitorApi } from '../§API/shoppingCartApi';
import type { Offered, Visit, VisitCart } from '../§API/shoppingCartApi';

const money = (value: number) => value.toFixed(2);

export function ShopPage() {
  const [search, setSearch] = useState('');
  const [offered, setOffered] = useState<Offered[] | null>(null);
  const [visit, setVisit] = useState<Visit | null>(rememberedVisit);
  const [cart, setCart] = useState<VisitCart | null>(null);
  const [wanted, setWanted] = useState<Record<number, string>>({});
  const [quantities, setQuantities] = useState<Record<number, string>>({});
«UNITS
  const [units, setUnits] = useState<Record<number, string>>({});
»UNITS
  const [message, setMessage] = useState('');

  const show =(next: VisitCart) => { setCart(next); setQuantities({}); };
  const forget = () => { rememberVisit(null); setVisit(null); setCart(null); };

  // a cart that is gone, or was taken over, is forgotten
  const failed = (error: unknown) => {
    if ((error as { status?: number }).status === 404) forget();
    setMessage(cartProblem(error));
  };

  useEffect(() => {
    let current = true;
    visitorApi.catalog(search).then((found) => { if (current) setOffered(found); }, (error) => { if (current) setMessage(cartProblem(error)); });
    return () => { current = false; };
  }, [search]);

  useEffect(() => {
    const stored = rememberedVisit();
    if (!stored) return;
    visitorApi.view(stored).then((found) => { if (found.status === 'open') show(found); else forget(); }, forget);
  }, []);

  const act = async (work: () => Promise<void>) => {
    setMessage('');
    try {
      await work();
    } catch (error) {
      failed(error);
    }
  };

  const add = (product: number) => act(async () => {
    let current = visit;
    if (!current) {
      const opened = await visitorApi.open();
      current = { id: opened.cart.id, session: opened.session };
      rememberVisit(current);
      setVisit(current);
    }
«NOUNITS
    show(await visitorApi.set(current, product, Number(wanted[product] ?? '1')));
»NOUNITS
«UNITS
    show(await visitorApi.set(current, product, Number(wanted[product] ?? '1'), units[product]?.trim() || undefined));
»UNITS
  });

  return (
    <section>
      <h1>§SHOPTITLE</h1>
      <p><Link to="/login">§SIGNIN</Link></p>
      <p><label>§SEARCH <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} /></label></p>
      {message && <p role="alert" className="error">{message}</p>}
      {offered && (offered.length === 0 ? <p>§NOPRODUCTS</p> : (
        <table>
          <thead>
            <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§PRICE</th><th>§QUANTITY</th><th /></tr>
          </thead>
          <tbody>
            {offered.map((p) => (
              <tr key={p.product}>
                <td>{p.number}</td>
                <td>{p.description}</td>
                <td>{p.price == null ? p.priceText ?? '' : money(p.price)}</td>
                <td><input type="number" min="0" aria-label={`§QUANTITY ${p.number}`} value={wanted[p.product] ?? '1'} onChange={(e) => setWanted({ ...wanted, [p.product]: e.target.value })} />
«UNITS
                  {' '}<input size={6} aria-label={`§UNITWORD ${p.number}`} value={units[p.product] ?? ''} onChange={(e) => setUnits({ ...units, [p.product]: e.target.value })} />
»UNITS
                </td>
                <td><button type="button" disabled={p.price == null} onClick={() => add(p.product)}>§ADD</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      ))}
      <h2>§TITLE</h2>
      {!cart || cart.lines.length === 0 ? <p>§EMPTY</p> : (
        <>
          <table>
            <thead>
              <tr><th>§NUMBER</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th /></tr>
            </thead>
            <tbody>
              {cart.lines.map((line) => (
                <tr key={line.product}>
                  <td>{line.number}</td>
                  <td>
«NOUNITS
                    <input type="number" min="0" aria-label={`Cart quantity ${line.number}`} value={quantities[line.product] ?? String(line.quantity)}
                      onChange={(e) => setQuantities({ ...quantities, [line.product]: e.target.value })} />
»NOUNITS
«UNITS
                    <input type="number" min="0" aria-label={`Cart quantity ${line.number}`} value={quantities[line.product] ?? String(line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity)}
                      onChange={(e) => setQuantities({ ...quantities, [line.product]: e.target.value })} />
                    {line.unit && <span title={String(line.quantity)}> {line.unit}</span>}
»UNITS
                  </td>
                  <td>{money(line.unitPrice)}</td>
                  <td>{money(line.lineTotal)}</td>
                  <td>
«NOUNITS
                    <button type="button" onClick={() => act(async () => show(await visitorApi.set(visit!, line.product, Number(quantities[line.product] ?? line.quantity))))}>§UPDATE</button>{' '}
»NOUNITS
«UNITS
                    <button type="button" onClick={() => act(async () => show(await visitorApi.set(visit!, line.product, Number(quantities[line.product] ?? (line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity)), line.unit ?? undefined)))}>§UPDATE</button>{' '}
»UNITS
                    <button type="button" onClick={() => act(async () => show(await visitorApi.remove(visit!, line.product)))}>§REMOVE</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <p><strong>§TOTAL: {money(cart.total)}{cart.currency ? ` ${cart.currency}` : ''}</strong></p>
        </>
      )}
    </section>
  );
}
""";

    private const string ReactTestText = """
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { visitorApi } from '../../§API/shoppingCartApi';
import type { VisitCart } from '../../§API/shoppingCartApi';
import { ShopPage } from '../ShopPage';

const cart: VisitCart = { id: 9, status: 'open', currency: 'USD', total: 4, lines: [{ product: 3, number: 'A-1', description: 'Wire', quantity: 2, unitPrice: 2, lineTotal: 4, available: null }] };

describe('ShopPage', () => {
  afterEach(() => { vi.restoreAllMocks(); localStorage.clear(); });

  it('opens a cart for the first product added and remembers it', async () => {
    vi.spyOn(visitorApi, 'catalog').mockResolvedValue([{ product: 3, number: 'A-1', description: 'Wire', price: 2 }]);
    const open = vi.spyOn(visitorApi, 'open').mockResolvedValue({ session: 'key', cart: { ...cart, lines: [], total: 0 } });
    const set = vi.spyOn(visitorApi, 'set').mockResolvedValue(cart);
    render(<MemoryRouter><ShopPage /></MemoryRouter>);
    fireEvent.change(await screen.findByLabelText('§QUANTITY A-1'), { target: { value: '2' } });
    fireEvent.click(screen.getByText('§ADD'));
«NOUNITS
    await waitFor(() => expect(set).toHaveBeenCalledWith({ id: 9, session: 'key' }, 3, 2));
»NOUNITS
«UNITS
    fireEvent.change(screen.getByLabelText('§UNITWORD A-1'), { target: { value: 'cs' } });
    fireEvent.click(screen.getByText('§ADD'));
    await waitFor(() => expect(set).toHaveBeenCalledWith({ id: 9, session: 'key' }, 3, 2, 'cs'));
»UNITS
    expect(open).toHaveBeenCalledTimes(1);
    expect(await screen.findByText('§TOTAL: 4.00 USD')).toBeInTheDocument();
    expect(localStorage.getItem('cartVisit')).toContain('key');
  });

  it('shows the text in place of a hidden price and adds nothing', async () => {
    vi.spyOn(visitorApi, 'catalog').mockResolvedValue([{ product: 3, number: 'A-1', description: 'Wire', price: null, priceText: 'Call for price' }]);
    render(<MemoryRouter><ShopPage /></MemoryRouter>);
    expect(await screen.findByText('Call for price')).toBeInTheDocument();
    expect(screen.getByText('§ADD')).toBeDisabled();
  });
});
""";

    private const string AngularText = """
import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Observable, map, of, switchMap, tap } from 'rxjs';
import { Offered, ShoppingCartService, Visit, VisitCart, cartProblem, rememberVisit, rememberedVisit } from '§SERVICES/shopping-cart.service';

/** The shop of a visitor who has not signed in: the products and a cart kept by its session key. */
@Component({
  selector: 'app-shop',
  changeDetection: ChangeDetectionStrategy.Default,
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  styles: ':host { display: block; padding: 0 24px 24px; }',
  template: `
    <section class="screen">
      <h1>§SHOPTITLE</h1>
      <p><a routerLink="/login">§SIGNIN</a></p>
      <p><label>§SEARCH <input type="search" [(ngModel)]="search" (ngModelChange)="load()" /></label></p>
      <p *ngIf="message" role="alert" class="error">{{ message }}</p>
      <p *ngIf="offered && offered.length === 0">§NOPRODUCTS</p>
      <table *ngIf="offered && offered.length > 0">
        <thead><tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§PRICE</th><th>§QUANTITY</th><th></th></tr></thead>
        <tbody>
          <tr *ngFor="let p of offered">
            <td>{{ p.number }}</td>
            <td>{{ p.description }}</td>
            <td>{{ p.price === null ? p.priceText ?? '' : (p.price | number: '1.2-2') }}</td>
            <td><input type="number" min="0" [attr.aria-label]="'§QUANTITY ' + p.number" [ngModel]="wanted[p.product] ?? 1" (ngModelChange)="wanted[p.product] = $event" />
«UNITS
              <input size="6" [attr.aria-label]="'§UNITWORD ' + p.number" [ngModel]="units[p.product] ?? ''" (ngModelChange)="units[p.product] = $event" />
»UNITS
            </td>
            <td><button type="button" class="btn-action" [disabled]="p.price === null" (click)="add(p.product)">§ADD</button></td>
          </tr>
        </tbody>
      </table>
      <h2>§TITLE</h2>
      <p *ngIf="!cart || cart.lines.length === 0">§EMPTY</p>
      <ng-container *ngIf="cart && cart.lines.length > 0">
        <table>
          <thead><tr><th>§NUMBER</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th></th></tr></thead>
          <tbody>
            <tr *ngFor="let line of cart.lines">
              <td>{{ line.number }}</td>
«NOUNITS
              <td><input type="number" min="0" [attr.aria-label]="'Cart quantity ' + line.number" [ngModel]="quantities[line.product] ?? line.quantity" (ngModelChange)="quantities[line.product] = $event" /></td>
»NOUNITS
«UNITS
              <td><input type="number" min="0" [attr.aria-label]="'Cart quantity ' + line.number" [ngModel]="quantities[line.product] ?? (line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity)" (ngModelChange)="quantities[line.product] = $event" /><span *ngIf="line.unit" [title]="line.quantity"> {{ line.unit }}</span></td>
»UNITS
              <td>{{ line.unitPrice | number: '1.2-2' }}</td>
              <td>{{ line.lineTotal | number: '1.2-2' }}</td>
              <td>
«NOUNITS
                <button type="button" class="btn-action" (click)="set(line.product, quantities[line.product] ?? line.quantity)">§UPDATE</button>
»NOUNITS
«UNITS
                <button type="button" class="btn-action" (click)="set(line.product, quantities[line.product] ?? (line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity), line.unit)">§UPDATE</button>
»UNITS
                <button type="button" class="btn-action" (click)="remove(line.product)">§REMOVE</button>
              </td>
            </tr>
          </tbody>
        </table>
        <p><strong>§TOTAL: {{ cart.total | number: '1.2-2' }} {{ cart.currency }}</strong></p>
      </ng-container>
    </section>`
})
export class ShopComponent implements OnInit {
  search = '';
  offered: Offered[] | null = null;
  cart: VisitCart | null = null;
  wanted: Record<number, number> = {};
  quantities: Record<number, number> = {};
«UNITS
  units: Record<number, string> = {};
»UNITS
  message = '';
  private visit: Visit | null = rememberedVisit();

  constructor(private service: ShoppingCartService) { }

  ngOnInit(): void {
    this.load();
    if (this.visit) {
      this.service.visitView(this.visit).subscribe({ next: (cart) => (cart.status === 'open' ? this.show(cart) : this.forget()), error: () => this.forget() });
    }
  }

  load(): void {
    this.service.catalog(this.search).subscribe({ next: (found) => (this.offered = found), error: (error) => (this.message = cartProblem(error)) });
  }

  add(product: number): void {
«NOUNITS
    this.act(this.opened().pipe(switchMap((visit) => this.service.visitSet(visit, product, this.wanted[product] ?? 1))));
  }

  set(product: number, quantity: number): void {
    this.act(this.service.visitSet(this.visit!, product, quantity));
  }
»NOUNITS
«UNITS
    this.act(this.opened().pipe(switchMap((visit) => this.service.visitSet(visit, product, this.wanted[product] ?? 1, this.units[product]?.trim() || null))));
  }

  set(product: number, quantity: number, unit?: string | null): void {
    this.act(this.service.visitSet(this.visit!, product, quantity, unit));
  }
»UNITS

  remove(product: number): void {
    this.act(this.service.visitRemove(this.visit!, product));
  }

  private opened(): Observable<Visit> {
    if (this.visit) return of(this.visit);
    return this.service.visitOpen().pipe(
      map((opened) => ({ id: opened.cart.id, session: opened.session })),
      tap((visit) => { this.visit = visit; rememberVisit(visit); }));
  }

  private show(cart: VisitCart): void {
    this.cart = cart;
    this.quantities = {};
  }

  // a cart that is gone, or was taken over, is forgotten
  private forget(): void {
    rememberVisit(null);
    this.visit = null;
    this.cart = null;
  }

  private act(work: Observable<VisitCart>): void {
    this.message = '';
    work.subscribe({
      next: (cart) => this.show(cart),
      error: (error) => {
        if (error.status === 404) this.forget();
        this.message = cartProblem(error);
      }
    });
  }
}
""";

    private const string AngularSpecText = """
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ShopComponent } from './shop.component';

describe('ShopComponent', () => {
  afterEach(() => localStorage.clear());

  it('opens a cart for the first product added and remembers it', () => {
    TestBed.configureTestingModule({ imports: [ShopComponent], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    const component = TestBed.createComponent(ShopComponent).componentInstance;
    const http = TestBed.inject(HttpTestingController);
    component.ngOnInit();
    http.expectOne((r) => r.url === '§URL/catalog').flush([{ product: 3, number: 'A-1', description: 'Wire', price: 2 }]);
    component.add(3);
    http.expectOne('§URL/open-anonymous').flush({ session: 'key', cart: { id: 9, status: 'open', currency: 'USD', total: 0, lines: [] } });
    const set = http.expectOne('§URL/9/products/3');
    expect(set.request.headers.get('X-Cart-Session')).toBe('key');
    set.flush({ id: 9, status: 'open', currency: 'USD', total: 2, lines: [] });
    expect(component.cart?.total).toBe(2);
    expect(localStorage.getItem('cartVisit')).toContain('key');
  });
});
""";

    private const string BlazorText = """"
@page "/shop"
@using §NS.Services
@inject ShoppingCartClient Client
@inject Microsoft.JSInterop.IJSRuntime Js

<PageTitle>§SHOPTITLE</PageTitle>

<h1>§SHOPTITLE</h1>
<p><a href="login">§SIGNIN</a></p>
<p><label>§SEARCH <input type="search" @bind="search" @bind:event="oninput" @bind:after="LoadAsync" /></label></p>
@if (message.Length > 0)
{
    <p class="error" role="alert">@message</p>
}
@if (offered is { Count: 0 })
{
    <p>§NOPRODUCTS</p>
}
else if (offered is not null)
{
    <table>
        <thead><tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§PRICE</th><th>§QUANTITY</th><th></th></tr></thead>
        <tbody>
            @foreach (var p in offered)
            {
                <tr @key="p.Product">
                    <td>@p.Number</td>
                    <td>@p.Description</td>
                    <td>@(p.Price?.ToString("0.00") ?? p.PriceText)</td>
                    <td><input type="number" min="0" aria-label="@($"§QUANTITY {p.Number}")" value="@wanted.GetValueOrDefault(p.Product, 1)" @onchange="e => wanted[p.Product] = Number(e.Value)" />
«UNITS
                        <input size="6" aria-label="@($"§UNITWORD {p.Number}")" value="@units.GetValueOrDefault(p.Product, string.Empty)" @onchange="e => units[p.Product] = e.Value?.ToString() ?? string.Empty" />
»UNITS
                    </td>
                    <td><button type="button" disabled="@(p.Price is null)" @onclick="() => AddAsync(p.Product)">§ADD</button></td>
                </tr>
            }
        </tbody>
    </table>
}
<h2>§TITLE</h2>
@if (cart is not { Lines.Count: > 0 })
{
    <p>§EMPTY</p>
}
else
{
    <table>
        <thead><tr><th>§NUMBER</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th></th></tr></thead>
        <tbody>
            @foreach (var line in cart.Lines)
            {
                <tr @key="line.Product">
                    <td>@line.Number</td>
«NOUNITS
                    <td><input type="number" min="0" aria-label="@($"Cart quantity {line.Number}")" value="@line.Quantity" @onchange="e => changed[line.Product] = Number(e.Value)" /></td>
»NOUNITS
«UNITS
                    <td><input type="number" min="0" aria-label="@($"Cart quantity {line.Number}")" value="@(line.Unit is null ? line.Quantity : line.UnitQuantity ?? line.Quantity)" @onchange="e => changed[line.Product] = Number(e.Value)" />@if (line.Unit is not null){<span title="@line.Quantity"> @line.Unit</span>}</td>
»UNITS
                    <td>@line.UnitPrice.ToString("0.00")</td>
                    <td>@line.LineTotal.ToString("0.00")</td>
                    <td>
«NOUNITS
                        <button type="button" @onclick="() => SetAsync(line.Product, changed.GetValueOrDefault(line.Product, line.Quantity))">§UPDATE</button>
»NOUNITS
«UNITS
                        <button type="button" @onclick="() => SetAsync(line.Product, changed.GetValueOrDefault(line.Product, line.Unit is null ? line.Quantity : line.UnitQuantity ?? line.Quantity), line.Unit)">§UPDATE</button>
»UNITS
                        <button type="button" @onclick="() => RemoveAsync(line.Product)">§REMOVE</button>
                    </td>
                </tr>
            }
        </tbody>
    </table>
    <p><strong>§TOTAL: @cart.Total.ToString("0.00") @cart.Currency</strong></p>
}

@code {
    private string search = "", message = "";
    private List<ShoppingOffered>? offered;
    private ShoppingVisitCart? cart;
    private readonly Dictionary<int, decimal> wanted = new(), changed = new();
«UNITS
    private readonly Dictionary<int, string> units = new();
»UNITS

    private static decimal Number(object? value) => decimal.TryParse(value?.ToString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 0;

    protected override async Task OnInitializedAsync()
    {
        await ShoppingVisitStore.ReadAsync(Js);
        await LoadAsync();
        if (ShoppingCartClient.Visit is not null)
            await ActAsync(async () =>
            {
                var found = await Client.VisitViewAsync();
                if (found.Status == "open")
                    cart = found;
                else
                    await ForgetAsync();
            });
    }

    private Task LoadAsync() => ActAsync(async () => offered = await Client.CatalogAsync(search));

    private Task AddAsync(int product) => ActAsync(async () =>
    {
        if (ShoppingCartClient.Visit is null)
        {
            await Client.VisitOpenAsync();
            await ShoppingVisitStore.WriteAsync(Js);
        }
«NOUNITS
        Show(await Client.VisitSetAsync(product, wanted.GetValueOrDefault(product, 1)));
    });

    private Task SetAsync(int product, decimal quantity) => ActAsync(async () => Show(await Client.VisitSetAsync(product, quantity)));
»NOUNITS
«UNITS
        Show(await Client.VisitSetAsync(product, wanted.GetValueOrDefault(product, 1), units.GetValueOrDefault(product, "").Trim() is { Length: > 0 } unit ? unit : null));
    });

    private Task SetAsync(int product, decimal quantity, string? unit = null) => ActAsync(async () => Show(await Client.VisitSetAsync(product, quantity, unit)));
»UNITS

    private Task RemoveAsync(int product) => ActAsync(async () => Show(await Client.VisitRemoveAsync(product)));

    private void Show(ShoppingVisitCart next)
    {
        cart = next;
        changed.Clear();
    }

    private async Task ForgetAsync()
    {
        ShoppingCartClient.Visit = null;
        cart = null;
        await ShoppingVisitStore.WriteAsync(Js);
    }

    private async Task ActAsync(Func<Task> work)
    {
        message = "";
        try
        {
            await work();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            // a cart that is gone, or was taken over, is forgotten
            if (ex is ApiException { Status: 404 })
                await ForgetAsync();
            message = ex.Message;
        }
    }
}
"""";
}
