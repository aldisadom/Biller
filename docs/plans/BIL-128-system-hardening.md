# Hardening: every service under one login, then reachable from the internet

Jira: BIL-128 (blocks BIL-126).
Repos: Biller, BillerFrontEnd (this plan), HomeServer (its `docs/plan.md` section 6: the server's
part), BillerContracts and BillioIntegrationTest (through BIL-126).

The repos, this plan and Jira are public: they describe the design and the target state. Secrets,
real addresses, the tunnel token and user names stay in `.env` files on the server.

## Context

Biller (Billio) runs on the home server next to Nextcloud, the media stack, Kibana and the gateway
pages (training, videos). Today they are reachable on the home network only, over HTTP. The goal:
one self-hosted OpenID Connect identity provider that every service signs in through, so that
Biller, the gateway pages, Kibana and Nextcloud can be opened from anywhere under
`*.home.billeris.uk`. Nothing goes public before its login works.

## Decisions (made)

1. Domain `billeris.uk`, DNS at Cloudflare. Home services under `*.home.billeris.uk` (one wildcard
   certificate); `billeris.uk` itself stays free for a public Biller later.
2. Public access through Cloudflare Tunnel (free): no port forward, home IP not in DNS, only the
   names in the tunnel's list are public. No video streaming through it.
3. Every web service needs a login through the provider, at home too. Apache (`mod_auth_openidc`)
   does it for apps that can't do OIDC themselves; apps that can (Nextcloud, pgAdmin, Biller) use
   the provider directly.
4. The provider is self-hosted on the home server (`services/identity` in HomeServer). Users have
   accounts in the provider; two-factor sign-in is required; no self-registration.
5. Jellyfin is not public. Existing Biller users are migrated later (not in this plan).
6. One Jira issue, BIL-128, for all of it. The Biller repos' steps are below; the server's steps
   (domain and HTTPS, research, the provider, login on everything, the tunnel, the gate before a
   name goes public) are in HomeServer's `docs/plan.md` section 6. Biller's own sign-in stays
   BIL-126.
7. The repos, plans and Jira are public: no secrets, real addresses, tunnel token or user names in git. Secrets
   live in `.env` files on the server.

## Open questions

1. Billio before BIL-126: put it behind Apache's login at home in the server's step 4 (anyone
   signed in sees every Biller user's data until BIL-126 separates them)? Default in this plan: yes,
   home only.

The server's open questions (which services go public, which provider, Kibana's login) are in
HomeServer's `docs/plan.md` section 6.

## Step 1: Biller secrets in `.env`, ports on the server only (Biller, BillerFrontEnd) (done in code; the production passwords change when it is deployed)

Done as planned, with these differences: `make update` needs no change, because compose itself stops
when a key is missing (`${KEY:?...}`); `.gitignore` gets `.env` (it had no such line; `.dockerignore`
already kept it out of the image); `CLAUDE.md`'s Environments note says the two settings are set
from `.env`. The Prod settings file has no `PasswordEncryption` and no `ConnectionStrings` block.

Biller:
- `docker-compose.yml` reads `POSTGRES_PASSWORD`, `PGADMIN_DEFAULT_PASSWORD` and
  `LIQUIBASE_COMMAND_PASSWORD` from `.env` (`${BILLER_DB_PASSWORD:?set it in .env}`), and passes the
  API its connection string and pepper as `ConnectionStrings__PostgreConnection` and
  `PasswordEncryption__Pepper`. New `.env.example` with the keys; `.env` is git-ignored.
- `appsettings.Prod.json` loses `Password=` and `Pepper` (the environment supplies them). Dev and
  the test stack keep their throwaway values. CI writes a throwaway `.env` before `docker compose up`.
- Ports `5437`, `8888`, `8085` and `8090` bind to `127.0.0.1`. Only Apache and the server itself
  reach them; from a PC, pgAdmin is opened through the gateway.
- `make update` stops when `.env` is missing.
- Production gets new passwords when they move to `.env` (`ALTER USER ... PASSWORD` through
  `docker exec`, once). The pepper moves to `.env` as well; whether it changes is decided in BIL-126,
  which replaces Biller's own passwords (a new pepper invalidates every stored Biller password).
- README and `docs/README_lt.md`: the `.env` keys and the one-time password change.

BillerFrontEnd:
- Port `8080` binds to `127.0.0.1`.

BillerContracts, BillioIntegrationTest: no change (the tests use the throwaway stack).

## Step 2: the server (HomeServer, `docs/plan.md` section 6)

Domain and HTTPS, the research, the provider, login on everything, the tunnel, and the gate every
name passes before it goes public. Step 3 here waits for its step 4 (login on everything).

## Step 3: pgAdmin signs in through the provider (Biller)

- pgAdmin in Biller's `docker-compose.yml` signs in through the provider (`PGADMIN_CONFIG_OAUTH2_*`
  with the `pgadmin` client, server mode on); the client secret comes from `.env`.
- README and `docs/README_lt.md`: how to open pgAdmin.

## Step 4: BIL-126 (Biller, BillerFrontEnd, BillerContracts, BillioIntegrationTest)

As in the issue: the API checks audience and scopes, Biller finds its user by the token's `sub`,
the front end signs in and BillerContracts sends the token, the integration tests get tokens from a
test realm on the throwaway stack. What happens to Biller's own `Login` endpoint, passwords and
pepper is decided there. Afterwards `billio` and `billio-api` go into the tunnel, through the
server's gate.

## Verification

- Step 1: `run-coverage.sh`, the test stack and `run-integration.sh --repeat 3` pass; CI passes with
  its throwaway `.env`; on the server `make update` starts with the new passwords, and the old
  password no longer opens the database.
- Step 2: HomeServer's `docs/plan.md` section 6.
- Step 3: pgAdmin asks for the provider's login, then opens the Billio database.
- Step 4: BIL-126's own plan.

## Out of scope

Jellyfin and Plex from outside, migrating existing Biller users, mail for password resets (the
provider's admin resets them meanwhile), Grafana (not installed), the home VPN (HomeServer's
`docs/plan.md` section 5).
