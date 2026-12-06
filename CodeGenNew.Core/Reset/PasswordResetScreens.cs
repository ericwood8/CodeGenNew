using CodeGenNew.Core.Queue;
namespace CodeGenNew.Core.Reset;

/// <summary> The Forgot Password page of the web front ends (<c>PasswordResetTable</c>) and the link on the sign-in page: ask for a reset code by user name or email, set a new password with the code, and have the user name sent to an email.
/// Open to anyone, in React, Angular and Blazor. </summary>
public static class PasswordResetScreens
{
    public const string Path = "forgot-password";
    public const string Title = "Forgot your user name or password";
    public const string LoginLabel = "User name or email";
    public const string SendButton = "Send reset code";
    public const string CodeLabel = "Reset code";
    public const string NewLabel = "New password";
    public const string ConfirmLabel = "Confirm password";
    public const string ResetButton = "Set password";
    public const string EmailLabel = "Email";
    public const string RemindButton = "Send my user name";
    public const string ResetHeading = "Set a new password";
    public const string SendHeading = "Reset my password";
    public const string RemindHeading = "Remind me of my user name";
    public const string DoneText = "Your password has been changed. You can sign in now.";
    public const string Differ = "The passwords do not match.";
    public const string FailedText = "The request could not be sent.";
    public const string LinkText = "Forgot your user name or password?";
    public const string SignInText = "Sign in";
    public const int MinimumPasswordLength = 8;

    public static string TooShort => $"Use at least {MinimumPasswordLength} characters.";

    public const string ReactApiName = "passwordResetApi";
    public const string ReactPageName = "ForgotPasswordPage";
    public const string AngularStem = "forgot-password";
    public const string AngularClass = "ForgotPasswordComponent";
    public const string BlazorPage = "ForgotPassword";
    public const string BlazorClient = "PasswordResetClient";

