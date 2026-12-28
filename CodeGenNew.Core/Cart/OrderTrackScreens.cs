namespace CodeGenNew.Core.Cart;

/// <summary> The guest Track Order page of the web front ends (<c>OrderTrackEmail</c>): the order number and the email, and what <c>GET /api/order-track</c> answers. Open to anyone, in React, Angular and Blazor. </summary>
public static class OrderTrackScreens
{
    public const string Path = "track-order";
    public const string Title = "Track Order";
    public const string NumberLabel = "Order number";
    public const string EmailLabel = "Email";
    public const string Button = "Track";
    public const string StatusLabel = "Status";
    public const string PlacedLabel = "Placed";
    public const string LinesLabel = "Lines";
    public const string ShipmentsLabel = "Shipments";
    public const string FailedText = "The order could not be looked up.";
    public const string TrackLink = "Track the package";

    public const string ReactApiName = "orderTrackApi";
    public const string ReactPageName = "TrackOrderPage";
    public const string AngularStem = "track-order";
    public const string AngularClass = "TrackOrderComponent";
    public const string BlazorPage = "TrackOrder";
    public const string BlazorClient = "OrderTrackClient";

    private const string Answer = "{ number: string; status: string | null; placedOn: string | null; currency: string | null; total: number | null; lines: { description: string | null; quantity: number; unitPrice: number }[]; shipments: { status: string | null; carrier: string | null; tracking: string | null; trackingUrl: string | null; shippedOn: string | null }[] }";
    private const string TestAnswer = "{ number: '7', status: 'shipped', placedOn: '2026-11-20T09:30:00', currency: 'USD', total: 40, lines: [{ description: 'Wire 12 AWG', quantity: 20, unitPrice: 1.5 }], shipments: [{ status: 'shipped', carrier: 'UPS', tracking: '1Z999', trackingUrl: 'https://track.example.test/?n=1Z999', shippedOn: null }] }";

    public static string ReactApi() => $$"""
import { request } from './client';

export type TrackedOrder = {{Answer}};

/** Guest order tracking: the order is found by its number and the email of its customer. */
export const {{ReactApiName}} = {
  track: (number: string, email: string) => request<TrackedOrder>(`{{OrderTrackWords.Path}}?${new URLSearchParams({ {{OrderTrackWords.NumberParameter}}: number, {{OrderTrackWords.EmailParameter}}: email })}`),
};

/** The sentence of a refusal: the API's problem detail, else the error's text. */
export function trackProblem(error: unknown): string {
  const text = error instanceof Error ? error.message : String(error);
  try {
    const body = JSON.parse(text) as { detail?: string; title?: string };
    return body.detail ?? body.title ?? text;
  } catch {
    return text;
  }
}

""";

    public static string ReactPage(string apiFolder) => $$"""
import { useState } from 'react';
import { {{ReactApiName}}, trackProblem } from '../{{apiFolder}}/{{ReactApiName}}';
import type { TrackedOrder } from '../{{apiFolder}}/{{ReactApiName}}';

/** A guest gives an order number and the email of its customer and sees the order, its lines and its shipments. */
export function {{ReactPageName}}() {
  const [number, setNumber] = useState('');
  const [email, setEmail] = useState('');
  const [order, setOrder] = useState<TrackedOrder | null>(null);
  const [message, setMessage] = useState('');

  const track = async (event: { preventDefault: () => void }) => {
    event.preventDefault();
    setMessage('');
    setOrder(null);
    try {
      setOrder(await {{ReactApiName}}.track(number.trim(), email.trim()));
    } catch (error) {
      setMessage(trackProblem(error) || '{{FailedText}}');
    }
  };

  return (
    <section aria-label="{{Title}}">
      <h1>{{Title}}</h1>
      <form onSubmit={track}>
        <p><label>{{NumberLabel}} <input value={number} onChange={(event) => setNumber(event.target.value)} /></label></p>
        <p><label>{{EmailLabel}} <input type="email" value={email} onChange={(event) => setEmail(event.target.value)} /></label></p>
        <button type="submit">{{Button}}</button>
      </form>
      {message && <p role="alert">{message}</p>}
      {order && (
        <div>
          <h2>#{order.number}</h2>
          <p>{{StatusLabel}}: {order.status}</p>
          {order.placedOn && <p>{{PlacedLabel}}: {order.placedOn.includes('T00:00:00') ? order.placedOn.slice(0, 10) : new Date(order.placedOn.replace('Z', '') + 'Z').toLocaleDateString('en-CA')}</p>}
          <h3>{{LinesLabel}}</h3>
          <ul>
            {order.lines.map((line, index) => <li key={index}>{line.description} x {line.quantity} @ {line.unitPrice.toFixed(2)}</li>)}
          </ul>
          {order.shipments.length > 0 && <h3>{{ShipmentsLabel}}</h3>}
          <ul>
            {order.shipments.map((sent, index) => (
              <li key={index}>{sent.status} {sent.carrier} {sent.tracking} {sent.trackingUrl && <a href={sent.trackingUrl}>{{TrackLink}}</a>}</li>
            ))}
          </ul>
        </div>
      )}
    </section>
  );
}

""";

