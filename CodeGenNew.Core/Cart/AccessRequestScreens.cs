namespace CodeGenNew.Core.Cart;

/// <summary> The application page of the web front ends (<c>AccessRequestTables</c>): one box for each text column of the applicant table, a Send button and, with <c>CreditApplicationAsset</c>, a link that downloads the credit application.
/// Open to anyone, in React, Angular and Blazor. </summary>
public static class AccessRequestScreens
{
    public const string Path = "request-access";
    public const string Title = "Request Access";
    public const string Button = "Send request";
    public const string FailedText = "The request could not be sent.";
    public const string CreditLink = "Download the credit application";

    public const string ReactApiName = "accessRequestApi";
    public const string ReactPageName = "RequestAccessPage";
    public const string AngularStem = "request-access";
    public const string AngularClass = "RequestAccessComponent";
    public const string BlazorPage = "RequestAccess";
    public const string BlazorClient = "AccessRequestClient";

    private const string TestReceived = "Your request has been received.";

    private static string Sample(AccessRequestField box) => box.Json.Contains("mail", StringComparison.OrdinalIgnoreCase) ? "ann@example.test" : "Ann " + box.Label;

    public static string ReactApi() => $$"""
import { request } from './client';

/** The access request: a person asks for access without signing in; an administrator decides. */
export const {{ReactApiName}} = {
  send: (values: Record<string, string>) => request<{ message: string }>('{{AccessRequestWords.Path}}', { method: 'POST', body: JSON.stringify(values) }),
};

/** The sentence of a refusal: the API's problem detail, else the error's text. */
export function accessProblem(error: unknown): string {
  const text = error instanceof Error ? error.message : String(error);
  try {
    const body = JSON.parse(text) as { detail?: string; title?: string };
    return body.detail ?? body.title ?? text;
  } catch {
    return text;
  }
}

""";

    public static string ReactPage(AccessRequestShape a, string apiFolder)
    {
        string inputs = string.Concat(a.Boxes.Select(b => $"        <p><label>{b.Label} <input {(b.Json.Contains("mail", StringComparison.OrdinalIgnoreCase) ? "type=\"email\" " : "")}value={{values['{b.Json}'] ?? ''}} onChange={{(event) => setValues({{ ...values, '{b.Json}': event.target.value }})}} /></label></p>\n"));
        string credit = a.Credit is null ? "" : $"      <p><a href={{`${{import.meta.env.VITE_API_BASE_URL ?? ''}}{AccessRequestWords.CreditPath}`}}>{CreditLink}</a></p>\n";
        return $$"""
import { useState } from 'react';
import { {{ReactApiName}}, accessProblem } from '../{{apiFolder}}/{{ReactApiName}}';

/** A person asks for access: the boxes of the application, and a link to the credit application form. */
export function {{ReactPageName}}() {
  const [values, setValues] = useState<Record<string, string>>({});
  const [message, setMessage] = useState('');
  const [failed, setFailed] = useState(false);

  const send = async (event: { preventDefault: () => void }) => {
    event.preventDefault();
    setMessage('');
    setFailed(false);
    try {
      setMessage((await {{ReactApiName}}.send(values)).message);
    } catch (error) {
      setFailed(true);
      setMessage(accessProblem(error) || '{{FailedText}}');
    }
  };

  return (
    <section aria-label="{{Title}}">
      <h1>{{Title}}</h1>
      <form onSubmit={send}>
{{inputs}}        <button type="submit">{{Button}}</button>
      </form>
      {message && <p role={failed ? 'alert' : 'status'}>{message}</p>}
{{credit}}    </section>
  );
}

""";
    }