    public static string ReactApi() => $$"""
import { request } from './client';

/** The forgotten user name and password routes: none of them needs a sign-in, and forgot and remind answer the same whether or not the person exists. */
export const {{ReactApiName}} = {
  forgot: (login: string) => request<{ message: string }>('{{PasswordResetWords.ForgotPath}}', { method: 'POST', body: JSON.stringify({ {{PasswordResetWords.LoginField}}: login }) }),
  remind: (email: string) => request<{ message: string }>('{{PasswordResetWords.RemindPath}}', { method: 'POST', body: JSON.stringify({ {{PasswordResetWords.EmailField}}: email }) }),
  reset: (token: string, password: string) => request<void>('{{PasswordResetWords.ResetPath}}', { method: 'POST', body: JSON.stringify({ {{PasswordResetWords.TokenField}}: token, {{PasswordResetWords.PasswordField}}: password }) }),
};

/** The sentence of a refusal: the API's problem detail, else the error's text. */
export function resetProblem(error: unknown): string {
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
import { Link, useSearchParams } from 'react-router-dom';
import { {{ReactApiName}}, resetProblem } from '../{{apiFolder}}/{{ReactApiName}}';

/** Asks for a reset code by user name or email, sets a new password with the code, and has the user name sent to an email. Nobody needs to be signed in. */
export function {{ReactPageName}}() {
  const [params] = useSearchParams();
  const [login, setLogin] = useState('');
  const [code, setCode] = useState(params.get('token') ?? '');
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [email, setEmail] = useState('');
  const [sentText, setSentText] = useState('');
  const [remindText, setRemindText] = useState('');
  const [message, setMessage] = useState('');
  const [done, setDone] = useState(false);

  const send = async (event: { preventDefault: () => void }) => {
    event.preventDefault();
    setMessage('');
    try {
      setSentText((await {{ReactApiName}}.forgot(login.trim())).message);
    } catch (error) {
      setMessage(resetProblem(error) || '{{FailedText}}');
    }
  };

  const remind = async (event: { preventDefault: () => void }) => {
    event.preventDefault();
    setMessage('');
    try {
      setRemindText((await {{ReactApiName}}.remind(email.trim())).message);
    } catch (error) {
      setMessage(resetProblem(error) || '{{FailedText}}');
    }
  };

  const reset = async (event: { preventDefault: () => void }) => {
    event.preventDefault();
    setMessage('');
    setDone(false);
    if (password.length < {{MinimumPasswordLength}}) { setMessage('{{TooShort}}'); return; }
    if (password !== confirm) { setMessage('{{Differ}}'); return; }
    try {
      await {{ReactApiName}}.reset(code.trim(), password);
      setDone(true);
      setPassword('');
      setConfirm('');
    } catch (error) {
      setMessage(resetProblem(error) || '{{FailedText}}');
    }
  };

  return (
    <div className="login-container">
      <h1>{{Title}}</h1>
      {message && <p className="error" role="alert">{message}</p>}
      <form onSubmit={send} aria-label="{{SendHeading}}">
        <h2>{{SendHeading}}</h2>
        <div className="form-group"><label htmlFor="forgotLogin">{{LoginLabel}}</label><input id="forgotLogin" value={login} onChange={(event) => setLogin(event.target.value)} /></div>
        <button type="submit">{{SendButton}}</button>
        {sentText && <p role="status">{sentText}</p>}
      </form>
      <form onSubmit={reset} aria-label="{{ResetHeading}}">
        <h2>{{ResetHeading}}</h2>
        <div className="form-group"><label htmlFor="resetCode">{{CodeLabel}}</label><input id="resetCode" value={code} onChange={(event) => setCode(event.target.value)} autoComplete="one-time-code" /></div>
        <div className="form-group"><label htmlFor="resetPassword">{{NewLabel}}</label><input id="resetPassword" type="password" value={password} onChange={(event) => setPassword(event.target.value)} autoComplete="new-password" /></div>
        <div className="form-group"><label htmlFor="resetConfirm">{{ConfirmLabel}}</label><input id="resetConfirm" type="password" value={confirm} onChange={(event) => setConfirm(event.target.value)} autoComplete="new-password" /></div>
        <button type="submit">{{ResetButton}}</button>
        {done && <p role="status">{{DoneText}} <Link to="/login">{{SignInText}}</Link></p>}
      </form>
      <form onSubmit={remind} aria-label="{{RemindHeading}}">
        <h2>{{RemindHeading}}</h2>
        <div className="form-group"><label htmlFor="remindEmail">{{EmailLabel}}</label><input id="remindEmail" type="email" value={email} onChange={(event) => setEmail(event.target.value)} /></div>
        <button type="submit">{{RemindButton}}</button>
        {remindText && <p role="status">{remindText}</p>}
      </form>
      <p><Link to="/login">{{SignInText}}</Link></p>
    </div>
  );
}

""";