    public static string ReactTest(string apiFolder) => $$"""
import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { {{ReactApiName}} } from '../../{{apiFolder}}/{{ReactApiName}}';
import { {{ReactPageName}} } from '../{{ReactPageName}}';

describe('{{ReactPageName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('asks for the number and the email and shows the order with its shipment', async () => {
    const read = vi.spyOn({{ReactApiName}}, 'track').mockResolvedValue({{TestAnswer}} as never);
    render(<{{ReactPageName}} />);
    fireEvent.change(screen.getByLabelText('{{NumberLabel}}'), { target: { value: '7' } });
    fireEvent.change(screen.getByLabelText('{{EmailLabel}}'), { target: { value: 'ann@example.test' } });
    fireEvent.click(screen.getByRole('button', { name: '{{Button}}' }));
    expect(await screen.findByText('#7')).toBeTruthy();
    expect(read).toHaveBeenCalledWith('7', 'ann@example.test');
    expect(screen.getByText('{{TrackLink}}')).toHaveAttribute('href', 'https://track.example.test/?n=1Z999');
  });

  it('shows the sentence of a refusal', async () => {
    vi.spyOn({{ReactApiName}}, 'track').mockRejectedValue(new Error('{"detail":"No order matches that number and email."}'));
    render(<{{ReactPageName}} />);
    fireEvent.click(screen.getByRole('button', { name: '{{Button}}' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('No order matches that number and email.');
  });
});

""";

    public static string AngularComponent() => $$$"""
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';

type TrackedOrder = {{{Answer}}};

@Component({
  selector: 'app-{{{AngularStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
<section aria-label="{{{Title}}}">
  <h1>{{{Title}}}</h1>
  <form (ngSubmit)="track()">
    <p><label>{{{NumberLabel}}} <input name="number" [(ngModel)]="number" /></label></p>
    <p><label>{{{EmailLabel}}} <input name="email" type="email" [(ngModel)]="email" /></label></p>
    <button type="submit">{{{Button}}}</button>
  </form>
  <p role="alert" *ngIf="message">{{ message }}</p>
  <div *ngIf="order">
    <h2>#{{ order.number }}</h2>
    <p>{{{StatusLabel}}}: {{ order.status }}</p>
    <p *ngIf="order.placedOn">{{{PlacedLabel}}}: {{ (order.placedOn && !order.placedOn.includes('T00:00:00') ? order.placedOn.replace('Z', '') + 'Z' : order.placedOn) | date: 'yyyy-MM-dd' }}</p>
    <h3>{{{LinesLabel}}}</h3>
    <ul><li *ngFor="let line of order.lines">{{ line.description }} x {{ line.quantity }} @ {{ line.unitPrice.toFixed(2) }}</li></ul>
    <h3 *ngIf="order.shipments.length > 0">{{{ShipmentsLabel}}}</h3>
    <ul><li *ngFor="let sent of order.shipments">{{ sent.status }} {{ sent.carrier }} {{ sent.tracking }} <a *ngIf="sent.trackingUrl" [href]="sent.trackingUrl">{{{TrackLink}}}</a></li></ul>
  </div>
</section>
`,
})
export class {{{AngularClass}}} {
  number = '';
  email = '';
  order: TrackedOrder | null = null;
  message = '';

  constructor(private http: HttpClient) { }

  track(): void {
    this.message = '';
    this.order = null;
    this.http.get<TrackedOrder>('{{{OrderTrackWords.Path}}}', { params: { {{{OrderTrackWords.NumberParameter}}}: this.number.trim(), {{{OrderTrackWords.EmailParameter}}}: this.email.trim() } }).subscribe({
      next: (found) => { this.order = found; },
      error: (error: HttpErrorResponse) => { this.message = error.error?.detail ?? '{{{FailedText}}}'; }
    });
  }
}

""";

