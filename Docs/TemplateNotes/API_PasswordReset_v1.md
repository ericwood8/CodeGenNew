# API_PasswordReset_v1 and the PasswordResetTable setting

`PasswordResetTable=PasswordReset` adds a forgotten user name and password flow to a project that has `ApiAuth`, a `UserTable` and a token table. It writes `Apis/PasswordReset.cs` (`API_PasswordReset`), `app/routes/password_reset.py` (`PY_PasswordReset`) and `src/routes/password_reset.rs` (`RS_PasswordReset`), and with `Auth=true` a Forgot Password page and a link on the sign-in page of React (`TSX_PasswordReset`), Angular (`TS_PasswordReset`) and Blazor (`BLZ_PasswordReset`, with a bUnit test from `BLZ_PasswordResetTest` when `BlazorTests=true`). The rule is `PasswordResetPlan` in Core.

## What the project already had

`ApiAuth` gives `POST /api/auth/login` and the user table's `PUT /api/auth/password`, which needs a signed-in caller. `TokenTables` with a `PasswordReset` table gives the hash column, the expiry, the used flag, `IssueAsync` and `SpendAsync`, and `TokenAnonymousSpend=PasswordReset` lets `spend` be called without a sign-in. None of them makes a code, finds a person by email, sets a password from a spent code or tells the person anything, so the flow was missing and a project had to write it. The generator never sent an email and still does not.

## Settings

| Setting | Meaning |
|---|---|
| `PasswordResetTable` | The token table of the codes. It must be in `TokenTables` and have a foreign key to the user table; every other column that cannot be NULL needs a default. Not with `TenantTable`. |
| `PasswordResetEmail` | The text column of the user table with the email (blank: the one column called `Email`, `EmailAddress` or `Mail`). |
| `PasswordResetQueue` | `Mail:ToColumn:BodyColumn`: a table of `QueueTables`, the text column with the address and the text column with the message (at least 200 characters). Its other columns that cannot be NULL need a default. |
| `PasswordResetMinutes` | How long a code lasts (60). |
| `PasswordResetPerMinute` | Requests a minute from one address (5). |

## Routes

None needs a sign-in, and all three share the limit per address (429, the count is of one process).

| Route | What it does |
|---|---|
| `POST /api/auth/forgot` `{ "login": "..." }` | A user name or an email. For each person it finds that has an email (at most five, so an email shared by several accounts reaches each of them) it makes a 64 character random code, stores only its SHA-256 through the token table with the expiry and the person, and writes a message to the queue. Answers 202 `{ "message": "If that person is known, a message has been sent to them." }` for a known person, an unknown one and a person with no email alike; an empty login is 400. |
| `POST /api/auth/remind` `{ "email": "..." }` | Writes a `remind` message with the user name of each person with that email. The same 202 for every email. |
| `POST /api/auth/reset` `{ "token": "...", "password": "..." }` | A password shorter than the user table's minimum (8) is 400 `password-reset-short` and does not spend the code. Then the code is spent once by the token table's guarded UPDATE and the person's password is set; an unknown, used, expired or missing code is the token table's 400 `token-not-valid`. 204 on success. |

## The message

A message is a pending row of the queue table with the email as its address and a JSON body: `{"kind":"reset","userName":"ann","token":"..."}` or `{"kind":"remind","userName":"ann"}`. The code exists only in that row, since the token table holds its hash, so a worker that claims the rows (`claim`, `complete`, `fail` of `QueueTables`) builds the email and the link (the Forgot Password page reads `?token=`). Nothing is sent by the API. In ASP.NET the row is written by `QueuePasswordResetDelivery` through `IPasswordResetDelivery`; register another implementation to send the message some other way. A delivery that fails is logged and the answer is unchanged.

## Limits

A person who exists makes the request do more work than one who does not, so the time of the answer can tell them apart; the limit per address makes that slow to use. A new request does not end the earlier codes of the person, which stay valid until they expire. A reset does not end the person's open sessions.

## Front ends

The Forgot Password page (`/forgot-password`, open to anyone) has three forms: a user name or email to send a code to, the code (filled from `?token=`) with the new password twice, and an email to send the user name to. The sign-in page of the three web front ends links to it. The desktop front ends have no page: their sign-in reads the database itself.

## Checked with

`Docs/Verification/Tools/password_reset_run.py` plays the routes against the ASP.NET, Python and Rust APIs over a scratch SQLite copy of `Schemas/password_reset.sql`. `Matrix/password_reset.settings` and `Matrix/password_reset_angular.settings` build and test the stacks and the pages with `matrix_check.py --frontend`.
