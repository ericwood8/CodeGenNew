# TSX_EssentialAuth_v1

The `Auth` essentials group of the React stack (written once and kept; `--replace` refreshes it). `Auth=true` in the project ticks it, as it does for Angular. It is the sign-in of the app; the API half is `ApiAuth=true` (the `Jwt` group), and the same `POST /api/auth/login` answers `{ token, expiresUtc, user: { name, role, ownerId } }` from the ASP.NET, Python and Rust APIs.

- `src/api/auth.ts`: the session (token and user in `sessionStorage`, so the sign-in ends with the tab; a session past `expiresUtc` is dropped on the next visit), `login(userName, password)` (a refused sign-in is a `LoginError` with the status: 401 a wrong name or password, 429 too many tries), `logout()`, `hasRole(roles)`, `getToken()` and the `useAuth()` hook that components read it with (they draw again when the person signs in or out). `setSession` is what the tests use.
- `src/pages/LoginPage.tsx`: the sign-in page (`/login`), with the messages "The user name or password is not right.", "Too many tries. Wait a minute and try again." and "Could not sign in right now."; the password is cleared after a failure; a sign-in goes to `/`, which opens the first screen the person may read.
- `src/components/RequireAuth.tsx`: sends a person who is not signed in to `/login`; with `roles`, sends a person whose role is not one of them to `/`.
- `src/components/auth.css`: the sign-in page and the top bar.
- Tests: `api/__tests__/auth.test.ts` (sign in, refused sign-in, sign out, roles, a saved session and an expired one, and the shared request helper sending the token and signing out on a 401), `pages/__tests__/LoginPage.test.tsx` and `components/__tests__/RequireAuth.test.tsx`.

With `Auth=true` the other React files change too (the REST and OData api modules go through `request`, so they send the token without further change):
- **Support group** `api/client.ts`: sends `Authorization: Bearer <token>` with every call and signs the person out when the API answers 401.
- **Shell group** `App.tsx`: the menu and the hamburger show only to a signed-in person; the top bar shows the user's name with Sign out (with `TenantTable` and `TenantMembership` also the `TenantSwitcher`: the tenant's name, or a drop-down when the person belongs to several, which asks `POST /api/auth/switch-tenant` for a token and makes every screen again); every route is behind `RequireAuth`; a screen the person's role may not read is not in the menu.
- **`screens.tsx`** (`TSX_Screens`): a screen of a table with `ReadRoles` or `TableReadRoles` carries `roles: [...]`; the shell hides it and `RequireAuth` sends another role to the start page.
- **Pages** (`TSX_Page`, `TSX_DetailMasterPage`, their OData and name/active forms): with `WriteRoles` or `TableWriteRoles` for the table, Add New, Edit, Clone and Delete show only to the roles that may write (`canWrite`); the page's test checks Add New for a listed role and an unlisted one.

A project made before needs `--replace` of the Support, Shell and Auth groups. The page, the dashboard and the API modules are not otherwise aware of the sign-in; a table the API refuses to a role (403) shows the page's own error text.

**Checked:** generated for a scratch copy of the SQL Server InvoiceSystem with `ApiAuth`, the user table, `WriteRoles=Manager`, `TableWriteRoles=Item:Administrator` and `TableReadRoles=Item:Administrator` into a copy of the React sample: `tsc -b`, `vite build` and 75 Vitest tests pass, and in the browser against the real API with three real sign-ins: an address that needs a sign-in goes to `/login`, a wrong password says so and clears the box, the employee sees the lists but no Add, Edit, Clone or Delete and no Item screen (an address typed for it goes back to the start page), the manager can change customers and still has no Item screen, the administrator has everything, Sign out clears the session, a change saved with the token (`PUT /api/customers/6`, 200) and a token with a broken signature signed the person out on the next call.

**Tenant drop-down.** With `TenantTable` and `TenantMembership` the sign-in page has a Tenant drop-down (the person picks a tenant by name; `signInTenants()` reads the list). The names come from `GET /api/auth/sign-in-tenants` (no sign-in needed: the tenants that are active and not marked deleted, by name); the first entry is blank and means the person's first tenant; when the list cannot be read the drop-down holds only the blank entry. `login(userName, password, tenantId?)` posts the `tenantId` only when a tenant is picked, and a 403 says the person is not a member of that tenant or it is switched off (`TenantWords`).

## The first administrator

While the user table has no rows the sign-in turns into "Create the first administrator": a Confirm password box shows, the tenant drop-down hides and the button reads "Create and sign in". The page asks `GET /api/auth/first-person` when it opens (`{ "open": true }` while the table is empty; false when the API cannot say), refuses a password under 8 characters or two different ones before any call, then posts `{ userName, password }` to `POST /api/auth/first-person` and signs the person in as usual. A 409 says someone was added first and shows the plain sign-in. Whoever reaches an empty system first claims it. See `API_UserDirectory_v1.md` for the routes.

## Why nobody can sign in

The sign-in page reads the database check of the API (`GET /api/health/database`, `DatabaseCheckWriter` in Core) when it opens and after a sign-in fails, and shows why nobody can sign in: the database cannot be opened, the login is refused, the tables are missing, nobody has a password, no tenant is active, or the API does not answer. The sentences with the fix come from the API in Development; otherwise the page points at the API window.

## AuthProvider=Auth0

With `AuthProvider=Auth0` the group writes a different `auth.ts` (Authorization Code with PKCE: `authorizeUrl`, `login`, `completeLogin`, `logout`, `endSession`; the session is in memory only and the PKCE flow is kept in sessionStorage for the callback), a `LoginPage` with one button and no password box, an `AuthCallbackPage` for `/callback` (the shell adds the route and `client.ts` calls `endSession` on a 401), and tests for each. See [Auth0.md](../Auth0.md).
