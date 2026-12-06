namespace CodeGenNew.Core.Quoting;

/// <summary> The Request a Quote block of the product page (<c>QuoteRequestTable</c>) in React, Angular and Blazor: a button that opens a form, a check of the same three rules in each, and a post to the collect route of the inbound table. </summary>
public static class QuoteRequestScreens
{
    public const string ReactApiName = "quoteRequestApi";
    public const string ReactName = "RequestQuote";
    public const string AngularStem = "request-quote";
    public const string AngularClass = "RequestQuoteComponent";
    public const string BlazorClass = "RequestQuote";

    private const string SentLead = QuoteRequestWords.SentText;

    public static string ReactApi(string path) => $$"""
import { request } from './client';

export type QuoteRequestBody = { name: string; company: string; email: string; phone: string; product: string; productKey: string; quantity: number | null; note: string };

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

    public static string ReactComponent(string apiFolder) => $$"""
import { useState } from 'react';
import { {{ReactApiName}}, quoteProblem } from '../{{apiFolder}}/{{ReactApiName}}';

const emailPattern = /{{QuoteRequestWords.EmailPattern}}/;
const quantityPattern = /{{QuoteRequestWords.QuantityPattern}}/;
const empty = { name: '', company: '', email: '', phone: '', quantity: '', note: '', {{QuoteRequestWords.Honeypot}}: '' };

/** A button that opens the Request a Quote form of a product. The hidden {{QuoteRequestWords.Honeypot}} field is for scripts: a request that fills it is dropped without a word. */
export function {{ReactName}}({ product, productKey }: { product: string; productKey: number | string }) {
  const [open, setOpen] = useState(false);
  const [form, setForm] = useState(empty);
  const [message, setMessage] = useState('');
  const [sent, setSent] = useState('');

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
        await {{ReactApiName}}.send({ name: form.name.trim(), company: form.company.trim(), email, phone: form.phone.trim(), product, productKey: String(productKey), quantity: quantity ? Number(quantity) : null, note: form.note.trim() });
      }
      setSent(`{{SentLead}}${email}.`);
    } catch (error) {
      setMessage(quoteProblem(error) || '{{QuoteRequestWords.FailedText}}');
    }
  };

  if (sent) return <p role="status">{sent}</p>;
  if (!open) return <p><button type="button" onClick={() => setOpen(true)}>{{QuoteRequestWords.Title}}</button></p>;
  return (
    <form aria-label="{{QuoteRequestWords.Title}}" onSubmit={send}>
      <h3>{{QuoteRequestWords.Title}}</h3>
      <p><label>{{QuoteRequestWords.NameLabel}} <input value={form.name} onChange={change('name')} /></label></p>
      <p><label>{{QuoteRequestWords.CompanyLabel}} <input value={form.company} onChange={change('company')} /></label></p>
      <p><label>{{QuoteRequestWords.EmailLabel}} <input type="email" value={form.email} onChange={change('email')} /></label></p>
      <p><label>{{QuoteRequestWords.PhoneLabel}} <input value={form.phone} onChange={change('phone')} /></label></p>
      <p><label>{{QuoteRequestWords.QuantityLabel}} <input value={form.quantity} onChange={change('quantity')} /></label></p>
      <p><label>{{QuoteRequestWords.NoteLabel}} <textarea value={form.note} onChange={change('note')} /></label></p>
      <p hidden aria-hidden="true"><input tabIndex={-1} autoComplete="off" data-testid="{{QuoteRequestWords.Honeypot}}" value={form.{{QuoteRequestWords.Honeypot}}} onChange={change('{{QuoteRequestWords.Honeypot}}')} /></p>
      <button type="submit">{{QuoteRequestWords.Send}}</button>
      {message && <p role="alert">{message}</p>}
    </form>
  );
}

""";

    public static string ReactTest(string apiFolder) => $$"""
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
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Send}}' }));
    expect(await screen.findByRole('status')).toHaveTextContent('{{SentLead}}ann@example.test.');
    expect(send).toHaveBeenCalledWith({ name: 'Ann Lee', company: '', email: 'ann@example.test', phone: '', product: 'NM-B-14/2 - Building Wire', productKey: '7', quantity: 250, note: '' });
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
    fireEvent.click(screen.getByRole('button', { name: '{{QuoteRequestWords.Send}}' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Too many messages');
  });
});

""";

    public static string AngularComponent(string path) => $$$"""
