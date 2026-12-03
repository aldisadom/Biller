# Plan: items belong to the seller, with customer prices and customer-only items (BIL-124)

Jira: [BIL-124](https://aldisadom.atlassian.net/browse/BIL-124). Epic: BIL-89 (Billeris).
Diagram (first version model, out of date since 2026-12-01): https://claude.ai/artifact/Xqdk1Usz2a5SkJStxpzMCG

Written on 2026-11-28 from the issue description (the user's decisions) and the code on master in
all four repos, and updated the same day (open question 1, several users, decision 18). Steps 1–10
were then implemented on branch `BIL-124-items-seller` in all four repos (open PRs: Biller #97,
BillerContracts #24, BillioIntegrationTest #36, BillerFrontEnd #37).

Updated on 2026-12-01 with the user's new version model: one version sequence per item, set by the
default; a customer's own price sits on the default's version number ("How it works"). It replaces
decisions 5, 6 and 13 and the parts of 3, 4, 7, 8, 10, 15 and 17 that depended on them, and adds
decisions 19 ("Always replace") and 20. Each step says what was done and what changes now. The new
SQL in steps 2 and 3 was run on Postgres 16 against master's tables with sample rows: migration 042,
its rollback and re-apply, the user's example (customer price, default price change, rename, price
replaced, back to the default, a later default change), Alfa's and Beta's invoice lines on each
version, the item lists, the version lists, the customers-only check, unlisting, and the deletes and
cascades.

Updated again on 2026-12-01 by hand with the user's answers to that run's questions and gaps (the
user's table): a new default version carries no customer prices; a customer's price at a version is
set once and never changed, and is deleted only while no invoice of that customer uses that version;
it can't be set while one already does. "Always replace" is withdrawn, so a saved invoice never
changes after an item edit, as on master (decisions 5–7, 19, 20). The SQL changed by this update
(steps 3, 4) wasn't run on Postgres yet.

## Open questions

None. Answered on 2026-12-01: keep `items.version` (decision 2); the rollback drops the customer
prices (decision 15). Open question 1 of 2026-11-28 (which versions an invoice item of a customer
can use) is replaced by the 2026-12-01 model: any version of the item, at the customer's price at
that version (decision 13).

## Goal

- An item belongs to a seller, not to a customer. It has a default name and price.
- A customer of that seller can have its own price for the item. Other customers get the default.
- An item can be limited to the customers listed on it. Other customers can't use it (400).
- A customer never sees another customer's price: not on an item list, a version list, an invoice
  or its PDF.
- Saved invoices keep the item versions they were saved with, and never change after an item edit:
  not after a default name or price change, and not after a customer price is set or deleted
  (decision 19).

## Current state (master @ 44b1bb8)

Siblings, from `sync-repos.sh` (check mode) on 2026-12-01: all `ok`, on `BIL-124-items-seller` and up
to date. Master hasn't moved since the plan was written in any repo: Biller 44b1bb8, BillerContracts
ab1dfc8, BillerFrontEnd 5ce583c, BillioIntegrationTest 295dc2f. All three reference BillerContracts
6.0.0 on master.

| Where | What |
|---|---|
| Who owns what | Several users. A user has sellers (`sellers.user_id`); a seller has series and customers; a customer has items. No authentication: requests name their ids, and `InvoiceService.Validate` checks the seller is the user's, the customer the seller's and the items the customer's |
| `items` (006, 025, 027, 041) | `id`, `customer_id uuid NOT NULL` (FK `fk_invoice_customers_id` → `customers`, no cascade; index `idx_items_user_id`), `quantity numeric`. No name or price (041 moved them), no current-version column |
| `item_versions` (039) | PK `(item_id, version)`, `name`, `price`, `changed_date`. FK `fk_item_versions_item_id` → `items` ON DELETE CASCADE. Rows are only inserted. No customer column |
| `invoice_items` (036, 039, 041) | `item_id` FK `fk_invoice_items_item_id` (no cascade: an item an invoice uses can't be deleted), `version NOT NULL`, FK `fk_invoice_items_item_id_version` → `item_versions` |
| `customers`, `sellers` | `customers.seller_id NOT NULL` (FK `fk_seller_id`). `customers`, `series` and `invoices` all reference `sellers` without cascade |
| Current version | `MAX(version)`: `ItemRepository.Get(id, version)` (line 24), `ItemRepository.Get(customerId, page, pageSize)` (38), `InvoiceRepository.Add` (106) |
| `InvoiceRepository.ItemsSql` | An invoice item shows its version's `name` and `price` (join on `item_versions`); the PDF reads the same invoice (`InvoiceService.GeneratePDF` → `Get`) |
| `ItemRepository` | `Get(id, version)`; `Get(customerId, page, pageSize)` ordered by name; `GetVersions(itemId)`, every version; `GetIdsForCustomer(ids, customerId)` (`customer_id = @CustomerId`); `Add` (item and version 1 in one statement); `Update` (quantity, and a new version when name or price differs from the latest); `Delete` |
| `ItemService` | `Add` has no customer check: an unknown customer fails the FK, 400 "Key does not exist: invoice_customers_id". `CheckForCustomer(List<Guid> ids, customerId)` throws "Items id … is invalid for customer id …"; it checks items, not versions |
| `InvoiceService.Validate` (141) | `SellerService.GetForUser`, `CustomerService.GetForSeller`, `ItemService.CheckForCustomer(item ids, customer id)`, for `POST` and `PUT /invoices`. A version the item doesn't have fails `fk_invoice_items_item_id_version` (400 "Key does not exist: invoice_items_item_id_version"). `PUT /invoices` may change the invoice's customer |
| `InvoiceUpdateValidator` | Every line of `PUT /invoices` must have a version ("Please specify item version for {id}"), so `InvoiceRepository.Update` never picks one |
| `ItemController` (`items`) | `GET {id}[?version=]`, `GET {id}/versions` (every version), `GET` (`CustomerId` filter, paging), `POST`, `PUT`, `DELETE {id}` |
| `ErrorChecking` | A Postgres FK error on insert gives 400 "Key does not exist: <constraint without fk_>"; on delete 400 "Can not delete (please clear all dependants) or update (item not found): <…>" |
| Seller and customer delete | Plain `DELETE`; FKs give the 400s. A customer with items or invoices can't be deleted |
| `.claude/skills/_test-stack/scripts/test-stack.sh` (`seed`, line 136) | Posts the item with `customerId` |
| CI coverage minimums | `COVERAGE_MIN_LINE` 93.1, `COVERAGE_MIN_BRANCH` 89.4 |
| BillerContracts | `ItemAddRequest` (`Name`, `Price`, `CustomerId`, `Quantity`), `ItemUpdateRequest` (`Id`, `Name`, `Price`, `Quantity`), `ItemGetRequest : PagedRequest` (`CustomerId?`), `ItemResponse` (`Id`, `CustomerId`, `Name`, `Price`, `Quantity`, `Version`), `ItemVersionListResponse` (`ItemId`, `Versions`), `ItemVersionResponse` (`Version`, `Name`, `Price`, `ChangedDate`). `IItemClient`: `Add`, `Delete`, `Get()`, `Get(request)`, `Get(id)`, `Get(id, version)`, `GetVersions(id)`, `Update`. `Clients.Tests/ItemClientTest.cs` |
| BillerFrontEnd | `Items/Items_add.razor` (CustomerId text box, from `?customerId=`), `Items_id.razor` (details, versions table, "Add invoice" → `/invoices/add?customerId=`), `Items_update.razor` (name, price, quantity), `Items.razor` (all items). `Customers_id.razor`: "Invoice items" grid (`GET /items?customerId=`) with Add → `/items/add?customerId=`. `Sellers_id.razor`: series and customers, no items. `Invoices_add.razor` and `Invoices_update.razor` load items with `GetAllForCustomer`; `Invoices_update.razor`: `IsOutdated` is `line.Version is null \|\| line.Version < current`, the version list comes from `GetVersions(id)`, and `CanSave` needs the line's version in that list. `CLAUDE.md`: the update page's total comes from "the name and price of the version it names (BIL-85)". `MappingProfiles/ItemMappingProfile.cs` `ToUpdateRequest` with its test |
| BillioIntegrationTest | `Tests/ItemTest.cs`: items per customer (`ItemModel.CustomerEmail`), "No customer" expects `invoice_customers_id`, `ItemGetAllForCustomer_Valid_Success`. `Tests/InvoiceTest.cs`: setup makes two items per customer, keyed `Item×Customer×Seller×User` (line 1297); cases "Invalid items id" and "Item of another customer"; `AddInvoiceWithOwnData`, `AddOwnItem` and the numbering test add items by customer; `CustomerDelete_WhenHasItemAndInvoice_Fail` expects `invoice_customers_id` and reads `item.CustomerId` (2436) |

## Branch state (BIL-124-items-seller, 2026-12-01)

Steps 1–10 as first planned. What the 2026-12-01 change touches:

| Repo (head, PR) | Done with the first model | Changes now |
|---|---|---|
| Biller (8d81810, #97) | Migration 042 with `item_versions.customer_id` and `item_customers.version`; `ItemRepository` numbers customer versions after the default; `GetIdsNotForCustomer` checks versions; `InvoiceRepository.Add` picks the customer's version; `ItemVersionEntity`/`Model.CustomerId`; first-model wording in `CLAUDE.md` and `REVIEW.md`; 963 tests; `COVERAGE_MIN_LINE` 93.3 | Steps 2–4, 6–8 |
| BillerContracts (9027db9, #24) | `ItemVersionResponse.CustomerId`; `7.0.0-preview.20` published and referenced by the other three | Step 1 |
| BillioIntegrationTest (efc0715, #36) | `ItemCustomerPrice_Success` (v1–v5, `CustomerId` on versions), `CustomerDelete_WhenListedOnItem_Success`, `InvoiceAdd_CustomerPrice_Success`, `InvoiceAdd_/InvoiceUpdate_OtherCustomersVersion_Fail`; 290 passed ×3 | Step 9 |
| BillerFrontEnd (98df66d, #37) | Item page versions table with a Customer column; `Invoices_update.razor`: `IsOutdated` is `line.Version != current`, versions from `GetVersions(id, customerId)` | Step 10 |

## How it works

One item of seller S, with customers Alfa and Beta (the user's example, 2026-12-01). Version
numbers come only from the default; a customer's price sits on the default's number:

| Step | `item_versions` (new row) | `item_customer_prices` | `items.version` | Alfa's new invoice item | Beta's |
|---|---|---|---|---|---|
| Add "Web hosting" 50 | v1 Web hosting 50 | | 1 | v1, 50 | v1, 50 |
| Alfa's own price 45 | | v1 Alfa 45 | 1 | v1, 45 | v1, 50 |
| Default price 55 | v2 Web hosting 55 | nothing copied | 2 | v2, 55 | v2, 55 |
| Rename "Hosting" | v3 Hosting 55 | | 3 | v3 Hosting, 55 | v3 Hosting, 55 |
| Alfa's own price 90 | | v3 Alfa 90 | 3 | v3, 90 | v3, 55 |
| Alfa's price 80 at v3 | | 400: already set at v3 | 3 | v3, 90 | v3, 55 |

An invoice item names only its version. It shows that version's name, and the invoice customer's
price at that version if there is one, else the version's price. So:

- A customer's price applies only at the version it was set on. A new default version (price change
  or rename) starts every customer on the default price; the customer gets its own price again by
  setting one at the new version.
- Alfa's invoices on v1 show 45, on v2 55, on v3 90 (saved after Alfa's 90), always.
- Alfa's price at v3 can't be changed (400). It can be deleted (back to the default, or unlisting
  Alfa) only while no Alfa invoice uses v3; then Alfa's new lines on v3 get 55.
- If an Alfa invoice already used v3 at 55 before "Alfa's own price 90", setting it gets 400: change
  the default (v4) first, then set Alfa's price at v4. So no saved invoice ever changes.
- Every customer of the seller can name any version. Beta's invoice naming v1 shows 50; Alfa's 45.
- Version lists: `GET /items/{id}/versions?customerId=Alfa` is v1 45, v2 55, v3 90; Beta's and the
  one without a customer are v1 50, v2 55, v3 55.

With `customers_only` on and only Alfa listed, Beta gets 400 on `POST` and `PUT /invoices` and
doesn't see the item in `GET /items?customerId=`.

## Database, before and after

| Table | Before (master) | After |
|---|---|---|
| `items` | `id`, `customer_id` (FK `fk_invoice_customers_id`), `quantity` | `id`, `seller_id NOT NULL` (FK `fk_items_seller_id`, no cascade, index `idx_items_seller_id`), `quantity`, `version NOT NULL` (FK `fk_items_id_version` → `item_versions`), `customers_only boolean NOT NULL DEFAULT false` |
| `item_versions` | PK `(item_id, version)`, `name`, `price`, `changed_date` | Unchanged: the default's rows only, insert-only (the first model added `customer_id` and a unique key; both go) |
| `item_customers` | none | PK `(item_id, customer_id)`; FK `fk_item_customers_item_id` → `items` and `fk_item_customers_customer_id` → `customers`, both ON DELETE CASCADE; index on `customer_id` (the first model's `version` column and `fk_item_customers_own_version` go) |
| `item_customer_prices` | none | PK `(item_id, version, customer_id)`, `price numeric NOT NULL`; FK `fk_item_customer_prices_item_id_version` → `item_versions` and `fk_item_customer_prices_customer_id` → `customers`, both ON DELETE CASCADE |
| `invoice_items`, `invoices` | | unchanged |

## Design decisions

From the issue (the user's), with what the code adds. "Changed 2026-12-01" marks the new model.

1. **An item belongs to its seller** (`items.seller_id`). The migration takes it from
   `customers.seller_id` and drops `items.customer_id`, so every item stays with the user it had.
   Every item gets `customers_only = false`, so after the deploy every customer of a seller can use
   all of that seller's items, and a seller whose customers each had a "Hosting" item has several.
   Merging them is left out (issue).
2. **`items.version` is the default version** and replaces `MAX(version)` in all three places. A
   FK `(id, version)` → `item_versions` keeps it pointing at a real row. It and
   `fk_item_versions_item_id` point at each other; `ItemRepository.Add` writes the item and its
   version 1 in one statement, and Postgres checks both keys at the end of that statement (tried on
   Postgres 16). Deleting an item still works (its versions cascade). With one version sequence
   (decision 13) it is also the item's highest version; kept (the user's, 2026-12-01).
3. **`item_customers (item_id, customer_id)` only lists customers** (changed 2026-12-01: no `version`
   column). A row lists a customer on an item: for `customers_only`, and for the item page's
   customer list. A row goes with its item or its customer (ON DELETE CASCADE): deleting a customer
   without invoices doesn't need unlisting it from every item first, and a customer with invoices
   still can't be deleted (`fk_invoices_customer_id`).
4. **`items.customers_only`:** when true, only listed customers can use the item; others get 400 on
   `POST` and `PUT /invoices`. Changed 2026-12-01: the check is master's again with the seller and
   customers-only rules added, and no version check (decision 13):
   `ItemService.CheckForCustomer(List<Guid> ids, customerId)` and
   `ItemRepository.GetIdsForCustomer(List<Guid> ids, customerId)`, master's signatures, same message ("Items id … is invalid for customer id …"). An invoice item's item must
   be of the customer's seller: one user's invoice can't use another user's item, or another
   seller's. The check covers every line of the request (Out of scope says what that means for saved
   invoices).
5. **A customer's own price is a price at a version, not a version** (changed 2026-12-01; replaces
   "a customer's version"). Storage: `item_customer_prices (item_id, version, customer_id, price)`,
   the user's suggestion as given. Why: `item_versions` stays as on master (the default's rows, PK
   `(item_id, version)`), so `fk_invoice_items_item_id_version`, `fk_items_id_version` and every
   version read work unchanged; a customer's row holds only a price, the name coming from the
   version's row, so a rename copies no names; and `item_customers` stays one unversioned row per
   listed customer. Customer rows in `item_versions` would need a third key column, and
   `(item_id, version)` would no longer identify the row an invoice item names.
   `PUT /items/{id}/customers/{customerId}` lists the customer and, with a `Price`, sets its price at
   the item's current version (`items.version`); no new version. It is set once (decision 19): 400
   when the customer already has a price at that version, or when an invoice of that customer
   already uses that version (it would change). Without a `Price` it lists the customer and deletes
   its price at the current version, if any: the default price from this version on; 400 while an
   invoice of that customer uses that version. Its prices at older versions stay. A price equal to
   the current version's price is a valid override (the user's, 2026-12-01; a "must differ" rule was
   tried and dropped the same day), so `GET /items/{id}` lists each customer's overrides
   (`ItemCustomerResponse.Prices`: version and price, oldest first) for the item page. The
   customer must be one of the item's seller's
   (`CustomerService.GetForSeller`), so a user can't list another user's customer on an item, or
   give it a price there.
6. **A new default version carries no customer prices** (the user's, 2026-12-01): `PUT /items` that
   changes the name or the price adds version `items.version + 1` (`ItemRepository.Update`, master's
   numbering on `items.version`), and every customer is on the default price there until it gets a
   price at that version.
7. **`item_versions` stays insert-only, and saved invoice items keep their versions.** A default
   name or price edit only adds rows, so it never changes a saved invoice or its PDF. A customer
   price is only inserted, or deleted while no invoice shows it (decisions 5, 19, 20), so it never
   changes a saved invoice either. Turning `customers_only` on changes no saved invoice: `PUT
   /items` that turns it from off to on also lists every customer whose invoices use the item, in
   the same statement (the user's, 2026-12-02), so those invoices stay editable, and gives each
   customer it lists the item's price as its override at the (new) current version, so no invoice
   changes. Only on that change: a later `PUT` doesn't list a customer that was removed since.
8. **An invoice item sent without a version gets `items.version`** (changed 2026-12-01; was the
   customer's own version). The customer's price needs no choosing: an invoice item shows the
   invoice customer's price at its version when there is one, else the version's
   (`InvoiceRepository.ItemsSql`, read by `GET /invoices`, the lists and the PDF). That is
   `InvoiceRepository.Add` only: `PUT /invoices` already needs a version on every line. A `PUT` that
   changes the invoice's customer shows the new customer's prices (invoices show current data).
9. **Deleting a seller who has items returns 400**, from the FK `fk_items_seller_id` without
   cascade: "Can not delete (please clear all dependants) or update (item not found):
   items_seller_id". No code, as for the seller's customers and series.
10. **Endpoints.**
    - `PUT /items/{id}/customers/{customerId}`, body `ItemCustomerRequest { decimal? Price }`: 204
      (decision 5). 404 "Item:{id} not found"; 400 "Customer id {c} is invalid for seller id {s}" for
      an unknown customer or one of another seller (and so of any other user); 400 "Please provide
      price that must be > 0"; 400 "Customer id {c} already has a price for item {id} version {v}";
      400 "Customer id {c} invoices use item {id} version {v}" (setting a price, or deleting one, while
      an invoice of that customer uses the current version).
    - `DELETE /items/{id}/customers/{customerId}`: 204 (decision 20); 404 for an unknown item; 400
      "Customer id {c} invoices use item {id}" while any invoice of that customer uses the item. A
      customer that isn't listed: nothing to remove, still 204 (when it has no invoices with it).
    - `GET /items/{id}` returns the default version (or `?version=`, any version, at the item's own
      price: it is the seller's view of its item) and `Customers`: each listed customer with the
      price it gets at the current version (always set: its own, else the default; 2026-11-29),
      ordered by company name. List responses leave `Customers` empty: a list asked for one customer
      must not carry the other customers' prices, no list page shows them, and it saves a query per
      page.
    - `GET /items?sellerId=&customerId=`, both optional. `sellerId`: that seller's items, at their
      own prices. With `customerId`: only items of that customer's seller that it can use, each at
      `items.version` with that customer's price, never another customer's. An unknown customer
      gives an empty list, as an unknown filter does now.
    - `GET /items/{id}/versions?customerId=` (changed 2026-12-01): every version, oldest first, each
      at that customer's price (its own at that version, else the version's). Without `customerId`,
      the item's own prices. No version belongs to a customer, so `ItemVersionResponse` has no
      `CustomerId` (decision 11).
11. **BillerContracts 7.0.0** (major): `CustomerId` becomes `SellerId` on `ItemAddRequest` and
    `ItemResponse`. Changed 2026-12-01: `ItemVersionResponse.CustomerId` is removed again (master's
    shape); 7.0.0 isn't released, so a new preview carries it.
12. **Left out** (issue): merging items that have the same name after the move; getting back an
    item's old customer on rollback.
13. **One version sequence per item** (changed 2026-12-01; replaces `item_versions.customer_id`, the
    answer (b) of 2026-11-28). Version numbers come only from the default; a customer's price sits on
    the default's number. An invoice item names only a version. Every read joins the customer price
    on the reader's customer (the invoice's, or the one asked for), so Beta never sees Alfa's rows.
    There is no "another customer's version" any more: any customer of the seller can name any
    version of the item, so `CheckForCustomer`'s version check and its 400 go (decision 4). A version
    the item doesn't have still fails `fk_invoice_items_item_id_version`, so that message stays.
14. **One changeset (042)**, not three. Postgres runs a changeset's DDL and data in one transaction,
    so a failure leaves master's tables, and `SET NOT NULL` is the check (no precondition needed:
    041 gave every item a version, and every customer has a seller). 042 isn't on master, so it is
    edited in place for the new model; it keeps its `-- rollback`, which is tested again
    (Verification 2).
15. **The rollback** gives `customer_id` back from a listed customer, else the seller's first
    customer (not the old one, decision 12); either way a customer of the item's seller, so the item
    stays with its user. It fails, changing nothing, while a seller has items and no customers: add
    a customer or delete those items, then roll back again. Changed 2026-12-01: `item_versions` holds
    only the default's rows, so master's `MAX(version)` is the default again without copying a row
    (the first model's first rollback statement goes). It drops `item_customer_prices`: an invoice
    that showed a customer's price then shows its version's price (the user's, 2026-12-01).
16. **Mapping:** `ItemModel.ToEntity` maps `Customers` too (the repository ignores them on add and
    update), so `CLAUDE.md`'s two mapping exceptions stay as they are.
17. **The customer price table's keys** (changed 2026-12-01; replaces "no FK from
    `item_versions.customer_id`"): `(item_id, version)` → `item_versions` and `customer_id` →
    `customers`, both ON DELETE CASCADE. A customer that can be deleted has no invoices, so no
    invoice shows its prices; an item that can be deleted has no invoice items. No key to
    `item_customers`: a customer's prices at older versions stay after it is unlisted, for its
    invoices on them.
18. **No race handling.** Each user works only on their own sellers, customers and items, so several
    users don't make concurrent edits of one item likely (`CLAUDE.md`). No transactions, locks or
    extra checks: each write is one statement, as before.

Added on 2026-12-01:

19. **A customer price is set once** (the user's, 2026-12-01; replaces "Always replace"). A
    customer's price at a version can't be changed; it can be deleted only while no invoice of that
    customer uses that version, and it can't be set while one already does (that invoice would start
    showing it). To give a customer another price, change the default first (a new version), then set
    the price there. So no saved invoice or PDF ever changes after an item edit, and the `CLAUDE.md`
    rule stays (step 7 only adds the customer price to it). The checks are in `ItemService`, from one
    read (`ItemRepository.GetCustomerPrice`: the customer's price at the current version and whether
    an invoice of that customer uses that version); then one write. No race handling (decision 18).
20. **Unlisting drops the customer's price at the current version** (the user's). `DELETE
    /items/{id}/customers/{customerId}` removes the listing and the price at `items.version`, in one
    statement; 400 "Customer id {c} invoices use item {id}" while any invoice of that customer uses
    the item, at any version (changed 2026-12-03: was only an invoice on the current version when the
    customer had a price there). So a listed customer with invoices stays listed and its invoices stay
    editable. Its prices at older versions stay, for the invoices on them.

## Dependencies

- None blocking: the issue has no links.
- The Jira description's "Decisions" still describe the first model (`item_versions.customer_id`,
  customer versions, renames adding versions, `item_versions` insert-only with no exception): the
  caller updates them with decisions 3, 5–8, 13, 19 and 20.
- BIL-75 (units, To Do): its plan is stale (old migration numbers, a unit snapshot). It touches
  `items`, `item_versions` and the item queries; re-plan it with `_write-plan` after this merges.
- BIL-85 (done): its open question 1, an optional `current_item_versions` view, is moot:
  `items.version` replaces the latest-version subqueries.
- BIL-90 (seller summary) and BIL-87 (front-end tests): no overlap.

## Step 0: Setup

- Done: branch `BIL-124-items-seller` in all four repos, with the several-users wording in
  `CLAUDE.md`, `REVIEW.md`, README.md and docs/README_lt.md.
- Jira: the `Plan:` line is in the description; the decisions there need the update above.

## Step 1: BillerContracts 7.0.0

Done on BillerContracts branch `BIL-124-items-seller`, PR aldisadom/BillerContracts#24, published as
`7.0.0-preview.20`, as first planned:

- `ItemAddRequest`: `CustomerId` → `Guid SellerId`, `bool CustomersOnly`. `ItemUpdateRequest`:
  `bool CustomersOnly`. `ItemGetRequest`: `Guid? SellerId`. New `ItemCustomerRequest` (`decimal?
  Price`).
- `ItemResponse`: `CustomerId` → `Guid SellerId`, `bool CustomersOnly`,
  `List<ItemCustomerResponse> Customers = []`. New `ItemCustomerResponse` (`Guid CustomerId`,
  `decimal Price`, always set).
- `IItemClient` / `ItemClient`: `SetCustomer`, `RemoveCustomer`, `GetVersions(Guid id, Guid
  customerId)` (an overload, so `GetVersions(id)` calls and mocks stay), with their client tests.

**Change (2026-12-01):**

- `Responses/Item/ItemVersionResponse`: remove `Guid? CustomerId` (back to master's file).
- `Responses/Item/ItemCustomerResponse`: add `List<ItemCustomerPriceResponse> Prices = []`, new
  `ItemCustomerPriceResponse` (`int Version`, `decimal Price`): the customer's overrides, oldest
  first (decision 5). `7.0.0-preview.22`.
- `Clients.Tests/ItemClientTest.cs`: the version list test drops `CustomerId = Id` (line 122).
- `GetVersions(id, customerId)` stays: it now returns every version at that customer's prices.
- README.md and docs/README_lt.md: nothing becomes wrong (they list the clients, not their fields).
- Publish a new `7.0.0-preview.<run>` from the branch and set it in Biller (`src/Domain/Domain.csproj`),
  BillerFrontEnd and BillioIntegrationTest. 7.0.0 from master at the end ("Order of work").

## Step 2: Migration 042 (`_add-db-migration`)

Done with the first model, and checked on the test stack on 2026-11-29. **Change (2026-12-01):**
replace `migrations/sql/042-Alter-table-items_seller_id_version_item_customers.sql` in place (not on
master) with:

```sql
--liquibase formatted sql

-- changeset Aldis:42
-- comment: Items belong to their seller (BIL-124). items.seller_id comes from the item's customer, and items.customer_id is dropped. items.version is the item's current version, the highest (every version is the item's own). items.customers_only limits an item to the customers listed in item_customers. item_customer_prices holds a customer's own price at a version of the item; the name is that version's. One transaction: a failure leaves the tables as they were. The rollback gives each item a listed customer, else its seller's first customer, not the old one; it fails while a seller has items and no customers. It drops the customer prices, so an invoice that showed one shows its version's price.
CREATE TABLE item_customers (
    item_id uuid NOT NULL,
    customer_id uuid NOT NULL,

    PRIMARY KEY (item_id, customer_id),
    CONSTRAINT fk_item_customers_item_id
      FOREIGN KEY (item_id) REFERENCES items(id) ON DELETE CASCADE,
    CONSTRAINT fk_item_customers_customer_id
      FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE
);

CREATE INDEX idx_item_customers_customer_id ON item_customers (customer_id);

CREATE TABLE item_customer_prices (
    item_id uuid NOT NULL,
    version integer NOT NULL,
    customer_id uuid NOT NULL,
    price numeric NOT NULL,

    PRIMARY KEY (item_id, version, customer_id),
    CONSTRAINT fk_item_customer_prices_item_id_version
      FOREIGN KEY (item_id, version) REFERENCES item_versions (item_id, version) ON DELETE CASCADE,
    CONSTRAINT fk_item_customer_prices_customer_id
      FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE
);

ALTER TABLE items
    ADD COLUMN seller_id uuid,
    ADD COLUMN version integer,
    ADD COLUMN customers_only boolean NOT NULL DEFAULT false;

UPDATE items i
SET seller_id = c.seller_id,
    version = (SELECT MAX(version) FROM item_versions v WHERE v.item_id = i.id)
FROM customers c
WHERE c.id = i.customer_id;

ALTER TABLE items
    ALTER COLUMN seller_id SET NOT NULL,
    ALTER COLUMN version SET NOT NULL,
    ADD CONSTRAINT fk_items_seller_id
      FOREIGN KEY (seller_id) REFERENCES sellers(id),
    ADD CONSTRAINT fk_items_id_version
      FOREIGN KEY (id, version) REFERENCES item_versions (item_id, version),
    DROP COLUMN customer_id;

CREATE INDEX idx_items_seller_id ON items (seller_id);

-- rollback ALTER TABLE items ADD COLUMN customer_id uuid;
-- rollback UPDATE items i SET customer_id = COALESCE((SELECT customer_id FROM item_customers WHERE item_id = i.id ORDER BY customer_id LIMIT 1), (SELECT id FROM customers WHERE seller_id = i.seller_id ORDER BY id LIMIT 1));
-- rollback ALTER TABLE items ALTER COLUMN customer_id SET NOT NULL, ADD CONSTRAINT fk_invoice_customers_id FOREIGN KEY (customer_id) REFERENCES customers(id);
-- rollback CREATE INDEX idx_items_user_id ON items (customer_id);
-- rollback DROP TABLE item_customer_prices;
-- rollback DROP TABLE item_customers;
-- rollback ALTER TABLE items DROP COLUMN seller_id, DROP COLUMN version, DROP COLUMN customers_only;
```

`item_versions` isn't touched, so the first model's unique key and its comment go. Dropping
`items.version` drops `fk_items_id_version` with it. A database that already ran the first 042 (a
test stack's volume, or the local billio stack if it ran this branch) fails Liquibase's checksum
check: roll it back with the old file first (`git show 8d81810:<path>`), or drop the throwaway
stack's volume.

## Step 3: Domain and Infrastructure

Done with the first model. **Change (2026-12-01):**

- `Domain/Entities/ItemVersionEntity`: remove `CustomerId` (back to master's file).
- `ItemEntity` (`SellerId`, `CustomersOnly`, `Customers`) and `ItemCustomerEntity` (`CustomerId`,
  `Price`): unchanged.
- `IItemRepository`: `GetIdsNotForCustomer(Guid[] itemIds, int?[] versions, Guid customerId)` →
  master's `GetIdsForCustomer(List<Guid> ids, Guid customerId)`: which of these ids the customer can
  use. New `GetCustomerPrice(Guid id, Guid customerId)` returning
  `ItemCustomerPriceEntity? { int Version, decimal? Price, bool InvoicesUse }` (null: unknown item).
  The rest stays: `Get(id, version)`, `Get(sellerId, customerId, page, pageSize)`,
  `GetVersions(itemId, customerId)`, `Add`, `Update`, `SetCustomer(id, customerId, price)`,
  `RemoveCustomer(id, customerId)`, `Delete`.

`ItemRepository`, each write one statement. Unchanged: `Get(id, version)`'s item query, `Add`,
`Delete` (its comment adds that the customer prices go with the versions). New SQL:

```sql
-- Get(id, version), then, only when the item was found: the listed customers, each with the price
-- it gets at the current version (its own, else the default)
SELECT ic.customer_id, COALESCE(cp.price, v.price) AS price
FROM item_customers ic
JOIN customers c ON c.id = ic.customer_id
JOIN items i ON i.id = ic.item_id
JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
LEFT JOIN item_customer_prices cp ON cp.item_id = i.id AND cp.version = i.version AND cp.customer_id = ic.customer_id
WHERE ic.item_id = @Id
ORDER BY c.company_name, c.id;
```

```sql
-- Get(sellerId, customerId, page, pageSize); countSql uses the same FROM and WHERE
SELECT i.id, i.seller_id, i.quantity, i.customers_only, v.version, v.name,
       COALESCE(cp.price, v.price) AS price, COUNT(*) OVER() AS total_count
FROM items i
JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
LEFT JOIN item_customer_prices cp ON cp.item_id = i.id AND cp.version = i.version AND cp.customer_id = @CustomerId
WHERE (@SellerId IS NULL OR i.seller_id = @SellerId)
  AND (@CustomerId IS NULL OR (i.seller_id = (SELECT seller_id FROM customers WHERE id = @CustomerId)
                               AND (NOT i.customers_only
                                    OR EXISTS (SELECT 1 FROM item_customers ic WHERE ic.item_id = i.id AND ic.customer_id = @CustomerId))))
ORDER BY v.name, i.id
LIMIT @PageSize OFFSET @Offset
```

```sql
-- GetVersions(itemId, customerId): every version, each at that customer's price; without a
-- customer the join matches nothing, so the item's own prices
SELECT v.version, v.name, COALESCE(cp.price, v.price) AS price, v.changed_date
FROM item_versions v
LEFT JOIN item_customer_prices cp ON cp.item_id = v.item_id AND cp.version = v.version AND cp.customer_id = @CustomerId
WHERE v.item_id = @ItemId
ORDER BY v.version
```

```sql
-- GetIdsForCustomer(ids, customerId): the ids of the customer's seller's items it can use
-- (listed, when the item is customers-only)
SELECT i.id FROM items i
WHERE i.id = ANY(@Ids)
  AND i.seller_id = (SELECT seller_id FROM customers WHERE id = @CustomerId)
  AND (NOT i.customers_only
       OR EXISTS (SELECT 1 FROM item_customers ic WHERE ic.item_id = i.id AND ic.customer_id = @CustomerId))
```

```sql
-- Update: quantity and customers_only; when the name or price differs, a new version (decision 6;
-- no customer price is copied)
WITH item AS (
    SELECT i.id, i.version, v.name, v.price
    FROM items i
    JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
    WHERE i.id = @Id),
new_version AS (
    INSERT INTO item_versions (item_id, version, name, price)
    SELECT id, version + 1, @Name, @Price FROM item
    WHERE (name, price) IS DISTINCT FROM (@Name::varchar, @Price::numeric)
    RETURNING version)
UPDATE items i
SET quantity = @Quantity, customers_only = @CustomersOnly,
    version = COALESCE((SELECT version FROM new_version), i.version)
WHERE i.id = @Id
```

```sql
-- GetCustomerPrice(id, customerId): the customer's price at the current version (NULL: none), and
-- whether an invoice of that customer uses that version (decision 19)
SELECT i.version,
       (SELECT cp.price FROM item_customer_prices cp
        WHERE cp.item_id = i.id AND cp.version = i.version AND cp.customer_id = @CustomerId) AS price,
       EXISTS (SELECT 1 FROM invoice_items ii JOIN invoices inv ON inv.id = ii.invoice_id
               WHERE ii.item_id = i.id AND ii.version = i.version AND inv.customer_id = @CustomerId) AS invoices_use
FROM items i
WHERE i.id = @Id
```

```sql
-- SetCustomer(id, customerId, price): list the customer; with a price, insert it at the current
-- version (ItemService has checked there is none and no invoice uses it); without, delete it there
WITH item AS (
    SELECT id, version FROM items WHERE id = @Id),
listed AS (
    INSERT INTO item_customers (item_id, customer_id)
    SELECT id, @CustomerId FROM item
    ON CONFLICT DO NOTHING),
cleared AS (
    DELETE FROM item_customer_prices cp
    USING item
    WHERE @Price::numeric IS NULL
      AND cp.item_id = item.id AND cp.version = item.version AND cp.customer_id = @CustomerId)
INSERT INTO item_customer_prices (item_id, version, customer_id, price)
SELECT id, version, @CustomerId, @Price FROM item
WHERE @Price::numeric IS NOT NULL
```

A second price at the same version fails the primary key if `ItemService`'s check is passed by a
race (decision 18), so a price is never replaced.

```sql
-- RemoveCustomer(id, customerId): unlist, and delete its price at the current version (decision 20)
WITH unlisted AS (
    DELETE FROM item_customers WHERE item_id = @Id AND customer_id = @CustomerId)
DELETE FROM item_customer_prices cp
USING items i
WHERE i.id = @Id AND cp.item_id = i.id AND cp.version = i.version AND cp.customer_id = @CustomerId
```

`InvoiceRepository`:

```sql
-- ItemsSql: an invoice item shows its version's name, and the invoice customer's price at that
-- version when there is one, else the version's (BIL-85, BIL-124)
SELECT ii.*, v.name, COALESCE(cp.price, v.price) AS price FROM invoice_items ii
JOIN invoices inv ON inv.id = ii.invoice_id
JOIN item_versions v ON v.item_id = ii.item_id AND v.version = ii.version
LEFT JOIN item_customer_prices cp ON cp.item_id = ii.item_id AND cp.version = ii.version AND cp.customer_id = inv.customer_id
WHERE ii.invoice_id = ANY(@Ids)
ORDER BY ii.invoice_id, ii.line_no
```

- `Add`: an invoice item without a version gets the item's current version (decision 8); the
  comment above it says so and that the customer's price shows when the invoice is read:

```sql
COALESCE(ii.version, (SELECT i.version FROM items i WHERE i.id = ii.item_id)),
```

## Step 4: Application

Done with the first model (models, mapping, `SetCustomer`, `RemoveCustomer`, `GetVersions(id,
customerId)`, `ICustomerService` in `ItemService`). **Change (2026-12-01):**

- `Models/ItemVersionModel`: remove `CustomerId`. `MappingProfiles/ItemMappingProfile.cs`:
  `ItemVersionEntity.ToModel` and `ItemVersionModel.ToResponse` back to master's (no `CustomerId`);
  the rest stays.
- `IItemService` / `ItemService`: `CheckForCustomer(List<Guid> ids, Guid customerId)` back to
  master's signature and body (the ids `GetIdsForCustomer` doesn't return, in request order, in the
  message); its comment says what "can use" means: an item of the customer's seller, and listed when
  customers-only. `GetVersions`: code unchanged. `SetCustomer(id, customerId, price)`: `Get(id,
  null)` (404), `GetForSeller` (400), then `GetCustomerPrice`: with a price, 400 "Customer id {c}
  already has a price for item {id} version {v}" when one is set, else 400 "Customer id {c} invoices
  use item {id} version {v}" when `InvoicesUse`; without a price, that second 400 when a price is set
  and `InvoicesUse`; then the repository. `RemoveCustomer`: `GetCustomerPrice` (404 when null), 400
  "Customer id {c} invoices use item {id}" when `InvoicesUseItem` (any invoice of the customer uses
  the item, at any version; decision 20), then the repository.
- `InvoiceService.Validate`: back to master's call,
  `CheckForCustomer(invoiceData.Items.Select(ii => ii.ItemId).ToList(), invoiceData.CustomerId)`;
  its comment: an empty version becomes the item's current version in `InvoiceRepository.Add`, the
  invoice customer's price at a version shows when the invoice is read, and a version the item
  doesn't have fails `fk_invoice_items_item_id_version`.

## Step 5: Validators

Done (`ItemAddValidator` `SellerId`, `ItemGetValidator` `SellerId`, new `ItemCustomerValidator`).
No change.

## Step 6: WebAPI

Done with the first model. **Change (2026-12-01):**

- `ItemController` XML docs:
  - `GetVersions`: "every version, oldest first; with a customer, each at that customer's price:
    its own at that version, else the version's". `customerId`: "Customer whose prices to show; the
    item's own prices when empty".
  - `SetCustomer`: "List a customer on an item. With a price, it is the customer's price at the
    item's current version, set once: 400 when it already has one there, or when an invoice of that
    customer already uses that version. Without a price the customer gets the default price from the
    current version on (400 while an invoice of it uses its price there)". Produces 400 and 404.
  - `RemoveCustomer`: "Remove a customer from an item, with its own price at the item's current
    version (400 while any invoice of that customer uses the item)". Produces 400 and 404.
- `SwaggerExamples/Item/ItemVersionListResponseExample`: back to master's file (no `CustomerId`).

## Step 7: Rules, skills and READMEs

Done with the first model. **Change (2026-12-01):**

- `CLAUDE.md`, "Conventions": the invoice bullet becomes:
  "Invoices store their user, seller and customer ids and show the current data. They keep their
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
  be renamed."
- `REVIEW.md` failure list:
  - "An old invoice or its PDF changes after an item or unit is edited" stays as it is.
  - After the `item_versions` line: "An `item_customer_prices` row is updated, or set or deleted
    while an invoice of its customer uses its version."
  - The customer line becomes: "A customer gets another customer's price: on an item list, a
    version list, an invoice or its PDF. Or a customer not listed on a customers-only item can use
    it."
- `.claude/skills/_test-stack/scripts/test-stack.sh` `seed`: no change (posts the item with
  `sellerId`).
- README.md and docs/README_lt.md: nothing becomes wrong (no command, setting, port, endpoint group,
  package or project layout changes). Check again against the final diff.

## Step 8: Unit tests (`_write-tests`)

Done with the first model: 963 pass; line 94.3%, branch 90.4% on `7.0.0-preview.20`; CI minimums
raised to `COVERAGE_MIN_LINE` 93.3 (branch 89.4 kept). `ItemServiceTest` matches the add and update
entities with a `SameAs` helper (`Customers` compares by reference). **Change (2026-12-01):**

- `Application/Services/ItemServiceTest`: the two `CheckForCustomer` tests back to master's
  (`GetIdsForCustomer` with the ids list; all returned passes; some missing throws the message
  naming each, in request order). `SetCustomer`: unknown item 404; customer of another seller 400;
  with a price: a price already set 400, an invoice uses the version 400, else the repository with
  the price; without a price: a set price an invoice uses 400, else the repository with null (no
  price set, or not used). `RemoveCustomer`: `GetCustomerPrice` null 404; an invoice of the
  customer uses the item (with or without a price, on the current or an older version) 400; else
  the repository. Each 400 case verifies the repository write isn't called. The rest
  stays.
- `Application/Services/InvoiceServiceTest`: back to master's `ItemIds` matcher and
  `CheckForCustomer(It.IsAny<List<Guid>>(), …)` setups and verifies (the branch's hunks for
  `InvoiceItems` reverted).
- `Application/MappingProfiles/ItemMappingProfileTest`: the two version mapping tests drop
  `CustomerId`.
- `WebAPI/Swagger/ItemSwaggerExampleTest`: unchanged (it checks every example's fields).
- Coverage: `run-coverage.sh` (Release) after the last code change, on the new preview; compare with
  the branch's 93.3 / 89.4 + 1 (`CLAUDE.md`, "Coverage never goes down"; never below master's
  93.1 / 89.4).

## Step 9: Integration tests (BillioIntegrationTest, same branch name)

Done with the first model on `7.0.0-preview.20` (`run-integration.sh --repeat 3`, 290 passed, 0
failed each run). Tests that add their own user, seller and customers wait for
`Invoice_BeforeTests_DBEmpty`; `ItemGetAllForCustomer_Valid_Success` stays next to
`ItemGetAllForSeller_Valid_Success`; `CustomerDelete_WhenHaveSeller_Fail` was removed.
**Change (2026-12-01)**, package: the new preview.

`Tests/ItemTest.cs`:
- `AssertVersions` drops the `CustomerId` column; `ItemVersions_Valid_Success` drops its
  null-`CustomerId` check.
- `ItemCustomerPrice_Success` follows the new "How it works" table (no invoices). After each step,
  `AssertItemCustomers` (`Version`, `Customers`) and `AssertListed` for Alfa, Beta and the seller:
  - Add 50: v1; Alfa and Beta v1 50.
  - Alfa 45: still v1; Alfa v1 45, Beta and the seller v1 50; `Customers` [(Alfa, 45)]. Alfa 45
    again: 400 "already has a price".
  - Default 55: v2; Alfa and Beta v2 55 (nothing carried); `Customers` [(Alfa, 55)].
  - Rename "Hosting": v3; Alfa and Beta v3 Hosting 55.
  - Alfa 90: Alfa v3 90; Alfa 80: 400. `Customers` [(Alfa, 90, Prices v1 45, v3 90)].
    `GetVersions(id)` and `GetVersions(id, Beta)`: (1, Web
    hosting, 50), (2, Web hosting, 55), (3, Hosting, 55); `GetVersions(id, Alfa)`: 45, 55, 90.
  - Alfa back to the default (no invoice uses v3): Alfa v3 55, `Customers` [(Alfa, 55)].
  - Alfa 70, then `RemoveCustomer`: `Customers` empty; Alfa v3 55.
- New `ItemCustomerPrice_InvoiceUses_Fail` (own data, waits for the invoice count tests like the
  other invoice-adding tests): an Alfa invoice on v1 at 50, then Alfa 45 at v1 gets 400 "Customer id
  {Alfa} invoices use item {id} version 1" and the invoice still shows 50; after a default change
  (v2) Alfa 45 is set at v2; an Alfa invoice on v2 shows 45; then back to the default gets the same
  400 for version 2, `RemoveCustomer` gets 400 "Customer id {Alfa} invoices use item {id}", and the
  invoice still shows 45.
- `CustomerDelete_WhenListedOnItem_Success`: Beta's prices go with Beta (comment);
  `GetVersions(id, Alfa)` is [(1, Shovel, 50)] without `CustomerId`.

`Tests/InvoiceTest.cs`:
- `AddItemWithAlfasPrice`: only `InvoiceAdd_CustomerPrice_Success` uses it now, and that test needs
  an Alfa invoice before Alfa's price, so the test adds the item and sets the price itself and the
  helper goes.
- `InvoiceAdd_CustomerPrice_Success` (each check through `AssertSingleLine`, which checks the total):
  - Alfa's 45 at v1 (no invoices yet). Alfa's and Beta's new invoices without a version: v1, 45 and
    v1, 50.
  - Default 55 (v2, nothing carried): Alfa's new invoice without a version is v2, 55; Alfa's v1
    invoice still 45. An Alfa invoice naming v1 shows 45; a `PUT` of Beta's invoice to v1 shows 50
    (Beta never sees Alfa's price on the same version).
- `InvoiceAdd_OtherCustomersVersion_Fail` and `InvoiceUpdate_OtherCustomersVersion_Fail`: removed
  (no version belongs to a customer; Beta's lines above cover "never another customer's price").
- `InvoiceAdd_/InvoiceUpdate_CustomersOnlyUnlisted_Fail`, the setup and the other first-model
  changes: unchanged.
- READMEs: checked, nothing becomes wrong.

## Step 10: BillerFrontEnd (its own `CLAUDE.md`; no comments or hint text without asking first)

Done with the first model on `7.0.0-preview.20` (seller's Items grid, item page customers table with
Set and Remove, "Customers only" on add, update and details, invoice update page with the
customer's version list), rendered against the test stack. **Change (2026-12-01):**

- `FrontEnd.csproj`: the new preview.
- `Items/Items_id.razor`: the versions table drops the Customer column (`ItemVersionResponse` has no
  `CustomerId`); it lists the item's own versions. The customers table stays.
- `Invoice/Invoices_update.razor`: `IsOutdated` back to master's `current is not null &&
  (line.Version is null || line.Version < current)`: the customer's current version is the item's
  again, never lower than a line's. `GetVersions(item.Id, invoiceUpdate.CustomerId)` and the fallback for a line whose item
  the customer can no longer use stay: the version list now shows every version at this customer's
  prices, so a line's price and the total match the API. "Refresh" appears after a default name or
  price change.
- `Items/Items_id.razor` (the user's layout, 2026-12-01): the customers table has, per listed
  customer, the default price (the item's), its override (from `Prices` at the item's version; when
  it has none there, its latest earlier one as "earlier: v{n} {price}"), a price box and Set
  (disabled, and its handler returns, when it has an override at the current version), and Remove. The add row's dropdown lists only the seller's
  customers not on the item yet, with an optional price and Add. Biller's 400s show through
  `AppErrorBoundary`, as on every other page; no new text.
- `CLAUDE.md`, the `Invoices_update.razor` exception: "because each invoice item shows the name and
  price of the version it names (BIL-85)" → "because each invoice item shows the name of the version
  it names and the invoice customer's price at that version (BIL-85, BIL-124)".
- READMEs: nothing becomes wrong.
- Render against the test stack (`render-page.sh`): the item page's versions table without the
  Customer column; the invoice update page's version options at the customer's prices.

## Verification

1. `bash .claude/skills/_test-coverage/scripts/build.sh` and `run-coverage.sh`: build and unit tests
   pass; coverage per step 8.
2. `_test-stack` from the branch: `test-stack.sh up --seed`; setting the seeded customer's price on
   the seeded item gets 400 (the seeded invoice uses v1); change the default price (v2) and set the
   customer's price at v2; then `test-stack.sh rollback-check --table
   items`: after the rollback `items` has `customer_id`, `item_customers` and `item_customer_prices`
   are gone, and the seeded invoice is unchanged; after the update again `items` has
   `seller_id`, `version` and `customers_only`, and both tables are back (empty). Then
   `run-integration.sh --repeat 3`. (Done for the first model on 2026-11-29; to do again.)
3. On a copy of production: save `GET /items`, `GET /invoices` (all pages) and every invoice PDF as
   text; migrate; save again and diff. Expected: items show `SellerId`, `CustomersOnly` false and
   empty `Customers` instead of `CustomerId`; versions as before; invoices and PDFs unchanged.
4. Browser, against the throwaway stack with the front end: set and remove a customer price on the
   item page, and see the 400 for a second price; the invoice add page shows the customer's price;
   the invoice update page lists every version at this customer's prices, and "Refresh" appears
   after a default change; a customers-only item is missing for an unlisted customer; the seller
   page lists the seller's items.
5. `_pre-pr` in each repo.

## Out of scope

- Merging same-name items after the move (issue).
- Getting back an item's old customer on rollback (issue; decision 15 says what the rollback does).
- After a rollback, the customer prices are lost: an invoice that showed one shows its version's
  price (decision 15, the user's).
- A saved invoice whose item the customer can no longer use: removing a customer with invoices is
  refused (decision 20) and turning `customers_only` on lists the invoices' customers (decision 7),
  so this needs a customer listed on no item from before this change with a customers-only item;
  such an invoice reads and prints as before, but a `PUT` that keeps that line gets 400 until the
  customer is listed again or the line is removed.
- A customer's own name or quantity for an item: only the price.
- A customer's price history on the item page: it shows the current prices and the item's own
  versions; `GET /items/{id}/versions?customerId=` has the rest.
- Changing a customer's price at the same version (the user's: set once; change the default first).
- Moving an item to another seller.
- Concurrent edits of one item (decision 18).
- Lists without filters (`GET /items`, as `GET /sellers` and `GET /customers` now) return every
  user's rows: there is no authentication, and this issue doesn't add it.

## Order of work

1. The user approves this update; the caller updates the Jira decisions ("Dependencies").
2. BillerContracts step 1 change; push to PR #24; publish a new `7.0.0-preview.<run>`.
3. Biller steps 2–4, 6–8 on the new preview (042 in place; `CLAUDE.md`, `REVIEW.md`); build, unit
   tests, coverage.
4. BillioIntegrationTest step 9 and BillerFrontEnd step 10 on the new preview.
5. Verification 2 and 4 (migration, rollback, integration tests ×3, pages).
6. `_pre-pr` for each repo; push to the open PRs (their descriptions say the version model changed).
7. Merge BillerContracts and publish 7.0.0; set 7.0.0 in Biller, BillerFrontEnd and
   BillioIntegrationTest. Verification 3; merge Biller with BillioIntegrationTest, then
   BillerFrontEnd.
8. Deploy Biller and BillerFrontEnd together (`make update` takes the backup first): the old front
   end can't add items to 7.0.0's API.
