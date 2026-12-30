# Biller

[Lietuviškai](docs/README_lt.md)

Biller is an invoicing backend: a REST API that keeps users, sellers, customers, items, invoice
series and invoices, and makes invoice and job-done-act PDFs in Lithuanian and English. It has several
users, each with their own sellers, customers and items, and runs in Docker Compose on a small
Linux PC.

## The four repos

| Repo | What it is |
|---|---|
| Biller (this one) | The API, the database migrations and the PDFs |
| [BillerContracts](https://github.com/aldisadom/BillerContracts) | Request and response records, enums and typed HTTP clients, published as the `BillerContracts` and `BillerContracts.Clients` NuGet packages |
| [BillerFrontEnd](https://github.com/aldisadom/BillerFrontEnd) | The Blazor UI. It calls this API through `BillerContracts.Clients` |
| [BillioIntegrationTest](https://github.com/aldisadom/BillioIntegrationTest) | Tests that call a running API over HTTP |

A change to a request or response goes into BillerContracts first. It reaches the other repos after
a new package version is published and each repo's package reference is updated.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/get-started) with Docker Compose
- For the coverage report: `dotnet tool install -g dotnet-reportgenerator-globaltool`

## Run

Create `.env` first (see Secrets below); Compose stops and names the key when one is missing.

```sh
docker compose up -d --build    # or: make run
```

| Container | What | Where |
|---|---|---|
| `billio-webapi` | The API | http://localhost:8090, Swagger at http://localhost:8090/swagger |
| `billio-db` | PostgreSQL 16, database `Data` | localhost:5437 |
| `billio-liquibase` | Applies the migrations, then stops | |
| `billio-pgadmin4` | pgAdmin | http://localhost:8888 |

`make update` is for the PC the app is deployed on: it takes a backup, then deploys the newest
version on `master` (below).

The API, the database, pgAdmin and Liquibase publish their ports on `127.0.0.1` only: they answer on
the PC itself, not on its network.

### Secrets

The database password, pgAdmin's password and the password pepper are in `.env` (git-ignored), never
in git. Copy `.env.example` and give each password a value: `openssl rand -hex 24` (hex only, because
the database password goes into a connection string). `BILLER_PEPPER` must stay the value the stored
user passwords were made with: changing it makes every stored password wrong. A new install generates
it the same way. An install that already has users keeps the pepper of the version it runs: the
`Pepper` value under `PasswordEncryption` in `git show <that version>:src/WebAPI/appsettings.Prod.json`.

A database that already exists keeps the password it was created with. To change it (once, on the PC,
right after creating `.env`, then deploy with `make update`):

```sh
set -a; . ./.env; set +a
docker exec -i billio-db psql -U postgres -v "pw=$BILLER_DB_PASSWORD" <<< "ALTER USER postgres PASSWORD :'pw'"
```

The API keeps its old connections until it is recreated, so deploy right away.

### Versions

Each master that passes CI gets a git tag, its version: `YYYY.MM.DD-<short sha>`, e.g.
`2026.12.07-e2cd600` (list them with `git tag` or on GitHub). After a merge, wait for master's CI
run (its "Tag the version" job): until then `make update` deploys the version before.

```sh
make run VERSION=<version>         # check out that version, build and start it
make update                        # backup, then make run VERSION=<newest version on master>
make rollback VERSION=<older one>  # backup, roll the database back, then make run VERSION=<older one>
```

`make run VERSION=<version>` fetches the tags, checks the version out (changes to tracked files are
lost, and so is an untracked file at a path the version tracks), builds and starts it, and adds a
line `<UTC time> <version>` to `deployed.log`. The checkout stays on that tag. Other untracked files
stay. One in a project under `src/` is built into the API (an untracked `.cs` file is compiled in),
unless `.dockerignore` leaves it out (`bin/`, `obj/` and others). An untracked changeset file in
`migrations/sql/` (`.sql`, `.yaml`, `.yml`, `.xml` or `.json`) is run against the database, so don't
leave one there. Make reads the makefile before it checks out the version, so a change to the
makefile takes effect from the deploy after the one that brings it.

To go back to an older version, run `make rollback VERSION=<older one>` from the version that is
running. It takes a backup, rolls back the changesets added since the older version
(`liquibase rollback-count`, with the running version's migrations, which hold their rollbacks),
then runs the older version. With the same schema it rolls back nothing. Data stays, except what a
rolled-back changeset held (042's rollback drops the customers' own prices). If a rollback fails,
`make restore` the backup it took. Don't go back to an older schema with plain `make run VERSION=`:
the newer changesets would stay under the old API. A version from before `.env` (Secrets above) has
its database password in its own `docker-compose.yml`. Before going back to one, set
`BILLER_DB_PASSWORD` in `.env` to that password and run the two Secrets commands, then
`make rollback` right away: its rollback step reads `.env`, and the older version uses its own.

### Local BillerContracts

To work with contracts that aren't published yet, keep the `BillerContracts` checkout next to this
one (`../BillerContracts`) and create an empty `.local-contracts` file in this repo's root (it is
git-ignored). Visual Studio, `dotnet build` and `dotnet test`, the test scripts and the throwaway
test stack then build against `../BillerContracts` instead of the NuGet package. Run the containers
with `make run-local` (`docker compose -f docker-compose.yml -f docker-compose.local-contracts.yml up -d --build`).
Delete `.local-contracts` to go back to the package. `make run`, `make update` and CI always use
the package, so a branch builds there only once its BillerContracts version is published.

## Test

```sh
bash .claude/skills/_test-coverage/scripts/run-coverage.sh    # unit tests and the coverage report
bash .claude/skills/_test-coverage/scripts/build.sh           # build only
```

Both build Release, as CI does. The coverage report goes to `coveragereport/`.

The integration tests are in BillioIntegrationTest and delete all data through the API, so they run
against a throwaway stack, never against the containers above. `run-integration.sh` takes the tests
from a BillioIntegrationTest checkout next to this one (`../BillioIntegrationTest`), or from the
folder given with `--repo`:

```sh
bash .claude/skills/_test-stack/scripts/test-stack.sh up
bash .claude/skills/_test-stack/scripts/run-integration.sh
bash .claude/skills/_test-stack/scripts/test-stack.sh down
```

CI (`.github/workflows/CI.yaml`) builds, then runs two jobs side by side: the unit tests, which fail
when coverage drops below its minimums, and the integration tests from the BillioIntegrationTest
branch with the same name as this branch, or from its master. On master, a run that passes both
also tags the version (Versions).

## Configuration

Docker Compose runs the API as `Prod`, so the settings come from `src/WebAPI/appsettings.json` and
`src/WebAPI/appsettings.Prod.json`. CI (`BILLER_ENVIRONMENT=Dev`) and the test stack run it as
`Dev`, with `src/WebAPI/appsettings.Dev.json` instead:

- `ConnectionStrings:PostgreConnection`: the database. Compose sets it from `.env`.
- `FontSettings`: the font files for the PDFs, each with only a `Path`. Compose mounts `./Fonts` at
  `/Fonts`. The API doesn't start when the section has no font, when a file is missing or isn't a
  readable font, when none of them holds the documents' font family (Calibri), or when they don't
  all have A-Z, a-z and 0-9. The files also decide what text can be saved: a request with a
  character that isn't in every configured file (an emoji, Chinese), or with a control character
  other than a line break, is rejected with 400 "Validation failure" naming the character. That
  covers every string a user, customer, seller, item or series is saved with (except the password)
  and the comments of an invoice and of its lines.
- `PasswordEncryption:Pepper`: mixed into password hashes. Changing it makes every stored password
  wrong. Compose sets it from `.env`.
- `Serilog`: logging.

Ports and the database name are in `docker-compose.yml`, the passwords in `.env`.

Invoices that are past their due date become overdue when the API starts and every day at 03:00 UTC.
Editing an invoice sets its status back to Created, except a Payed one.

## Where things go

- `src/WebAPI`: controllers, Swagger examples, middleware, background jobs.
- `src/Validators`: request validators.
- `src/Application`: services, models, mapping methods, PDF documents, amounts in words.
- `src/Domain`: entities, repository interfaces, exceptions.
- `src/Infrastructure`: Dapper repositories, registration of the database and the PDF generator.
- `tests/xUnitTests`: unit tests, in the same folders as `src`.
- `migrations/sql`: Liquibase changesets.
- `docs/plans`: one plan per Jira issue.
- [docs/api-restrictions.md](docs/api-restrictions.md): what the API refuses because of saved data or Biller's own rules.

The conventions and review rules are in [CLAUDE.md](CLAUDE.md) and [REVIEW.md](REVIEW.md), the
package limits in [docs/package-limits.md](docs/package-limits.md).

## Migrations

The schema is managed by Liquibase. Every `.sql` file in `migrations/sql/` is a changeset:
`migrations/dbChangeLog.yaml` includes the whole folder, and the `billio-liquibase` container applies
the files in file-name order (the number at the start) each time the stack starts. With
`docker compose up` (and `make run`), `billio-webapi` starts only after the database accepts
connections and every migration succeeded: when one fails, `up` stops with an error, the API isn't
started, and `docker compose logs liquibase` shows why. Docker itself doesn't wait for Liquibase: after
a reboot it restarts `billio-webapi` on its own, so fix a failed migration before restarting the PC.
A changeset that
is on master is never edited; a fix is a new changeset. A new changeset has a `-- rollback` line.
Four old ones (023, 024, 026 and 027) have none, so a rollback can't go back past them.

## Backup and restore

`make update` and `make rollback` take a backup first and stop if it fails. Run `make backup`
yourself before any other change that touches data, such as deploying a migration by hand.

```sh
make backup     # saves backup/billio-YYYYMMDD-HHMMSS.dump (UTC), keeps the newest 14
make restore    # lists the backups in backup/, asks which one, then restores it into Data
```

A restore goes into a temp database first, so a broken backup leaves `Data` as it was. Only when
that succeeds does it stop `webapi`, back up the current `Data` to
`backup/billio-YYYYMMDD-HHMMSS-before-restore.dump` (so picking the wrong file can be undone), swap
the restored database in, run Liquibase and start `webapi` again. If Liquibase fails, `webapi` is
left stopped. The backup includes
Liquibase's `databasechangelog` table, so after restoring an older backup only the newer migrations
are applied.

**Check a backup** without touching the live database: restore it into a scratch database, compare
its row counts with the live ones, then drop it:

```sh
docker exec billio-db psql -U postgres -d postgres -c "CREATE DATABASE \"Data_restore_test\" TEMPLATE template0;"
docker exec -i billio-db pg_restore -U postgres -d Data_restore_test --no-owner --exit-on-error < backup/billio-....dump
docker exec billio-db psql -U postgres -d Data_restore_test -c "SELECT count(*) FROM invoices;"
docker exec billio-db psql -U postgres -d Data -c "SELECT count(*) FROM invoices;"
docker exec billio-db psql -U postgres -d postgres -c "DROP DATABASE \"Data_restore_test\";"
```

**Without the scripts:**

```sh
# backup
docker exec billio-db pg_dump -U postgres -d Data -Fc > backup/billio.dump

# restore: into a temp database first; go on only if pg_restore succeeds
docker exec billio-db psql -U postgres -d postgres -c "DROP DATABASE IF EXISTS \"Data_restore_tmp\" WITH (FORCE);"
docker exec billio-db psql -U postgres -d postgres -c "CREATE DATABASE \"Data_restore_tmp\" TEMPLATE template0;"
docker exec -i billio-db pg_restore -U postgres -d Data_restore_tmp --no-owner --exit-on-error < backup/billio.dump
docker stop billio-webapi
# back up the current Data; go on only if both commands succeed
undo=backup/billio-$(date -u +%Y%m%d-%H%M%S)-before-restore.dump
docker exec billio-db pg_dump -U postgres -d Data -Fc > "$undo"
docker exec -i billio-db pg_restore --list < "$undo" | grep -m1 "TABLE DATA"
# swap, migrate, and drop the old database only once Liquibase succeeded
docker exec billio-db psql -U postgres -d postgres -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = 'Data'; ALTER DATABASE \"Data\" RENAME TO \"Data_restore_old\"; ALTER DATABASE \"Data_restore_tmp\" RENAME TO \"Data\";"
docker start -a billio-liquibase
docker exec billio-db psql -U postgres -d postgres -c "DROP DATABASE \"Data_restore_old\" WITH (FORCE);"
docker start billio-webapi
```

Keep a copy of the backups off the PC (USB drive or cloud folder). A backup on the same disk does
not survive a disk failure.

## Licence

MIT, see [LICENSE.txt](LICENSE.txt).