import { ChangeDetectionStrategy, Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';

const emailPattern = /{{{QuoteRequestWords.EmailPattern}}}/;
const quantityPattern = /{{{QuoteRequestWords.QuantityPattern}}}/;

/** A button that opens the Request a Quote form of a product. The hidden {{{QuoteRequestWords.Honeypot}}} field is for scripts: a request that fills it is dropped without a word. */
@Component({
  selector: 'app-{{{AngularStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
<p role="status" *ngIf="sent">{{ sent }}</p>
<p *ngIf="!sent && !open"><button type="button" (click)="open = true">{{{QuoteRequestWords.Title}}}</button></p>
<form *ngIf="!sent && open" aria-label="{{{QuoteRequestWords.Title}}}" (ngSubmit)="send()">
  <h3>{{{QuoteRequestWords.Title}}}</h3>
  <p><label>{{{QuoteRequestWords.NameLabel}}} <input name="name" [(ngModel)]="form.name" /></label></p>
  <p><label>{{{QuoteRequestWords.CompanyLabel}}} <input name="company" [(ngModel)]="form.company" /></label></p>
  <p><label>{{{QuoteRequestWords.EmailLabel}}} <input type="email" name="email" [(ngModel)]="form.email" /></label></p>
  <p><label>{{{QuoteRequestWords.PhoneLabel}}} <input name="phone" [(ngModel)]="form.phone" /></label></p>
  <p><label>{{{QuoteRequestWords.QuantityLabel}}} <input name="quantity" [(ngModel)]="form.quantity" /></label></p>
  <p><label>{{{QuoteRequestWords.NoteLabel}}} <textarea name="note" [(ngModel)]="form.note"></textarea></label></p>
  <p hidden aria-hidden="true"><input name="{{{QuoteRequestWords.Honeypot}}}" tabindex="-1" autocomplete="off" [(ngModel)]="form.{{{QuoteRequestWords.Honeypot}}}" /></p>
  <button type="submit">{{{QuoteRequestWords.Send}}}</button>
  <p role="alert" *ngIf="message">{{ message }}</p>
</form>
`,
})
export class {{{AngularClass}}} {
  @Input() product = '';
  @Input() productKey: number | string = '';

  open = false;
  message = '';
  sent = '';
  form = { name: '', company: '', email: '', phone: '', quantity: '', note: '', {{{QuoteRequestWords.Honeypot}}}: '' };

  constructor(private http: HttpClient) { }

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
    const body = { name: this.form.name.trim(), company: this.form.company.trim(), email, phone: this.form.phone.trim(), product: this.product, productKey: String(this.productKey), quantity: quantity ? Number(quantity) : null, note: this.form.note.trim() };
    this.http.post('{{{path}}}', body).subscribe({
      next: thanks,
      error: (error: HttpErrorResponse) => { this.message = error.error?.detail ?? error.error?.title ?? '{{{QuoteRequestWords.FailedText}}}'; },
    });
  }
}

""";

    public static string AngularSpec(string path) => $$$"""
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
    form.send();
    const call = http.expectOne('{{{path}}}');
    expect(call.request.body).toEqual({ name: 'Ann Lee', company: '', email: 'ann@example.test', phone: '', product: 'NM-B-14/2 - Building Wire', productKey: '7', quantity: 250, note: '' });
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
    form.send();
    http.expectOne('{{{path}}}').flush({ detail: 'Too many messages from this address; try again in a minute.' }, { status: 429, statusText: 'Too Many Requests' });
    expect(form.message).toContain('Too many messages');
  });
});

""";

    public static string BlazorComponent(string path) => $$"""
@using System.Net.Http.Json
@using System.Text.Json
@using System.Text.RegularExpressions
@inject HttpClient Http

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
        <button type="submit">{{QuoteRequestWords.Send}}</button>
        @if (Message is not null)
        {
            <p role="alert">@Message</p>
        }
    </form>
}

@code {
    [Parameter] public string Product { get; set; } = "";
    [Parameter] public string ProductKey { get; set; } = "";

    private bool IsOpen;
    private string? Sent, Message;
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
                var response = await Http.PostAsJsonAsync("{{path}}", new Dictionary<string, object?>
                {
                    ["name"] = Name.Trim(), ["company"] = Company.Trim(), ["email"] = email, ["phone"] = Phone.Trim(), ["product"] = Product, ["productKey"] = ProductKey,
                    ["quantity"] = quantity.Length > 0 ? int.Parse(quantity) : null, ["note"] = Note.Trim(),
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

    public static string BlazorTest(string ns, string path) => $$"""
using Bunit;
using System.Net;
using {{ns}}.Components;

namespace {{ns}}.Tests;

[TestClass]
public class {{BlazorClass}}Tests : PageTestContext
{
    private IRenderedComponent<{{BlazorClass}}> Open()
    {
        var form = Render<{{BlazorClass}}>(p => p.Add(x => x.Product, "NM-B-14/2 - Building Wire").Add(x => x.ProductKey, "7"));
        form.Find("button").Click();
        return form;
    }

    private static void Fill(IRenderedComponent<{{BlazorClass}}> form, string name, string email, string quantity = "")
    {
        var inputs = form.FindAll("input");
        inputs[0].Change(name);
        inputs[2].Change(email);
        inputs[4].Change(quantity);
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
        StringAssert.Contains(posted.Body, "\"quantity\":250");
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
