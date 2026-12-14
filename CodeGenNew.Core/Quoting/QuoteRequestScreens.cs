namespace CodeGenNew.Core.Quoting;

/// <summary> The Request a Quote block of the product page (<c>QuoteRequestTable</c>) in React, Angular and Blazor: a button that opens a form, a check of the same three rules in each, and a post to the collect route of the inbound table. </summary>
public static class QuoteRequestScreens
{
    public const string ReactApiName = "requestQuoteApi";
    public const string ReactName = "RequestQuote";
    public const string AngularStem = "request-quote";
    public const string AngularClass = "RequestQuoteComponent";
    public const string BlazorClass = "RequestQuote";
    public const string LinkPath = "request-quote";
    public const string ReactPageName = "RequestQuotePage";
    public const string AngularPageStem = "request-quote-page";
    public const string AngularPageClass = "RequestQuotePageComponent";
    public const string BlazorPage = "RequestQuotePage";

    private const string SentLead = QuoteRequestWords.SentText;

    /// <summary> The terms sentence in a paragraph on its own line, or nothing. </summary>
    private static string Line(QuoteTerms? terms, string open, string close) => terms is null ? "" : $"{open}{terms.Markup()}{close}\n";

    // The page a link opens: /request-quote?product=<text>&key=<product key> shows the form, open, with the product filled in.

    public static string ReactPage() => $$"""
import { useSearchParams } from 'react-router-dom';
import { {{ReactName}} } from './{{ReactName}}';

/** The page a link to a product's quote request opens: /{{LinkPath}}?product=text&key=product key shows the form with the product filled in. */
export function {{ReactPageName}}() {
  const [params] = useSearchParams();
  const product = params.get('product') ?? '';
  return (
    <section aria-label="{{QuoteRequestWords.Title}}">
      <h1>{{QuoteRequestWords.Title}}</h1>
      {product && <p>{product}</p>}
      <{{ReactName}} product={product} productKey={params.get('key') ?? ''} startOpen />
    </section>
  );
}

""";

    public static string ReactPageTest() => $$"""
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { {{ReactPageName}} } from '../{{ReactPageName}}';

describe('{{ReactPageName}}', () => {
  it('opens the form with the product of the link', () => {
    render(<MemoryRouter initialEntries={['/{{LinkPath}}?product=NM-B-14%2F2%20-%20Building%20Wire&key=7']}><{{ReactPageName}} /></MemoryRouter>);
    expect(screen.getByText('NM-B-14/2 - Building Wire')).toBeInTheDocument();
    expect(screen.getByRole('form')).toBeInTheDocument();
  });
});

""";

    public static string AngularPage() => $$$"""
import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { {{{AngularClass}}} } from '../{{{AngularStem}}}/{{{AngularStem}}}.component';

/** The page a link to a product's quote request opens: /{{{LinkPath}}}?product=text&key=product key shows the form with the product filled in. */
@Component({
  selector: 'app-{{{AngularPageStem}}}',
  standalone: true,
  imports: [CommonModule, {{{AngularClass}}}],
  template: `
<section aria-label="{{{QuoteRequestWords.Title}}}">
  <h1>{{{QuoteRequestWords.Title}}}</h1>
  <p *ngIf="product">{{ product }}</p>
  <app-{{{AngularStem}}} [product]="product" [productKey]="key" [startOpen]="true"></app-{{{AngularStem}}}>
</section>
`,
})
export class {{{AngularPageClass}}} {
  product: string;
  key: string;

  constructor(route: ActivatedRoute) {
    this.product = route.snapshot.queryParamMap.get('product') ?? '';
    this.key = route.snapshot.queryParamMap.get('key') ?? '';
  }
}

""";

    public static string AngularPageSpec() => $$$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';

import { {{{AngularPageClass}}} } from './{{{AngularPageStem}}}.component';

describe('{{{AngularPageClass}}}', () => {
  it('opens the form with the product of the link', async () => {
    await TestBed.configureTestingModule({
      imports: [{{{AngularPageClass}}}],
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({ product: 'NM-B-14/2 - Building Wire', key: '7' }) } } }],
    }).compileComponents();
    const fixture = TestBed.createComponent({{{AngularPageClass}}});
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('NM-B-14/2 - Building Wire');
    expect(root.querySelector('form')).not.toBeNull();
  });
});