    public static string ReactTest(string apiFolder) => $$"""
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { {{ReactApiName}} } from '../../{{apiFolder}}/{{ReactApiName}}';
import { {{ReactPageName}} } from '../{{ReactPageName}}';

const page = (url = '/{{Path}}') => render(<MemoryRouter initialEntries={[url]}><{{ReactPageName}} /></MemoryRouter>);

describe('{{ReactPageName}}', () => {
  afterEach(() => { vi.restoreAllMocks(); });

  it('asks for a reset code by user name or email and shows the answer', async () => {
    const forgot = vi.spyOn({{ReactApiName}}, 'forgot').mockResolvedValue({ message: '{{PasswordResetWords.Sent}}' });
    page();
    fireEvent.change(screen.getByLabelText('{{LoginLabel}}'), { target: { value: ' ann@example.test ' } });
    fireEvent.click(screen.getByRole('button', { name: '{{SendButton}}' }));
    expect(await screen.findByText('{{PasswordResetWords.Sent}}')).toBeTruthy();
    expect(forgot).toHaveBeenCalledWith('ann@example.test');
  });

  it('takes the code from the address, refuses a short or different password and then sets the password', async () => {
    const reset = vi.spyOn({{ReactApiName}}, 'reset').mockResolvedValue(undefined as never);
    page('/{{Path}}?token=abc123');
    expect((screen.getByLabelText('{{CodeLabel}}') as HTMLInputElement).value).toBe('abc123');
    fireEvent.change(screen.getByLabelText('{{NewLabel}}'), { target: { value: 'short' } });
    fireEvent.click(screen.getByRole('button', { name: '{{ResetButton}}' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('{{TooShort}}');
    fireEvent.change(screen.getByLabelText('{{NewLabel}}'), { target: { value: 'long enough pw' } });
    fireEvent.change(screen.getByLabelText('{{ConfirmLabel}}'), { target: { value: 'another one' } });
    fireEvent.click(screen.getByRole('button', { name: '{{ResetButton}}' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('{{Differ}}');
    expect(reset).not.toHaveBeenCalled();
    fireEvent.change(screen.getByLabelText('{{ConfirmLabel}}'), { target: { value: 'long enough pw' } });
    fireEvent.click(screen.getByRole('button', { name: '{{ResetButton}}' }));
    expect(await screen.findByText(/{{DoneText}}/)).toBeTruthy();
    expect(reset).toHaveBeenCalledWith('abc123', 'long enough pw');
  });

  it('shows the sentence of a refused code', async () => {
    vi.spyOn({{ReactApiName}}, 'reset').mockRejectedValue(new Error('{"detail":"The token is not known, was already used or revoked, or has expired."}'));
    page('/{{Path}}?token=old');
    fireEvent.change(screen.getByLabelText('{{NewLabel}}'), { target: { value: 'long enough pw' } });
    fireEvent.change(screen.getByLabelText('{{ConfirmLabel}}'), { target: { value: 'long enough pw' } });
    fireEvent.click(screen.getByRole('button', { name: '{{ResetButton}}' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('has expired');
  });

  it('asks for the user name to be sent to an email', async () => {
    const remind = vi.spyOn({{ReactApiName}}, 'remind').mockResolvedValue({ message: '{{PasswordResetWords.Sent}}' });
    page();
    fireEvent.change(screen.getByLabelText('{{EmailLabel}}'), { target: { value: 'ann@example.test' } });
    fireEvent.click(screen.getByRole('button', { name: '{{RemindButton}}' }));
    expect(await screen.findByText('{{PasswordResetWords.Sent}}')).toBeTruthy();
    expect(remind).toHaveBeenCalledWith('ann@example.test');
  });
});

""";

    public static string AngularComponent() => $$$"""
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';

@Component({
  selector: 'app-{{{AngularStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
<div class="login-container">
  <h1>{{{Title}}}</h1>
  <p class="error" role="alert" *ngIf="message">{{ message }}</p>
  <form (ngSubmit)="send()" aria-label="{{{SendHeading}}}">
    <h2>{{{SendHeading}}}</h2>
    <div class="form-group"><label for="forgotLogin">{{{LoginLabel}}}</label><input id="forgotLogin" name="login" [(ngModel)]="login" /></div>
    <button type="submit">{{{SendButton}}}</button>
    <p role="status" *ngIf="sentText">{{ sentText }}</p>
  </form>
  <form (ngSubmit)="reset()" aria-label="{{{ResetHeading}}}">
    <h2>{{{ResetHeading}}}</h2>
    <div class="form-group"><label for="resetCode">{{{CodeLabel}}}</label><input id="resetCode" name="code" [(ngModel)]="code" autocomplete="one-time-code" /></div>
    <div class="form-group"><label for="resetPassword">{{{NewLabel}}}</label><input id="resetPassword" name="password" type="password" [(ngModel)]="password" autocomplete="new-password" /></div>
    <div class="form-group"><label for="resetConfirm">{{{ConfirmLabel}}}</label><input id="resetConfirm" name="confirm" type="password" [(ngModel)]="confirm" autocomplete="new-password" /></div>
    <button type="submit">{{{ResetButton}}}</button>
    <p role="status" *ngIf="done">{{{DoneText}}} <a routerLink="/login">{{{SignInText}}}</a></p>
  </form>
  <form (ngSubmit)="remind()" aria-label="{{{RemindHeading}}}">
    <h2>{{{RemindHeading}}}</h2>
    <div class="form-group"><label for="remindEmail">{{{EmailLabel}}}</label><input id="remindEmail" name="email" type="email" [(ngModel)]="email" /></div>
    <button type="submit">{{{RemindButton}}}</button>
    <p role="status" *ngIf="remindText">{{ remindText }}</p>
  </form>
  <p><a routerLink="/login">{{{SignInText}}}</a></p>
</div>
`,
})
export class {{{AngularClass}}} {
  login = '';
  code = '';
  password = '';
  confirm = '';
  email = '';
  sentText = '';
  remindText = '';
  message = '';
  done = false;

  constructor(private http: HttpClient, route: ActivatedRoute) {
    this.code = route.snapshot.queryParamMap.get('token') ?? '';
  }

  private refused(error: HttpErrorResponse): void {
    this.message = error.error?.detail ?? '{{{FailedText}}}';
  }

  send(): void {
    this.message = '';
    this.http.post<{ message: string }>('{{{PasswordResetWords.ForgotPath}}}', { {{{PasswordResetWords.LoginField}}}: this.login.trim() }).subscribe({
      next: (answer) => { this.sentText = answer.message; },
      error: (error: HttpErrorResponse) => this.refused(error)
    });
  }

  remind(): void {
    this.message = '';
    this.http.post<{ message: string }>('{{{PasswordResetWords.RemindPath}}}', { {{{PasswordResetWords.EmailField}}}: this.email.trim() }).subscribe({
      next: (answer) => { this.remindText = answer.message; },
      error: (error: HttpErrorResponse) => this.refused(error)
    });
  }

  reset(): void {
    this.message = '';
    this.done = false;
    if (this.password.length < {{{MinimumPasswordLength}}}) { this.message = '{{{TooShort}}}'; return; }
    if (this.password !== this.confirm) { this.message = '{{{Differ}}}'; return; }
    this.http.post('{{{PasswordResetWords.ResetPath}}}', { {{{PasswordResetWords.TokenField}}}: this.code.trim(), {{{PasswordResetWords.PasswordField}}}: this.password }).subscribe({
      next: () => { this.done = true; this.password = ''; this.confirm = ''; },
      error: (error: HttpErrorResponse) => this.refused(error)
    });
  }
}

""";