    public static string ReactTest(AccessRequestShape a, string apiFolder)
    {
        string fills = string.Concat(a.Boxes.Select(b => $"    fireEvent.change(screen.getByLabelText('{b.Label}'), {{ target: {{ value: '{Sample(b)}' }} }});\n"));
        string expected = string.Join(", ", a.Boxes.Select(b => $"'{b.Json}': '{Sample(b)}'"));
        string credit = a.Credit is null ? "" : $"    expect(screen.getByText('{CreditLink}')).toHaveAttribute('href', expect.stringContaining('{AccessRequestWords.CreditPath}'));\n";
        return $$"""
import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { {{ReactApiName}} } from '../../{{apiFolder}}/{{ReactApiName}}';
import { {{ReactPageName}} } from '../{{ReactPageName}}';

describe('{{ReactPageName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('sends the boxes and shows the answer', async () => {
    const send = vi.spyOn({{ReactApiName}}, 'send').mockResolvedValue({ message: '{{TestReceived}}' });
    render(<{{ReactPageName}} />);
{{fills}}    fireEvent.click(screen.getByRole('button', { name: '{{Button}}' }));
    expect(await screen.findByText('{{TestReceived}}')).toBeTruthy();
    expect(send).toHaveBeenCalledWith({ {{expected}} });
{{credit}}  });

  it('shows the sentence of a refusal', async () => {
    vi.spyOn({{ReactApiName}}, 'send').mockRejectedValue(new Error('{"detail":"Fill in the boxes marked required."}'));
    render(<{{ReactPageName}} />);
    fireEvent.click(screen.getByRole('button', { name: '{{Button}}' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Fill in the boxes marked required.');
  });
});

""";
    }

