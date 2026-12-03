# Biller

Invoicing backend: REST API plus invoice and act PDFs (LT, EN). Several users, each with their own
sellers, customers and items; runs in docker compose on a small Linux PC.

## Stack
- .NET 10 Web API, Dapper with raw SQL on PostgreSQL 16, Liquibase SQL changesets in `migrations/sql/`.
- QuestPDF, FluentValidation, Serilog, Swagger with examples.
- Tests: xUnit v3, strict Moq mocks, AwesomeAssertions in `tests/xUnitTests`.
- Sibling repos, each with its own `CLAUDE.md`: `BillerContracts` (request/response records, enums
  and typed HTTP clients, published as the `BillerContracts` and `BillerContracts.Clients` NuGet
  packages), `BillerFrontEnd` (Blazor), `BillioIntegrationTest` (API tests; CI uses its branch with
  the same name as the Biller branch, else master).

## Where things go
- `src/WebAPI`: controllers, Swagger examples, middleware.
- `src/Validators`: request validators.
- `src/Application`: services, models, `*Extensions` mapping methods (`MappingProfiles/`), PDF documents, number-to-words.
- `src/Domain`: entities, repository interfaces, exceptions.
- `src/Infrastructure`: Dapper repositories, DI for the DB and PDF generation.

## Conventions
- Keep it simple. Before writing a plan, code or a fix, ask: can this be made simpler? Fewer
  types, layers, options, checks and steps. Handle what a few users on one machine actually meet.
  Leave out cases that need an unusual setup or concurrent requests, and say in one line what was
  left out. A small known gap is better than code that guards against it.
