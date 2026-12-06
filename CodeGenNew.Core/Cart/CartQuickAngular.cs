namespace CodeGenNew.Core.Cart;

/// <summary> The Angular quick order screen (<c>QuickOrderPage=true</c>): a list kept in the browser, one Add to Cart. </summary>
public static class CartQuickAngular
{
    public static string Component(CartScreenPlan plan, string servicesPath) =>
        CartAngularCode.Fill(CartQuickReact.Words(ComponentText), plan, ("§SERVICES", servicesPath), ("§STRIPSCOMPONENT", plan.HasPageStrips ? ", PageStripsComponent" : ""));

    public static string Spec(CartScreenPlan plan, string servicesPath) =>
        CartAngularCode.Fill(CartQuickReact.Words(SpecText), plan, ("§SERVICES", servicesPath));

    private const string ComponentText = """
import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
«STRIPS
import { PageStripsComponent } from '../page-strips/page-strips.component';
»STRIPS
import { Cart, CartChoice, ShoppingCartService, cartProblem, rememberCustomer, rememberedCustomer } from '§SERVICES/shopping-cart.service';

export interface QuickRow { id: number; number: string; quantity: string; reason?: string; choices?: CartChoice[] }

const storeKey = 'quickOrderRows';

/** One line each: a number, then a tab, a comma, a semicolon, a space or an x, then a quantity. A line with no quantity keeps an empty one, which the cart refuses with its reason. */
export function parseQuickLines(text: string): { number: string; quantity: string }[] {
  return text.split('\n').map((raw) => raw.trim()).filter((line) => line.length > 0).map((line) => {
    const found = /^(.*?)[\s,;]+x?\s*(\d+(?:\.\d+)?)$/i.exec(line);
    return found && found[1].trim() ? { number: found[1].trim(), quantity: found[2] } : { number: line, quantity: '' };
  });
}

@Component({
  selector: 'app-quick-order',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink§STRIPSCOMPONENT],
  styles: ':host { display: block; padding: 0 24px 24px; }',
  template: `
<h2>§QTITLE</h2>
<p>
  <label>§CUSTOMERWORD
    <select [ngModel]="customer" (ngModelChange)="choose($event)" aria-label="§CUSTOMERWORD">
      <option [ngValue]="null">§CHOOSE</option>
      <option *ngFor="let c of customers" [ngValue]="c.id">{{ c.name }}</option>
    </select>
  </label>
</p>
<p *ngIf="message" role="alert">{{ message }}</p>
<p>
  <label>§NUMBER <input [(ngModel)]="number" /></label>
  <label>§QUANTITY <input type="number" min="0" [(ngModel)]="quantity" /></label>
  <button type="button" class="add-line" [disabled]="!number.trim()" (click)="addLine()">§QADDLINE</button>
</p>
<fieldset>
  <legend>§QBULK</legend>
  <textarea aria-label="§QBULK" rows="5" cols="50" placeholder="§PASTEHINT" [(ngModel)]="text"></textarea>
  <br />
  <button type="button" class="add-pasted" [disabled]="!text.trim()" (click)="addPasted()">§PASTEBUTTON</button>
</fieldset>
«EXCEL
<p>
  <button type="button" class="download-template" (click)="downloadTemplate()">§QTEMPLATE</button>
  <label>§QUPLOAD <input type="file" accept=".xlsx" aria-label="§QUPLOAD" [disabled]="!cart" (change)="upload($event)" /></label>
</p>
»EXCEL
<p role="status">{{ rows.length }} §QSUMMARY: {{ totalQuantity }}</p>
<table *ngIf="rows.length > 0">
  <thead>
    <tr><th>§NUMBER</th><th>§QUANTITY</th><th></th><th></th></tr>
  </thead>
  <tbody>
    <tr *ngFor="let row of rows">
      <td>{{ row.number }}</td>
      <td><input type="number" min="0" [attr.aria-label]="'§QUANTITY ' + row.number" [(ngModel)]="row.quantity" (ngModelChange)="save()" /></td>
      <td>
        <span *ngIf="row.reason" role="status">{{ row.reason }}</span>
        <ul *ngIf="row.choices?.length" aria-label="§QHELD">
          <li *ngFor="let c of row.choices">
            {{ c.manufacturer ? c.manufacturer + ' ' : '' }}{{ c.number }} {{ c.description }}
            <button type="button" class="select" (click)="select(row, c.product)">§QSELECT</button>
          </li>
        </ul>
      </td>
      <td><button type="button" (click)="removeRow(row)">§REMOVE</button></td>
    </tr>
  </tbody>
</table>
<p>
  <button type="button" class="add-to-cart" [disabled]="!cart || rows.length === 0" (click)="send()">§QADDTOCART</button>
  <a routerLink="/§QPATH">§QVIEWCART</a>
</p>
<table *ngIf="added.length > 0">
  <caption>§QADDED</caption>
  <thead>
    <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§AVAILABLE</th></tr>
  </thead>
  <tbody>
    <tr *ngFor="let line of added">
      <td>{{ line.number }}</td>
      <td>{{ line.description }}</td>
      <td>{{ line.quantity }}</td>
«NOAVAIL
      <td>{{ line.available ?? '§QCALL' }}</td>
»NOAVAIL
«AVAIL
      <td>{{ line.availability ?? '§QCALL' }}</td>
»AVAIL
    </tr>
  </tbody>
</table>
«STRIPS
<app-page-strips></app-page-strips>
»STRIPS
`
})
export class QuickOrderComponent implements OnInit {
  customers: { id: number; name: string }[] = [];
  customer: number | null = rememberedCustomer();
  cart: Cart | null = null;
  rows: QuickRow[] = QuickOrderComponent.stored();
  number = '';
  quantity = '1';
  text = '';
  message = '';
  added: Cart['lines'] = [];

  constructor(private service: ShoppingCartService) { }

  private static stored(): QuickRow[] {
    try { return JSON.parse(localStorage.getItem(storeKey) ?? '[]') as QuickRow[]; } catch { return []; }
  }

  get totalQuantity(): number {
    return this.rows.reduce((sum, row) => sum + (Number(row.quantity) || 0), 0);
  }

  ngOnInit(): void {
    this.service.customers('').subscribe({
      next: (found) => { this.customers = found; this.choose(rememberedCustomer()); },
      error: (error) => (this.message = cartProblem(error))
    });
  }

  choose(customer: number | null): void {
    this.customer = customer;
    rememberCustomer(customer);
    this.cart = null;
    if (!customer) return;
    this.service.open(customer).subscribe({ next: (cart) => { if (customer === this.customer) this.cart = cart; }, error: (error) => (this.message = cartProblem(error)) });
  }

  save(): void {
    try { localStorage.setItem(storeKey, JSON.stringify(this.rows)); } catch { /* storage unavailable: the list is not kept */ }
  }

  private append(found: { number: string; quantity: string }[]): void {
    let id = Math.max(0, ...this.rows.map((row) => row.id));
    this.rows = [...this.rows, ...found.map((f) => ({ ...f, id: ++id }))];
    this.save();
  }

  addLine(): void {
    this.append([{ number: this.number.trim(), quantity: String(this.quantity) }]);
    this.number = '';
  }

  addPasted(): void {
    this.append(parseQuickLines(this.text));
    this.text = '';
  }

  removeRow(row: QuickRow): void {
    this.rows = this.rows.filter((r) => r.id !== row.id);
    this.save();
  }

«EXCEL
  downloadTemplate(): void {
    this.service.downloadTemplate().subscribe({
      next: (blob) => {
        const link = document.createElement('a');
        link.href = URL.createObjectURL(blob);
        link.download = 'quick-order.xlsx';
        link.click();
        URL.revokeObjectURL(link.href);
      },
      error: (error) => (this.message = cartProblem(error))
    });
  }

  // the filled workbook is read like the paste box: its lines go straight to the cart, and what the cart refused is said
  upload(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || !this.cart) return;
    this.message = '';
    this.service.uploadOrder(this.cart.id, file).subscribe({
      next: (result) => {
        this.cart = result.cart;
        this.added = result.cart.lines;
        if (result.unmatched.length > 0) this.message = result.unmatched.map((u) => `${u.line}. ${u.text}: ${u.reason}`).join(' ');
      },
      error: (error) => (this.message = cartProblem(error))
    });
  }
»EXCEL

  // one request: the lines the cart took leave the list, the others stay with their reason (and candidates)
  send(): void {
    this.message = '';
    const rows = this.rows;
    this.service.quickOrder(this.cart!.id, rows.map((r) => `${r.number}\t${r.quantity}`).join('\n')).subscribe({
      next: (result) => {
        const failed = new Map(result.unmatched.map((u) => [u.line, u]));
        this.rows = rows.flatMap((r, index) => { const u = failed.get(index + 1); return u ? [{ ...r, reason: u.reason, choices: u.choices }] : []; });
        this.save();
        this.cart = result.cart;
        this.added = result.cart.lines;
      },
      error: (error) => (this.message = cartProblem(error))
    });
  }

  select(row: QuickRow, product: number): void {
    this.message = '';
    this.service.set(this.cart!.id, product, Number(row.quantity)).subscribe({
      next: (cart) => { this.cart = cart; this.added = cart.lines; this.removeRow(row); },
      error: (error) => (this.message = cartProblem(error))
    });
  }
}
""";

