namespace CodeGenNew.Core.Cart;

/// <summary> The Angular files of the cart (TS_Cart): the service, the shopping cart screen, the "add to cart" bar, the product screen that hosts the bar and the screen's spec. </summary>
public static class CartAngularCode
{
    private static string Fill(string text, CartScreenPlan plan, params (string Token, string Value)[] more)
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
        text = Block(Block(Block(Block(Block(Block(Block(Block(text.Replace("\r\n", "\n"), "NOUNITS", !plan.HasUnits), "UNITS", plan.HasUnits), "NOVISITORS", !plan.HasVisitors), "ORDERS", plan.HasOrders), "LISTS", plan.HasLists), "PERSON", plan.HasPerson), "STAFF", !plan.HasPerson), "VISITORS", plan.HasVisitors);
        return TemplateText.FillAll(text, [
            ("§ROUTE", plan.Route.TrimStart('/')), ("§BUYERS", plan.BuyerRoute.TrimStart('/')), ("§TITLE", CartScreens.Title), ("§CUSTOMERWORD", plan.BuyerWord), ("§FIND", CartScreens.FindCustomer), ("§CHOOSE", CartScreens.Choose),
            ("§NUMBER", CartScreens.Number), ("§UNITWORD", CartScreens.Unit), ("§QUANTITY", CartScreens.Quantity), ("§ADDALL", CartScreens.AddAll), ("§ADDED", CartScreens.Added), ("§ADD", CartScreens.Add), ("§UPDATE", CartScreens.Update), ("§REMOVE", CartScreens.Remove),
            ("§PASTEHINT", CartScreens.PasteHint), ("§PASTEBUTTON", CartScreens.PasteButton), ("§PASTE", CartScreens.Paste), ("§NOTADDED", CartScreens.NotAdded), ("§ORDER", CartScreens.Order), ("§REORDER", CartScreens.Reorder),
            ("§LIST", CartScreens.SavedList), ("§CHECKOUT", CartScreens.Checkout), ("§TOTAL", CartScreens.Total), ("§EMPTY", CartScreens.Empty), ("§AVAILABLE", CartScreens.Available), ("§PRICE", CartScreens.UnitPrice),
            ("§LINETOTAL", CartScreens.LineTotal), ("§DESCRIPTION", CartScreens.Description), ("§NOMATCH", CartWords.NoMatch),
            ("§CLAIMHINT", CartScreens.ClaimHint), ("§CLAIMBUTTON", CartScreens.ClaimButton), ("§SESSION", CartWords.SessionHeader), .. more]);
    }

    public static string Service(CartScreenPlan plan) => Fill(ServiceText, plan);

    public static string Component(CartScreenPlan plan, string servicesPath) => Fill(ComponentText, plan, ("§SERVICES", servicesPath));

    public static string Html(CartScreenPlan plan) => Fill(HtmlText, plan);

    public static string Bar(CartScreenPlan plan, string servicesPath) => Fill(BarText, plan, ("§SERVICES", servicesPath));

    /// <summary> The buttons of the product rows and of the saved list rows. </summary>
    public static string RowButtons(CartScreenPlan plan, string servicesPath) =>
        Fill(plan.HasLists ? RowButtonText + ListButtonText : RowButtonText, plan, ("§SERVICES", servicesPath), ("§NOTALL", CartScreens.NotAll), ("§NOCUSTOMER", CartScreens.NoCustomer));

    private const string RowButtonText = """
import { ChangeDetectionStrategy, Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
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
  imports: [CommonModule],
  template: '<button type="button" class="btn-action" (click)="add()">§ADD</button> <span *ngIf="message" role="status">{{ message }}</span>'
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

«VISITORS
// ---- the cart of a visitor who has not signed in, kept by its session key ----
export interface Offered { product: number; number: string; description: string; price: number | null; priceText?: string | null }

export interface Visit { id: number; session: string }

export type VisitCart = Omit<Cart, 'customer'>;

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

  quickOrder(cart: number, text: string): Observable<CartResult> { return this.http.post<CartResult>(`${this.url}/${cart}/quick-order`, { text }); }

  choices(customer: number): Observable<CartChoices> { return this.http.get<CartChoices>(`${this.url}/choices?customer=${customer}`); }
«ORDERS

  reorder(cart: number, order: number): Observable<CartResult> { return this.http.post<CartResult>(`${this.url}/${cart}/reorder?order=${order}`, null); }

  checkout(cart: number): Observable<{ order: number }> { return this.http.post<{ order: number }>(`${this.url}/${cart}/checkout`, null); }
»ORDERS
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
«NOVISITORS
import { Cart, CartChoices, CartResult, CartUnmatched, ShoppingCartService, cartProblem, rememberCustomer, rememberedCustomer } from '§SERVICES/shopping-cart.service';
»NOVISITORS
«VISITORS
import { Cart, CartChoices, CartResult, CartUnmatched, ShoppingCartService, cartProblem, rememberCustomer, rememberVisit, rememberedCustomer, rememberedVisit } from '§SERVICES/shopping-cart.service';
»VISITORS

@Component({
  selector: 'app-shopping-cart',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './shopping-cart.component.html',
  styles: ':host { display: block; padding: 0 24px 24px; }'
})
export class ShoppingCartComponent implements OnInit {
  search = '';
  customers: { id: number; name: string }[] = [];
  customer: number | null = rememberedCustomer();
  cart: Cart | null = null;
  choices: CartChoices = { orders: [], lists: [] };
  quantities: Record<number, number> = {};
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
    const customer = this.customer;
    if (!customer) return;
    this.service.open(customer).subscribe({ next: (cart) => { if (customer === this.customer) this.show(cart); }, error: (error) => (this.message = cartProblem(error)) });
    this.service.choices(customer).subscribe({ next: (found) => { if (customer === this.customer) this.choices = found; }, error: (error) => (this.message = cartProblem(error)) });
  }

  private show(cart: Cart): void {
    this.cart = cart;
«NOUNITS
    this.quantities = Object.fromEntries(cart.lines.map((line) => [line.product, line.quantity]));
»NOUNITS
«UNITS
    this.quantities = Object.fromEntries(cart.lines.map((line) => [line.product, line.unit ? (line.unitQuantity ?? line.quantity) : line.quantity]));
»UNITS
  }

  // every action says what went wrong, and a refused one reads the cart again (its prices may have changed)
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
      this.message = `Order ${placed.order} was placed.`;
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
  <p *ngIf="cart.lines.length === 0">§EMPTY</p>
  <table *ngIf="cart.lines.length > 0">
    <thead>
      <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th>§AVAILABLE</th><th></th></tr>
    </thead>
    <tbody>
      <tr *ngFor="let line of cart.lines">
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
        <td>{{ line.available }}</td>
        <td>
          <button type="button" (click)="update(line.product)">§UPDATE</button>
          <button type="button" (click)="removeLine(line.product)">§REMOVE</button>
        </td>
      </tr>
    </tbody>
  </table>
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
        <option *ngFor="let o of choices.orders" [ngValue]="o.id">{{ o.id }} {{ o.placedOn | date: 'yyyy-MM-dd' }} {{ o.total | number: '1.2-2' }}</option>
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
});
""";
}