    public static string AngularSpec() => $$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { {{AngularClass}} } from './{{AngularStem}}.component';

describe('{{AngularClass}}', () => {
  it('sends the number and the email and shows the order with its shipment', async () => {
    await TestBed.configureTestingModule({ imports: [{{AngularClass}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{AngularClass}});
    const http = TestBed.inject(HttpTestingController);
    fixture.componentInstance.number = '7';
    fixture.componentInstance.email = 'ann@example.test';
    fixture.componentInstance.track();
    http.expectOne((r) => r.url === '{{OrderTrackWords.Path}}' && r.params.get('{{OrderTrackWords.NumberParameter}}') === '7' && r.params.get('{{OrderTrackWords.EmailParameter}}') === 'ann@example.test').flush({{TestAnswer}});
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('#7');
    expect(root.querySelector('a[href="https://track.example.test/?n=1Z999"]')).not.toBeNull();
  });

  it('shows the sentence of a refusal', async () => {
    await TestBed.configureTestingModule({ imports: [{{AngularClass}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{AngularClass}});
    const http = TestBed.inject(HttpTestingController);
    fixture.componentInstance.track();
    http.expectOne((r) => r.url === '{{OrderTrackWords.Path}}').flush({ detail: 'No order matches that number and email.' }, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No order matches that number and email.');
  });
});

""";

    public static string BlazorClientText(string ns) => $$"""
using System.Text.Json;

namespace {{ns}}.Services;

/// <summary> The guest order lookup: a refusal is thrown as an <see cref="ApiException"/> that holds the API's own sentence. </summary>
public class {{BlazorClient}}(HttpClient http)
{
    public async Task<JsonElement> TrackAsync(string number, string email)
    {
        var response = await http.GetAsync($"{{OrderTrackWords.Path}}?{{OrderTrackWords.NumberParameter}}={Uri.EscapeDataString(number)}&{{OrderTrackWords.EmailParameter}}={Uri.EscapeDataString(email)}");
        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync();
            string text = $"{(int)response.StatusCode} {response.ReasonPhrase}";
            try
            {
                if (JsonDocument.Parse(body).RootElement.TryGetProperty("detail", out var detail) && detail.GetString() is { Length: > 0 } sentence)
                    text = sentence;
            }
            catch (JsonException)
            {
            }
            throw new ApiException((int)response.StatusCode, text);
        }
        return await response.ReadAsync<JsonElement>();
    }
}

""";

    public static string BlazorPageText(string ns) => $$"""
@page "/{{Path}}"
@using {{ns}}.Services
@using System.Text.Json
@inject {{BlazorClient}} Client

<PageTitle>{{Title}}</PageTitle>

<section aria-label="{{Title}}">
    <h1>{{Title}}</h1>
    <form @onsubmit="TrackAsync">
        <p><label>{{NumberLabel}} <input @bind="Number" /></label></p>
        <p><label>{{EmailLabel}} <input type="email" @bind="Email" /></label></p>
        <button type="submit">{{Button}}</button>
    </form>
    @if (Message is not null)
    {
        <p role="alert">@Message</p>
    }
    @if (Order is { } order)
    {
        <div>
            <h2>#@order.GetProperty("number").GetString()</h2>
            <p>{{StatusLabel}}: @Text(order, "status")</p>
            <p>{{PlacedLabel}}: @Text(order, "placedOn")</p>
            <h3>{{LinesLabel}}</h3>
            <ul>
                @foreach (var line in order.GetProperty("lines").EnumerateArray())
                {
                    <li>@Text(line, "description") x @line.GetProperty("quantity").GetDecimal() @@ @line.GetProperty("unitPrice").GetDecimal().ToString("0.00")</li>
                }
            </ul>
            @if (order.GetProperty("shipments").GetArrayLength() > 0)
            {
                <h3>{{ShipmentsLabel}}</h3>
            }
            <ul>
                @foreach (var sent in order.GetProperty("shipments").EnumerateArray())
                {
                    <li>@Text(sent, "status") @Text(sent, "carrier") @Text(sent, "tracking") @if (Text(sent, "trackingUrl") is { Length: > 0 } url) { <a href="@url">{{TrackLink}}</a> }</li>
                }
            </ul>
        </div>
    }
</section>

@code {
    private string Number = "", Email = "";
    private JsonElement? Order;
    private string? Message;

    // a time of day means the moment was stamped in UTC; midnight is a typed day
    private static string Day(string text) => DateTime.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var at)
        ? (at.TimeOfDay == TimeSpan.Zero ? at : at.ToLocalTime()).ToString("yyyy-MM-dd") : text;

    private static string Text(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? (name == "placedOn" ? Day(value.GetString()!) : value.GetString() ?? "") : "";

    private async Task TrackAsync()
    {
        Message = null;
        Order = null;
        try
        {
            Order = await Client.TrackAsync(Number.Trim(), Email.Trim());
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException)
        {
            Message = ex is ApiException ? ex.Message : "{{FailedText}}";
        }
    }
}

""";

    public static string BlazorTestText(string ns) => $$"""
using Bunit;
using {{ns}}.Pages;
using {{ns}}.Services;

namespace {{ns}}.Tests;

[TestClass]
public class {{BlazorPage}}Tests : PageTestContext
{
    [TestMethod]
    public void Shows_the_order_and_its_shipment_for_the_number_and_the_email()
    {
        Api.Answer("/{{OrderTrackWords.Route}}", "{ \"number\": \"7\", \"status\": \"shipped\", \"placedOn\": \"2026-11-20T09:30:00\", \"currency\": \"USD\", \"total\": 40, \"lines\": [{ \"description\": \"Wire 12 AWG\", \"quantity\": 20, \"unitPrice\": 1.5 }], \"shipments\": [{ \"status\": \"shipped\", \"carrier\": \"UPS\", \"tracking\": \"1Z999\", \"trackingUrl\": \"https://track.example.test/?n=1Z999\", \"shippedOn\": null }] }");
        var page = Render<{{BlazorPage}}>();
        page.FindAll("input")[0].Change("7");
        page.FindAll("input")[1].Change("ann@example.test");
        page.Find("form").Submit();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Wire 12 AWG"));
        StringAssert.Contains(page.Markup, "href=\"https://track.example.test/?n=1Z999\"");
        Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains("number=7") && r.Path.Contains("email=ann%40example.test")));
    }
}

""";
}
