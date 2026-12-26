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

## Writing code
Write code that a simplification pass would leave as it is. Clear beats short.
- Reuse first. Before writing a helper, query, check or mapping, look for one in this repo (the
  same layer of an existing feature), in .NET and in the framework, and use it. Don't hand-build
  what the framework or the database already guarantees.
- The smallest change that does the task: no type, layer, interface, option, parameter or wrapper
  it doesn't need, and no helper with one caller unless it names a concept. Change only the code
  the task touches; name other improvements in the reply instead of making them.
- Reuse before copying: when a method or record already does the job, use it instead of adding a
  near-copy with small differences or a `bool` that switches behaviour. A new resource is not a
  near-copy: it mirrors the Item feature layer by layer (Conventions) and uses the shared paging
  pieces (`QueryPage`, `PagedRequestValidator`, `WithPaging`) instead of adding a new shared base.
- No duplicate state: inside a class or page, don't keep a field that only mirrors another one
  (a flag next to the value it tests, a count next to its list); compute it where it's used.
  A new column, table or saved copy is a design decision: add one only when the plan or this
  file says so.
- Flat control flow: guard clauses and early returns, at most two levels of nesting, no nested
  ternaries (a `switch` expression or `if`/`else` instead). Readable steps over dense one-liners.
- The codebase's words: name a value after its type and the domain (`invoiceEntities`, `Sellers`,
  "version"), not after the conversation or the task. No generic name for a value of a known type:
  an invoice item is `invoiceItem`, never `item`; no `result` or `data`. A generic name stays only
  where the type is generic (`QueryPage<T>` returns `Items`); a lambda parameter may be one or two
  letters (`i`, `ii`). Rename existing names only in code the task changes.
- Types, not strings: the existing enums and constants and `nameof`, not raw strings or magic numbers.
  In tests an expected message or number never comes from the constant the code uses: write the
  spec's literal, or take it from the request or the test's own data.
- One job per method and class, in the place this file says it goes.
- Fetch what a request needs in one call: filter, page and join where the data is (SQL, the API).
  No call per row, no loading a list to find one row. Don't add checks the operation already makes
  (a constraint, an affected-row count, the API's 404) beyond what the existing features do.
- Async all the way: `await`, never `.Result` or `.Wait()`.
- An error never stops the application. Throw, and let the exception reach the code that handles
  it: in the API the error middleware (`ErrorChecking`), which logs it and answers with the right
  status code and message; in a background job its loop, which logs it and carries on; in the front
  end the error boundary, which logs it and shows a message. Add no other `catch` that only logs,
  rethrows or returns a default. A `catch` that turns an exception into a check's answer is fine
  (`EmailValidator` returns false, so the request gets 400), and so is one that logs the error of a
  call a newer call replaced and drops it (`Customers_add.razor`).
- In scripts and makefiles every failure is either fatal or handled where it happens. A command
  whose result later steps need stops the run (`&&`, `|| exit 1`). A command allowed to fail says
  so: it is a condition (`if`, `&&`, `||`), or it has `|| <fallback>` that warns when the run goes
  on with older data (`sync-repos.sh`: "fetch failed, using the last fetched state"). No pipe or
  `$(...)` hides any other failure.
- No dead code: remove the usings, parameters, methods and files the change left unused (search the
  repo first), and leave no commented-out code. A public type or member of BillerContracts is its
  API, used by the other repos: removing, renaming or reshaping one is a breaking change (a major
  version, BillerContracts' Conventions), never a cleanup; name it in the reply instead.
- Comments, where this file allows them, say why, never what the code already says, and carry no
  history ("changed in BIL-x"): git has it. XML docs where the project requires them.
- Never simplify away a safety check (validation, ownership, a data-loss guard), and never loosen an
  assert, skip a test or weaken a type to make code pass.
- Before calling code done, read the diff once as a reviewer with these rules and fix what it finds.

## Non-goals
- No ORM.
- No AutoMapper or any other mapping library, in any Biller repo. Map with hand-written extension methods.
- No AutoFixture or shared test-data builders.
- No seed data in migrations.

## Package limits
Read `docs/package-limits.md` before adding, updating or removing a package, or changing
`AddPdfGenerator` or the PDF fonts: target `net10.0`, QuestPDF Community licence, AwesomeAssertions,
Moq pinned below 4.20.0, `xunit.v3.mtp-off`, strict PDFs.

## Commands
- Tests and coverage: `bash .claude/skills/_test-coverage/scripts/run-coverage.sh`
- Build any repo, warnings in changed files only: `bash .claude/skills/_test-coverage/scripts/build.sh [repo]`
- Both build Release only, as CI does: Debug gives other coverage numbers.
- Throwaway stack and integration tests: the `_test-stack` skill (`test-stack.sh up`, `run-integration.sh`, `test-stack.sh down`).
- The user's local stack: `docker compose up -d --build` (Swagger at http://localhost:8090/swagger, DB on port 5437). Don't use it for tests.
- Environments: `docker compose` (and `make run`/`make update`) runs the API as `Prod`
  (`appsettings.Prod.json`); the test stack and CI run it as `Dev` (`appsettings.Dev.json`),
  CI through `BILLER_ENVIRONMENT=Dev docker compose up -d --build`. Change both files together
  unless a setting is meant to differ. The database password and the pepper are such a setting:
  compose sets them from `.env` (`.env.example` lists the keys; CI writes a throwaway one), and
  `appsettings.Prod.json` has neither. Never put a password in a committed file.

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