    public static string AngularComponent(AccessRequestShape a)
    {
        string inputs = string.Concat(a.Boxes.Select(b => $"    <p><label>{b.Label} <input name=\"{b.Json}\" {(b.Json.Contains("mail", StringComparison.OrdinalIgnoreCase) ? "type=\"email\" " : "")}[(ngModel)]=\"values['{b.Json}']\" /></label></p>\n"));
        string credit = a.Credit is null ? "" : $"  <p><a href=\"{AccessRequestWords.CreditPath}\">{CreditLink}</a></p>\n";
        return $$$"""
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';

@Component({
  selector: 'app-{{{AngularStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
<section aria-label="{{{Title}}}">
  <h1>{{{Title}}}</h1>
  <form (ngSubmit)="send()">
{{{inputs}}}    <button type="submit">{{{Button}}}</button>
  </form>
  <p [attr.role]="failed ? 'alert' : 'status'" *ngIf="message">{{ message }}</p>
{{{credit}}}</section>
`,
})
export class {{{AngularClass}}} {
  values: Record<string, string> = {};
  message = '';
  failed = false;

  constructor(private http: HttpClient) { }

  send(): void {
    this.message = '';
    this.failed = false;
    this.http.post<{ message: string }>('{{{AccessRequestWords.Path}}}', this.values).subscribe({
      next: (answer) => { this.message = answer.message; },
      error: (error: HttpErrorResponse) => { this.failed = true; this.message = error.error?.detail ?? '{{{FailedText}}}'; }
    });
  }
}

""";
    }

    public static string AngularSpec(AccessRequestShape a)
    {
        string fills = string.Concat(a.Boxes.Select(b => $"    fixture.componentInstance.values['{b.Json}'] = '{Sample(b)}';\n"));
        string expected = string.Join(", ", a.Boxes.Select(b => $"{b.Json}: '{Sample(b)}'"));
        string credit = a.Credit is null ? "" : $"    expect(root.querySelector('a[href=\"{AccessRequestWords.CreditPath}\"]')).not.toBeNull();\n";
        return $$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { {{AngularClass}} } from './{{AngularStem}}.component';

describe('{{AngularClass}}', () => {
  it('sends the boxes and shows the answer', async () => {
    await TestBed.configureTestingModule({ imports: [{{AngularClass}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{AngularClass}});
    const http = TestBed.inject(HttpTestingController);
{{fills}}    fixture.componentInstance.send();
    const call = http.expectOne('{{AccessRequestWords.Path}}');
    expect(call.request.body).toEqual({ {{expected}} });
    call.flush({ message: '{{TestReceived}}' });
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('{{TestReceived}}');
{{credit}}  });

  it('shows the sentence of a refusal', async () => {
    await TestBed.configureTestingModule({ imports: [{{AngularClass}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{AngularClass}});
    const http = TestBed.inject(HttpTestingController);
    fixture.componentInstance.send();
    http.expectOne('{{AccessRequestWords.Path}}').flush({ detail: 'Fill in the boxes marked required.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Fill in the boxes marked required.');
  });
});

""";
    }

    public static string BlazorClientText(string ns, AccessRequestShape a) => $$"""
using System.Net.Http.Json;
using System.Text.Json;

namespace {{ns}}.Services;

/// <summary> The access request: a refusal is thrown as an <see cref="ApiException"/> that holds the API's own sentence. </summary>
public class {{BlazorClient}}(HttpClient http)
{
    /// <summary> The address of the credit application download, which the page links to. </summary>
    public string CreditUrl => http.BaseAddress is { } baseAddress ? new Uri(baseAddress, "{{AccessRequestWords.CreditPath}}").ToString() : "{{AccessRequestWords.CreditPath}}";

    public async Task<string> SendAsync(Dictionary<string, string> values)
    {
        var response = await http.PostAsJsonAsync("{{AccessRequestWords.Path}}", values);
        string body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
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
        return JsonDocument.Parse(body).RootElement.TryGetProperty("message", out var message) ? message.GetString() ?? "" : "";
    }
}

""";

    public static string BlazorPageText(string ns, AccessRequestShape a)
    {
        var boxes = a.Boxes;
        string inputs = string.Concat(boxes.Select((b, i) => $"        <p><label>{b.Label} <input {(b.Json.Contains("mail", StringComparison.OrdinalIgnoreCase) ? "type=\"email\" " : "")}@bind=\"Box{i}\" /></label></p>\n"));
        string fields = string.Concat(boxes.Select((b, i) => $"    private string Box{i} = \"\";\n"));
        string values = string.Join(", ", boxes.Select((b, i) => $"[\"{b.Json}\"] = Box{i}.Trim()"));
        string credit = a.Credit is null ? "" : $"    <p><a href=\"@Client.CreditUrl\">{CreditLink}</a></p>\n";
        return $$"""
@page "/{{Path}}"
@using {{ns}}.Services
@inject {{BlazorClient}} Client

<PageTitle>{{Title}}</PageTitle>

<section aria-label="{{Title}}">
    <h1>{{Title}}</h1>
    <form @onsubmit="SendAsync">
{{inputs}}        <button type="submit">{{Button}}</button>
    </form>
    @if (Message is not null)
    {
        <p role="@(Failed ? "alert" : "status")">@Message</p>
    }
{{credit}}</section>

@code {
{{fields}}    private string? Message;
    private bool Failed;

    private async Task SendAsync()
    {
        Message = null;
        Failed = false;
        try
        {
            Message = await Client.SendAsync(new Dictionary<string, string> { {{values}} });
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or System.Text.Json.JsonException or InvalidOperationException)
        {
            Failed = true;
            Message = ex is ApiException ? ex.Message : "{{FailedText}}";
        }
    }
}

""";
    }

    public static string BlazorTestText(string ns, AccessRequestShape a)
    {
        var boxes = a.Boxes;
        string fills = string.Concat(boxes.Select((b, i) => $"        page.FindAll(\"input\")[{i}].Change(\"{Sample(b)}\");\n"));
        string asserts = string.Concat(boxes.Select(b => $"        Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Post && r.Body.Contains(\"\\\"{b.Json}\\\":\\\"{Sample(b)}\\\"\")));\n"));
        string credit = a.Credit is null ? "" : $"        StringAssert.Contains(page.Markup, \"{AccessRequestWords.CreditPath}\");\n";
        return $$"""
using Bunit;
using {{ns}}.Pages;
using {{ns}}.Services;

namespace {{ns}}.Tests;

[TestClass]
public class {{BlazorPage}}Tests : PageTestContext
{
    [TestMethod]
    public void Sends_the_boxes_and_shows_the_answer()
    {
        Api.AnswerWrite(HttpMethod.Post, "/{{AccessRequestWords.Route}}", "{ \"message\": \"{{TestReceived}}\" }");
        var page = Render<{{BlazorPage}}>();
{{fills}}        page.Find("form").Submit();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "{{TestReceived}}"));
{{asserts}}{{credit}}    }
}

""";
    }
}