""";

    public static string BlazorPageText(string ns) => $$"""
@page "/{{LinkPath}}"
@using {{ns}}.Components

<PageTitle>{{QuoteRequestWords.Title}}</PageTitle>

<section aria-label="{{QuoteRequestWords.Title}}">
    <h1>{{QuoteRequestWords.Title}}</h1>
    @if (!string.IsNullOrEmpty(Product))
    {
        <p>@Product</p>
    }
    <{{BlazorClass}} Product="@(Product ?? "")" ProductKey="@(Key ?? "")" StartOpen="true" />
</section>

@code {
    /// <summary> The text of the product: /{{LinkPath}}?product=text&amp;key=product key. </summary>
    [SupplyParameterFromQuery(Name = "product")] public string? Product { get; set; }

    [SupplyParameterFromQuery(Name = "key")] public string? Key { get; set; }
}

""";

    public static string ReactApi(string path) => $$"""
import { request } from './client';

export type QuoteRequestBody = { name: string; company: string; email: string; phone: string; product: string; productKey: string; quantity: number | null; note: string; botToken?: string };

/** Request a Quote: the inbound table keeps the body as text, and the route is open to anyone with a limit on how often one address may post. */
export const {{ReactApiName}} = {
  send: (body: QuoteRequestBody) => request<void>('{{path}}', { method: 'POST', body: JSON.stringify(body) }),
};

/** The sentence of a refusal: the API's problem detail, else the error's text. */
export function quoteProblem(error: unknown): string {
  const text = error instanceof Error ? error.message : String(error);
  try {
    const body = JSON.parse(text) as { detail?: string; title?: string };
    return body.detail ?? body.title ?? text;
  } catch {
    return text;
  }
}

""";

    public static string ReactComponent(string apiFolder, BotWidget? bot = null, string siteKey = "", QuoteTerms? terms = null) => $$"""
import { {{QuoteBotScreens.ReactHooks(bot)}} } from 'react';
import { {{ReactApiName}}, quoteProblem } from '../{{apiFolder}}/{{ReactApiName}}';

const emailPattern = /{{QuoteRequestWords.EmailPattern}}/;
const quantityPattern = /{{QuoteRequestWords.QuantityPattern}}/;
const empty = { name: '', company: '', email: '', phone: '', quantity: '', note: '', {{QuoteRequestWords.Honeypot}}: '' };
{{QuoteBotScreens.ReactLoader(bot, siteKey)}}
/** A button that opens the Request a Quote form of a product. The hidden {{QuoteRequestWords.Honeypot}} field is for scripts: a request that fills it is dropped without a word. */
export function {{ReactName}}({ product, productKey, startOpen = false }: { product: string; productKey: number | string; startOpen?: boolean }) {
  const [open, setOpen] = useState(startOpen);
  const [form, setForm] = useState(empty);
  const [message, setMessage] = useState('');
  const [sent, setSent] = useState('');
{{QuoteBotScreens.ReactRefs(bot)}}
  const change = (field: keyof typeof empty) => (event: { target: { value: string } }) => setForm({ ...form, [field]: event.target.value });

  const send = async (event: { preventDefault: () => void }) => {
    event.preventDefault();
    setMessage('');
    const email = form.email.trim();
    const quantity = form.quantity.trim();
    if (!form.name.trim() || !emailPattern.test(email)) {
      setMessage('{{QuoteRequestWords.NeedContact}}');
      return;
    }
    if (quantity && !quantityPattern.test(quantity)) {
      setMessage('{{QuoteRequestWords.BadQuantity}}');
      return;
    }
    try {
      if (!form.{{QuoteRequestWords.Honeypot}}) {
{{QuoteBotScreens.ReactToken(bot)}}        await {{ReactApiName}}.send({ name: form.name.trim(), company: form.company.trim(), email, phone: form.phone.trim(), product, productKey: String(productKey), quantity: quantity ? Number(quantity) : null, note: form.note.trim(){{QuoteBotScreens.ReactTokenField(bot)}} });
      }
      setSent(`{{SentLead}}${email}.`);
    } catch (error) {
      setMessage(quoteProblem(error) || '{{QuoteRequestWords.FailedText}}');
    }
  };

  if (sent) return <p role="status">{sent}</p>;
  if (!open) return <p><button type="button" onClick={() => setOpen(true)}>{{QuoteRequestWords.Title}}</button></p>;
  return (
    <form {{QuoteBotScreens.ReactFormRef(bot)}}aria-label="{{QuoteRequestWords.Title}}" onSubmit={send}>
      <h3>{{QuoteRequestWords.Title}}</h3>
      <p><label>{{QuoteRequestWords.NameLabel}} <input value={form.name} onChange={change('name')} /></label></p>
      <p><label>{{QuoteRequestWords.CompanyLabel}} <input value={form.company} onChange={change('company')} /></label></p>
      <p><label>{{QuoteRequestWords.EmailLabel}} <input type="email" value={form.email} onChange={change('email')} /></label></p>
      <p><label>{{QuoteRequestWords.PhoneLabel}} <input value={form.phone} onChange={change('phone')} /></label></p>
      <p><label>{{QuoteRequestWords.QuantityLabel}} <input value={form.quantity} onChange={change('quantity')} /></label></p>
      <p><label>{{QuoteRequestWords.NoteLabel}} <textarea value={form.note} onChange={change('note')} /></label></p>
      <p hidden aria-hidden="true"><input tabIndex={-1} autoComplete="off" data-testid="{{QuoteRequestWords.Honeypot}}" value={form.{{QuoteRequestWords.Honeypot}}} onChange={change('{{QuoteRequestWords.Honeypot}}')} /></p>
{{QuoteBotScreens.ReactBox(bot)}}{{Line(terms, "      <p>", "</p>")}}      <button type="submit">{{QuoteRequestWords.Send}}</button>
      {message && <p role="alert">{message}</p>}
    </form>
  );
}