- Make changes in this checkout (and the siblings' own checkouts), on the issue's branch. Don't
  create git worktrees: no `git worktree add`, no `EnterWorktree`, no agents with
  `isolation: "worktree"`.
- A write that touches several rows or tables is one SQL statement (data-modifying CTE).
- Race conditions are almost impossible: each user works only on their own sellers, customers and
  items, and at most about 1 request per second creates invoices for the same customer. So no explicit transactions or row locks (`FOR UPDATE`): a single statement
  is enough. Accepted on purpose: a series update at the same time as an invoice create in that
  series (any of its customers) can set `next_number` to a number just taken. The unique index on
  `(series_id, invoice_number)` then fails the next create instead of saving a duplicate number.
- Never edit a changeset that is already on master. Fix it with a new one. Every changeset has a `-- rollback`.
- Invoices store their user, seller and customer ids and show the current data. They keep their
  own number and dates. Invoice items are rows in `invoice_items`: an invoice item names its item
  and the item version it was saved with, keeps its quantity and comments, and shows that version's
  name and price, or the invoice customer's own price at that version (`item_customer_prices`). The
  total is computed from the invoice items. An item belongs to a seller; `items.version` is its
  current version. Editing an item must not change an existing invoice or its PDF: a name or price
  edit adds a row to `item_versions`, whose rows are never updated, and carries no customer prices.
  A customer's own price is set once at the current version, never changed, and set or deleted only
  while no invoice of that customer uses that version. `PUT /invoices` never moves an invoice item
  to another version by itself. A customer never sees another customer's price. An item that an
  invoice uses can't be deleted (400). The series name isn't copied, so a series with invoices can't
  be renamed.
- Mirror the Item feature when adding a layer. Map every property by hand. Two exceptions:
  `ItemModel.ToEntity` leaves `Version` out, since the repository numbers item versions; and
  `ToInvoiceItemEntity` leaves `InvoiceId` and `LineNo` out, since `InvoiceRepository` takes them
  from the invoice and the list order.
- Before reading, comparing or using a sibling repo, run the `_sync-repos` skill. Siblings must be
  on the branch with Biller's branch name, else on up-to-date master.
- Working copies on Windows have CRLF line endings (`.gitattributes` stores LF). Change files with
  the Edit tool, which keeps them. Don't rewrite source files with sed or Python scripts.
- Update `README.md` in the same change when the change makes it wrong: a new or changed command,
  setting, port, endpoint group, package, or project layout. And `docs/README_lt.md`, its Lithuanian
  translation, with it.
- Coverage never goes down. CI fails below `COVERAGE_MIN_LINE` / `COVERAGE_MIN_BRANCH` in
  `.github/workflows/CI.yaml`, which are master's coverage minus 1 point, rounded down to one decimal
  (Release, Infrastructure left out). Before opening a PR, after the last code change, compare the
  branch's numbers (`run-coverage.sh`, Release) with the minimums + 1: lower means add tests; higher
  means raise the minimums in the branch to the new numbers minus 1, so the PR carries them. If the PR's
  CI gate line shows other numbers, set the minimums this branch raised from CI's numbers instead.
  Never go below master's minimums.

## Non-goals
- No ORM.
- No AutoMapper or any other mapping library, in any Biller repo. Map with hand-written extension methods.
- No AutoFixture or shared test-data builders.
- No seed data in migrations.

## Package limits
Every Biller repo has these limits. Keep them when updating packages.
- Target `net10.0`. A package whose newest version needs a newer .NET stays on the last version that
  supports `net10.0`, until all four repos move .NET together.
- QuestPDF: Community licence only (`LicenseType.Community`). Before an update, check that the
  business still qualifies (under USD 1M revenue, not public sector or publicly traded) and read the
  new version's licence.
- Assertions: AwesomeAssertions (Apache 2.0). Don't add FluentAssertions back: v8+ needs a paid
  licence for commercial use.
- Moq: below 4.20.0, pinned as `[4.18.4,4.20.0)` (4.20.0 added SponsorLink build-time telemetry).
- xUnit: `xunit.v3.mtp-off`, not `xunit.v3`. The .NET 10 SDK's `dotnet test` doesn't run xUnit's
  default Microsoft.Testing.Platform runner through VSTest, and the test scripts rely on VSTest.
- Before taking a new major version, read its release notes and check its licence.
- This repo only: PDFs are strict. `AddPdfGenerator` sets QuestPDF to use only the registered fonts
  and to throw on a missing font family or a character the font can't draw; keep it that way, and
  look for new such settings in the release notes. For a major update, compare `swagger.json` and the
  LT/EN invoice and act PDFs before and after (BIL-94 plan, step 6).

## Commands
- Tests and coverage: `bash .claude/skills/_test-coverage/scripts/run-coverage.sh`
- Build any repo, warnings in changed files only: `bash .claude/skills/_test-coverage/scripts/build.sh [repo]`
- Both build Release only, as CI does: Debug gives other coverage numbers.
- Throwaway stack and integration tests: the `_test-stack` skill (`test-stack.sh up`, `run-integration.sh`, `test-stack.sh down`).
- The user's local stack: `docker compose up -d --build` (Swagger at http://localhost:8090/swagger, DB on port 5437). Don't use it for tests.
- Environments: `docker compose` (and `make run`/`make update`) runs the API as `Prod`
  (`appsettings.Prod.json`); the test stack and CI run it as `Dev` (`appsettings.Dev.json`),
  CI through `BILLER_ENVIRONMENT=Dev docker compose up -d --build`. Change both files together
  unless a setting is meant to differ.

## More
- Plans: `docs/plans/BIL-<n>-<slug>.md` (Jira project BIL), in the repo the work is in. Only plans
  that change several repos, or Biller itself, live here. The `_write-plan` skill writes and checks them,
  only when the user asks; answers and changed decisions in between go into the plan file directly.
- Skills set their model and effort in their frontmatter: Sonnet at high effort by default,
  `_write-plan` on Opus (xhigh, in its own context), `_pr-review` on Opus (high). A new skill gets
  `model:` and `effort:` lines too.
- Review rules: `REVIEW.md`. Past bugs to test reviews against: `docs/review-evals.md`.
- `docs/api-restrictions.md` lists what each endpoint refuses because of saved data or Biller's own
  rules (not input checks). A change that adds, removes or changes such a restriction updates it.
- Before opening a PR, use the `_pre-pr` skill. The build and tests must pass: don't open a PR, or
  push code to one, with a build error or a failing test. A failure this change didn't cause is fixed
  on master first. CI also runs a Release build and the integration tests.
