# Plan: sign-in through Keycloak, each user sees only their own data (BIL-126)

Jira: [BIL-126](https://aldisadom.atlassian.net/browse/BIL-126). Epic: BIL-89 (Billeris).
Blocked by BIL-128 (Done). The Keycloak side (realm `home`, its clients, scopes and groups) is in
HomeServer (`services/identity/configure.sh`), not in this issue.

Written on 2026-12-27 from the issue description and the code on master in all four repos, checked
with `sync-repos.sh` (all `ok`, on up-to-date master), and HomeServer read for the Keycloak setup.
None of the sign-in code below was tried yet: the BIL-128 research left Biller's sign-in (Blazor
Server tokens, Swagger, scope checks) to this issue, so the steps marked "try first" are tried on
the test stack before the rest is built on them.

The repos, this plan and Jira are public: no secrets, real addresses or Keycloak user ids in git.
The test realm's values (step 8) are throwaway, like Dev's database password.

## Open questions

None.

Answered (the user, 2026-12-28; Swagger and scripts on 2026-12-30 and 2026-12-31):
- **No scripts through `billio-api` for now.** Apache's `GatewayLogin` checks a `scripts/token.sh`
  token and then removes the `Authorization: Bearer` header (HomeServer `host/apache/gateway.conf`,
  "the app doesn't get it"), so Biller gets no token and answers 401. `billio-api` stays as it is:
  people use Billio through the front end, which calls the API over the containers' network.
  Letting scripts through is a later HomeServer change (Out of scope). Biller needs no code for it:
  it already takes such a token as its person (below).
- **Script tokens ask for the read scopes too** (HomeServer, Dependencies): `scripts/token.sh` asks
  only for the five `biller.<part>.readwrite` scopes, and Keycloak leaves out what the person's
  roles don't give, so a `billio/customerAdmins` person (`biller.sellers.read` only) would get no
  sellers scope. The script also asks for the five `.read` scopes.
- **An invoice's PDF needs the user's name.** The PDF prints "Invoiced by: {name} {last name}" from
  the user's current details, and a new person's user starts empty. `POST /invoices/generate`
  answers 400 while the user's name or last name is empty; creating and editing invoices doesn't
  need it. The front end still sends a person with an empty name to "My details" (decision 10).
- **Scripts' tokens** (client `claude`): since HomeServer's BIL-133, Claude and scripts work as the
  person signed in on that computer (`scripts/token.sh`, a device sign-in), with that person's
  `sub`, groups and roles. Biller treats such a token as that person: the same user and data, and
  only the scopes the person's roles give. No code; there are no service accounts.
- **`biller.read` and `biller.write`** go: the API checks only the ten per-part scopes. HomeServer
  has dropped the two (its master, 2026-12-30).
- **Front-end tokens** (5 minutes, realm `home`; a Billio page stays open for hours): the front end
  renews the access token with the refresh token when it has under 30 seconds left; when that
  fails it signs in again (decision 10). No HomeServer change.
- **No Swagger in Prod**: neither the page nor its JSON. Swagger runs only in `Dev`, where it
  signs in through the test realm (decision 11). So realm `home` needs no `biller-swagger` client.
- **`render-page.sh`** stays and signs in through the test realm (step 8).

## Goal

- People sign in to Billio with their Keycloak account (realm `home`). A Keycloak token of the
  person signed in on a computer is taken as that person, once HomeServer lets scripts reach the
  API (later). Swagger only in `Dev`.
- The API accepts only Keycloak access tokens for `biller-api`, and checks the controller's scope:
  `biller.<part>.read` to read, `biller.<part>.readwrite` to read and change, for sellers,
  customers, items, series and invoices. `/health` stays open.
- Each user sees and changes only their own sellers, customers, items, series and invoices. The
  user comes from the token's `sub`, never from a request.
- A user's name, last name and email are Biller's own, edited in "My details"
  (`GET`/`PUT /users/me`). A person new to Biller gets an empty user on their first call.
- Biller's own login, passwords, salts and pepper go. The existing users are linked to their
  Keycloak accounts by SQL on the server.

## Current state (master @ 6d18753)

Siblings, from `sync-repos.sh` (check mode) on 2026-12-27: all `ok`, on up-to-date master:
BillerContracts 522bfd0, BillerFrontEnd 37dd4e3, BillioIntegrationTest b775f62. All reference
BillerContracts 7.0.0. HomeServer: master 9881f55 (read again on 2026-12-30), with the groups,
the hand-made roles and scopes, and `claude` as the signed-in person.

