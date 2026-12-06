namespace CodeGenNew.Core.Cart;

/// <summary> The Contact Us page of the web front ends (<c>BranchTables</c>, <c>SupportMessageTable</c>): the branches with their address, hours, phone and map link, and the form that sends a support message.
/// Open to anyone, in React, Angular and Blazor. The form is drawn only when the API says a message may be sent. </summary>
public static class ContactScreens
{
    public const string Path = "contact";
    public const string Title = "Contact Us";
    public const string NameLabel = "Name";
    public const string EmailLabel = "Email";
    public const string SubjectLabel = "Subject";
    public const string MessageLabel = "Message";
    public const string Button = "Send";
    public const string HoursLabel = "Hours";
    public const string PhoneLabel = "Phone";
    public const string DirectionsLink = "Get Directions";
    public const string SentText = "Thank you. Your message was sent.";
    public const string FailedText = "The message could not be sent.";
    public const string LoadFailedText = "The branches could not be loaded.";

    public const string ReactApiName = "contactApi";
    public const string ReactPageName = "ContactPage";
    public const string AngularStem = "contact";
    public const string AngularClass = "ContactComponent";
    public const string BlazorPage = "Contact";
    public const string BlazorClient = "ContactClient";

    private const string Answer = "{ branches: { name: string | null; address: string | null; hours: string | null; phone: string | null; email: string | null; mapUrl: string | null }[]; canMessage: boolean }";
    private const string TestAnswer = "{ branches: [{ name: 'Dallas', address: '1 Main St', hours: '7 to 5', phone: '555-0100', email: 'dallas@example.test', mapUrl: 'https://maps.example.test/dallas' }], canMessage: true }";

    public static string ReactApi() => $$"""
import { request } from './client';

export type ContactView = {{Answer}};
export type ContactMessage = { name?: string; email: string; subject?: string; message: string };

/** Contact Us: the branches, and the form that sends a support message. Neither needs a sign-in. */
export const {{ReactApiName}} = {
  read: () => request<ContactView>('{{ContactWords.Path}}'),
  send: (message: ContactMessage) => request<{ {{ContactWords.Received}}: boolean }>('{{ContactWords.Path}}', { method: 'POST', body: JSON.stringify(message) }),
};

/** The sentence of a refusal: the API's problem detail, else the error's text. */
export function contactProblem(error: unknown): string {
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
import { useEffect, useState } from 'react';
import { {{ReactApiName}}, contactProblem } from '../{{apiFolder}}/{{ReactApiName}}';
import type { ContactView } from '../{{apiFolder}}/{{ReactApiName}}';

/** The branches with their address, hours, phone and map link, and a form that sends a message to the support table. */
export function {{ReactPageName}}() {
  const [view, setView] = useState<ContactView | null>(null);
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [subject, setSubject] = useState('');
  const [message, setMessage] = useState('');
  const [note, setNote] = useState('');
  const [failed, setFailed] = useState('');

  useEffect(() => {
    {{ReactApiName}}.read().then(setView).catch(() => setFailed('{{LoadFailedText}}'));
  }, []);

  const send = async (event: { preventDefault: () => void }) => {
    event.preventDefault();
    setNote('');
    setFailed('');
    try {
      await {{ReactApiName}}.send({ name: name.trim() || undefined, email: email.trim(), subject: subject.trim() || undefined, message: message.trim() });
      setNote('{{SentText}}');
      setMessage('');
      setSubject('');
    } catch (error) {
      setFailed(contactProblem(error) || '{{FailedText}}');
    }
  };

  return (
    <section aria-label="{{Title}}">
      <h1>{{Title}}</h1>
      {view?.branches.map((branch, index) => (
        <div key={index}>
          <h2>{branch.name}</h2>
          {branch.address && <p>{branch.address}</p>}
          {branch.hours && <p>{{HoursLabel}}: {branch.hours}</p>}
          {branch.phone && <p>{{PhoneLabel}}: {branch.phone}</p>}
          {branch.email && <p><a href={`mailto:${branch.email}`}>{branch.email}</a></p>}
          {branch.mapUrl && <p><a href={branch.mapUrl}>{{DirectionsLink}}</a></p>}
        </div>
      ))}
      {view?.canMessage && (
        <form onSubmit={send}>
          <p><label>{{NameLabel}} <input value={name} onChange={(event) => setName(event.target.value)} /></label></p>
          <p><label>{{EmailLabel}} <input type="email" value={email} onChange={(event) => setEmail(event.target.value)} /></label></p>
          <p><label>{{SubjectLabel}} <input value={subject} onChange={(event) => setSubject(event.target.value)} /></label></p>
          <p><label>{{MessageLabel}} <textarea value={message} onChange={(event) => setMessage(event.target.value)} /></label></p>
          <button type="submit">{{Button}}</button>
        </form>
      )}
      {note && <p role="status">{note}</p>}
      {failed && <p role="alert">{failed}</p>}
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

  it('lists the branches with a map link and sends the message', async () => {
    vi.spyOn({{ReactApiName}}, 'read').mockResolvedValue({{TestAnswer}} as never);
    const send = vi.spyOn({{ReactApiName}}, 'send').mockResolvedValue({ received: true } as never);
    render(<{{ReactPageName}} />);
    expect(await screen.findByText('Dallas')).toBeTruthy();
    expect(screen.getByText('{{DirectionsLink}}')).toHaveAttribute('href', 'https://maps.example.test/dallas');
    fireEvent.change(screen.getByLabelText('{{EmailLabel}}'), { target: { value: 'ann@example.test' } });
    fireEvent.change(screen.getByLabelText('{{MessageLabel}}'), { target: { value: 'Hello' } });
    fireEvent.click(screen.getByRole('button', { name: '{{Button}}' }));
    expect(await screen.findByText('{{SentText}}')).toBeTruthy();
    expect(send).toHaveBeenCalledWith({ name: undefined, email: 'ann@example.test', subject: undefined, message: 'Hello' });
  });

  it('shows the sentence of a refusal', async () => {
    vi.spyOn({{ReactApiName}}, 'read').mockResolvedValue({{TestAnswer}} as never);
    vi.spyOn({{ReactApiName}}, 'send').mockRejectedValue(new Error('{"detail":"Message is required."}'));
    render(<{{ReactPageName}} />);
    await screen.findByText('Dallas');
    fireEvent.click(screen.getByRole('button', { name: '{{Button}}' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Message is required.');
  });
});

""";