    public static string AngularSpec() => $$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { {{AngularClass}} } from './{{AngularStem}}.component';

async function create() {
  await TestBed.configureTestingModule({ imports: [{{AngularClass}}], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] }).compileComponents();
  const fixture = TestBed.createComponent({{AngularClass}});
  return { fixture, http: TestBed.inject(HttpTestingController) };
}

describe('{{AngularClass}}', () => {
  it('asks for a reset code by user name or email and shows the answer', async () => {
    const { fixture, http } = await create();
    fixture.componentInstance.login = ' ann@example.test ';
    fixture.componentInstance.send();
    const call = http.expectOne('{{PasswordResetWords.ForgotPath}}');
    expect(call.request.body).toEqual({ {{PasswordResetWords.LoginField}}: 'ann@example.test' });
    call.flush({ message: '{{PasswordResetWords.Sent}}' });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('{{PasswordResetWords.Sent}}');
  });

  it('refuses a short or different password without calling the API and then sets the password', async () => {
    const { fixture, http } = await create();
    const page = fixture.componentInstance;
    page.code = 'abc123';
    page.password = 'short';
    page.confirm = 'short';
    page.reset();
    expect(page.message).toBe('{{TooShort}}');
    page.password = 'long enough pw';
    page.reset();
    expect(page.message).toBe('{{Differ}}');
    http.expectNone('{{PasswordResetWords.ResetPath}}');
    page.confirm = 'long enough pw';
    page.reset();
    const call = http.expectOne('{{PasswordResetWords.ResetPath}}');
    expect(call.request.body).toEqual({ {{PasswordResetWords.TokenField}}: 'abc123', {{PasswordResetWords.PasswordField}}: 'long enough pw' });
    call.flush(null, { status: 204, statusText: 'No Content' });
    expect(page.done).toBe(true);
  });

  it('shows the sentence of a refused code', async () => {
    const { fixture, http } = await create();
    const page = fixture.componentInstance;
    page.password = 'long enough pw';
    page.confirm = 'long enough pw';
    page.reset();
    http.expectOne('{{PasswordResetWords.ResetPath}}').flush({ detail: 'The token is not known, was already used or revoked, or has expired.' }, { status: 400, statusText: 'Bad Request' });
    expect(page.message).toContain('has expired');
  });

  it('asks for the user name to be sent to an email', async () => {
    const { fixture, http } = await create();
    fixture.componentInstance.email = 'ann@example.test';
    fixture.componentInstance.remind();
    const call = http.expectOne('{{PasswordResetWords.RemindPath}}');
    expect(call.request.body).toEqual({ {{PasswordResetWords.EmailField}}: 'ann@example.test' });
    call.flush({ message: '{{PasswordResetWords.Sent}}' });
    expect(fixture.componentInstance.remindText).toBe('{{PasswordResetWords.Sent}}');
  });
});

