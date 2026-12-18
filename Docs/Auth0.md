# Signing in through Auth0

`AuthProvider=Auth0` (the default whenever `ApiAuth` or `Auth` is on) lets Auth0 own the password, multi-factor and single sign-on logins. The generated API only checks the Auth0 access token, and the front end sends the person to the Auth0 Universal Login page and back. `AuthProvider=Local` keeps the API's own login route and password check. Exactly one is active, and the setting never turns sign-in on: `ApiAuth` and `Auth` do that.

Written so far: the C#, Python and Rust APIs (`ApiAuth`) and the React, Angular, Blazor, WinUI3 and Uno apps (`Auth`): every stack.

## Settings

| Setting | Meaning |
|---|---|
| `AuthProvider` | `Auth0` (blank) or `Local` |
| `Auth0Domain` | the tenant domain, for example `dev-abc123.eu.auth0.com` |
| `Auth0Audience` | the identifier of the Auth0 API |
| `Auth0ClientId` | the client id of the Auth0 application (with `Auth`) |
| `Auth0DesktopPort` | WinUI3 and Uno: the loopback port of the callback, default 54321 |
| `AuthRoleClaim`, `AuthOwnerClaim`, `AuthAdminRole` | the access-token claims that carry the role and the owner id, and the administrator role |

All three Auth0 values are public. No client secret is used, and none is written into a generated file.

With Auth0, these settings are refused because Auth0 holds the people, their passwords and their tokens: `UserTable`, `PasswordResetTable`, `TokenTables`, `TenantTable` and `PermissionTables`.

The Generate all dialog has the same choices for **New from choices** and for a **saved project**: two boxes for `ApiAuth` and `Auth`, a **Sign-in provider** list, the three Auth0 values and, for a WinUI3 or Uno app, the desktop port. For a saved project the boxes show what its file says. Generate checks them (it stops with the same messages as the command line) and writes only the values that changed into the project file, keeping its comments and order; a dry run writes nothing.

On the command line: `--api-sign-in`, `--ui-sign-in` (the screen needs `--api-sign-in`), `--auth-provider auth0|local`, `--auth0-domain`, `--auth0-audience`, `--auth0-client-id` and `--auth0-port`. With the technology choices (`--ui` and so on) they are part of the project that is saved; with `--project` they are laid over that project for the run and nothing is written to its file.

## What to set up in Auth0

1. **API.** Create an API (Applications, APIs). Its identifier is `Auth0Audience`. Keep the signing algorithm RS256.
2. **Application.** Create a Single Page Application for the React, Angular or Blazor (WebAssembly) app. Its client id is `Auth0ClientId`. Authorization Code with PKCE is the default flow for this type.
3. **Addresses.** On the application, add the front end's origin plus `/callback` to Allowed Callback URLs (for the dev servers `http://localhost:5173/callback` for React and `http://localhost:4200/callback` for Angular), the origin to Allowed Logout URLs and the origin to Allowed Web Origins.
4. **Desktop apps (WinUI3, Uno).** Create a Native application. Add `http://127.0.0.1:<Auth0DesktopPort>/callback` to its Allowed Callback URLs and `http://127.0.0.1:<Auth0DesktopPort>/loggedout` to its Allowed Logout URLs (the default port is 54321). A project with a web front end and a desktop app needs one Auth0 application of each type, so give each its own project file.
5. **Role and owner claims.** Auth0 adds a custom claim to a token only when its name is a web address. Add an Action (Login flow) that sets the names you gave in `AuthRoleClaim` and `AuthOwnerClaim` on the access token, for example:

   ```js
   exports.onExecutePostLogin = async (event, api) => {
     api.accessToken.setCustomClaim('https://example.com/roles', event.authorization?.roles ?? []);
     api.accessToken.setCustomClaim('https://example.com/ownerId', event.user.app_metadata?.ownerId);
   };
   ```

   Set `AuthRoleClaim=https://example.com/roles` and `AuthOwnerClaim=https://example.com/ownerId` in the project. The owner id is only needed for `OwnedTables`.

## What the generated code does

- **API.** `Apis/Auth.cs` configures JWT bearer against `https://<domain>/` with the audience. The signing keys come from the tenant's published key set. Every endpoint but the open ones needs a token. There is no login route.
- **React, Angular and Blazor.** The sign-in page has one button. It sends the person to Auth0 (Authorization Code with PKCE and a random state), and `/callback` trades the code for the tokens. The access token is kept in memory only; a reload signs in again, which Auth0 answers at once while its own session lasts. Sign out clears the session and calls Auth0's logout.
- **WinUI3 and Uno.** The app opens the system browser on the Auth0 login page (Authorization Code with PKCE) and listens on `http://127.0.0.1:<port>/callback` with a small listener of its own, which needs no administrator right. An embedded web view is not used, since Auth0 does not allow one for the password. The Uno app sends the access token to the API; the WinUI3 app reads the database itself, so Auth0 only tells it who the person is (name, role, owner id) for the menu and the write buttons. The tokens stay in memory. Sign out also ends the Auth0 session in the browser. The **Uno browser head** has no loopback listener: the page itself goes to the Auth0 login page and Auth0 returns to the page's own address (its origin and a slash), where the app finishes the sign-in at start and takes the answer off the address; register that address in the application's Allowed Callback URLs, Allowed Logout URLs and Allowed Web Origins (a Single Page Application).
- **Python.** `app/auth.py` checks the token with PyJWT: RS256 against the tenant's published keys, issuer and audience. `check_configuration()` stops the start-up when the domain or audience is missing. `APP_ENV` (default production) decides whether `Auth0__TestSigningKey` may be used. A token with several roles passes a role rule when any of them matches. The generated Python tests override the sign-in, so they need no token.
- **Rust.** `src/auth.rs` checks the token with the `jsonwebtoken` crate: RS256 against the tenant's key set, which it fetches with `reqwest`, keeps for ten minutes and asks for again when a key id is unknown (at most once a minute). `check_configuration()` stops the start-up for a missing domain or audience, or a test key in production. The generated Rust tests sign their own tokens with the test key.
- **Tests.** The generated API tests make their tokens with a test key. The API accepts that key only outside production (`Auth0__TestSigningKey`) and refuses to start with it in production. No test calls the tenant.

## Trying it without a tenant

`Docs/Verification/Tools/auth0_mock.py` is a stand-in for a tenant: a login page that lists demo people to sign in as (no password), the token call with the PKCE check, the logout address and CORS for the app's origin. It signs HS256 with a test key (`--key`, or `Auth0__TestSigningKey`) and the API accepts that only when it runs with the same `Auth0__TestSigningKey` and `APP_ENV=Development`. The React app uses it when it is built or served with `VITE_AUTH0_ORIGIN=http://localhost:<port>`, which replaces `https://<domain>` for the login page, the token call and the logout; never set it in a real deployment. `auth0_mock_check.py` plays an app against it. The CustomerPortal sample has `docs/Auth0Demo.md` with the three commands.

## What is not checked

There is no Auth0 tenant in the repository. The generated code is built and its generated tests are run, but the redirect to a real tenant, the token exchange and the Action's claims have not been run against one. Click through the sign-in once with your own tenant before relying on it.
