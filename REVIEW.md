# Review rules for Biller

Failure here looks like:
- An invoice total, line sum, or amount in words is wrong.
- Two invoices get the same number, or a number is skipped without a delete.
- An old invoice or its PDF changes after an item or unit is edited.
- A `PUT /invoices` changes an invoice item's name or price though the request kept its version.
- An `item_versions` row is updated, or deleted while its item still exists.
- An `item_customer_prices` row is updated, or set or deleted while an invoice of its customer uses its version.
- An item is deleted while an invoice item still uses it.
- A customer gets another customer's price: on an item list, a version list, an invoice or its PDF.
  Or a customer not listed on a customers-only item can use it.
- A migration loses data, can't roll back, or edits an already-applied changeset.
- A password, hash, or salt ends up in a response, log, or invoice.
- A request for one user's data returns another user's data.
- A validator or ownership check always passes or always fails.
- A test passes whatever the code does (wrong class under test, missing `Verify`, expected value copied from the output).
- A mapping library (AutoMapper or similar) is added, or a mapping method misses a property, other
  than the exceptions `CLAUDE.md` names (`ItemModel.ToEntity` without `Version`, `ToInvoiceItemEntity`
  without `InvoiceId` and `LineNo`).
- `COVERAGE_MIN_LINE` or `COVERAGE_MIN_BRANCH` in `.github/workflows/CI.yaml` is lowered (coverage never goes down, see `CLAUDE.md`).
- A change makes `README.md` wrong and doesn't update it, or updates it without `docs/README_lt.md`.

Report only what a realistic input breaks for a few users on one machine. Don't report cases that
need an unusual setup (unusual git or tool config, hand-edited files, unmounted drives, two tools
racing) or that no request can reach. When the fix would add more code than the case is worth, say
so in the finding instead of asking for the fix (`CLAUDE.md`, "Keep it simple"). Report a
**Pre-existing** finding only when it is on the failure list above.

Don't report races that need concurrent requests on the same customer, series or invoice: they are
almost impossible, since each user works only on their own sellers, customers and items, at most
about 1 request per second per customer (see `CLAUDE.md`). Don't ask for
transactions or row locks. A write that touches several rows or tables in separate statements is
still a finding: it must be one statement.

Skip: `bin/`, `obj/`, `coveragereport/`, `TestResults/`, `*.Designer.cs`, migrations already on master (flag edits to them instead).

Tag each finding **Important**, **Nit**, or **Pre-existing** (the bug was there before this change). At most 2 Nits. No naming or formatting comments.

Every finding cites `file:line` and a concrete input that fails. No guesses from names.

Start with the number of Important findings. If there are none, say "No issues found."

When the same kind of bug appears in several places, report it once and list every place.

When a finding repeats across reviews, propose a rule for `CLAUDE.md`, a skill, or an analyzer instead of repeating it.
