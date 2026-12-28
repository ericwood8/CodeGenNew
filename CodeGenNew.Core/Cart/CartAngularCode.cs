using System.Text.RegularExpressions;

namespace CodeGenNew.Core.Cart;

/// <summary> The Angular files of the cart (TS_Cart): the service, the shopping cart screen, the "add to cart" bar, the product screen that hosts the bar and the screen's spec. </summary>
public static class CartAngularCode
{
    internal static string Fill(string text, CartScreenPlan plan, params (string Token, string Value)[] more)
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
            ("NOEXCEL", !plan.HasExcel), ("NOACTIONS", !plan.HasActions), ("NOUNITS", !plan.HasUnits), ("UNITS", plan.HasUnits), ("NOVISITORS", !plan.HasVisitors), ("ORDERS", plan.HasOrders), ("NEEDS", plan.HasNeeds), ("LISTS", plan.HasLists), ("PERSON", plan.HasPerson), ("STAFF", !plan.HasPerson),
            ("VISITORS", plan.HasVisitors), ("NOCUSTOM", !plan.HasCustom), ("CUSTOM", plan.HasCustom), ("NONOTE", !plan.HasNote), ("NOTE", plan.HasNote), ("PICKS", plan.HasPicks), ("STRIPS", plan.HasPageStrips), ("NOAVAIL", !plan.HasAvailability), ("AVAIL", plan.HasAvailability), ("ACTIONS", plan.HasActions), ("SAVE", plan.HasSave), ("EXCEL", plan.HasExcel),
        })
            text = Block(text, name, keep);
        return TemplateText.FillAll(text, [
            ("§ROUTE", plan.Route.TrimStart('/')), ("§BUYERS", plan.BuyerRoute.TrimStart('/')), ("§TITLE", CartScreens.Title), ("§CUSTOMERWORD", plan.BuyerWord), ("§FIND", CartScreens.FindCustomer), ("§CHOOSE", CartScreens.Choose),
            ("§NUMBER", CartScreens.Number), ("§UNITWORD", CartScreens.Unit), ("§QUANTITY", CartScreens.Quantity), ("§ADDALL", CartScreens.AddAll), ("§ADDED", CartScreens.Added), ("§ADD", CartScreens.Add), ("§UPDATE", CartScreens.Update), ("§REMOVE", CartScreens.Remove),
            ("§PASTEHINT", CartScreens.PasteHint), ("§PASTEBUTTON", CartScreens.PasteButton), ("§PASTE", CartScreens.Paste), ("§NOTADDED", CartScreens.NotAdded), ("§ORDER", CartScreens.Order), ("§REORDER", CartScreens.Reorder),
            ("§LIST", CartScreens.SavedList), ("§CHECKOUT", CartScreens.Checkout), ("§TOTAL", CartScreens.Total), ("§EMPTY", CartScreens.Empty), ("§AVAILABLE", CartScreens.Available), ("§PRICE", CartScreens.UnitPrice),
            ("§LINETOTAL", CartScreens.LineTotal), ("§DESCRIPTION", CartScreens.Description), ("§NOMATCH", CartWords.NoMatch),
            ("§CLAIMHINT", CartScreens.ClaimHint), ("§CLAIMBUTTON", CartScreens.ClaimButton), ("§SESSION", CartWords.SessionHeader), ("§NOTEWORD", CartScreens.NoteWord), ("§NOTESAVE", CartScreens.NoteSave),
            ("§REMOVEALL", CartScreens.RemoveAll), ("§SAVELATER", CartScreens.SaveLater), ("§SORTBY", CartScreens.SortBy), ("§SORTADDED", CartScreens.SortAdded), ("§SORTPRODUCT", CartScreens.SortProduct),
            ("§COUNTLINES", CartScreens.CountLines), ("§COUNTQUANTITY", CartScreens.CountQuantity), ("§VIEWCART", CartScreens.QuickViewCart), ("§CARTPATH", CartScreens.Path), ("§COUNTKEY", CartScreens.CountKey), ("§HEADERCART", CartScreens.HeaderCart), .. more]);
    }

    public static string Service(CartScreenPlan plan)
    {
        string text = Fill(ServiceText.Replace("§CHOICETYPES", plan.HasChoiceTypes ? "export interface CartChoice { product: number; number: string; description: string; manufacturer: string | null }\n\n" : "").Replace("§CHOICEFIELD", plan.HasChoiceTypes ? "; choices?: CartChoice[]" : ""), plan);
        if (!plan.HasActions)
            return text;
        text = Regex.Replace(text, @"(Observable<(Cart|CartResult)> \{ return )(this\.http\.[a-z]+<\2>\(.*\))(; \})", "$1this.seen($3)$4");
        return text.Replace("return this.http.post<CartResult>(`${this.url}/${cart}/quick-order/upload`, form);", "return this.seen(this.http.post<CartResult>(`${this.url}/${cart}/quick-order/upload`, form));")
            .Replace("import { Observable } from 'rxjs';", "import { Observable, tap } from 'rxjs';").Replace("import { Observable, switchMap } from 'rxjs';", "import { Observable, switchMap, tap } from 'rxjs';");
    }

    /// <summary> The link to the cart in the top bar, with the count the last read cart left in the browser (<c>CartLineActions</c>). </summary>
    public static string Badge(CartScreenPlan plan, string servicesPath) => Fill(BadgeText, plan, ("§SERVICES", servicesPath));

    public static string BadgeSpec(CartScreenPlan plan, string servicesPath) => Fill(BadgeSpecText, plan, ("§SERVICES", servicesPath));

    public const string BadgeStem = "cart-badge";
    public const string BadgeClass = "CartBadgeComponent";

    private const string BadgeText = """
import { ChangeDetectionStrategy, Component, HostListener } from '@angular/core';
import { RouterLink } from '@angular/router';
import { rememberedCartCount } from '§SERVICES/shopping-cart.service';

@Component({
  selector: 'app-cart-badge',
  changeDetection: ChangeDetectionStrategy.Default,   // the count changes in an event handler
  standalone: true,
  imports: [RouterLink],
  template: `<a routerLink="/§CARTPATH" class="cart-badge" aria-label="cart in header">§HEADERCART{{ text }}</a>`,
})
export class CartBadgeComponent {
  text = this.read();

  @HostListener('window:§COUNTKEY')
  @HostListener('window:storage')
  refresh(): void { this.text = this.read(); }

  private read(): string {
    const count = rememberedCartCount();
    return count ? ` (${count.lines})` : '';
  }
}
""";

    private const string BadgeSpecText = """
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CartBadgeComponent } from './cart-badge.component';
import { rememberCartCount } from '§SERVICES/shopping-cart.service';

describe('CartBadgeComponent', () => {
  afterEach(() => localStorage.clear());

  it('links to the cart and shows the lines of the last cart read', () => {
    TestBed.configureTestingModule({ imports: [CartBadgeComponent], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(CartBadgeComponent);
    fixture.detectChanges();
    const link = (fixture.nativeElement as HTMLElement).querySelector('a')!;
    expect(link.getAttribute('href')).toBe('/§CARTPATH');
    expect(link.textContent).toBe('§HEADERCART');
    rememberCartCount({ lines: 3, quantity: 8 });
    fixture.detectChanges();
    expect(link.textContent).toBe('§HEADERCART (3)');
    rememberCartCount(null);
    fixture.detectChanges();
    expect(link.textContent).toBe('§HEADERCART');
  });
});
""";

    public static string Component(CartScreenPlan plan, string servicesPath) => Fill(ComponentText.Replace("§CARTLINEIMPORT", plan.HasCustom || plan.HasActions ? "import { CartLine } from '§SERVICES/shopping-cart.service';\n" : "").Replace("§SHOWNLINES", plan.HasActions ? "this.shownLines" : "this.cart!.lines").Replace("§PICKSIMPORT", (plan.HasPicks ? Catalog.CatalogHomeExtrasAngular.Import(Catalog.CatalogHomeExtrasAngular.PicksClass, Catalog.CatalogHomeExtrasAngular.PicksStem) + "\n" : "") + (plan.HasPageStrips ? Catalog.CatalogHomeExtrasAngular.Import(Catalog.CatalogHomeExtrasAngular.StripsClass, Catalog.CatalogHomeExtrasAngular.StripsStem) + "\n" : "")).Replace("§PICKSCOMPONENT", (plan.HasPicks ? ", " + Catalog.CatalogHomeExtrasAngular.PicksClass : "") + (plan.HasPageStrips ? ", " + Catalog.CatalogHomeExtrasAngular.StripsClass : "")), plan, ("§SERVICES", servicesPath));

    public static string Html(CartScreenPlan plan) => Fill(HtmlText.Replace("§SHOWN", plan.HasActions ? "shownLines" : "cart.lines"), plan) + (plan.HasPicks ? $"<app-{Catalog.CatalogHomeExtrasAngular.PicksStem}></app-{Catalog.CatalogHomeExtrasAngular.PicksStem}>\n" : "") + (plan.HasPageStrips ? $"<app-{Catalog.CatalogHomeExtrasAngular.StripsStem}></app-{Catalog.CatalogHomeExtrasAngular.StripsStem}>\n" : "");

    public static string Bar(CartScreenPlan plan, string servicesPath) => Fill(BarText, plan, ("§SERVICES", servicesPath));

    /// <summary> The buttons of the product rows and of the saved list rows. </summary>
    public static string RowButtons(CartScreenPlan plan, string servicesPath) =>
        Fill(plan.HasLists ? RowButtonText + ListButtonText : RowButtonText, plan, ("§SERVICES", servicesPath), ("§NOTALL", CartScreens.NotAll), ("§NOCUSTOMER", CartScreens.NoCustomer));

    private const string RowButtonText = """
import { ChangeDetectionStrategy, Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
«ACTIONS
import { RouterLink } from '@angular/router';
»ACTIONS
import { switchMap } from 'rxjs';
import { ShoppingCartService, cartProblem, rememberCustomer, rememberedCustomer, rememberedQuantity } from '§SERVICES/shopping-cart.service';
«UNITS
import { rememberedUnit } from '§SERVICES/shopping-cart.service';
»UNITS

/** On a product row: puts the product, in the quantity the bar was last given, in the chosen customer's open cart. */
@Component({
  selector: 'app-add-to-cart-button',
  changeDetection: ChangeDetectionStrategy.Default,
  standalone: true,
«NOACTIONS
  imports: [CommonModule],
»NOACTIONS
«ACTIONS
  imports: [CommonModule, RouterLink],
»ACTIONS
«NOACTIONS
  template: '<button type="button" class="btn-action" (click)="add()">§ADD</button> <span *ngIf="message" role="status">{{ message }}</span>'
»NOACTIONS
«ACTIONS
  template: '<button type="button" class="btn-action" (click)="add()">§ADD</button> <span *ngIf="message" role="status">{{ message }}</span> <a *ngIf="message === ' + "'§ADDED'" + '" routerLink="/§CARTPATH">§VIEWCART</a>'
»ACTIONS
})
export class AddToCartButtonComponent {
  @Input() product!: number;
  message = '';

  constructor(private service: ShoppingCartService) { }

  add(): void {
    const customer = rememberedCustomer();
    if (!customer) { this.message = '§NOCUSTOMER'; return; }
«NOUNITS
    this.service.open(customer).pipe(switchMap((cart) => this.service.set(cart.id, this.product, rememberedQuantity()))).subscribe({
»NOUNITS
«UNITS
    this.service.open(customer).pipe(switchMap((cart) => this.service.set(cart.id, this.product, rememberedQuantity(), rememberedUnit()))).subscribe({
»UNITS
      next: () => (this.message = '§ADDED'),
      error: (error) => (this.message = cartProblem(error))
    });
  }
}
""";

    private const string ListButtonText = """

/** On a saved list row: puts every product of the list in the open cart of the list's customer. */
@Component({
  selector: 'app-add-list-to-cart-button',
  changeDetection: ChangeDetectionStrategy.Default,
  standalone: true,
  imports: [CommonModule],
  template: '<button type="button" class="btn-action" (click)="add()">§ADDALL</button> <span *ngIf="message" role="status">{{ message }}</span>'
})
export class AddListToCartButtonComponent {
  @Input() list!: number;
  @Input() customer!: number;
  message = '';

  constructor(private service: ShoppingCartService) { }

  add(): void {
    this.service.open(this.customer).pipe(switchMap((cart) => this.service.addList(cart.id, this.list))).subscribe({
      next: (result) => {
        rememberCustomer(this.customer);
        this.message = result.unmatched.length === 0 ? '§ADDED' : `${result.unmatched.length} §NOTALL: ${result.unmatched[0].reason}`;
      },
      error: (error) => (this.message = cartProblem(error))
    });
  }
}
""";

    public static string ProductScreen(CartScreenPlan plan, string screenClass, string screenStem) => Fill(ProductScreenText, plan, ("§CLASS", screenClass), ("§STEM", screenStem));

    public static string Spec(CartScreenPlan plan) => Fill(SpecText, plan);

    private const string ServiceText = """
import { Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
«STAFF
import { Observable } from 'rxjs';
»STAFF
«PERSON
import { Observable, switchMap } from 'rxjs';
»PERSON

// The cart routes. Every route that fills the cart sets a product's quantity, so a request sent twice changes nothing.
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

/** The sentence of a refusal: the API's problem detail. */
export function cartProblem(error: unknown): string {
  const body = error instanceof HttpErrorResponse ? (error.error as { detail?: string; title?: string } | null) : null;
  return body?.detail ?? body?.title ?? 'The request failed.';
}

// the customer last worked with, shared by the cart screen and the bar of the product list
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

export function rememberUnit(unit: string): void {
  try { localStorage.setItem('cartUnit', unit.trim()); } catch { /* storage unavailable: the base unit is added */ }
}
»UNITS

export function rememberedCustomer(): number | null {
  try { return Number(localStorage.getItem('cartCustomer')) || null; } catch { return null; }
}

export function rememberCustomer(customer: number | null): void {
  try { localStorage.setItem('cartCustomer', String(customer ?? '')); } catch { /* storage unavailable: the choice is not remembered */ }
}
«ACTIONS

// ---- the count the header shows: every cart read sets it, in the browser's storage so a new page load still has it ----
export interface CartCount { lines: number; quantity: number }

export function rememberedCartCount(): CartCount | null {
  try { return JSON.parse(localStorage.getItem('§COUNTKEY') ?? 'null') as CartCount | null; } catch { return null; }
}

export function rememberCartCount(count: CartCount | null): void {
  try {
    if (count) localStorage.setItem('§COUNTKEY', JSON.stringify(count));
    else localStorage.removeItem('§COUNTKEY');
  } catch { /* storage unavailable: the header shows no count */ }
  window.dispatchEvent(new Event('§COUNTKEY'));
}
»ACTIONS

«VISITORS
// ---- the cart of a visitor who has not signed in, kept by its session key ----
export interface Offered { product: number; number: string; description: string; price: number | null; priceText?: string | null }

export interface Visit { id: number; session: string }

// a visitor's cart has no line without a product (a custom line comes from a pasted quick order), so the key is always a number
export type VisitCart = Omit<Cart, 'customer' | 'lines'> & { lines: (Omit<CartLine, 'product'> & { product: number })[] };

export function rememberedVisit(): Visit | null {
  try { return JSON.parse(localStorage.getItem('cartVisit') ?? 'null') as Visit | null; } catch { return null; }
}

export function rememberVisit(visit: Visit | null): void {
  try {
    if (visit) localStorage.setItem('cartVisit', JSON.stringify(visit));
    else localStorage.removeItem('cartVisit');
  } catch { /* storage unavailable: the visit lasts as long as the page */ }
}

»VISITORS
@Injectable({ providedIn: 'root' })
export class ShoppingCartService {
  private readonly url = '§ROUTE';

  constructor(private http: HttpClient) { }

«STAFF
  customers(search: string): Observable<{ id: number; name: string }[]> {
    return this.http.get<{ id: number; name: string }[]>('§BUYERS/lookup', { params: search ? { search, take: 100 } : { take: 100 } });
  }
»STAFF
«PERSON
  // a person who is a customer is offered that customer only, already chosen
  customers(search: string): Observable<{ id: number; name: string }[]> {
    return this.http.get<{ customer: number | null }>(`${this.url}/mine`).pipe(switchMap((own) => {
      if (own.customer) rememberCustomer(own.customer);
      const params: Record<string, string | number> = own.customer ? { ids: own.customer } : search ? { search, take: 100 } : { take: 100 };
      return this.http.get<{ id: number; name: string }[]>('§BUYERS/lookup', { params });
    }));
  }
»PERSON

  open(customer: number): Observable<Cart> { return this.http.post<Cart>(`${this.url}/open?customer=${customer}`, null); }

  view(cart: number): Observable<Cart> { return this.http.get<Cart>(`${this.url}/${cart}/view`); }

«NOUNITS
  set(cart: number, product: number, quantity: number): Observable<Cart> { return this.http.put<Cart>(`${this.url}/${cart}/products/${product}`, { quantity }); }
»NOUNITS
«UNITS
  // a unit the product has (its code) says the quantity is in that unit
  set(cart: number, product: number, quantity: number, unit?: string | null): Observable<Cart> { return this.http.put<Cart>(`${this.url}/${cart}/products/${product}`, unit ? { quantity, unit } : { quantity }); }
»UNITS

  remove(cart: number, product: number): Observable<Cart> { return this.http.delete<Cart>(`${this.url}/${cart}/products/${product}`); }
«ACTIONS

  // Remove All empties an open cart; the count is how many lines and how much quantity it holds
  removeAll(cart: number): Observable<Cart> { return this.http.delete<Cart>(`${this.url}/${cart}/products`); }

  count(cart: number): Observable<{ lines: number; quantity: number }> { return this.http.get<{ lines: number; quantity: number }>(`${this.url}/${cart}/count`); }

  // every cart read tells the header its count
  private seen<T extends Cart | CartResult>(answer: Observable<T>): Observable<T> {
    return answer.pipe(tap((result) => {
      const cart: Cart = 'cart' in result ? (result as CartResult).cart : (result as Cart);
      rememberCartCount({ lines: cart.lines.length, quantity: cart.lines.reduce((sum, line) => sum + line.quantity, 0) });
    }));
  }
»ACTIONS
«SAVE

  // moves a line into the buyer's saved list
  saveForLater(cart: number, product: number): Observable<Cart> { return this.http.post<Cart>(`${this.url}/${cart}/products/${product}/save-for-later`, {}); }
»SAVE
«EXCEL

  // the workbook to fill in, and the filled one, read like the paste box
  downloadTemplate(): Observable<Blob> { return this.http.get(`${this.url}/quick-order/template`, { responseType: 'blob' }); }

  uploadOrder(cart: number, file: File): Observable<CartResult> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<CartResult>(`${this.url}/${cart}/quick-order/upload`, form);
  }
»EXCEL
«NOTE

  // the buyer's note on a line; an empty note clears it
  setNote(cart: number, product: number, note: string): Observable<Cart> { return this.http.put<Cart>(`${this.url}/${cart}/products/${product}/note`, { note }); }
»NOTE

  quickOrder(cart: number, text: string): Observable<CartResult> { return this.http.post<CartResult>(`${this.url}/${cart}/quick-order`, { text }); }
«CUSTOM

  // a line the buyer named, with no product: its details and quantity, or removal
  setCustom(cart: number, line: number, body: { name?: string; manufacturer?: string; note?: string; image?: string; quantity?: number }): Observable<Cart> { return this.http.put<Cart>(`${this.url}/${cart}/custom/${line}`, body); }

  removeCustom(cart: number, line: number): Observable<Cart> { return this.http.delete<Cart>(`${this.url}/${cart}/custom/${line}`); }
»CUSTOM

  choices(customer: number): Observable<CartChoices> { return this.http.get<CartChoices>(`${this.url}/choices?customer=${customer}`); }
«ORDERS

  reorder(cart: number, order: number): Observable<CartResult> { return this.http.post<CartResult>(`${this.url}/${cart}/reorder?order=${order}`, null); }

  checkout(cart: number): Observable<{ order: number; number?: string | null }> { return this.http.post<{ order: number; number?: string | null }>(`${this.url}/${cart}/checkout`, null); }
»ORDERS
«NEEDS

  needs(cart: number): Observable<CartNeed[]> { return this.http.get<CartNeed[]>(`${this.url}/${cart}/needs`); }

  setNeed(cart: number, field: string, value: number | null): Observable<CartNeed[]> { return this.http.put<CartNeed[]>(`${this.url}/${cart}/needs`, { field, value }); }
»NEEDS
«LISTS

  addList(cart: number, list: number): Observable<CartResult> { return this.http.post<CartResult>(`${this.url}/${cart}/add-list?list=${list}`, null); }
»LISTS
«VISITORS

  private keyed(visit: Visit) { return { headers: { '§SESSION': visit.session } }; }

  catalog(search: string): Observable<Offered[]> {
    const params: Record<string, string> = search ? { search } : {};
    return this.http.get<Offered[]>(`${this.url}/catalog`, { params });
  }

  visitOpen(): Observable<{ session: string; cart: VisitCart }> { return this.http.post<{ session: string; cart: VisitCart }>(`${this.url}/open-anonymous`, null); }

  visitView(visit: Visit): Observable<VisitCart> { return this.http.get<VisitCart>(`${this.url}/${visit.id}/view`, this.keyed(visit)); }

«NOUNITS
  visitSet(visit: Visit, product: number, quantity: number): Observable<VisitCart> { return this.http.put<VisitCart>(`${this.url}/${visit.id}/products/${product}`, { quantity }, this.keyed(visit)); }
»NOUNITS
«UNITS
  visitSet(visit: Visit, product: number, quantity: number, unit?: string | null): Observable<VisitCart> { return this.http.put<VisitCart>(`${this.url}/${visit.id}/products/${product}`, unit ? { quantity, unit } : { quantity }, this.keyed(visit)); }
»UNITS

  visitRemove(visit: Visit, product: number): Observable<VisitCart> { return this.http.delete<VisitCart>(`${this.url}/${visit.id}/products/${product}`, this.keyed(visit)); }

  claim(visit: Visit, customer: number): Observable<CartResult> { return this.http.post<CartResult>(`${this.url}/${visit.id}/claim?customer=${customer}`, null, this.keyed(visit)); }
»VISITORS
}
""";

    private const string ComponentText = """
import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
§PICKSIMPORT§CARTLINEIMPORT«NOVISITORS
import { Cart, CartChoices, CartNeed, CartResult, CartUnmatched, ShoppingCartService, cartProblem, rememberCustomer, rememberedCustomer } from '§SERVICES/shopping-cart.service';
»NOVISITORS
«VISITORS
import { Cart, CartChoices, CartNeed, CartResult, CartUnmatched, ShoppingCartService, cartProblem, rememberCustomer, rememberVisit, rememberedCustomer, rememberedVisit } from '§SERVICES/shopping-cart.service';
»VISITORS

@Component({
  selector: 'app-shopping-cart',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule§PICKSCOMPONENT],
  templateUrl: './shopping-cart.component.html',
  styles: ':host { display: block; padding: 0 24px 24px; }'
})
export class ShoppingCartComponent implements OnInit {
  search = '';
  customers: { id: number; name: string }[] = [];
  customer: number | null = rememberedCustomer();
  cart: Cart | null = null;
  choices: CartChoices = { orders: [], lists: [] };
«NEEDS
  needs: CartNeed[] = [];
  private needsFor: number | null = null;
»NEEDS
  quantities: Record<number, number> = {};
«NOTE
  notes: Record<number, string> = {};
»NOTE
«ACTIONS
  sort: 'added' | 'product' = 'added';
  count: { lines: number; quantity: number } | null = null;
»ACTIONS
  number = '';
  quantity = 1;
«UNITS
  unit = '';
»UNITS
  text = '';
  unmatched: CartUnmatched[] = [];
  message = '';
«VISITORS
  visit = rememberedVisit();
»VISITORS
«ORDERS
  order: number | null = null;
»ORDERS
«LISTS
  list: number | null = null;
»LISTS

  constructor(private service: ShoppingCartService) { }

  ngOnInit(): void {
    this.findCustomers();
    this.load();
  }

  findCustomers(): void {
«STAFF
    this.service.customers(this.search).subscribe({ next: (found) => (this.customers = found), error: (error) => (this.message = cartProblem(error)) });
»STAFF
«PERSON
    this.service.customers(this.search).subscribe({
      next: (found) => {
        this.customers = found;
        if (rememberedCustomer() !== this.customer) this.choose(rememberedCustomer());
      },
      error: (error) => (this.message = cartProblem(error))
    });
»PERSON
  }

  choose(customer: number | null): void {
    this.customer = customer;
    rememberCustomer(customer);
    this.load();
  }

  private load(): void {
    this.cart = null;
    this.unmatched = [];
    this.message = '';
    this.choices = { orders: [], lists: [] };
«NEEDS
    this.needs = [];
    this.needsFor = null;
»NEEDS
    const customer = this.customer;
    if (!customer) return;
    this.service.open(customer).subscribe({ next: (cart) => { if (customer === this.customer) this.show(cart); }, error: (error) => (this.message = cartProblem(error)) });
    this.service.choices(customer).subscribe({ next: (found) => { if (customer === this.customer) this.choices = found; }, error: (error) => (this.message = cartProblem(error)) });
  }

  private show(cart: Cart): void {
    this.cart = cart;
«NEEDS
    // the choices the order needs (the ship method) are read once for each cart
    if (this.needsFor !== cart.id) {
      this.needsFor = cart.id;
      this.service.needs(cart.id).subscribe({ next: (found) => { if (this.cart?.id === cart.id) this.needs = found; }, error: () => undefined });
    }
»NEEDS
«ACTIONS
    this.service.count(cart.id).subscribe({ next: (found) => (this.count = found), error: () => (this.count = null) });
»ACTIONS
«NOUNITS
«NOCUSTOM
    this.quantities = Object.fromEntries(cart.lines.map((line) => [line.product, line.quantity]));
»NOCUSTOM
«CUSTOM
    this.quantities = Object.fromEntries(cart.lines.map((line) => [line.product ?? -(line.custom?.line ?? 0), line.quantity]));
»CUSTOM
»NOUNITS
«UNITS
    this.quantities = Object.fromEntries(cart.lines.map((line) => [line.product, line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity]));
»UNITS
«NOTE
    this.notes = Object.fromEntries(cart.lines.filter((line) => line.product !== null).map((line) => [line.product as number, line.note ?? '']));
»NOTE
  }

  // every action says what went wrong, and a refused one reads the cart again (its prices may have changed)
«NEEDS
  chooseNeed(need: CartNeed, value: number | null): void {
    this.act(this.service.setNeed(this.cart!.id, need.field, value), (found) => (this.needs = found));
  }

»NEEDS
  private act<T>(request: Observable<T>, done: (value: T) => void): void {
    this.message = '';
    request.subscribe({
      next: done,
      error: (error) => {
        this.message = cartProblem(error);
        if (this.cart) this.service.view(this.cart.id).subscribe((cart) => this.show(cart));
      }
    });
  }

  private filled = (result: CartResult): void => {
    this.show(result.cart);
    this.unmatched = result.unmatched;
  };

  update(product: number): void {
«NOUNITS
    this.act(this.service.set(this.cart!.id, product, Number(this.quantities[product])), (cart) => this.show(cart));
»NOUNITS
«UNITS
    this.act(this.service.set(this.cart!.id, product, Number(this.quantities[product]), this.cart!.lines.find((line) => line.product === product)?.unit), (cart) => this.show(cart));
»UNITS
  }

  removeLine(product: number): void {
    this.act(this.service.remove(this.cart!.id, product), (cart) => this.show(cart));
  }
«NOTE

  saveNote(product: number): void {
    this.act(this.service.setNote(this.cart!.id, product, this.notes[product] ?? ''), (cart) => this.show(cart));
  }
»NOTE
«ACTIONS

  // the lines in the order the buyer chose
  get shownLines(): CartLine[] {
    const lines = this.cart!.lines;
    return this.sort === 'product' ? [...lines].sort((a, b) => a.number.localeCompare(b.number) || a.description.localeCompare(b.description)) : lines;
  }

  removeAll(): void {
    this.act(this.service.removeAll(this.cart!.id), (cart) => this.show(cart));
  }
»ACTIONS
«SAVE

  saveLater(product: number): void {
    this.act(this.service.saveForLater(this.cart!.id, product), (cart) => {
      this.show(cart);
      this.service.choices(cart.customer).subscribe((found) => (this.choices = found));
    });
  }
»SAVE
«CUSTOM

  get productLines(): (CartLine & { product: number })[] {
    return §SHOWNLINES.filter((line): line is CartLine & { product: number } => line.product !== null);
  }

  get customLines(): CartLine[] {
    return this.cart!.lines.filter((line) => line.custom);
  }

  updateCustom(line: number): void {
    this.act(this.service.setCustom(this.cart!.id, line, { quantity: Number(this.quantities[-line]) }), (cart) => this.show(cart));
  }

  removeCustom(line: number): void {
    this.act(this.service.removeCustom(this.cart!.id, line), (cart) => this.show(cart));
  }
»CUSTOM

  addNumber(): void {
«NOUNITS
    this.act(this.service.quickOrder(this.cart!.id, `${this.number}\t${this.quantity}`), (result) => {
»NOUNITS
«UNITS
    this.act(this.service.quickOrder(this.cart!.id, `${this.number}\t${this.quantity}${this.unit.trim() ? ' ' + this.unit.trim() : ''}`), (result) => {
»UNITS
      this.filled(result);
      if (result.unmatched.length === 0) this.number = '';
    });
  }

  addPasted(): void {
    this.act(this.service.quickOrder(this.cart!.id, this.text), this.filled);
  }
«VISITORS

  // the cart filled before signing in goes to the chosen customer; one that is gone is forgotten
  takeVisit(): void {
    this.message = '';
    const taken = () => { rememberVisit(null); this.visit = null; };
    this.service.claim(this.visit!, this.customer!).subscribe({
      next: (result) => { taken(); this.filled(result); },
      error: (error) => {
        if (error.status === 404) taken();
        this.message = cartProblem(error);
      }
    });
  }
»VISITORS
«ORDERS

  reorder(): void {
    this.act(this.service.reorder(this.cart!.id, Number(this.order)), this.filled);
  }

  checkout(): void {
    const customer = this.cart!.customer;
    this.act(this.service.checkout(this.cart!.id), (placed) => {
      this.load();
      this.message = `Order ${placed.number ?? placed.order} was placed.`;
      this.customer = customer;
    });
  }
»ORDERS
«LISTS

  addList(): void {
    this.act(this.service.addList(this.cart!.id, Number(this.list)), this.filled);
  }
»LISTS
}
""";

    private const string HtmlText = """
<h2>§TITLE</h2>
<p>
  <label>§FIND <input type="search" [(ngModel)]="search" (ngModelChange)="findCustomers()" /></label>
  <label>§CUSTOMERWORD
    <select [ngModel]="customer" (ngModelChange)="choose($event)" aria-label="§CUSTOMERWORD">
      <option [ngValue]="null">§CHOOSE</option>
      <option *ngFor="let c of customers" [ngValue]="c.id">{{ c.name }}</option>
    </select>
  </label>
</p>
<p *ngIf="message" role="alert">{{ message }}</p>
«VISITORS
<p *ngIf="visit && cart" role="status">§CLAIMHINT <button type="button" (click)="takeVisit()">§CLAIMBUTTON</button></p>
»VISITORS
<ng-container *ngIf="cart">
«ACTIONS
  <p role="status" aria-label="cart count" *ngIf="count">{{ count.lines }} §COUNTLINES, §COUNTQUANTITY {{ count.quantity }}</p>
  <p *ngIf="cart.lines.length > 0">
    <label>§SORTBY
      <select [(ngModel)]="sort" aria-label="§SORTBY">
        <option value="added">§SORTADDED</option>
        <option value="product">§SORTPRODUCT</option>
      </select>
    </label>
    <button type="button" class="remove-all" (click)="removeAll()">§REMOVEALL</button>
  </p>
»ACTIONS
  <p *ngIf="cart.lines.length === 0">§EMPTY</p>
  <table *ngIf="cart.lines.length > 0">
    <thead>
«NONOTE
      <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th>§AVAILABLE</th><th></th></tr>
»NONOTE
«NOTE
      <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th>§AVAILABLE</th><th>§NOTEWORD</th><th></th></tr>
»NOTE
    </thead>
    <tbody>
«NOCUSTOM
      <tr *ngFor="let line of §SHOWN">
»NOCUSTOM
«CUSTOM
      <tr *ngFor="let line of productLines">
»CUSTOM
        <td>{{ line.number }}</td>
        <td>{{ line.description }}</td>
«NOUNITS
        <td><input type="number" min="0" [attr.aria-label]="'§QUANTITY ' + line.number" [(ngModel)]="quantities[line.product]" /></td>
»NOUNITS
«UNITS
        <td><input type="number" min="0" [attr.aria-label]="'§QUANTITY ' + line.number" [(ngModel)]="quantities[line.product]" /><span *ngIf="line.unit" [title]="line.quantity"> {{ line.unit }}</span></td>
»UNITS
        <td>{{ line.unitPrice | number: '1.2-2' }}</td>
        <td>{{ line.lineTotal | number: '1.2-2' }}</td>
«NOAVAIL
        <td>{{ line.available }}</td>
»NOAVAIL
«AVAIL
        <td>{{ line.availability }}</td>
»AVAIL
«NOTE
        <td>
          <input type="text" [attr.aria-label]="'§NOTEWORD ' + line.number" [(ngModel)]="notes[line.product]" />
          <button type="button" (click)="saveNote(line.product)">§NOTESAVE</button>
        </td>
»NOTE
        <td>
          <button type="button" (click)="update(line.product)">§UPDATE</button>
          <button type="button" (click)="removeLine(line.product)">§REMOVE</button>
«SAVE
          <button type="button" (click)="saveLater(line.product)">§SAVELATER</button>
»SAVE
        </td>
      </tr>
    </tbody>
  </table>
«CUSTOM
  <table *ngIf="customLines.length > 0">
    <tbody>
      <tr *ngFor="let line of customLines">
        <td>{{ line.custom!.name }}</td>
        <td>{{ line.custom!.manufacturer }}</td>
        <td>{{ line.custom!.note }}</td>
        <td><input type="number" min="0" [attr.aria-label]="'§QUANTITY ' + line.custom!.name" [(ngModel)]="quantities[-line.custom!.line]" /></td>
        <td>
          <button type="button" (click)="updateCustom(line.custom!.line)">§UPDATE</button>
          <button type="button" (click)="removeCustom(line.custom!.line)">§REMOVE</button>
        </td>
      </tr>
    </tbody>
  </table>
»CUSTOM
  <p><strong>§TOTAL: {{ cart.total | number: '1.2-2' }} {{ cart.currency }}</strong></p>
  <p>
    <label>§NUMBER <input [(ngModel)]="number" /></label>
    <label>§QUANTITY <input type="number" min="0" [(ngModel)]="quantity" /></label>
«UNITS
    <label>§UNITWORD <input size="6" [(ngModel)]="unit" /></label>
»UNITS
    <button type="button" [disabled]="!number.trim()" (click)="addNumber()">§ADD</button>
  </p>
  <fieldset>
    <legend>§PASTE</legend>
    <textarea aria-label="§PASTE" rows="6" cols="50" placeholder="§PASTEHINT" [(ngModel)]="text"></textarea>
    <br />
    <button type="button" class="add-pasted" [disabled]="!text.trim()" (click)="addPasted()">§PASTEBUTTON</button>
  </fieldset>
  <div *ngIf="unmatched.length > 0" role="status">
    <strong>§NOTADDED</strong>
    <ul><li *ngFor="let u of unmatched">{{ u.line }}. {{ u.text }}: {{ u.reason }}</li></ul>
  </div>
«ORDERS
  <p>
    <label>§ORDER
      <select [(ngModel)]="order">
        <option [ngValue]="null"></option>
        <option *ngFor="let o of choices.orders" [ngValue]="o.id">{{ o.number ?? o.id }} {{ (o.placedOn && !o.placedOn.includes('T00:00:00') ? o.placedOn.replace('Z', '') + 'Z' : o.placedOn) | date: 'yyyy-MM-dd' }} {{ o.total | number: '1.2-2' }}</option>
      </select>
    </label>
    <button type="button" [disabled]="!order" (click)="reorder()">§REORDER</button>
  </p>
»ORDERS
«LISTS
  <p>
    <label>§LIST
      <select [(ngModel)]="list">
        <option [ngValue]="null"></option>
        <option *ngFor="let l of choices.lists" [ngValue]="l.id">{{ l.name }} ({{ l.lines }})</option>
      </select>
    </label>
    <button type="button" [disabled]="!list" (click)="addList()">§ADDALL</button>
  </p>
»LISTS
«NEEDS
  <p *ngFor="let need of needs">
    <label>{{ need.label }}
      <select [ngModel]="need.value" (ngModelChange)="chooseNeed(need, $event)">
        <option [ngValue]="null"></option>
        <option *ngFor="let o of need.options" [ngValue]="o.id">{{ o.name }}</option>
      </select>
    </label>
  </p>
»NEEDS
«ORDERS
  <button type="button" class="checkout" [disabled]="cart.lines.length === 0" (click)="checkout()">§CHECKOUT</button>
»ORDERS
</ng-container>
""";

    private const string BarText = """
import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { ShoppingCartService, cartProblem, rememberCustomer, rememberQuantity, rememberedCustomer, rememberedQuantity } from '§SERVICES/shopping-cart.service';
«UNITS
import { rememberUnit, rememberedUnit } from '§SERVICES/shopping-cart.service';
»UNITS

/** Above the product list: puts an item, by its number, in a customer's open cart. */
@Component({
  selector: 'app-add-to-cart-bar',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  styles: ':host { display: block; padding: 0 24px; }',
  template: `
    <p class="add-to-cart">
      <label>§CUSTOMERWORD
        <select [ngModel]="customer" (ngModelChange)="choose($event)" aria-label="§CUSTOMERWORD">
          <option [ngValue]="null">§CHOOSE</option>
          <option *ngFor="let c of customers" [ngValue]="c.id">{{ c.name }}</option>
        </select>
      </label>
      <label>§NUMBER <input [(ngModel)]="number" /></label>
      <label>§QUANTITY <input type="number" min="0" [(ngModel)]="quantity" (ngModelChange)="typed()" /></label>
«UNITS
      <label>§UNITWORD <input size="6" [(ngModel)]="unit" (ngModelChange)="typedUnit()" /></label>
»UNITS
      <button type="button" [disabled]="!customer || !number.trim()" (click)="add()">§ADD</button>
      <a routerLink="/shopping-cart">§TITLE</a>
      <span *ngIf="message" role="status">{{ message }}</span>
    </p>`
})
export class AddToCartBarComponent implements OnInit {
  customers: { id: number; name: string }[] = [];
  customer: number | null = rememberedCustomer();
  number = '';
  quantity = rememberedQuantity();
«UNITS
  unit = rememberedUnit() ?? '';
»UNITS
  message = '';

  constructor(private service: ShoppingCartService) { }

  ngOnInit(): void {
«STAFF
    this.service.customers('').subscribe({ next: (found) => (this.customers = found), error: (error) => (this.message = cartProblem(error)) });
»STAFF
«PERSON
    this.service.customers('').subscribe({ next: (found) => { this.customers = found; this.customer = rememberedCustomer(); }, error: (error) => (this.message = cartProblem(error)) });
»PERSON
  }

  choose(customer: number | null): void {
    this.customer = customer;
    rememberCustomer(customer);
  }

  typed(): void {
    rememberQuantity(String(this.quantity));
  }
«UNITS

  typedUnit(): void {
    rememberUnit(this.unit);
  }
»UNITS

  add(): void {
    this.message = '';
«NOUNITS
    this.service.open(this.customer!).pipe(switchMap((cart) => this.service.quickOrder(cart.id, `${this.number}\t${this.quantity}`))).subscribe({
»NOUNITS
«UNITS
    this.service.open(this.customer!).pipe(switchMap((cart) => this.service.quickOrder(cart.id, `${this.number}\t${this.quantity}${this.unit.trim() ? ' ' + this.unit.trim() : ''}`))).subscribe({
»UNITS
      next: (result) => {
        this.message = result.unmatched.length > 0 ? result.unmatched[0].reason : '§ADDED';
        if (result.unmatched.length === 0) this.number = '';
      },
      error: (error) => (this.message = cartProblem(error))
    });
  }
}
""";

    private const string ProductScreenText = """
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { NgComponentOutlet } from '@angular/common';
import { §CLASS } from '../§STEM/§STEM.component';
import { AddToCartBarComponent } from '../add-to-cart-bar/add-to-cart-bar.component';

/** The product screen with the "add to cart" bar above it. */
@Component({
  selector: 'app-product-with-cart',
  // not the OnPush that Angular 22 makes the default: it would stop change detection from reaching the product screen below, which would then show no rows
  changeDetection: ChangeDetectionStrategy.Default,
  standalone: true,
  imports: [NgComponentOutlet, AddToCartBarComponent],
  template: '<app-add-to-cart-bar></app-add-to-cart-bar><ng-container *ngComponentOutlet="screen"></ng-container>'
})
export class ProductWithCartComponent {
  readonly screen = §CLASS;
}
""";

    private const string SpecText = """
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { ShoppingCartComponent } from './shopping-cart.component';

const cart = (quantity: number) => ({ id: 7, customer: 1, status: 'open', currency: 'USD', total: quantity * 2, lines: [{ product: 3, number: 'A-1', description: 'Wire', quantity, unitPrice: 2, lineTotal: quantity * 2, available: null }] });

describe('ShoppingCartComponent', () => {
  afterEach(() => localStorage.clear());

  async function open() {
    localStorage.setItem('cartCustomer', '1');
    await TestBed.configureTestingModule({ imports: [ShoppingCartComponent], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent(ShoppingCartComponent);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
«PERSON
    http.expectOne('§ROUTE/mine').flush({ customer: null });
»PERSON
    http.expectOne((r) => r.url === '§BUYERS/lookup').flush([{ id: 1, name: 'Ace' }]);
    http.expectOne('§ROUTE/open?customer=1').flush(cart(5));
    http.expectOne('§ROUTE/choices?customer=1').flush({ orders: [], lists: [] });
«NEEDS
    http.expectOne('§ROUTE/7/needs').flush([{ field: 'shipMethodId', label: 'Ship Method', value: null, options: [{ id: 2, name: 'Pickup' }] }]);
»NEEDS
    fixture.detectChanges();
    await fixture.whenStable();
    return { fixture, http, element: fixture.nativeElement as HTMLElement };
  }

  it('shows the lines of the customer and sets a new quantity', async () => {
    const { fixture, http, element } = await open();
    expect(element.textContent).toContain('A-1');
    fixture.componentInstance.quantities[3] = 8;
    fixture.componentInstance.update(3);
    const request = http.expectOne('§ROUTE/7/products/3');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ quantity: 8 });
    request.flush(cart(8));
    fixture.detectChanges();
    expect(element.textContent).toContain('§TOTAL: 16.00 USD');
  });

  it('says which pasted lines were not added, and why', async () => {
    const { fixture, http, element } = await open();
    fixture.componentInstance.text = 'A-1,5\nNOPE,1';
    fixture.componentInstance.addPasted();
    http.expectOne('§ROUTE/7/quick-order').flush({ cart: cart(5), unmatched: [{ line: 2, text: 'NOPE,1', reason: '§NOMATCH' }] });
    fixture.detectChanges();
    expect(element.textContent).toContain('2. NOPE,1: §NOMATCH');
  });

  it('writes the sentence of a refusal', async () => {
    const { fixture, http, element } = await open();
    fixture.componentInstance.update(3);
    http.expectOne('§ROUTE/7/products/3').flush({ detail: 'The quantity must be greater than zero.' }, { status: 400, statusText: 'Bad Request' });
    http.expectOne('§ROUTE/7/view').flush(cart(5));
    fixture.detectChanges();
    expect(element.textContent).toContain('The quantity must be greater than zero.');
  });
«NEEDS

  it('shows the choice the order needs and saves the one the buyer picks', async () => {
    const { fixture, http, element } = await open();
    expect(element.textContent).toContain('Ship Method');
    fixture.componentInstance.chooseNeed(fixture.componentInstance.needs[0], 2);
    const request = http.expectOne('§ROUTE/7/needs');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ field: 'shipMethodId', value: 2 });
    request.flush([{ field: 'shipMethodId', label: 'Ship Method', value: 2, options: [{ id: 2, name: 'Pickup' }] }]);
    expect(fixture.componentInstance.needs[0].value).toBe(2);
  });
»NEEDS
});
""";
}