    public static string AngularComponent() => $$$"""
import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';

type ContactView = {{{Answer}}};

@Component({
  selector: 'app-{{{AngularStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
<section aria-label="{{{Title}}}">
  <h1>{{{Title}}}</h1>
  <div *ngFor="let branch of view?.branches">
    <h2>{{ branch.name }}</h2>
    <p *ngIf="branch.address">{{ branch.address }}</p>
    <p *ngIf="branch.hours">{{{HoursLabel}}}: {{ branch.hours }}</p>
    <p *ngIf="branch.phone">{{{PhoneLabel}}}: {{ branch.phone }}</p>
    <p *ngIf="branch.email"><a [href]="'mailto:' + branch.email">{{ branch.email }}</a></p>
    <p *ngIf="branch.mapUrl"><a [href]="branch.mapUrl">{{{DirectionsLink}}}</a></p>
  </div>
  <form *ngIf="view?.canMessage" (ngSubmit)="send()">
    <p><label>{{{NameLabel}}} <input name="name" [(ngModel)]="name" /></label></p>
    <p><label>{{{EmailLabel}}} <input name="email" type="email" [(ngModel)]="email" /></label></p>
    <p><label>{{{SubjectLabel}}} <input name="subject" [(ngModel)]="subject" /></label></p>
    <p><label>{{{MessageLabel}}} <textarea name="message" [(ngModel)]="message"></textarea></label></p>
    <button type="submit">{{{Button}}}</button>
  </form>
  <p role="status" *ngIf="note">{{ note }}</p>
  <p role="alert" *ngIf="failed">{{ failed }}</p>
</section>
`,
})
export class {{{AngularClass}}} implements OnInit {
  view: ContactView | null = null;
  name = '';
  email = '';
  subject = '';
  message = '';
  note = '';
  failed = '';

  constructor(private http: HttpClient) { }

  ngOnInit(): void {
    this.http.get<ContactView>('{{{ContactWords.Path}}}').subscribe({
      next: (found) => { this.view = found; },
      error: () => { this.failed = '{{{LoadFailedText}}}'; }
    });
  }

  send(): void {
    this.note = '';
    this.failed = '';
    this.http.post('{{{ContactWords.Path}}}', { name: this.name.trim() || null, email: this.email.trim(), subject: this.subject.trim() || null, message: this.message.trim() }).subscribe({
      next: () => { this.note = '{{{SentText}}}'; this.message = ''; this.subject = ''; },
      error: (error: HttpErrorResponse) => { this.failed = error.error?.detail ?? '{{{FailedText}}}'; }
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
  it('lists the branches with a map link and sends the message', async () => {
    await TestBed.configureTestingModule({ imports: [{{AngularClass}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{AngularClass}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.method === 'GET' && r.url === '{{ContactWords.Path}}').flush({{TestAnswer}});
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('Dallas');
    expect(root.querySelector('a[href="https://maps.example.test/dallas"]')).not.toBeNull();
    fixture.componentInstance.email = 'ann@example.test';
    fixture.componentInstance.message = 'Hello';
    fixture.componentInstance.send();
    const post = http.expectOne((r) => r.method === 'POST' && r.url === '{{ContactWords.Path}}');
    expect(post.request.body.email).toBe('ann@example.test');
    expect(post.request.body.message).toBe('Hello');
    post.flush({ received: true }, { status: 201, statusText: 'Created' });
    fixture.detectChanges();
    expect(root.textContent).toContain('{{SentText}}');
  });

  it('shows the sentence of a refusal', async () => {
    await TestBed.configureTestingModule({ imports: [{{AngularClass}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{AngularClass}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.method === 'GET').flush({{TestAnswer}});
    fixture.componentInstance.send();
    http.expectOne((r) => r.method === 'POST').flush({ detail: 'Message is required.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Message is required.');
  });
});

""";

