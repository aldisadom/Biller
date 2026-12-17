# Plan: a "Writing code" section in every Biller repo's CLAUDE.md (no Jira issue)

Repos: Biller, BillerContracts, BillerFrontEnd, BillioIntegrationTest, each on branch `code-guide`
from master. No Jira issue (the owner's choice, like the Guardrails PR #98). It changes several
repos, so it lives in Biller.

## Goal

Claude writes code that a simplification pass would leave as it is, instead of needing one
afterwards. The rules come from two simplification tools, turned into rules for writing:
Anthropic's code-simplifier agent
(`anthropics/claude-plugins-official`, `plugins/code-simplifier/agents/code-simplifier.md`) and
Every's simplify skill with its reuse, quality and efficiency reviewers
(`everyinc/compound-engineering-plugin`, `skills/ce-simplify-code`). Left out of them on purpose:
missed concurrency (a few users on one machine), wrapper elements (React only) and the plugin's
JavaScript/TypeScript rules.

## Decided

- A section in CLAUDE.md (always loaded), not a separate doc or a skill.
- The same section in all four repos, like their shared "Package limits".
- No Jira issue.

## Current state (2026-12-15)

- Each repo's CLAUDE.md has the "Writing code" section (the original 33 lines, with F1's fix:
  35), uncommitted: in Biller
  after Conventions, in the siblings after Conventions and before Package limits. The four copies
  are identical.
- Builds and tests pass in all four (Biller 984, BillerContracts 92, BillerFrontEnd 8,
  BillioIntegrationTest builds; its integration run skipped, only CLAUDE.md changed).
- `.claude/settings.local.json` in BillerFrontEnd stays out of the PR.

## Review findings (round 1 on the original section, 2026-12-15)

F1 to F7 fixed. One review covered all four repos, since the section is the same
(since F5, the same except one sentence per repo).

### Important