| Where | What |
|---|---|
| Authentication | `Program.cs` calls `UseAuthorization()`; no authentication scheme is registered and no controller has `[Authorize]`. This plan adds both |
| Who owns what | Requests name their user: `SellerAddRequest.UserId`, `SellerGetRequest.UserId?`, `InvoiceAddRequest.UserId`, `InvoiceGetRequest.UserId?`. `InvoiceService.Validate` checks that the seller is the user's (`SellerService.GetForUser`, 400), the customer the seller's (`CustomerService.GetForSeller`), the items the customer's (`ItemService.CheckForCustomer`). The repositories below read and change rows by id; this plan adds the user to their SQL |
| `users` (001, 029, 030) | `id`, `email` NOT NULL (`constrain_email` UNIQUE, index `idx_users_email`), `password` NOT NULL, `name` NOT NULL, `last_name` NOT NULL, `salt` NOT NULL. Referenced by `sellers.user_id` (`fk_user_id`, no cascade), `invoices.user_id` (index `idx_invoices_user_id`, 043) and `users_permissions` (004, 005; unused by the code) |
| `UserController` (`users`) | `POST Login` (email and password), `GET {id}`, `GET` (every user, paged), `POST`, `PUT` (`Id`, `Name`, `LastName`), `DELETE {id}` |
| `UserService`, `UserRepository` | `Login`, `Get(id)`, `Get(ids)` (invoice lists), `Get(query)`, `Add` (BCrypt with a salt and the pepper), `Update` (name, last name), `Delete`; repository `Get(email)` for the login. `IPasswordEncryptionService`, `PasswordEncryptionService`, `Domain/IOptions/PasswordEncryption`, `BCrypt.Net-Next` 4.2.0 in `Application.csproj` |
| Validators | `UserAddValidator` (name, last name, email, password strength), `UserLoginValidator`, `UserGetValidator`, `UserUpdateValidator` (`Id`, name, last name; drawable on the PDF). `SellerAddValidator`, `SellerGetValidator`, `InvoiceAddValidator`, `InvoiceGetValidator` each check `UserId` |
| Repositories by id | `SellerRepository.Get(id)`, `CustomerRepository.Get(id)`, `SeriesRepository.Get(id)`, `ItemRepository.Get(id, version)`, `GetVersions(itemId, customerId)`, `GetCustomerPrice(id, customerId)`, `InvoiceRepository.Get(id)`: by id only. Item `Update`/`Delete` and invoice `Delete`/`UpdateStatus` answer 404 from the affected-row count; seller, customer and series `Update`/`Delete` read with the service's `Get(id)` first |
| Lists | `sellers`: `@UserId IS NULL OR user_id = @UserId`; `customers`, `series`: optional `SellerId`; `items`: optional `SellerId`, `CustomerId`; `invoices`: optional `UserId`, `SellerId`, `CustomerId` |
| PDF | `InvoiceDocumentSF` and `InvoiceDocumentADA` print "Invoiced by: {User.Name} {User.LastName}", the invoice's user's current details (`InvoiceService.Get` → `UserService.Get(invoice.UserId)`) |
| Swagger | `StartupSwagger`: no security definition |
| `ErrorChecking` | `UnauthorizedAccessException` and `SecurityException` → 401 with an `ErrorResponse` |
| Settings | `PasswordEncryption:Pepper`: committed test value in `appsettings.Dev.json`; in Prod from `.env` (`BILLER_PEPPER`) through compose (`PasswordEncryption__Pepper`). No sign-in settings |
| `docker-compose.yml`, `.env.example` | `webapi` gets `PasswordEncryption__Pepper=${BILLER_PEPPER:?…}`; no `extra_hosts`. `docker-compose.ci.yml`: an override CI uses only for `logs` and `down` |
| `.github/workflows/CI.yaml` | The integration job writes `.env` (database, pgAdmin, pepper), starts `docker-compose.yml`, waits for `/health`. `COVERAGE_MIN_LINE` 94.8, `COVERAGE_MIN_BRANCH` 90.5 |
| `_test-stack` scripts | `test-stack.sh up`: Postgres, migrations, API (`Dev`), optionally the front end; `seed` posts a user, then a seller and an invoice with its `userId`. `run-integration.sh` exports the six `ClientsOptions__*Url`. `render-page.sh` fetches a page with `curl`, no sign-in |
| Docs | `docs/api-restrictions.md` has the users rows (`Login` 401, email used 400, delete with sellers 400) and "400 when the user doesn't exist" for `POST /sellers` and `POST /invoices`. README "Secrets" and "Configuration" describe the pepper; "Configuration" names `Prod` and `Dev` (#107; it said `LocalDocker` before). `CLAUDE.md` Environments: "The database password and the pepper are such a setting". `REVIEW.md`: "A password, hash, or salt ends up in a response, log, or invoice" |
| BillerContracts 7.0.0 | `Requests/User`: `UserAddRequest` (with `PasswordScore`, `PasswordAdvisor` in the same file), `UserLoginRequest`, `UserGetRequest`, `UserUpdateRequest` (`Id`, `Name`, `LastName`). `Responses/User`: `UserResponse` (`Id`, `Name`, `LastName`, `Email`), `UserListResponse`, `UserLoginResponse`. `SellerResponse.UserId`, `InvoiceResponse.UserId`. `IUserClient`: `Login`, `Get()`, `Get(request)`, `Get(id)`, `Add`, `Update`, `Delete`. `BaseHttpClient` sends no `Authorization` header (its `headerParameters` are unused by the clients); the clients take `IOptions<ClientsOptions>` and `IHttpClientFactory` and are registered scoped by `AddBillerClients` |
| BillerFrontEnd | Blazor Web App, every page interactive server (`App.razor`), no sign-in. Pages `Users/Users`, `Users_add`, `Users_id`, `Users_login` (calls `Login`), `Users_update`; NavMenu "Users". `Sellers_add.razor` has a User Id box (`?userId=`). `Invoices_add.razor` has a User Id box (`?userId=`), loads the user into a field it never shows, and lists sellers with `SellerClientExtensions.GetAllForUser(userId)`. `UserResponse.ToUpdateRequest` (`Id`, `Name`, `LastName`) with its test. Compose: `ASPNETCORE_ENVIRONMENT=Prod`, port `127.0.0.1:8080`, no `.env` (`.gitignore` has no `.env` line; `.dockerignore` has). `CLAUDE.md`: "One owner" |
| BillioIntegrationTest | TUnit chain users → sellers → customers → items → invoices. `UserTests.cs` (546 lines) adds, reads, updates, deletes and logs in users; sellers point at `UserTestDataSources.SavedUsers[email]`; `InvoiceTest.cs` keys its data `Item×Customer×Seller×User`. `TestClients`: one service provider, no token. `TestPreparation` deletes all data, users too, through the API. CI clones Biller, writes a throwaway `.env` (#41) and runs `docker compose up` |
| HomeServer (Keycloak 26.8.4) | Realm `home` at `https://auth.<domain>`: access tokens 300 s, sessions 12 h idle and 24 h at most (with "Remember me" 14 and 30 days), no direct password grants. Clients (`configure.sh`, master 9881f55): `biller-frontend` (confidential, redirect `https://billio.<domain>/signin-oidc`, logout `/signout-callback-oidc`), `claude` (public, device sign-in through `scripts/token.sh`, as the person signed in on that computer; audience `gateway` and the person's groups; the script asks for the five `biller.<part>.readwrite` scopes), `gateway`, `nextcloud`, `pgadmin`. The ten realm roles `biller.<part>.read`/`readwrite` and the ten client scopes of the same names (each adds audience `biller-api`, granted only with its role, optional on `biller-frontend` and `claude`) are made by hand in the admin console (HomeServer README). Groups below `billio` give the roles (`billio/admins`, `billio/sellerAdmins`: all; `billio/customerAdmins`: all but `biller.sellers.readwrite`). No client for Swagger. Apache: `GatewayLogin billio 8080 billio` and `GatewayLogin billio-api 8090 billio` (`Require claim aud:gateway`, also for bearer tokens, then the `Authorization` header is removed before the app) |

## How a request finds its user

1. JwtBearer checks the token's signature, issuer, lifetime and audience `biller-api`
   (`MapInboundClaims = false`, so `sub` and `scope` keep their names). No token or a bad one: 401.
2. `BillerUserClaims` (an `IClaimsTransformation`) takes `sub`, calls `IUserService.GetOrAddId`,
   and adds the claim `biller_user_id`. A person new to Biller gets an empty user here.
3. The controller's policies check `scope`. Without the scope: 403.
4. The action passes `User.UserId()` to every service call; the service passes it to the
   repository, whose SQL filters by it. Another user's id is answered like an id that doesn't exist.

## Database, before and after

| Table | Before | After |
|---|---|---|
| `users` | `id`, `email` NOT NULL UNIQUE (`constrain_email`, `idx_users_email`), `password`, `name`, `last_name`, `salt` | `id`, `email`, `name`, `last_name` (NOT NULL, DEFAULT `''`; email no longer unique), `subject` (UNIQUE `users_subject`, null until linked) |
| everything else | | unchanged |

## Design decisions

From the issue (the user's), with what the code adds.

1. **Keycloak tokens for `biller-api`.** The API takes access tokens from realm `home`
   (`https://auth.<domain>/realms/home`) whose audience is `biller-api`. `/health` stays
   anonymous (compose, CI and the test stack wait on it). Everything else needs a token through
   the fallback policy, so a new controller is closed until it says otherwise. The fallback also
   applies to requests without an endpoint, so `UseSwaggerWithUI()` moves before
   `UseAuthentication()`: the Swagger page loads without a token, its calls send one. 401 and 403
   come from the framework, without an `ErrorResponse` body.
2. **One scope per controller (issue), read and readwrite.** A read policy accepts
   `biller.<part>.read` or `biller.<part>.readwrite`; a readwrite policy only the second. Each of
   the five controllers gets `[Authorize(Policy = <part> read)]`, and each action that changes
   data adds `[Authorize(Policy = <part> readwrite)]`: ASP.NET Core requires both, so a change
   needs readwrite. The ten policies are registered in one loop from the space-separated `scope`
   claim. Reason: one attribute per controller and one per changing action, no custom policy
   provider.

   | Controller | Read | Readwrite |
   |---|---|---|
   | `sellers` | `GET /sellers/{id}`, `GET /sellers` | `POST`, `PUT /sellers`, `DELETE /sellers/{id}` |
   | `customers` | `GET /customers/{id}`, `GET /customers` | `POST`, `PUT /customers`, `DELETE /customers/{id}` |
   | `items` | `GET /items/{id}`, `GET /items/{id}/versions`, `GET /items` | `POST`, `PUT /items`, `PUT` and `DELETE /items/{id}/customers/{customerId}`, `DELETE /items/{id}` |
   | `series` | `GET /series/{id}`, `GET /series` | `POST`, `PUT /series`, `DELETE /series/{id}` |
   | `invoices` | `GET /invoices/{id}`, `GET /invoices`, `POST /invoices/generate` (makes a PDF, changes nothing) | `POST`, `PUT /invoices`, `PUT /invoices/update_status`, `DELETE /invoices/{id}` |
   | `users` | `GET /users/me`, `PUT /users/me`: a valid token, no scope (the fallback policy) | |
   | `health` | open (`[AllowAnonymous]`) | |

   `/users/me` needs no scope: everyone signed in may see and edit their own details, and the
   issue lists no users scope. The scope names are constants in BillerContracts (`BillerScopes`),
   because the API, the front end and Swagger must use the same ten names.
3. **The token says who, Biller says everything else (issue).** `users` gets `subject`, the
   Keycloak account's `sub`: unique, and null for an existing user until it is linked. Name, last
   name and email are never taken from the token. `GetOrAddId(subject)` is one statement (the issue's
   `INSERT ... ON CONFLICT (subject)`, with `DO UPDATE` instead of `DO NOTHING`):

   ```sql
   INSERT INTO users (subject) VALUES (@Subject)
   ON CONFLICT (subject) DO UPDATE SET subject = EXCLUDED.subject
   RETURNING id
   ```

   `DO UPDATE` returns the id also when the row exists, and also when two first calls come at once
   (the layout's `GET /users/me` and the page's own call, on most first visits): the second waits
   for the first and gets its row. `DO NOTHING` would return no row then. The cost is one row
   write per request, nothing at a few users. It runs in `BillerUserClaims`
   (How a request finds its user), once per request, the one place that needs `sub`; the subject
   stays in the database (no `Subject` on the entity, model or response). A token without `sub`
   gets no user claim, and `User.UserId()` throws `UnauthorizedAccessException` (401 through
   `ErrorChecking`).
4. **`users` loses its login (issue).** `password` and `salt` go, with `POST /users/Login`, the
   pepper, `PasswordEncryptionService` and BCrypt. Name, last name and email default to `''`, so
   the first call adds a row with only `subject`. Email is no longer unique (`constrain_email` and
   `idx_users_email` go): the login by email is gone, and every new user starts with an empty
   email, so the second new user would break the constraint.
5. **Users endpoints: only "My details".** `GET /users/me` returns the caller's `UserResponse`;
   `PUT /users/me` sets `Name`, `LastName` and `Email` (`UserUpdateRequest` without `Id`, with
   `Email`), validated as `POST /users` was: all required, a valid email, drawable on the PDF.
   `GET /users`, `GET /users/{id}`, `POST /users`, `PUT /users`, `DELETE /users/{id}` and
   `POST /users/Login` go: a person sees only themselves, and accounts are made in Keycloak (issue).
6. **Every query is the user's.** Each repository read and write that an endpoint reaches takes
   the user id and filters by it in SQL: `sellers.user_id`, through the seller for customers,
   series and items, `invoices.user_id` for invoices. The statuses stay those of today:

   | Resource | Asked for, changed or deleted by its id (also versions, customer price, generate, status) | Named as the parent or part of another request |
   |---|---|---|
   | Seller | 404 | `POST /items`, `POST`/`PUT /invoices`: 400 "Seller id … is invalid for user id …" (`GetForUser`); `POST /customers`: 400 "Series id … is invalid for seller id …" (the user's series lookup, as today); `POST /series`: 404 (its `Get`, as today) |
   | Customer, series | 404 | 400 from `GetForSeller`, as today (the seller is checked first) |
   | Item | 404 | 400 from `CheckForCustomer`, as today |
   | Invoice | 404 | |

   A list shows only the user's rows; a filter with another user's id gives an empty page, as an
   unknown id does today. Unscoped stay: `Get(ids)` of sellers, customers and users (the ids come
   from the user's invoices), `GetIdsForCustomer` (the customer is checked first) and
   `MarkOverdue` (the nightly job, for everyone). Seller, customer and series `Update`/`Delete`
   keep their check-then-write: the scoped `Get` first, then the write by id. Item and invoice
   writes that answer from the affected-row count filter in their own SQL.
7. **`UserId` leaves the requests (issue).** `SellerAddRequest`, `SellerGetRequest`,
   `InvoiceAddRequest`, `InvoiceGetRequest`. The responses keep `UserId` (`SellerResponse`,
   `InvoiceResponse`): it is always the caller's own id, and the issue removes it only from the
   requests.
8. **The clients send the token (issue) through a provider each consumer registers.**
   BillerContracts gets `IAccessTokenProvider` (`Task<string> GetAccessToken()`); `BaseHttpClient`
   takes it and sends `Authorization: Bearer <token>` on every call. Reason: the clients are
   scoped, so in the front end they get the circuit's token holder (decision 10); a
   `DelegatingHandler` from `IHttpClientFactory` runs in its own scope and can't reach it. Removing
   and changing members makes it 8.0.0.
9. **Existing users are linked by hand (issue).** At deploy, one SQL command per user on the
   server, before their first sign-in, and again after Keycloak is rebuilt (new account ids). The
   README has the command; the ids stay on the server.
10. **The front end signs in as `biller-frontend` (issue).** OpenID Connect code flow with its
    secret from `.env`, a cookie, the tokens saved in it (`SaveTokens`). Every page needs a
    signed-in person (fallback policy); static files don't. The tokens reach the circuit through
    the `App` component: it reads them from the `HttpContext` of the first request and hands them
    to `Routes` as a parameter, which puts them into a scoped token holder that implements
    `IAccessTokenProvider` (the documented way for interactive server rendering; try first). It
    renews the access token with the refresh token when under 30 seconds are left (answered); a
    token that can't be renewed sends the page to
    `/signin?returnUrl=…`, which asks Keycloak again (silently while its session lasts). The user
    pages and the login page go; "My details" (`/users/me`) replaces them, and the layout sends a
    person with an empty name there once per circuit (issue: the front end asks them to fill in
    their details). A "Sign out" link ends both sessions. No hint text (ask first).
11. **Swagger only in `Dev`** (answered, 2026-12-30). `Program.cs` calls `UseSwaggerWithUI()` only
    when the environment is `Dev`; in Prod `/swagger` doesn't exist (the fallback policy answers
    401 there, like any unknown path). `ConfigureSwagger()` stays unconditional, so the example
    tests and the build don't change. In `Dev` Swagger signs in with Authorization Code and PKCE
    through the test realm's public client `biller-swagger` (a page in the browser can't keep
    `biller-frontend`'s secret), and the ten scopes are listed in its "Authorize" dialog. Reason:
    Prod's API is used by Billio, not by hand, and realm `home` then needs no Swagger client.
12. **Tests get tokens from a test realm (issue).** One realm file in Biller
    (`tests/keycloak/biller-test-realm.json`), imported by a Keycloak container on the test stack
    and in both CIs. Two test people (`tester1`, `tester2`) sign in with a password through a
    public client `biller-test` that allows password grants and gets the ten scopes, and through
    `biller-test-reader`, which gets only the read scopes. Reason: one test person is the same
    Biller user in the integration tests, `seed`, `render-page.sh`, the browser and Swagger, with
    no service accounts. Password grants exist only in the test realm. The user's local stack on
    the dev PC uses the test realm too, started as CI starts it, through a new `make run-dev`
    (`BILLER_ENVIRONMENT=Dev`, `-f docker-compose.yml -f docker-compose.ci.yml`); `make run-local`
    does the same with the local contracts. The front end then runs as `Dev` too
    (`BILLER_ENVIRONMENT=Dev` in its compose, step 11). Its Swagger (8090) and front end (8080)
    sign in as a test person; realm `home` is reached only from the server (decision 14).
13. **Two Keycloak addresses in Dev.** Browsers and the tests reach the test realm at
    `http://localhost:8093/realms/biller-test`, containers at `http://keycloak:8080`. Keycloak runs
    with `KC_HOSTNAME=http://localhost:8093` and `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true`, so every
    token's issuer is the localhost one. `Auth:Authority` is that issuer (Swagger and the front end
    send browsers there); Dev alone sets `Auth:MetadataAddress` to the container address, where
    the API and the front end fetch the keys and the front end redeems the code. Prod has only
    `Auth:Authority`. Try first.
14. **Containers reach `auth.<domain>` at home** through `extra_hosts:
    "${BILLER_AUTH_HOST:?…}:host-gateway"` on `webapi` and `frontend` (HomeServer's plan, step 3,
    asks for it): Apache on the host answers, and no address goes into git. Check on the server.
15. **Deploy the API and the front end together.** The old front end sends no token; the new one
    needs the new API.
16. **The domain stays out of git (BIL-134).** The repos are public and don't name the home
    server's domain, so Prod's `Auth:Authority` isn't in `appsettings.Prod.json`: compose sets
    `Auth__Authority=${BILLER_AUTH_AUTHORITY:?…}` from `.env`, and `extra_hosts` takes
    `BILLER_AUTH_HOST`, in Biller and in BillerFrontEnd. `.env.example` lists both keys empty. A
    dev PC and both CIs' throwaway `.env` set them to the test realm's
    (`http://localhost:8093/realms/biller-test`, and any host name, such as `auth.test`); the test
    stack runs without compose and passes `Auth__Authority` itself. Plans, READMEs and comments
    write `<domain>`.

## Dependencies

- **BIL-128** (blocker): Done.
- **HomeServer** (the issue puts Keycloak's setup there): nothing left on its master for signing
  in to Billio as of 2026-12-30. Not blocking the deploy: `scripts/token.sh` also asks for the
  five `biller.<part>.read` scopes (answered); which issue carries it is the user's call. The groups
  are merged (#32), the ten roles and scopes are made by hand in the admin console and given to
  the groups below `billio` and to `biller-frontend` and `claude`, `biller.read` and
  `biller.write` are gone, and `claude` works as the signed-in person (BIL-133).
  Before the deploy, check in the admin console of the server that the roles, scopes and groups
  are there.
- **BIL-90** (ReOpened, invoice summary endpoints by seller) and **BIL-75** (To Do, units on item
  queries): whichever lands after this one filters its queries by the user (the `CLAUDE.md` line
  in step 7).
- **BIL-87** (To Do, front-end page tests with bUnit): its pages then need a signed-in state.
- **BillioIntegrationTest's CI `.env`**: fixed before this issue (BillioIntegrationTest #41, with
  Biller #107 for the README's `LocalDocker`).

## Step 0: Setup

Branch `BIL-126-<slug>` in Biller, BillerContracts, BillerFrontEnd and BillioIntegrationTest (the
CIs pair same-name branches). The `Plan:` line in the Jira description.

## Step 1: BillerContracts 8.0.0

- Remove `Requests/User/UserAddRequest.cs` (with `PasswordScore` and `PasswordAdvisor`),
  `UserLoginRequest.cs`, `UserGetRequest.cs`, `Responses/User/UserLoginResponse.cs`,
  `UserListResponse.cs`.
- `UserUpdateRequest`: remove `Id`, add `string Email`. Remove `UserId` from `SellerAddRequest`,
  `SellerGetRequest`, `InvoiceAddRequest`, `InvoiceGetRequest`. Keep `UserResponse`,
  `SellerResponse.UserId`, `InvoiceResponse.UserId` (decision 7).
- New `BillerScopes` (`Contracts/`, namespace `BillerContracts`): the ten scope names as constants
  (`SellersRead = "biller.sellers.read"`, `SellersReadWrite = "biller.sellers.readwrite"`, …) and
  `All`, the ten in a list.
- New `Clients/IAccessTokenProvider.cs`. `BaseHttpClient(IHttpClientFactory, IAccessTokenProvider,
  string urlBase)`; `SendAsync` sets `request.Headers.Authorization = new("Bearer", await
  GetAccessToken())`. Each client's constructor takes the provider and passes it on.
- `IUserClient`/`UserClient`: `Get()` (`GET me`) and `Update(UserUpdateRequest)` (`PUT me`); the
  other methods go.
- `Clients.Tests`: `BaseHttpClientTest` checks the header; the client tests build their clients
  with a fake provider; `UserClientTest` for the two methods; `DependencyInjectionTests` registers
  a provider.
- README and `docs/README_lt.md`: a consumer registers its `IAccessTokenProvider` (scoped) next to
  `AddBillerClients`.
- Publish `8.0.0-preview.<run>` from the branch for the other three repos; 8.0.0 from master at the
  end.

## Step 2: Migration (`_add-db-migration`, next free number, 044 today)

```sql
--liquibase formatted sql

-- changeset Aldis:44
-- comment: Users sign in through Keycloak (BIL-126). subject is the Keycloak account's sub: unique, null until an existing user is linked by hand. password and salt go with Biller's own login. name, last_name and email default to '' for the user a first sign-in adds, and email is no longer unique: the login by email is gone, and new users all start with an empty one; idx_users_email served only the login. The rollback can't bring back the password hashes: every user gets an empty password and salt, so the old POST /users/Login refuses everyone. An email that several users share becomes the user id for all but the first. The links to Keycloak go.
ALTER TABLE users
    ADD COLUMN subject character varying(255),
    ADD CONSTRAINT users_subject UNIQUE (subject),
    DROP CONSTRAINT constrain_email,
    DROP COLUMN password,
    DROP COLUMN salt,
    ALTER COLUMN name SET DEFAULT '',
    ALTER COLUMN last_name SET DEFAULT '',
    ALTER COLUMN email SET DEFAULT '';

DROP INDEX idx_users_email;

-- rollback CREATE INDEX idx_users_email ON users (email);
-- rollback UPDATE users u SET email = u.id::text WHERE EXISTS (SELECT 1 FROM users o WHERE o.email = u.email AND o.id < u.id);
-- rollback ALTER TABLE users ALTER COLUMN name DROP DEFAULT, ALTER COLUMN last_name DROP DEFAULT, ALTER COLUMN email DROP DEFAULT, ADD COLUMN password character varying NOT NULL DEFAULT '', ADD COLUMN salt character varying(255) NOT NULL DEFAULT '', ADD CONSTRAINT constrain_email UNIQUE (email), DROP COLUMN subject;
-- rollback ALTER TABLE users ALTER COLUMN password DROP DEFAULT, ALTER COLUMN salt DROP DEFAULT;
```

Check: `test-stack.sh rollback-check --table users` with two users that share an email and one
with a subject.

## Step 3: Domain and Infrastructure

- `UserEntity`: remove `Password`, `Salt`. `IUserRepository`: `GetOrAddId(string subject)`
  (decision 3), `Get(id)`, `Get(ids)`, `Update` (`SET name=@Name, last_name=@LastName,
  email=@Email WHERE id=@Id`). `Get(email)`, `Get(page, pageSize)`, `Add` and `Delete` go.
- Remove `Domain/IOptions/PasswordEncryption.cs`.
- Every repository method an endpoint reaches takes `Guid userId` (decision 6):

  | Repository | Change |
  |---|---|
  | `SellerRepository` | `Get(id, userId)`: `WHERE id=@Id AND user_id=@UserId`. `Get(userId, page, pageSize)`: `WHERE user_id=@UserId` (no longer optional) |
  | `CustomerRepository` | `Get(id, userId)`: `JOIN sellers sl ON sl.id = c.seller_id ... AND sl.user_id=@UserId`. `Get(userId, sellerId, page, pageSize)`: the same join in both the count and the page |
  | `SeriesRepository` | `Get(id, userId)` and `Get(userId, sellerId, page, pageSize)`: the same join |
  | `ItemRepository` | `Get(id, version, userId)`: `JOIN sellers s ON s.id = i.seller_id AND s.user_id=@UserId` (the customer and price queries run only for a found item). `Get(userId, sellerId, customerId, …)`: `i.seller_id IN (SELECT id FROM sellers WHERE user_id=@UserId)`. `GetVersions(itemId, customerId, userId)`: joins `items` and `sellers` (today it has no join). `GetCustomerPrice(id, customerId, userId)`: the join. `Update(item, userId)`: the `item` CTE filters by the user, and the final `UPDATE items i ... FROM item WHERE i.id = item.id`, so another user's item changes nothing and answers 404. `Delete(id, userId)`: `AND seller_id IN (SELECT id FROM sellers WHERE user_id=@UserId)` |
  | `InvoiceRepository` | `Get(id, userId)`: `AND i.user_id=@UserId`. `Get(userId, sellerId, customerId, …)`: `i.user_id=@UserId` (no longer optional). `UpdateStatus(id, status, userId)`, `Delete(id, userId)`: `AND user_id=@UserId` |

  Unchanged: `Get(ids)` of sellers, customers and users, `GetIdsForCustomer`, `SetCustomer`,
  `RemoveCustomer` (after the scoped `GetCustomerPrice`), the seller, customer and series
  `Add`/`Update`/`Delete`, `InvoiceRepository.Add`/`Update`, `MarkOverdue`.

## Step 4: Application

- `UserModel`: remove `Password`. `IUserService`: `GetOrAddId(subject)`, `Get(id)`, `Get(ids)`,
  `Update(user)`. `Login`, `Get(query)`, `Add`, `Delete` go. Remove `IPasswordEncryptionService`,
  `PasswordEncryptionService`, its registration, and `BCrypt.Net-Next` (`docs/package-limits.md`
  read first; removing needs no check there). `UserMappingProfile`: `ToEntity`/`ToModel` without
  `Password`; `ToModel(UserUpdateRequest)` maps `Name`, `LastName`, `Email`; the add and login
  mappings go.
- Every service method a controller calls takes `Guid userId` last and passes it down:
  `SellerService` (`Get(id, userId)`, `Get(query, userId)`, `Add` sets `seller.UserId`, `Update`,
  `Delete`; `GetForUser` reads with the scoped `Get`), `CustomerService` (`Add` passes `userId`
  to its series lookup, which then finds only the user's series, so another user's seller gets
  that lookup's 400 with no seller check of its own; `GetForSeller(id, sellerId, userId)`),
  `SeriesService` (`Add`: `_sellerService.Get(series.SellerId, userId)`; `GetForSeller(id,
  sellerId, userId)`), `ItemService` (gets `ISellerService`: `Add` checks
  `GetForUser(item.SellerId, userId)`, so an unknown seller gets that 400 instead of the foreign
  key's), `InvoiceService` (`Add` sets `invoice.UserId`; `Get`, `GeneratePDF`, `Update`,
  `UpdateStatus`, `Delete`; `Validate` uses `invoiceData.UserId`).
- `InvoiceService.GeneratePDF`: after `Get`, a `ValidationException` (400) when
  `invoiceData.User.Name` or `LastName` is empty, naming `PUT /users/me` (answered). The user is
  already loaded there, so no extra read.

## Step 5: Validators

- Remove `UserAddValidator`, `UserLoginValidator`, `UserGetValidator` and their registrations.
- `UserUpdateValidator`: no `Id` rule; `Email` with `EmailValidator.IsValidEmail` and
  `DrawableOnPdf`, as `UserAddValidator` had.
- Remove the `UserId` rules of `SellerAddValidator`, `SellerGetValidator`, `InvoiceAddValidator`,
  `InvoiceGetValidator`.

## Step 6: WebAPI

- `WebAPI.csproj`: `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.x (MIT, `net10.0`).
- New `Capabilities/StartupAuthentication.cs`, `ConfigureAuthentication(configuration)`, called
  from `Program.cs` next to `ConfigureSwagger`: JwtBearer from `Auth:Authority`,
  `Auth:MetadataAddress` (Dev only), `Auth:Audience`, `Auth:RequireHttpsMetadata`, with
  `MapInboundClaims = false`; `BillerUserClaims` as the `IClaimsTransformation`; authorization with
  the fallback policy (an authenticated user) and the ten scope policies (decision 2), named by the
  `BillerScopes` constants. `Program.cs`: `UseSwaggerWithUI()`, then `app.UseAuthentication()`
  and `UseAuthorization()`, after `ErrorChecking` (decision 1).
- New `Capabilities/BillerUserClaims.cs`: adds `biller_user_id` once (it may run twice in a
  request), and the `ClaimsPrincipal.UserId()` extension.
- Controllers: the attributes of decision 2; every action passes `User.UserId()`.
  `HealthController`: `[AllowAnonymous]`. `UserController`: `GET me`, `PUT me`, the rest goes.
- `StartupSwagger` (decision 11): an OAuth2 security definition (Authorization Code:
  `{Auth:Authority}/protocol/openid-connect/auth` and `/token`, the ten scopes from
  `BillerScopes.All`), the requirement on every operation, and in `UseSwaggerWithUI`
  `OAuthClientId(Auth:SwaggerClientId)` and `OAuthUsePkce()`. `Program.cs` calls
  `UseSwaggerWithUI()` only in `Dev`. Swashbuckle 10 uses Microsoft.OpenApi 2 (security scheme
  references changed).
- Swagger examples: remove `UserAddRequestExample`, `UserListResponseExample`,
  `UserLoginRequestExample`, `UserLoginResponseExample`; `UserUpdateRequestExample` without `Id`,
  with `Email`; `SellerAddRequestExample`, `InvoiceAddRequestExample` without `UserId`.
- `StartupInjection`: `services.Configure<PasswordEncryption>` goes.
- Settings, both env files (`Auth:Authority` and `Auth:MetadataAddress` differ on purpose):

  | Key | Prod | Dev |
  |---|---|---|
  | `Auth:Authority` | not in the file: `.env`'s `BILLER_AUTH_AUTHORITY` (decision 16) | `http://localhost:8093/realms/biller-test` |
  | `Auth:MetadataAddress` | | `http://keycloak:8080/realms/biller-test/.well-known/openid-configuration` |
  | `Auth:RequireHttpsMetadata` | `true` | `false` |
  | `Auth:Audience` | `biller-api` | `biller-api` |
  | `Auth:SwaggerClientId` | (none: no Swagger, decision 11) | `biller-swagger` |

  `PasswordEncryption` leaves `appsettings.Dev.json`.
- `docker-compose.yml`: `PasswordEncryption__Pepper` goes; `webapi` gets `extra_hosts`
  (decision 14) and `Auth__Authority` (decision 16). `.env.example`: `BILLER_PEPPER` goes;
  `BILLER_AUTH_AUTHORITY` and `BILLER_AUTH_HOST` come. Both CIs' throwaway `.env` get the two keys.
- `docker-compose.ci.yml`: a `keycloak` service (`quay.io/keycloak/keycloak:26.8.4`, as
  HomeServer's; `start-dev --import-realm`, the realm file mounted at `/opt/keycloak/data/import`,
  `KC_HOSTNAME=http://localhost:8093`, `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true`, port
  `127.0.0.1:8093:8080`, `restart: unless-stopped` like `webapi`, since it is the dev PC's
  Keycloak too, on `default` and `billio_network`, so the front end's container reaches
  it at `keycloak:8080` too). Its old `certs` volume and `ASPNETCORE_URLS` lines stay (another
  change).
- `Makefile`: `run-dev` runs `BILLER_ENVIRONMENT=Dev docker compose -f docker-compose.yml -f
  docker-compose.ci.yml up -d --build`; `run-local` adds `-f docker-compose.ci.yml` and
  `BILLER_ENVIRONMENT=Dev` to its local-contracts command (a dev PC only). `run` and `update` stay
  `Prod`, for the server.

## Step 7: Rules, docs and skills

- `docs/api-restrictions.md`: the intro says every endpoint but `GET /health` answers 401 without
  a valid token and 403 without its scope (decision 2's table or a link to it), and that another
  user's seller, customer, item, series or invoice is answered as one that doesn't exist. The
  users rows go; `POST /sellers` and `POST /invoices` lose "the user doesn't exist"; `POST /items`:
  400 when the seller isn't the user's; `POST /customers`: 400 when the seller isn't the user's;
  `POST /invoices/generate`: 400 while the user's name or last name is empty.
- `CLAUDE.md`: Environments: "The database password is such a setting", and `Auth:MetadataAddress`
  is Dev only; the pepper goes; CI and `make run-dev` start the stack with
  `BILLER_ENVIRONMENT=Dev` and `-f docker-compose.yml -f docker-compose.ci.yml` (was
  `BILLER_ENVIRONMENT=Dev docker compose up -d --build`). Conventions: "The token's user
  (`User.UserId()`) goes to every service call, and every repository read and write by id
  filters by it in SQL."
- `REVIEW.md`: "A password, hash, or salt ends up in a response, log, or invoice" becomes "A token,
  refresh token or client secret ends up in a response, log, page or committed file (the test
  realm's throwaway values aside)"; add "An endpoint answers without its controller's scope, or a
  change accepts the read scope".
- README and `docs/README_lt.md`: "Secrets" without the pepper, and: the server's `.env` keeps its
  `BILLER_PEPPER` line while a `make rollback` to a version before this one may be needed (its
  compose stops without it). "Configuration": the `Auth` keys, `PasswordEncryption` goes, the
  `Dev` settings point at the test realm, and Swagger runs only in `Dev` (decision 11): the
  services table's Swagger link becomes "Swagger with `make run-dev`". New "Users": people sign in
  with their Keycloak account (HomeServer: group `billio` and a group below it); a new person gets
  an empty user and fills in "My details"; linking an existing user, on the server, before their
  first sign-in:

  ```sh
  docker exec -i billio-db psql -U postgres -d Data -v "sub=<Keycloak user ID>" -v "id=<Biller user id>" \
    <<< "UPDATE users SET subject = :'sub' WHERE id = :'id'"
  ```

  The Keycloak ID is on the person's page in the admin console (realm `home` → Users); the Biller
  ids come from `SELECT id, name, last_name, email FROM users`. If the person signed in first,
  `DELETE FROM users WHERE subject = :'sub'` their new empty user before (it fails once they made a
  seller: then merge by hand). After Keycloak is rebuilt, run it again with the new IDs. "Test":
  the test stack starts a Keycloak with the test realm.
- The user's local stack (decision 12): `CLAUDE.md` Commands: `make run-dev` (Swagger at
  http://localhost:8090/swagger, "Authorize" as `tester1`, Keycloak on 8093) and `make run-local`
  with the local contracts; README "Run" and "Local BillerContracts", and `docs/README_lt.md`:
  `make run` on the server (realm `home`), `make run-dev` or `make run-local` on a dev PC. The
  skills that use the local stack name `make run-dev` instead of `docker compose up -d --build`:
  `_add-db-migration` (seed data through Swagger), `_add-language` (sample PDFs: fill in
  `tester1`'s "My details" first, `PUT /users/me`, since `generate` needs the name) and
  `_add-api-feature` (the user's own stack; `make run-local` for contract work). The comments
  that name the old way go with them: `docker-compose.yml`'s `ASPNETCORE_ENVIRONMENT` line (Prod
  for `make run`/`update`, Dev for CI and `make run-dev`), `docker-compose.ci.yml`'s header (CI and
  the dev PC, with `BILLER_ENVIRONMENT=Dev`), `docker-compose.local-contracts.yml`'s usage line;
  and README "Configuration" and its translation: `make run-dev` and `make run-local` run `Dev`
  too.
- Skills: `_test-stack` (`SKILL.md`: Keycloak, the port, `seed` prints a token), `_add-api-feature`
  and `_write-tests` (a new controller gets the scope attributes and passes `User.UserId()`;
  controller tests set the user claim).

## Step 8: Test realm and test stack (try first)

- `tests/keycloak/biller-test-realm.json`: realm `biller-test`, `sslRequired: none` (the API's
  requests come from a container), access tokens of 1 hour (no renewing in the tests). The ten
  client scopes, each with an audience mapper `biller-api`. Clients: `biller-test` (public, password
  grants, the ten scopes by default), `biller-test-reader` (public, password grants, the five read
  scopes), `biller-frontend` (confidential, a throwaway secret, redirects
  `http://localhost:8092/signin-oidc` for the test stack and `http://localhost:8080/signin-oidc` for
  the local stack), `biller-swagger` (public, PKCE, redirects
  `http://localhost:8091/swagger/oauth2-redirect.html` and the same on 8090, web origins
  `http://localhost:8091` and `http://localhost:8090`). Every
  client keeps Keycloak's `basic` scope, which puts `sub` in the token. Users `tester1`, `tester2`
  with throwaway passwords.
- `test-stack.sh up`: starts `biller-test-keycloak` (network alias `keycloak`, port
  `TEST_STACK_KEYCLOAK_PORT`, 8094 by default because the local stack's Keycloak has 8093;
  `KC_HOSTNAME=http://localhost:<port>`, otherwise as decision 13) and waits for the realm; passes
  `Auth__Authority` with that port; `--frontend` passes the
  front end's `Auth__*`. `status` and `down` include it. `seed`: a token for `tester1` through
  `biller-test`, no user add, the seller and invoice without `userId`, and prints the token for
  `curl`.
- `run-integration.sh`: exports `Auth__TokenUrl` (and adds it to `WSLENV`).
- `render-page.sh`: signs in as `tester1` first: follows the redirect to the test realm's login
  form, posts it, then posts Keycloak's `form_post` answer back, with a cookie jar.
- `CI.yaml`, integration job: `.env` without `BILLER_PEPPER`; `up` with `-f docker-compose.yml -f
  docker-compose.ci.yml`; also waits for
  `http://localhost:8093/realms/biller-test/.well-known/openid-configuration`.

## Step 9: Unit tests (`_write-tests`)

- Remove the tests of the removed code (`PasswordEncryptionServiceTest`, the user add, login and
  get validator tests, the removed user Swagger example tests and controller and service cases).
- Services: every scoped call with the user id in its strict mock setup and `Verify`;
  `CustomerService.Add` and `ItemService.Add` refuse another user's seller; `UserService.GetOrAddId`
  and `Update` (email); `InvoiceService.GeneratePDF` refuses a user with an empty name or last
  name (a theory, one labelled row each) and never calls the document factory then.
- Controllers: each test's `ControllerContext` has a user with the `biller_user_id` claim, and the
  service is called with that id. One reflection test: every action of the five controllers that
  isn't `GET` or `POST /invoices/generate` has the readwrite policy of its controller, and the
  controller has the read one.
- `StartupAuthentication`: through `IAuthorizationService`, a read scope passes read and fails
  readwrite, readwrite passes both, another part's scope and no scope fail, and the fallback
  needs an authenticated user. `BillerUserClaims`: adds the claim once, none without `sub`.
  `UserId()`: 401 without the claim.
- `UserUpdateValidator` (email), `UserMappingProfile`, Swagger example and DI tests updated.
- Coverage per `CLAUDE.md`: compare with the minimums + 1 after the last change.

## Step 10: Integration tests (BillioIntegrationTest, same branch name)

- `ApiClients/PasswordTokenProvider.cs` (`IAccessTokenProvider`): a password-grant token from
  `Auth:TokenUrl` for one client and person, fetched once per run. `TestClients`: three sets of
  clients, `tester1` (`biller-test`), `tester2` (`biller-test`), `tester1` read-only
  (`biller-test-reader`), each its own service provider. `appsettings.json`: `Auth:TokenUrl`
  (`http://localhost:8093/...`), the client ids and the test people's throwaway passwords.
- `UserTests.cs` becomes "My details": `GET /users/me` of a new person is empty; `PUT /users/me`
  sets name, last name and email; one test per validation error. The invoice tests that make a
  PDF `[DependsOn]` the test that sets `tester1`'s name. Left out: an integration case for the 400
  on `generate` with an empty name (it needs a third person with a whole seller-to-invoice chain);
  the unit test covers it.
- Sellers, customers, items, series, invoices: no `UserId` in requests; their models lose
  `UserEmail` and the `Item×Customer×Seller×User` keys lose the user (everything is `tester1`'s).
- Per resource, `tester2` against `tester1`'s row: `GET` by id 404, not in the lists, `PUT` 404,
  `DELETE` 404, and adding with `tester1`'s seller 400 (`POST /series` 404). Also item versions,
  customer price set and remove, `POST /invoices/generate` and `update_status`: 404.
- Per controller: a call without a token (a provider that returns an invalid one) gets 401; the
  read-only `tester1` reads its own rows (200) and gets 403 on one change.
- `POST /items` with an unknown seller now expects the `GetForUser` 400 instead of
  `items_seller_id`.
- `TestPreparation`: deletes all data of `tester1` and `tester2`; users stay (no delete endpoint;
  the stack is thrown away).
- CI: its throwaway `.env` (#41) loses `BILLER_PEPPER`; starts Biller with `-f docker-compose.yml -f
  docker-compose.ci.yml`, waits for the realm. README, `docs/README_lt.md` and `CLAUDE.md`: tokens
  from the test realm; a stack started by hand needs the test realm too (`BILLER_ENVIRONMENT=Dev`
  and the CI override), and a stack without it answers 401, so the tests can't delete its data.

## Step 11: BillerFrontEnd (its own `CLAUDE.md`; no comments or hint text without asking first)

- `FrontEnd.csproj`: `Microsoft.AspNetCore.Authentication.OpenIdConnect` 10.0.14 (the QuickGrid
  version).
- `Program.cs`: cookie plus OpenID Connect from `Auth:Authority`, `Auth:MetadataAddress` (Dev),
  `Auth:RequireHttpsMetadata`, `Auth:ClientId` (`biller-frontend`), `Auth:ClientSecret`; code flow,
  `SaveTokens`, `MapInboundClaims = false`, scopes `openid` and `BillerScopes.All` (Keycloak grants
  only those the person's groups allow). The fallback policy needs a signed-in person;
  `AddCascadingAuthenticationState`; `UseAuthentication`/`UseAuthorization` after
  `UseStaticFiles`. Endpoints `/signin?returnUrl=` (challenge) and `/signout` (both sessions).
- The token holder (`Capabilities/`, scoped, `IAccessTokenProvider`), filled through `App.razor` →
  `Routes.razor` (decision 10); it renews with the refresh token, and `/signin` when that fails.
  Try first, with a page that calls the API after the token expired.
- Pages: remove `Users.razor`, `Users_add`, `Users_id`, `Users_login`, `Users_update`; new
  `Users/Users_me.razor` ("My details": email, name, last name, Save). NavMenu: "My details" and
  "Sign out" instead of "Users". `MainLayout.razor`: `GET /users/me` once per circuit, and an empty
  name sends the person to `/users/me`.
- `Sellers_add.razor`: the User Id box and `?userId=` go. `Invoices_add.razor`: the User Id box,
  `?userId=`, `IUserClient` and the unused `user` field go; sellers from
  `SellerClientExtensions.GetAll()` (was `GetAllForUser(userId)`).
- `UserResponse.ToUpdateRequest`: `Name`, `LastName`, `Email`; its test. A test for the token
  holder's renewal and expiry.
- Settings: Prod `Auth:ClientId`, and `Auth:Authority` from `.env` (`BILLER_AUTH_AUTHORITY`,
  decision 16, with `BILLER_AUTH_HOST` for `extra_hosts`); Dev the
  test realm (decision 13). `docker-compose.yml`: `ASPNETCORE_ENVIRONMENT=${BILLER_ENVIRONMENT:-Prod}`
  (was `Prod`; a dev PC's `.env` sets `BILLER_ENVIRONMENT=Dev` and the test realm's throwaway
  secret, decision 12), `Auth__ClientSecret=${BILLER_FRONTEND_CLIENT_SECRET:?…}`,
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (Apache sends `X-Forwarded-Proto`, so the redirect
  address is `https://`), `extra_hosts` (decision 14). New `.env.example`; `.gitignore` gets
  `.env`.
- README, `docs/README_lt.md`: sign-in, the `.env` key (the secret is `BILLER_FRONTEND_CLIENT_SECRET`
  in `/srv/identity/.env` on the server; on a dev PC `BILLER_ENVIRONMENT=Dev` and the test realm's
  throwaway secret, next to Biller's `make run-dev`); the "Start Biller first" line (README and
  `docs/README_lt.md`) becomes `make run-dev # in ../Biller`. `CLAUDE.md`: several people signing
  in, not "One owner"; "Start Biller first" names `make run-dev`; the Dev settings serve the test
  stack and the dev PC.

## Verification

1. `build.sh` and `run-coverage.sh` in Biller; the BillerContracts and BillerFrontEnd tests.
2. Test stack from the branch: `test-stack.sh up --seed`; `curl` a seller without a token (401),
   with the seed token (200), with a read-only token on `PUT` (403); `test-stack.sh rollback-check
   --table users` (step 2's rows). Then `run-integration.sh --repeat 3`.
3. Browser, `test-stack.sh up --frontend --seed`: sign in as `tester1`, land on "My details", fill
   it, see the seeded seller and invoice, wait past a token's lifetime (a short one in the realm
   for this check) and click on; sign out. Sign in as `tester2`: no seeded data. Swagger at
   `http://localhost:8091/swagger`: "Authorize" as `tester1`, a call answers 200.
4. A copy of production on the test stack (`make backup`, restore into it): migrate, link the users
   with the README's command, save every invoice PDF before and after, diff: unchanged.
5. `_pre-pr` in each repo.
6. On the server after the deploy: link the users, each signs in and sees their own data;
   `https://billio-api.<domain>/swagger` doesn't answer with the Swagger page.

## Out of scope

- `billio` and `billio-api` in the tunnel (issue; HomeServer, after this).
- Scripts through `billio-api` (answered): Apache keeps removing the bearer header there; letting
  it through is HomeServer's, later.
- Keycloak's clients, scopes and groups, and adding people (issue: HomeServer).
- Deleting a Biller user, and merging the data of a person who used Billio before being linked:
  SQL by hand.
- The unused `permissions` and `users_permissions` tables (004, 005) stay.
- A restart of the front end signs everyone out of Billio (its data-protection keys live in the
  container); Keycloak signs them back in silently while its session lasts.
- Hiding the pages or buttons a person's scopes don't allow: the API answers 403 and the error box
  shows "The server answered 403 Forbidden."
- A JSON body on 401 and 403.

## Order of work

1. BillerContracts step 1; publish `8.0.0-preview.<run>`.
2. Biller step 8's realm and test stack, with a first `[Authorize]` controller, a token from the
   test realm and the front end's sign-in (decisions 10 and 13): the "try first" parts.
3. Biller steps 2–7 and 9 on the preview; build, unit tests, coverage.
4. BillioIntegrationTest step 10 and BillerFrontEnd step 11 on the preview.
5. Verification 2–4.
6. `_pre-pr` in each repo. Merge BillerContracts, publish 8.0.0, set it in the other three. Merge
   Biller with BillioIntegrationTest, then BillerFrontEnd.
7. Deploy: check realm `home`'s roles, scopes and groups (Dependencies); then on the server
   `BILLER_AUTH_AUTHORITY` and `BILLER_AUTH_HOST` into both `.env` files and
   `BILLER_FRONTEND_CLIENT_SECRET` into the front end's, `make update` in Biller (backup first) and in BillerFrontEnd right after;
   link the users before they sign in. Verification 6.