""";

    public static string ReactTest(string apiFolder, BotWidget? bot = null) => $$"""
import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { {{ReactApiName}} } from '../../{{apiFolder}}/{{ReactApiName}}';
import { {{ReactName}} } from '../{{ReactName}}';

const fill = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });

describe('{{ReactName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('posts the request with the product and thanks the visitor', async () => {
    const send = vi.spyOn({{ReactApiName}}, 'send').mockResolvedValue(undefined);
    render(<{{ReactName}} product="NM-B-14/2 - Building Wire" productKey={7} />);
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Title}}' }));
    fill('{{QuoteRequestWords.NameLabel}}', 'Ann Lee');
    fill('{{QuoteRequestWords.EmailLabel}}', 'ann@example.test');
    fill('{{QuoteRequestWords.QuantityLabel}}', '250');
{{QuoteBotScreens.ReactTestToken(bot)}}    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Send}}' }));
    expect(await screen.findByRole('status')).toHaveTextContent('{{SentLead}}ann@example.test.');
    expect(send).toHaveBeenCalledWith({ name: 'Ann Lee', company: '', email: 'ann@example.test', phone: '', product: 'NM-B-14/2 - Building Wire', productKey: '7', quantity: 250, note: ''{{QuoteBotScreens.ReactTestField(bot)}} });
  });

  it('asks for a name and an email, and for a whole quantity, before it posts', () => {
    const send = vi.spyOn({{ReactApiName}}, 'send').mockResolvedValue(undefined);
    render(<{{ReactName}} product="Wire" productKey={1} />);
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Title}}' }));
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Send}}' }));
    expect(screen.getByRole('alert')).toHaveTextContent('{{QuoteRequestWords.NeedContact}}');
    fill('{{QuoteRequestWords.NameLabel}}', 'Ann Lee');
    fill('{{QuoteRequestWords.EmailLabel}}', 'ann@example.test');
    fill('{{QuoteRequestWords.QuantityLabel}}', '2.5');
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Send}}' }));
    expect(screen.getByRole('alert')).toHaveTextContent('{{QuoteRequestWords.BadQuantity}}');
    expect(send).not.toHaveBeenCalled();
  });

  it('drops a request that fills the hidden field and still says thank you', async () => {
    const send = vi.spyOn({{ReactApiName}}, 'send').mockResolvedValue(undefined);
    render(<{{ReactName}} product="Wire" productKey={1} />);
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Title}}' }));
    fill('{{QuoteRequestWords.NameLabel}}', 'Bot');
    fill('{{QuoteRequestWords.EmailLabel}}', 'bot@example.test');
    fireEvent.change(screen.getByTestId('{{QuoteRequestWords.Honeypot}}'), { target: { value: 'http://spam.test' } });
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Send}}' }));
    expect(await screen.findByRole('status')).toBeTruthy();
    expect(send).not.toHaveBeenCalled();
  });

  it('shows the sentence of a refusal', async () => {
    vi.spyOn({{ReactApiName}}, 'send').mockRejectedValue(new Error('{"detail":"Too many messages from this address; try again in a minute."}'));
    render(<{{ReactName}} product="Wire" productKey={1} />);
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Title}}' }));
    fill('{{QuoteRequestWords.NameLabel}}', 'Ann Lee');
    fill('{{QuoteRequestWords.EmailLabel}}', 'ann@example.test');
{{QuoteBotScreens.ReactTestToken(bot)}}    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Send}}' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Too many messages');
  });
{{QuoteBotScreens.ReactTestMissing(bot)}}});