- **F1 `CLAUDE.md:78`, stored values. Fixed (2026-12-15).** "Don't store what can be derived: no
  field, column or cached copy" contradicts what CLAUDE.md stores on purpose: `series.next_number`,
  `items.version`, the `item_versions` copies of name and price, `item_customer_prices`. Followed
  literally, Claude computes `MAX(invoice_number)+1` or reads an item's current price, and an old
  invoice's number or price changes.
  Fix: the rule mixed in-memory duplicate state (what the simplifiers check) with stored data
  (a design decision). The bullet now covers only the first and sends the second to the plan:

  ```markdown
  - No duplicate state: inside a class or page, don't keep a field that only mirrors another one
    (a flag next to the value it tests, a count next to its list); compute it where it's used.
    A new column, table or saved copy is a design decision: add one only when the plan or this
    file says so.
  ```

  No list of exceptions: the stored values that exist come from plans and CLAUDE.md, and the
  rule only stops a new one the plan doesn't name. It also leaves alone the earlier attempt's
  cases: the stored OverDue status, page state (loaded data), response totals (contract record
  properties) and BillioIntegrationTest's `Saved<Resource>s` (test data). Rejected: dropping the
  bullet (loses the in-memory check) and listing the stored values (never complete: the earlier
  attempt's round 3 found OverDue after the list).
- **F2 `CLAUDE.md:90`, catches. Fixed (2026-12-15).** "No `catch` that only logs, rethrows or
  returns a default" would remove deliberate catches: `InvoiceOverdueJob.cs:101-105,116-118` logs
  and returns false (an escaping exception stops the host under the default hosted-service
  behaviour) and `EmailValidator.cs:17` returns false.
  Decided (owner): no error stops the application; it is logged, the application carries on, and
  the request gets the right status code and message. The code already does this, so no code
  changes: `ErrorChecking` logs every exception and answers by its type, the overdue job logs and
  waits for the next run, and BillerFrontEnd's `AppErrorBoundary` logs and shows a message. The
  bullet now names these handlers as where exceptions go, and allows a catch that turns an
  exception into a check's answer (`EmailValidator`):

  ```markdown
  - An error never stops the application. Throw, and let the exception reach the code that handles
    it: in the API the error middleware (`ErrorChecking`), which logs it and answers with the right
    status code and message; in a background job its loop, which logs it and carries on; in the front
    end the error boundary, which logs it and shows a message. Add no other `catch` that only logs,
    rethrows or returns a default. A `catch` that turns an exception into a check's answer is fine
    (`EmailValidator` returns false, so the request gets 400). In scripts and makefiles a failed
    command stops the run, and no pipe or `$(...)` swallows its error.
  ```

  `Customers_add.razor:91` dropped, without logging, the error of a series load that a newer load
  replaced (the earlier attempt's F15). Decided (owner): log it. It now logs a warning and still
  shows nothing, since that load no longer matters (BillerFrontEnd, branch `code-guide`). No test:
  FrontEnd.Tests has no page tests (no bUnit). The bullet's script half is F3.
- **F3 `CLAUDE.md:91`, scripts. Fixed (2026-12-15).** Decided (owner): change the rule and fix
  the two scripts it then catches. The scripts let a command fail in three ways on purpose: as a
  condition (`if git cat-file -e`, `grep -q`), with a fallback that warns (`sync-repos.sh` fetch),
  or by stopping the run (`make rollback`'s version check). The script sentence is now its own
  bullet that allows all three:

  ```markdown
  - In scripts and makefiles every failure is either fatal or handled where it happens. A command
    whose result later steps need stops the run (`&&`, `|| exit 1`). A command allowed to fail says
    so: it is a condition (`if`, `&&`, `||`), or it has `|| <fallback>` that warns when the run goes
    on with older data (`sync-repos.sh`: "fetch failed, using the last fetched state"). No pipe or
    `$(...)` hides any other failure.
  ```

  Fixed with it, both silent when offline: `.claude/hooks/protect-master-changesets.sh:18` now
  warns "fetch failed, checking the last fetched origin/master"; `scope.sh:104` treated an
  unreachable GitHub as "no such branch", so `scope.md` said `Same branch in: none`, and now adds a
  blocker per sibling it couldn't check. Tried with GitHub made unreachable through
  `GIT_CONFIG_*`: the hook warns, still blocks changeset 042 (exit 2) and lets a new one through;
  `scope.sh` lists three blockers and exits 1, and online none. Not changed: the hook's path
  parsing expects an absolute path, which the Edit and Write tools always send.

  The finding as reported: "A failed command stops the run, and no pipe or `$(...)` swallows
  its error" is broken by the repo's own scripts, on purpose: `sync-repos.sh:109,123` turns an
  offline fetch into a warning; `scope.sh:104,140` and `review-round.sh:27` fall back quietly on
  optional lookups. And by a real gap: in `makefile:31-33`, `make rollback`'s
  `$$(git diff ... | wc -l)` turns a `git diff` failure into 0, so it rolls back nothing and
  deploys.
- **F4 `../BillerContracts/CLAUDE.md:68` and `:51`, published package. Fixed (2026-12-15).**
  Decided (owner): one sentence in the dead-code bullet, the same in all four files, pointing to
  the versioning rule BillerContracts' Conventions already have:

  ```markdown
  A public type or member of BillerContracts is its API, used by the other repos: removing,
  renaming or reshaping one is a breaking change (a major version, BillerContracts' Conventions),
  never a cleanup; name it in the reply instead.
  ```

  It covers both halves: deleting a member no caller in the repo uses, and reshaping a record to
  generalize it. Adding a property, enum value or client method stays allowed. In all four, since a
  Biller task could also remove a client method Biller no longer calls. Rejected: the sentence only
  in BillerContracts (the four sections stop matching) and "search the repos that use it" (still
  removes members nobody calls today: a major bump nobody asked for). No code changes.

  The finding as reported: "No dead code (search the
  repo first)" and "generalize an existing record" would delete or change public records, enum
  members and client methods that only Biller, BillerFrontEnd and BillioIntegrationTest use: a
  breaking change shipped as a patch (BillerContracts/CLAUDE.md:28-31).
- **F5 `CLAUDE.md:76`, mirroring. Fixed (2026-12-15).** Decided (owner): split this bullet per
  repo; it is the one rule about each repo's layout, so the other bullets stay identical. The
  first sentence is the same in all four ("Reuse before copying: when a method or record already
  does the job, use it instead of adding a near-copy with small differences or a `bool` that
  switches behaviour."), which also drops the old wording's contradiction ("generalize ...
  instead of adding a parameter"). The second says what a new resource mirrors there, with the
  shared pieces it already has:
  - Biller: the Item feature layer by layer; `QueryPage`, `PagedRequestValidator`, `WithPaging`.
  - BillerContracts: a record per request and response; `PagedRequest`/`PagedResponse`,
    `BaseHttpClient`.
  - BillerFrontEnd: the four pages like Items; `PagedGridsUrl`, `PagedClientExtensions`.
  - BillioIntegrationTest: a file in `Tests/` like `ItemTest.cs`; `TestCaseModel<T>`, `DeleteAll`.

  The four sections now differ only in this sentence. No code changes.

  The finding as reported: "Extend before copying ... no near-copy" contradicts "Mirror
  the Item feature when adding a layer" (CLAUDE.md:49, `_add-api-feature`): a new resource is a
  near-copy of Item by design.

### Nits

- **F6 `CLAUDE.md:83`, names. Fixed (2026-12-15).** Decided (owner): the example names the real
  mistake, an invoice item called `item`. The bullet, the same in all four:

  ```markdown
  No generic name for a value of a known type: an invoice item is `invoiceItem`, never `item`; no
  `result` or `data`. A generic name stays only where the type is generic (`QueryPage<T>` returns
  `Items`). Rename existing names only in code the task changes.
  ```

  The generic-type exception and "only in code the task changes" come from the owner's BIL-113
  decision (memory "No generic names"). `_write-tests/SKILL.md:116` now shows
  `validationResult.Errors`, so the skill follows the rule.

  Decided later (owner): rename the existing ones now, on this branch. Every `result` variable
  is named after its type and entity: `validationResult` (validator tests), `actionResult`
  (controller tests, `ModelStateErrorsTest`), `words` (number and price to words), `<x>Model`
  and `added<X>Id` (service tests; `returnedUser` where `userModel` was taken), `<x>Response`,
  `<x>ListResponse` and `addResponse` (controllers), and a name per value elsewhere (`today`,
  `nextRun`, `total`, `fileDownload`, `url`, `queryParameters`...). An invoice item `item` is
  now `invoiceItem` (`InvoiceModel.CalculateTotal`, both PDF documents,
  `InvoiceMappingProfileTest`, the invoice validator tests, `Invoices_id.razor`), and the test
  helper `NewItems()` returning invoice items is `NewInvoiceItems()`; `item` for a catalog item
  stays (`ItemResponse` in the invoice pages' `itemsList` and the integration tests'
  `SavedItems`). Not renamed: lambda parameters over invoice items (`i`, `ii` after the SQL
  alias): decided (owner, 2026-12-16), a lambda parameter may stay one or two letters, now a
  clause in the names bullet of all four; and the API's error text ("Please specify item
  version"), which the integration tests check.
  73 files: Biller 65, BillerContracts 6, BillerFrontEnd 1 (plus its `Customers_add.razor`
  logging from F2). Left: page text in `Error.razor` and a comment in
  `DocumentTextCheckerTest.cs:39` that use "result" as a word. Builds have no warnings in the
  changed files; tests pass: Biller 984, BillerContracts 92, BillerFrontEnd 8.

  The finding as reported: "No generic names (`items`, `result`, `data`)" against the
  `_write-tests` example `result.Errors` (SKILL.md:116), about 247 existing `result` uses, and
  `items` as a domain word.
- **F7 `../BillerFrontEnd/CLAUDE.md:83`, comments. Fixed (2026-12-16).** Decided (owner): one
  clause in the shared bullet, the same in all four: "Comments, where this file allows them, say
  why, ...". In BillerFrontEnd it points to the ask-first rule in Conventions; the other three
  don't limit comments, so nothing changes there. Rejected: a per-repo split (repeats
  BillerFrontEnd's own rule) and answering without a change. No code changes.

  The finding as reported: "Comments say why" invites comments, but
  BillerFrontEnd/CLAUDE.md:41-42 says to ask the owner before adding any comment on a page.

## Review round 2 (2026-12-16)

Scope, tests and integration (291/291, 3 runs) passed in all four. Two findings, both rule text:

- **F8 `../BillerFrontEnd/CLAUDE.md:88`, catches. Fixed (2026-12-16).** "Add no other `catch`
  that only logs, rethrows or returns a default" banned this branch's own stale-load catch in
  `Customers_add.razor`. Decided (owner): the catch sentence also allows "one that logs the error
  of a call a newer call replaced and drops it (`Customers_add.razor`)". No code change.
- **F9 `CLAUDE.md:92`, expected values in tests. Fixed (2026-12-16).** "Types, not strings: the
  existing enums and constants and `nameof`" had no exception for a test's expected values; a
  validator test would assert `DocumentTextRule.Message` instead of its literal
  (`CustomerAddValidatorTest.cs:108`), so a broken message still passes. Decided (owner): the
  bullet adds "In tests an expected message or number is a literal from the spec, not the constant
  the code uses (`_write-tests`), so a wrong constant fails the test." Enums and `nameof` stay in
  tests (a wrong one fails to compile or fails the request). Rejected: limiting the bullet to
  production code (tests lose `nameof`), and leaving it to `_write-tests` (the review and
  BillioIntegrationTest don't read it). No code change.

## Review round 3 (2026-12-16, the last)

- **F10 `CLAUDE.md:92`, F9's wording. Fixed (2026-12-16), not reviewed.** "An expected message
  or number is a literal from the spec" contradicted BillioIntegrationTest/CLAUDE.md:34 (expected
  values from the request, the spec or the test's data) and would hard-code values tests take
  from their request (`SeriesTests.cs:257`, `InvoiceTest.cs:2265`). Decided (owner): "In tests an
  expected message or number never comes from the constant the code uses: write the spec's
  literal, or take it from the request or the test's own data." No code change.

### What keeps coming back

Every finding is a rule that is good advice in general but, read as absolute, collides with a
pattern a repo relies on. An earlier attempt (2026-12-12, reverted) fixed them one by one with
exceptions over three review rounds: each round found new collisions (19 findings in all: the
same catches, scripts, stored values and mirroring as above, plus the layer interfaces, hand-written
mappings, test expected values, request validators repeating database constraints, the front end's
stale-load catch and handler guards, the stored OverDue status, per-row client calls where the API
has no list call, Razor markup nesting), and the section grew from 33 to 46 lines. The fixed limits
("two levels of nesting", "one call", "the values this file names") broke most often.

## Open question

How to fix the findings:
1. **Defaults, existing code wins (recommended).** A shorter section (~20 lines) whose rules are
   defaults: "The code around the change is the reference: when a rule here and an existing pattern
   disagree, follow the pattern and say so in the reply." No fixed limits; failures may be tolerated
   on purpose when the code says why. Draft:

   ```markdown
   ## Writing code
   Write code that a simplification pass would leave as it is: clear beats short. These are defaults.
   The code around the change is the reference: when a rule here and an existing pattern disagree,
   follow the pattern and say so in the reply.
   - Reuse what exists (this repo, .NET, the framework) before writing a helper, query or check.
   - The smallest change that does the task: no type, layer, option, parameter, wrapper or one-caller
     helper it doesn't need. Name other improvements in the reply instead of making them.
   - Reuse a method or record that already fits instead of a near-copy, a new parameter or a `bool`
     that switches behaviour.
   - Flat, readable control flow: guard clauses and early returns, no nested ternaries, no dense
     one-liners.
   - Names from the codebase and the domain, after the value's type; no generic names.
   - Existing enums and constants instead of raw strings and magic numbers in production code.
   - No call or query per row where one call can fetch them all.
   - Async all the way: `await`, never `.Result` or `.Wait()`.
   - No failure is lost by accident: every `catch`, `2>/dev/null` or `|| true` handles the error on
     purpose, with a comment when the reason isn't obvious.
   - No dead or commented-out code. A published package's public members are its API, not dead code.
   - Comments say why, never what, and carry no history.
   - Never simplify away a safety check, and never loosen a test to make code pass.
   - Before calling code done, read the diff once as a reviewer with these rules.
   ```

2. **Keep the 33-line section and add an exception per finding** (F1-F7). Likely to need more
   rounds, as the earlier attempt did.

F3's `make rollback` pipe (`git diff ... | wc -l` would turn a failure into 0) needs no fix:
`makefile:28` stops first when the version isn't a commit, and a `git diff` between two commits
that exist doesn't fail in practice. A known gap, left as it is ("Keep it simple").

None of F1-F7 points at code that is wrong. Left as they are, the rules would lead to changes
that break things (F1 stored values, F2 the overdue job's catch, F3 the offline fallbacks in the
scripts, F4 removing package members, F5 not mirroring Item) or to churn (F6 renaming `result`,
F7 comments on pages). The section needs fixing, not the code.

## Steps

1. [ ] Answer the open question and change the section in all four CLAUDE.md files.
2. [ ] `_pre-pr` again (review on the new text), then commit, push and open four PRs, each linking
   the others.