    public static string BlazorClientText(string ns) => $$"""
using System.Net.Http.Json;
using System.Text.Json;

namespace {{ns}}.Services;

/// <summary> Contact Us: the branches and the message form. A refusal is thrown as an <see cref="ApiException"/> that holds the API's own sentence. </summary>
public class {{BlazorClient}}(HttpClient http)
{
    public async Task<JsonElement> ReadAsync() => await (await http.GetAsync("{{ContactWords.Path}}")).ReadAsync<JsonElement>();

    public async Task SendAsync(string? name, string email, string? subject, string message)
    {
        var response = await http.PostAsJsonAsync("{{ContactWords.Path}}", new { name, email, subject, message });
        if (response.IsSuccessStatusCode)
            return;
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
    @if (View is { } view)
    {
        @foreach (var branch in view.GetProperty("branches").EnumerateArray())
        {
            <div>
                <h2>@Text(branch, "name")</h2>
                @if (Text(branch, "address") is { Length: > 0 } address) { <p>@address</p> }
                @if (Text(branch, "hours") is { Length: > 0 } hours) { <p>{{HoursLabel}}: @hours</p> }
                @if (Text(branch, "phone") is { Length: > 0 } phone) { <p>{{PhoneLabel}}: @phone</p> }
                @if (Text(branch, "email") is { Length: > 0 } mail) { <p><a href="mailto:@mail">@mail</a></p> }
                @if (Text(branch, "mapUrl") is { Length: > 0 } map) { <p><a href="@map">{{DirectionsLink}}</a></p> }
            </div>
        }
        @if (view.GetProperty("canMessage").GetBoolean())
        {
            <form @onsubmit="SendAsync">
                <p><label>{{NameLabel}} <input @bind="Name" /></label></p>
                <p><label>{{EmailLabel}} <input type="email" @bind="Email" /></label></p>
                <p><label>{{SubjectLabel}} <input @bind="Subject" /></label></p>
                <p><label>{{MessageLabel}} <textarea @bind="Message"></textarea></label></p>
                <button type="submit">{{Button}}</button>
            </form>
        }
    }
    @if (Note is not null)
    {
        <p role="status">@Note</p>
    }
    @if (Failed is not null)
    {
        <p role="alert">@Failed</p>
    }
</section>

@code {
    private JsonElement? View;
    private string Name = "", Email = "", Subject = "", Message = "";
    private string? Note, Failed;

    private static string Text(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    protected override async Task OnInitializedAsync()
    {
        try
        {
            View = await Client.ReadAsync();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException)
        {
            Failed = "{{LoadFailedText}}";
        }
    }

    private async Task SendAsync()
    {
        Note = Failed = null;
        try
        {
            await Client.SendAsync(Name.Trim() is { Length: > 0 } name ? name : null, Email.Trim(), Subject.Trim() is { Length: > 0 } subject ? subject : null, Message.Trim());
            Note = "{{SentText}}";
            Message = Subject = "";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException)
        {
            Failed = ex is ApiException ? ex.Message : "{{FailedText}}";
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
    public void Lists_the_branch_with_its_map_link_and_sends_the_message()
    {
        Api.Answer("/{{ContactWords.Route}}", "{ \"branches\": [{ \"name\": \"Dallas\", \"address\": \"1 Main St\", \"hours\": \"7 to 5\", \"phone\": \"555-0100\", \"email\": \"dallas@example.test\", \"mapUrl\": \"https://maps.example.test/dallas\" }], \"canMessage\": true }");
        var page = Render<{{BlazorPage}}>();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Dallas"));
        StringAssert.Contains(page.Markup, "href=\"https://maps.example.test/dallas\"");
        page.FindAll("input")[1].Change("ann@example.test");
        page.Find("textarea").Change("Hello");
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Post && r.Path.EndsWith("/{{ContactWords.Route}}") && r.Body.Contains("ann@example.test"))));
    }
}

""";
}