    private const string SpecText = """
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { QuickOrderComponent, parseQuickLines } from './quick-order.component';

const cart = (quantity: number) => ({ id: 7, customer: 1, status: 'open', currency: 'USD', total: quantity * 2, lines: [{ product: 3, number: 'A-1', description: 'Wire', quantity, unitPrice: 2, lineTotal: quantity * 2, available: null }] });

describe('QuickOrderComponent', () => {
  afterEach(() => localStorage.clear());

  async function open() {
    localStorage.setItem('cartCustomer', '1');
    await TestBed.configureTestingModule({ imports: [QuickOrderComponent], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] }).compileComponents();
    const fixture = TestBed.createComponent(QuickOrderComponent);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
«PERSON
    http.expectOne('§ROUTE/mine').flush({ customer: null });
»PERSON
    http.expectOne((r) => r.url === '§BUYERS/lookup').flush([{ id: 1, name: 'Ace' }]);
    http.expectOne('§ROUTE/open?customer=1').flush({ ...cart(0), lines: [] });
    fixture.detectChanges();
    await fixture.whenStable();
    return { fixture, http, element: fixture.nativeElement as HTMLElement };
  }

  it('reads a number and a quantity split by a comma, a semicolon, a space or an x', () => {
    expect(parseQuickLines('A-1, 5\nB-2;3\nC-3 4\nD-4 x 6\n\nE-5')).toEqual([
      { number: 'A-1', quantity: '5' }, { number: 'B-2', quantity: '3' }, { number: 'C-3', quantity: '4' }, { number: 'D-4', quantity: '6' }, { number: 'E-5', quantity: '' },
    ]);
  });

  it('keeps the list in the browser and sends it with one Add to Cart', async () => {
    const { fixture, http, element } = await open();
    fixture.componentInstance.text = 'A-1, 5\nB-2, 2';
    fixture.componentInstance.addPasted();
    fixture.detectChanges();
    expect(element.textContent).toContain('2 §QSUMMARY: 7');
    http.expectNone('§ROUTE/7/quick-order');
    fixture.componentInstance.send();
    const request = http.expectOne('§ROUTE/7/quick-order');
    expect(request.request.body).toEqual({ text: 'A-1\t5\nB-2\t2' });
    request.flush({ cart: cart(5), unmatched: [] });
    fixture.detectChanges();
    expect(element.textContent).toContain('Wire');
    expect(element.textContent).toContain('§QCALL');
    expect(element.textContent).toContain('0 §QSUMMARY: 0');
  });

  it('keeps a line the cart refused, and a pick of its candidates sets that product', async () => {
    const { fixture, http, element } = await open();
    fixture.componentInstance.number = 'TWIN';
    fixture.componentInstance.quantity = '2';
    fixture.componentInstance.addLine();
    fixture.componentInstance.send();
    http.expectOne('§ROUTE/7/quick-order').flush({
      cart: { ...cart(0), lines: [] },
      unmatched: [{ line: 1, text: 'TWIN', reason: 'More than one product has this number.', choices: [{ product: 5, number: 'TWIN', description: 'Twin one', manufacturer: 'ACME' }, { product: 6, number: 'TWIN', description: 'Twin two', manufacturer: null }] }],
    });
    fixture.detectChanges();
    expect(element.textContent).toContain('More than one product has this number.');
    fixture.componentInstance.select(fixture.componentInstance.rows[0], 5);
    const request = http.expectOne('§ROUTE/7/products/5');
    expect(request.request.body).toEqual({ quantity: 2 });
    request.flush(cart(2));
    fixture.detectChanges();
    expect(element.textContent).toContain('0 §QSUMMARY: 0');
  });
});
""";
}