""";

    public static string AngularComponent(string path, BotWidget? bot = null, string siteKey = "", QuoteTerms? terms = null) => $$$"""
import { {{{QuoteBotScreens.AngularCoreImports(bot)}}} } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';

const emailPattern = /{{{QuoteRequestWords.EmailPattern}}}/;
const quantityPattern = /{{{QuoteRequestWords.QuantityPattern}}}/;
{{{QuoteBotScreens.AngularLoader(bot, siteKey)}}}
/** A button that opens the Request a Quote form of a product. The hidden {{{QuoteRequestWords.Honeypot}}} field is for scripts: a request that fills it is dropped without a word. */
@Component({
  selector: 'app-{{{AngularStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
<p role="status" *ngIf="sent">{{ sent }}</p>
<p *ngIf="!sent && !open"><button type="button" (click)="show()">{{{QuoteRequestWords.Title}}}</button></p>
<form *ngIf="!sent && open" aria-label="{{{QuoteRequestWords.Title}}}" (ngSubmit)="send()">
  <h3>{{{QuoteRequestWords.Title}}}</h3>
  <p><label>{{{QuoteRequestWords.NameLabel}}} <input name="name" [(ngModel)]="form.name" /></label></p>
  <p><label>{{{QuoteRequestWords.CompanyLabel}}} <input name="company" [(ngModel)]="form.company" /></label></p>
  <p><label>{{{QuoteRequestWords.EmailLabel}}} <input type="email" name="email" [(ngModel)]="form.email" /></label></p>
  <p><label>{{{QuoteRequestWords.PhoneLabel}}} <input name="phone" [(ngModel)]="form.phone" /></label></p>
  <p><label>{{{QuoteRequestWords.QuantityLabel}}} <input name="quantity" [(ngModel)]="form.quantity" /></label></p>
  <p><label>{{{QuoteRequestWords.NoteLabel}}} <textarea name="note" [(ngModel)]="form.note"></textarea></label></p>
  <p hidden aria-hidden="true"><input name="{{{QuoteRequestWords.Honeypot}}}" tabindex="-1" autocomplete="off" [(ngModel)]="form.{{{QuoteRequestWords.Honeypot}}}" /></p>
{{{QuoteBotScreens.AngularBox(bot)}}}{{{Line(terms, "  <p>", "</p>")}}}  <button type="submit">{{{QuoteRequestWords.Send}}}</button>
  <p role="alert" *ngIf="message">{{ message }}</p>
</form>
`,
})
export class {{{AngularClass}}} implements OnInit {
  @Input() product = '';
  @Input() productKey: number | string = '';
  @Input() startOpen = false;

  open = false;
  message = '';
  sent = '';
  form = { name: '', company: '', email: '', phone: '', quantity: '', note: '', {{{QuoteRequestWords.Honeypot}}}: '' };

  constructor(private http: HttpClient{{{QuoteBotScreens.AngularHost(bot)}}}) { }

  ngOnInit(): void {
    if (this.startOpen) {
      this.show();
    }
  }

  show(): void {
    this.open = true;{{{QuoteBotScreens.AngularShow(bot)}}}
  }

  send(): void {
    this.message = '';
    const email = this.form.email.trim();
    const quantity = this.form.quantity.trim();
    if (!this.form.name.trim() || !emailPattern.test(email)) {
      this.message = '{{{QuoteRequestWords.NeedContact}}}';
      return;
    }
    if (quantity && !quantityPattern.test(quantity)) {
      this.message = '{{{QuoteRequestWords.BadQuantity}}}';
      return;
    }
    const thanks = () => { this.sent = `{{{SentLead}}}${email}.`; };
    if (this.form.{{{QuoteRequestWords.Honeypot}}}) {
      thanks();
      return;
    }
{{{QuoteBotScreens.AngularToken(bot)}}}    const body = { name: this.form.name.trim(), company: this.form.company.trim(), email, phone: this.form.phone.trim(), product: this.product, productKey: String(this.productKey), quantity: quantity ? Number(quantity) : null, note: this.form.note.trim(){{{QuoteBotScreens.AngularTokenField(bot)}}} };
    this.http.post('{{{path}}}', body).subscribe({
      next: thanks,
      error: (error: HttpErrorResponse) => { this.message = error.error?.detail ?? error.error?.title ?? '{{{QuoteRequestWords.FailedText}}}'; },
    });
  }
}

""";

    public static string AngularSpec(string path, BotWidget? bot = null) => $$$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { {{{AngularClass}}} } from './{{{AngularStem}}}.component';

describe('{{{AngularClass}}}', () => {
  const create = async () => {
    await TestBed.configureTestingModule({ imports: [{{{AngularClass}}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{{AngularClass}}});
    fixture.componentInstance.product = 'NM-B-14/2 - Building Wire';
    fixture.componentInstance.productKey = 7;
    fixture.detectChanges();
    return fixture;
  };

  it('opens the form from the button', async () => {
    const fixture = await create();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('form')).toBeNull();
    (root.querySelector('button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(root.querySelector('form')).not.toBeNull();
  });

  it('posts the request with the product and thanks the visitor', async () => {
    const fixture = await create();
    const http = TestBed.inject(HttpTestingController);
    const form = fixture.componentInstance;
    form.form.name = 'Ann Lee';
    form.form.email = 'ann@example.test';
    form.form.quantity = '250';
{{{QuoteBotScreens.AngularSpecToken(bot)}}}    form.send();
    const call = http.expectOne('{{{path}}}');
    expect(call.request.body).toEqual({ name: 'Ann Lee', company: '', email: 'ann@example.test', phone: '', product: 'NM-B-14/2 - Building Wire', productKey: '7', quantity: 250, note: ''{{{QuoteBotScreens.AngularSpecField(bot)}}} });
    call.flush(null, { status: 202, statusText: 'Accepted' });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('{{{SentLead}}}ann@example.test.');
  });

  it('asks for a name and an email, and for a whole quantity, before it posts', async () => {
    const fixture = await create();
    const http = TestBed.inject(HttpTestingController);
    const form = fixture.componentInstance;
    form.send();
    expect(form.message).toBe('{{{QuoteRequestWords.NeedContact}}}');
    form.form.name = 'Ann Lee';
    form.form.email = 'ann@example.test';
    form.form.quantity = '2.5';
    form.send();
    expect(form.message).toBe('{{{QuoteRequestWords.BadQuantity}}}');
    http.expectNone('{{{path}}}');
  });

  it('drops a request that fills the hidden field and still says thank you', async () => {
    const fixture = await create();
    const http = TestBed.inject(HttpTestingController);
    const form = fixture.componentInstance;
    form.form.name = 'Bot';
    form.form.email = 'bot@example.test';
    form.form.{{{QuoteRequestWords.Honeypot}}} = 'http://spam.test';
    form.send();
    expect(form.sent).toContain('bot@example.test');
    http.expectNone('{{{path}}}');
  });

  it('shows the sentence of a refusal', async () => {
    const fixture = await create();
    const http = TestBed.inject(HttpTestingController);
    const form = fixture.componentInstance;
    form.form.name = 'Ann Lee';
    form.form.email = 'ann@example.test';
{{{QuoteBotScreens.AngularSpecToken(bot)}}}    form.send();
    http.expectOne('{{{path}}}').flush({ detail: 'Too many messages from this address; try again in a minute.' }, { status: 429, statusText: 'Too Many Requests' });
    expect(form.message).toContain('Too many messages');
  });
{{{QuoteBotScreens.AngularSpecMissing(bot, path)}}}});

""";

    public static string BlazorComponent(string path, BotWidget? bot = null, string siteKey = "", QuoteTerms? terms = null) => $$"""
@using System.Net.Http.Json
@using System.Text.Json
@using System.Text.RegularExpressions
@inject HttpClient Http
{{QuoteBotScreens.BlazorInject(bot)}}
@if (Sent is not null)
{
    <p role="status">@Sent</p>
}
else if (!IsOpen)
{
    <p><button type="button" @onclick="() => IsOpen = true">{{QuoteRequestWords.Title}}</button></p>
}
else
{
    <form aria-label="{{QuoteRequestWords.Title}}" @onsubmit="SendAsync">
        <h3>{{QuoteRequestWords.Title}}</h3>
        <p><label>{{QuoteRequestWords.NameLabel}} <input @bind="Name" /></label></p>
        <p><label>{{QuoteRequestWords.CompanyLabel}} <input @bind="Company" /></label></p>
        <p><label>{{QuoteRequestWords.EmailLabel}} <input type="email" @bind="Email" /></label></p>
        <p><label>{{QuoteRequestWords.PhoneLabel}} <input @bind="Phone" /></label></p>
        <p><label>{{QuoteRequestWords.QuantityLabel}} <input @bind="Quantity" /></label></p>
        <p><label>{{QuoteRequestWords.NoteLabel}} <textarea @bind="Note"></textarea></label></p>
        <p hidden aria-hidden="true"><input name="{{QuoteRequestWords.Honeypot}}" tabindex="-1" autocomplete="off" @bind="Website" /></p>
{{QuoteBotScreens.BlazorBox(bot)}}{{Line(terms, "        <p>", "</p>")}}        <button type="submit">{{QuoteRequestWords.Send}}</button>
        @if (Message is not null)
        {
            <p role="alert">@Message</p>
        }
    </form>
}

@code {
    [Parameter] public string Product { get; set; } = "";
    [Parameter] public string ProductKey { get; set; } = "";
    [Parameter] public bool StartOpen { get; set; }

{{QuoteBotScreens.BlazorCode(bot, siteKey)}}    private bool IsOpen;
    private string? Sent, Message;

    protected override void OnInitialized() => IsOpen = StartOpen;

    private string Name = "", Company = "", Email = "", Phone = "", Quantity = "", Note = "", Website = "";

    /// <summary> The hidden field is for scripts: a request that fills it is dropped without a word. </summary>
    private async Task SendAsync()
    {
        Message = null;
        string email = Email.Trim(), quantity = Quantity.Trim();
        if (Name.Trim().Length == 0 || !Regex.IsMatch(email, @"{{QuoteRequestWords.EmailPattern}}"))
        {
            Message = "{{QuoteRequestWords.NeedContact}}";
            return;
        }
        if (quantity.Length > 0 && !Regex.IsMatch(quantity, "{{QuoteRequestWords.QuantityPattern}}"))
        {
            Message = "{{QuoteRequestWords.BadQuantity}}";
            return;
        }
        if (Website.Length == 0)
        {
            try
            {
{{QuoteBotScreens.BlazorToken(bot)}}                var response = await Http.PostAsJsonAsync("{{path}}", new Dictionary<string, object?>
                {
                    ["name"] = Name.Trim(), ["company"] = Company.Trim(), ["email"] = email, ["phone"] = Phone.Trim(), ["product"] = Product, ["productKey"] = ProductKey,
                    ["quantity"] = quantity.Length > 0 ? int.Parse(quantity) : null, ["note"] = Note.Trim(){{QuoteBotScreens.BlazorTokenField(bot)}},
                });
                if (!response.IsSuccessStatusCode)
                {
                    Message = await SentenceAsync(response);
                    return;
                }
            }
            catch (HttpRequestException)
            {
                Message = "{{QuoteRequestWords.FailedText}}";
                return;
            }
        }
        Sent = $"{{SentLead}}{email}.";
    }

    private static async Task<string> SentenceAsync(HttpResponseMessage response)
    {
        try
        {
            if (JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.TryGetProperty("detail", out var detail) && detail.GetString() is { Length: > 0 } sentence)
                return sentence;
        }
        catch (JsonException)
        {
        }
        return "{{QuoteRequestWords.FailedText}}";
    }
}

""";

    public static string BlazorTest(string ns, string path, BotWidget? bot = null) => $$"""
using Bunit;
using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using {{ns}}.Components;
using {{ns}}.Pages;

namespace {{ns}}.Tests;

[TestClass]
public class {{BlazorClass}}Tests : PageTestContext
{
    private IRenderedComponent<{{BlazorClass}}> Open()
    {
{{QuoteBotScreens.BlazorTestSetup(bot)}}        var form = Render<{{BlazorClass}}>(p => p.Add(x => x.Product, "NM-B-14/2 - Building Wire").Add(x => x.ProductKey, "7"));
        form.Find("button").Click();
        return form;
    }

    private static void Fill(IRenderedComponent<{{BlazorClass}}> form, string name, string email, string quantity = "")
    {
        form.FindAll("input")[0].Change(name);
        form.FindAll("input")[2].Change(email);
        form.FindAll("input")[4].Change(quantity);
    }

    [TestMethod]
    public void Posts_the_request_with_the_product_and_thanks_the_visitor()
    {
        var form = Open();
        Fill(form, "Ann Lee", "ann@example.test", "250");
        form.Find("form").Submit();
        form.WaitForAssertion(() => StringAssert.Contains(form.Markup, "{{SentLead}}ann@example.test."));
        var posted = Api.Requests.Single(r => r.Method == HttpMethod.Post && r.Path == "{{path}}");
        StringAssert.Contains(posted.Body, "\"email\":\"ann@example.test\"");
        StringAssert.Contains(posted.Body, "\"productKey\":\"7\"");
        StringAssert.Contains(posted.Body, "\"quantity\":250");{{QuoteBotScreens.BlazorTestField(bot)}}
    }
{{QuoteBotScreens.BlazorTestMissing(bot)}}
    [TestMethod]
    public void Opens_the_form_with_the_product_of_a_link()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/{{LinkPath}}?product=NM-B-14%2F2%20-%20Building%20Wire&key=7");
        var page = Render<{{BlazorPage}}>();
        StringAssert.Contains(page.Markup, "NM-B-14/2 - Building Wire");
        Assert.AreEqual(1, page.FindAll("form").Count, "the form is open");
    }

    [TestMethod]
    public void Asks_for_a_name_and_an_email_and_a_whole_quantity_before_it_posts()
    {
        var form = Open();
        form.Find("form").Submit();
        StringAssert.Contains(form.Markup, "{{QuoteRequestWords.NeedContact}}");
        Fill(form, "Ann Lee", "ann@example.test", "2.5");
        form.Find("form").Submit();
        StringAssert.Contains(form.Markup, "{{QuoteRequestWords.BadQuantity}}");
        Assert.IsFalse(Api.Requests.Any(r => r.Method == HttpMethod.Post));
    }

    [TestMethod]
    public void Drops_a_request_that_fills_the_hidden_field_and_still_says_thank_you()
    {
        var form = Open();
        Fill(form, "Bot", "bot@example.test");
        form.FindAll("input")[5].Change("http://spam.test");
        form.Find("form").Submit();
        form.WaitForAssertion(() => StringAssert.Contains(form.Markup, "{{SentLead}}bot@example.test."));
        Assert.IsFalse(Api.Requests.Any(r => r.Method == HttpMethod.Post));
    }

    [TestMethod]
    public void Shows_a_refusal_of_the_server()
    {
        Api.FailWrite(HttpMethod.Post, "{{path}}", HttpStatusCode.TooManyRequests);
        var form = Open();
        Fill(form, "Ann Lee", "ann@example.test");
        form.Find("form").Submit();
        form.WaitForAssertion(() => StringAssert.Contains(form.Markup, "{{QuoteRequestWords.FailedText}}"));
    }
}

""";
}