""";

    public static string BlazorClientText(string ns) => $$"""
using System.Net.Http.Json;
using System.Text.Json;

namespace {{ns}}.Services;

/// <summary> The forgotten user name and password routes: a refusal is thrown as an <see cref="ApiException"/> that holds the API's own sentence. </summary>
public class {{BlazorClient}}(HttpClient http)
{
    public async Task<string> ForgotAsync(string login) => await PostAsync("{{PasswordResetWords.ForgotPath}}", new { {{PasswordResetWords.LoginField}} = login });

    public async Task<string> RemindAsync(string email) => await PostAsync("{{PasswordResetWords.RemindPath}}", new { {{PasswordResetWords.EmailField}} = email });

    public async Task ResetAsync(string token, string password) => await PostAsync("{{PasswordResetWords.ResetPath}}", new { {{PasswordResetWords.TokenField}} = token, {{PasswordResetWords.PasswordField}} = password });

    private async Task<string> PostAsync(string path, object body)
    {
        var response = await http.PostAsJsonAsync(path, body);
        string text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            string sentence = $"{(int)response.StatusCode} {response.ReasonPhrase}";
            try
            {
                if (JsonDocument.Parse(text).RootElement.TryGetProperty("detail", out var detail) && detail.GetString() is { Length: > 0 } given)
                    sentence = given;
            }
            catch (JsonException)
            {
            }
            throw new ApiException((int)response.StatusCode, sentence);
        }
        try
        {
            return JsonDocument.Parse(text).RootElement.TryGetProperty("message", out var message) ? message.GetString() ?? "" : "";
        }
        catch (JsonException)
        {
            return "";
        }
    }
}

""";

    public static string BlazorPageText(string ns) => $$"""
@page "/{{Path}}"
@using {{ns}}.Services
@inject {{BlazorClient}} Client

<PageTitle>{{Title}}</PageTitle>

<div class="login">
    <h1>{{Title}}</h1>
    @if (Message is not null)
    {
        <p class="error" role="alert">@Message</p>
    }
    <form id="send" @onsubmit="SendAsync" aria-label="{{SendHeading}}">
        <h2>{{SendHeading}}</h2>
        <div class="field"><label for="forgotLogin">{{LoginLabel}}</label><input id="forgotLogin" @bind="Login" @bind:event="oninput" /></div>
        <button type="submit">{{SendButton}}</button>
        @if (SentText is not null)
        {
            <p role="status">@SentText</p>
        }
    </form>
    <form id="reset" @onsubmit="ResetAsync" aria-label="{{ResetHeading}}">
        <h2>{{ResetHeading}}</h2>
        <div class="field"><label for="resetCode">{{CodeLabel}}</label><input id="resetCode" autocomplete="one-time-code" @bind="Code" @bind:event="oninput" /></div>
        <div class="field"><label for="resetPassword">{{NewLabel}}</label><input id="resetPassword" type="password" autocomplete="new-password" @bind="Password" @bind:event="oninput" /></div>
        <div class="field"><label for="resetConfirm">{{ConfirmLabel}}</label><input id="resetConfirm" type="password" autocomplete="new-password" @bind="Confirm" @bind:event="oninput" /></div>
        <button type="submit">{{ResetButton}}</button>
        @if (Done)
        {
            <p role="status">{{DoneText}} <a href="login">{{SignInText}}</a></p>
        }
    </form>
    <form id="remind" @onsubmit="RemindAsync" aria-label="{{RemindHeading}}">
        <h2>{{RemindHeading}}</h2>
        <div class="field"><label for="remindEmail">{{EmailLabel}}</label><input id="remindEmail" type="email" @bind="Email" @bind:event="oninput" /></div>
        <button type="submit">{{RemindButton}}</button>
        @if (RemindText is not null)
        {
            <p role="status">@RemindText</p>
        }
    </form>
    <p><a href="login">{{SignInText}}</a></p>
</div>

@code {
    [SupplyParameterFromQuery(Name = "token")]
    public string? Token { get; set; }

    private string Login = "", Code = "", Password = "", Confirm = "", Email = "";
    private string? SentText, RemindText, Message;
    private bool Done;

    protected override void OnParametersSet()
    {
        if (Code.Length == 0 && !string.IsNullOrEmpty(Token))
            Code = Token;
    }

    private async Task SendAsync()
    {
        Message = null;
        try
        {
            SentText = await Client.ForgotAsync(Login.Trim());
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            Message = ex is ApiException ? ex.Message : "{{FailedText}}";
        }
    }

    private async Task RemindAsync()
    {
        Message = null;
        try
        {
            RemindText = await Client.RemindAsync(Email.Trim());
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            Message = ex is ApiException ? ex.Message : "{{FailedText}}";
        }
    }

    private async Task ResetAsync()
    {
        Message = null;
        Done = false;
        if (Password.Length < {{MinimumPasswordLength}})
        {
            Message = "{{TooShort}}";
            return;
        }
        if (Password != Confirm)
        {
            Message = "{{Differ}}";
            return;
        }
        try
        {
            await Client.ResetAsync(Code.Trim(), Password);
            Done = true;
            Password = Confirm = "";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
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
    public void Asks_for_a_reset_code_by_user_name_or_email_and_shows_the_answer()
    {
        Api.AnswerWrite(HttpMethod.Post, "{{PasswordResetWords.ForgotPath}}", "{ \"message\": \"{{PasswordResetWords.Sent}}\" }");
        var page = Render<{{BlazorPage}}>();
        page.Find("#forgotLogin").Input("ann@example.test");
        page.Find("form#send").Submit();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "{{PasswordResetWords.Sent}}"));
        Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Post && r.Path.EndsWith("{{PasswordResetWords.ForgotPath}}") && r.Body.Contains("\"{{PasswordResetWords.LoginField}}\":\"ann@example.test\"")));
    }

    [TestMethod]
    public void Refuses_a_short_or_different_password_without_calling_the_API_and_then_sets_the_password()
    {
        Api.AnswerWrite(HttpMethod.Post, "{{PasswordResetWords.ResetPath}}", "");
        var page = Render<{{BlazorPage}}>();
        page.Find("#resetCode").Input("abc123");
        page.Find("#resetPassword").Input("short");
        page.Find("form#reset").Submit();
        StringAssert.Contains(page.Markup, "{{TooShort}}");
        page.Find("#resetPassword").Input("long enough pw");
        page.Find("#resetConfirm").Input("another one");
        page.Find("form#reset").Submit();
        StringAssert.Contains(page.Markup, "{{Differ}}");
        Assert.IsFalse(Api.Requests.Any(r => r.Method == HttpMethod.Post));
        page.Find("#resetConfirm").Input("long enough pw");
        page.Find("form#reset").Submit();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "{{DoneText}}"));
        Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Post && r.Body.Contains("\"{{PasswordResetWords.TokenField}}\":\"abc123\"") && r.Body.Contains("\"{{PasswordResetWords.PasswordField}}\":\"long enough pw\"")));
    }

    [TestMethod]
    public void Asks_for_the_user_name_to_be_sent_to_an_email()
    {
        Api.AnswerWrite(HttpMethod.Post, "{{PasswordResetWords.RemindPath}}", "{ \"message\": \"{{PasswordResetWords.Sent}}\" }");
        var page = Render<{{BlazorPage}}>();
        page.Find("#remindEmail").Input("ann@example.test");
        page.Find("form#remind").Submit();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "{{PasswordResetWords.Sent}}"));
        Assert.IsTrue(Api.Requests.Any(r => r.Path.EndsWith("{{PasswordResetWords.RemindPath}}") && r.Body.Contains("ann@example.test")));
    }
}

""";
}
