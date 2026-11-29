# Plan: items belong to the seller, with customer prices and customer-only items (BIL-124)

Jira: [BIL-124](https://aldisadom.atlassian.net/browse/BIL-124). Epic: BIL-89 (Billeris).
Diagram: https://claude.ai/artifact/Xqdk1Usz2a5SkJStxpzMCG

Written on 2026-11-28 from the issue description (the user's decisions) and the code on master in
all four repos. Updated the same day with the user's answer to open question 1, option (b)
(decisions 13 and 17), and two corrections: Biller has several users, each with their own sellers,
customers and items, and races stay out of the design (decision 18). The SQL in steps 2 and 3 was
run on Postgres 16 against master's tables with sample rows: the migration, its rollback and
re-apply, item add, update (price change, rename, both), customer price, the item list, the version
lists, the item and version check, the version choice and the deletes.

## Open questions

None. Open question 1 (which versions an invoice item of a customer can use) was answered on
2026-11-28: option (b), `item_versions.customer_id` (decision 13).

## Goal

- An item belongs to a seller, not to a customer. It has a default name and price.
- A customer of that seller can have its own price for the item. Other customers get the default.
- An item can be limited to the customers listed on it. Other customers can't use it (400).
- A customer sees and uses only the default versions and its own: another customer's price never
  shows on its version list or its invoices.
- Saved invoices keep the item versions they were saved with, as now.

## Current state (master @ 44b1bb8)

Siblings, from `sync-repos.sh` (check mode): all `ok`, on master and up to date. BillerContracts
ab1dfc8, BillerFrontEnd 5ce583c, BillioIntegrationTest 295dc2f. All three reference
BillerContracts 6.0.0.

| Where | What |
|---|---|
| Who owns what | Several users. A user has sellers (`sellers.user_id`); a seller has series and customers; a customer has items. No authentication: requests name their ids, and `InvoiceService.Validate` checks the seller is the user's, the customer the seller's and the items the customer's |
| `items` (006, 025, 027, 041) | `id`, `customer_id uuid NOT NULL` (FK `fk_invoice_customers_id` → `customers`, no cascade; index `idx_items_user_id`), `quantity numeric`. No name or price (041 moved them), no current-version column |
| `item_versions` (039) | PK `(item_id, version)`, `name`, `price`, `changed_date`. FK `fk_item_versions_item_id` → `items` ON DELETE CASCADE. Rows are only inserted. No customer column |
| `invoice_items` (036, 039, 041) | `item_id` FK `fk_invoice_items_item_id` (no cascade: an item an invoice uses can't be deleted), `version NOT NULL`, FK `fk_invoice_items_item_id_version` → `item_versions` |
| `customers`, `sellers` | `customers.seller_id NOT NULL` (FK `fk_seller_id`). `customers`, `series` and `invoices` all reference `sellers` without cascade |
| Current version | `MAX(version)`: `ItemRepository.Get(id, version)` (line 24), `ItemRepository.Get(customerId, page, pageSize)` (38), `InvoiceRepository.Add` (106) |
| `ItemRepository` | `Get(id, version)`; `Get(customerId, page, pageSize)` ordered by name; `GetVersions(itemId)`, every version; `GetIdsForCustomer(ids, customerId)` (`customer_id = @CustomerId`); `Add` (item and version 1 in one statement); `Update` (quantity, and a new version when name or price differs from the latest); `Delete` |
| `ItemService` | `Add` has no customer check: an unknown customer fails the FK, 400 "Key does not exist: invoice_customers_id". `CheckForCustomer(ids, customerId)` throws "Items id … is invalid for customer id …"; it checks items, not versions |
| `InvoiceService.Validate` (141) | `SellerService.GetForUser`, `CustomerService.GetForSeller`, `ItemService.CheckForCustomer(item ids, customer id)`, for `POST` and `PUT /invoices`. A version the item doesn't have fails `fk_invoice_items_item_id_version` (400 "Key does not exist: invoice_items_item_id_version") |
| `InvoiceUpdateValidator` | Every line of `PUT /invoices` must have a version ("Please specify item version for {id}"), so `InvoiceRepository.Update` never picks one |
| `ItemController` (`items`) | `GET {id}[?version=]`, `GET {id}/versions` (every version), `GET` (`CustomerId` filter, paging), `POST`, `PUT`, `DELETE {id}` |
| `ErrorChecking` | A Postgres FK error on insert gives 400 "Key does not exist: <constraint without fk_>"; on delete 400 "Can not delete (please clear all dependants) or update (item not found): <…>" |
| Seller and customer delete | Plain `DELETE`; FKs give the 400s. A customer with items or invoices can't be deleted |
| `.claude/skills/_test-stack/scripts/test-stack.sh` (`seed`, line 136) | Posts the item with `customerId` |
| CI coverage minimums | `COVERAGE_MIN_LINE` 93.1, `COVERAGE_MIN_BRANCH` 89.4 |
| `CLAUDE.md`, `REVIEW.md`, README.md, docs/README_lt.md | On this branch they already say several users, each with their own sellers, customers and items, and that races are almost impossible (no transactions or locks) |
| BillerContracts | `ItemAddRequest` (`Name`, `Price`, `CustomerId`, `Quantity`), `ItemUpdateRequest` (`Id`, `Name`, `Price`, `Quantity`), `ItemGetRequest : PagedRequest` (`CustomerId?`), `ItemResponse` (`Id`, `CustomerId`, `Name`, `Price`, `Quantity`, `Version`), `ItemVersionListResponse` (`ItemId`, `Versions`), `ItemVersionResponse` (`Version`, `Name`, `Price`, `ChangedDate`). `IItemClient`: `Add`, `Delete`, `Get()`, `Get(request)`, `Get(id)`, `Get(id, version)`, `GetVersions(id)`, `Update`. `Clients.Tests/ItemClientTest.cs` |
| BillerFrontEnd | `Items/Items_add.razor` (CustomerId text box, from `?customerId=`), `Items_id.razor` (details, versions table, "Add invoice" → `/invoices/add?customerId=`), `Items_update.razor` (name, price, quantity), `Items.razor` (all items). `Customers_id.razor`: "Invoice items" grid (`GET /items?customerId=`) with Add → `/items/add?customerId=`. `Sellers_id.razor`: series and customers, no items. `Invoices_add.razor` and `Invoices_update.razor` load items with `GetAllForCustomer`; `Invoices_update.razor`: `IsOutdated` is `line.Version < current`, the version list comes from `GetVersions(id)`, and `CanSave` needs the line's version in that list. `MappingProfiles/ItemMappingProfile.cs` `ToUpdateRequest` with its test |
| BillioIntegrationTest | `Tests/ItemTest.cs`: items per customer (`ItemModel.CustomerEmail`), "No customer" expects `invoice_customers_id`, `ItemGetAllForCustomer_Valid_Success`. `Tests/InvoiceTest.cs`: setup makes two items per customer, keyed `Item×Customer×Seller×User` (line 1297); cases "Invalid items id" and "Item of another customer"; `AddInvoiceWithOwnData`, `AddOwnItem` and the numbering test add items by customer; `CustomerDelete_WhenHasItemAndInvoice_Fail` expects `invoice_customers_id` and reads `item.CustomerId` (2436) |

## How it works

One item of seller S, with customers Alfa and Beta (the diagram's example):

| Step | New `item_versions` rows | `items.version` | `item_customers` | Alfa's new invoice item | Beta's |
|---|---|---|---|---|---|
| Add "Web hosting" 50 | v1 Web hosting 50 | 1 | | v1, 50 | v1, 50 |
| Alfa's own price 45 | v2 Web hosting 45 (Alfa) | 1 | Alfa → 2 | v2, 45 | v1, 50 |
| Default price 55 | v3 Web hosting 55 | 3 | Alfa → 2 | v2, 45 | v3, 55 |
| Rename "Hosting" | v4 Hosting 55, v5 Hosting 45 (Alfa) | 4 | Alfa → 5 | v5, 45 | v4, 55 |
| Alfa back to default | | 4 | Alfa → NULL | v4, 55 | v4, 55 |

Alfa's version list is v1–v5; Beta's is v1, v3 and v4. An invoice item of Beta's that names v2 or
v5 gets 400. Saved invoice items keep their versions throughout. With `customers_only` on and only
Alfa listed, Beta gets 400 on `POST` and `PUT /invoices` and doesn't see the item in
`GET /items?customerId=`.

## Database, before and after

| Table | Before | After |
|---|---|---|
| `items` | `id`, `customer_id` (FK `fk_invoice_customers_id`), `quantity` | `id`, `seller_id NOT NULL` (FK `fk_items_seller_id`, no cascade, index `idx_items_seller_id`), `quantity`, `version NOT NULL` (FK `fk_items_id_version` → `item_versions`), `customers_only boolean NOT NULL DEFAULT false` |
| `item_versions` | PK `(item_id, version)`, `name`, `price`, `changed_date` | adds `customer_id uuid NULL` (NULL: a default version; no FK, decision 17) and `UNIQUE (item_id, version, customer_id)` for the key below. Still insert-only |
| `item_customers` | none | PK `(item_id, customer_id)`, `version NULL`; FK `fk_item_customers_item_id` → `items` and `fk_item_customers_customer_id` → `customers`, both ON DELETE CASCADE; FK `fk_item_customers_own_version (item_id, version, customer_id)` → `item_versions`; index on `customer_id` |
| `invoice_items`, `invoices` | | unchanged |

## Design decisions

From the issue (the user's), with what the code adds:

1. **An item belongs to its seller** (`items.seller_id`). The migration takes it from
   `customers.seller_id` and drops `items.customer_id`, so every item stays with the user it had.
   Every item gets `customers_only = false`, so after the deploy every customer of a seller can use
   all of that seller's items, and a seller whose customers each had a "Hosting" item has several.
   Merging them is left out (issue).
2. **`items.version` is the default version** and replaces `MAX(version)` in all three places. A
   FK `(id, version)` → `item_versions` keeps it pointing at a real row. It and
   `fk_item_versions_item_id` point at each other; `ItemRepository.Add` writes the item and its
   version 1 in one statement, and Postgres checks both keys at the end of that statement (tried on
   Postgres 16). Deleting an item still works (its versions cascade). Only the code sets
   `items.version`, and only to a default version.
3. **`item_customers (item_id, customer_id, version NULL)`.** A row lists a customer on an item;
   `version` is that customer's own price, NULL for the default price. Its key
   `(item_id, version, customer_id)` → `item_versions` lets `version` name only a version of that
   item with that customer on it, so no row can point a customer at another customer's price. A row
   goes with its item or its customer (ON DELETE CASCADE): deleting a customer without invoices
   doesn't need unlisting it from every item first, and a customer with invoices still can't be
   deleted (`fk_invoices_customer_id`).
4. **`items.customers_only`:** when true, only listed customers can use the item; others get 400 on
   `POST` and `PUT /invoices`. The check stays in `ItemService.CheckForCustomer`, with the same
   message ("Items id … is invalid for customer id …"), and now checks each invoice item's version
   too (decision 13), so it takes the invoice items instead of their ids. An invoice item's item
   must be of the customer's seller: one user's invoice can't use another user's item, or another
   seller's. The check covers every line of the request (decision 7 says what that means for saved
   invoices).
5. **A customer's version changes only the price**; the name comes from the default.
   `PUT /items/{id}/customers/{customerId}` with a `Price` adds a version with the default's name,
   that price and the customer on it, and points the customer at it, unless the customer's own
   version already has that price (no new row for the same value, as `PUT /items` does). Without a
   `Price` the customer is listed with the default price (`version` NULL). A price equal to the
   default still gets its own version: it is the price set for that customer, so a later default
   price change leaves it. The customer must be one of the item's seller's
   (`CustomerService.GetForSeller`), so a user can't list another user's customer on an item, or
   give it a price there.
6. **A rename adds versions for every customer with its own price, in one statement**
   (`ItemRepository.Update`): the default gets the next number, then each such customer, ordered by
   customer id, with the new name, its own price and the customer on the row, and `item_customers`
   points at the new rows. Changing only the default price adds one version and leaves the
   customers' prices as they are.
7. **`item_versions` stays insert-only**, and saved invoice items keep their versions; nothing here
   updates or deletes a version while its item exists. Unlisting a customer, or turning
   `customers_only` on, doesn't change saved invoices or their PDFs.
8. **An invoice item sent without a version** gets the customer's own price version if there is
   one, else `items.version`. That is `InvoiceRepository.Add` only: `PUT /invoices` already needs a
   version on every line (`InvoiceUpdateValidator`), so `Update` has nothing to choose (the diagram
   says "Add and Update"; Update needs no change).
9. **Deleting a seller who has items returns 400**, from the FK `fk_items_seller_id` without
   cascade: "Can not delete (please clear all dependants) or update (item not found):
   items_seller_id". No code, as for the seller's customers and series.
10. **Endpoints.**
    - `PUT /items/{id}/customers/{customerId}`, body `ItemCustomerRequest { decimal? Price }`: 204.
      404 "Item:{id} not found"; 400 "Customer id {c} is invalid for seller id {s}" for an unknown
      customer or one of another seller (and so of any other user); 400 "Please provide price that
      must be > 0".
    - `DELETE /items/{id}/customers/{customerId}`: 204; 404 for an unknown item. A customer that
      isn't listed: nothing to remove, still 204 (no extra query or message).
    - `GET /items/{id}` returns the default version (or `?version=`, any version: it is the
      seller's own view of its item) and `Customers`: each listed customer with the price it gets
      (always set: its own, else the default version's; changed on 2026-11-29 from a null price for
      the default), ordered by company name. List responses leave `Customers` empty:
      a list asked for one customer must not carry the other customers' prices, no list page shows
      them, and it saves a query per page.
    - `GET /items?sellerId=&customerId=`, both optional. `sellerId`: that seller's items. With
      `customerId`: only items of that customer's seller that it can use, each with that customer's
      version, name and price, never another customer's. An unknown customer gives an empty list, as
      an unknown filter does now.
    - `GET /items/{id}/versions?customerId=` (decision 13).
11. **BillerContracts 7.0.0** (major): `CustomerId` becomes `SellerId` on `ItemAddRequest` and
    `ItemResponse`.
12. **Left out** (issue): merging items that have the same name after the move; getting back an
    item's old customer on rollback.
13. **`item_versions.customer_id`** (open question 1, answered (b)): NULL on a default version, the
    customer on its own-price versions. A price agreed with one customer must not show up for
    another customer of the seller:
    - `GET /items/{id}/versions?customerId=` lists the default versions and that customer's own,
      oldest first. Without `customerId` it lists every version with its `CustomerId`: the seller's
      own view, for the item page.
    - The versions an invoice item of a customer can name are the same: the default versions and
      any of that customer's own, older ones too (a saved invoice item keeps its version). Another
      customer's version gets 400 on `POST` and `PUT /invoices` from `CheckForCustomer`, with the
      same message as an item the customer can't use. A version the item doesn't have still fails
      `fk_invoice_items_item_id_version`, so that message stays as it is.
    - The migration marks every existing version as a default (they were all defaults).

Added by this plan:

14. **One changeset (042)**, not three. Postgres runs a changeset's DDL and data in one transaction,
    so a failure leaves master's tables, and `SET NOT NULL` is the check (no precondition needed:
    041 gave every item a version, and every customer has a seller).
15. **The rollback** gives `customer_id` back from a listed customer, else the seller's first
    customer (not the old one, decision 12); either way a customer of the item's seller, so the item
    stays with its user. It fails, changing nothing, while a seller has items and no customers: add
    a customer or delete those items, then roll back again. It first copies each item's default
    version as its newest, so master's `MAX(version)` shows the default price, not a customer's. It
    drops `item_versions.customer_id`, so which versions were a customer's own is lost (Out of scope).
16. **Mapping:** `ItemModel.ToEntity` maps `Customers` too (the repository ignores them on add and
    update), so `CLAUDE.md`'s two mapping exceptions stay as they are.
17. **No FK from `item_versions.customer_id` to `customers`.** Versions are insert-only and invoice
    items may name them, so the other choices break something: ON DELETE SET NULL would turn the
    customer's price into a default every customer of the seller could pick, CASCADE would delete
    versions, and NO ACTION would stop any customer that ever had its own price from being deleted.
    A deleted customer's versions keep its id, which matches no customer, so nobody sees them.
18. **No race handling.** Each user works only on their own sellers, customers and items, so several
    users don't make concurrent edits of one item likely (`CLAUDE.md`). No transactions, locks or
    extra checks: each write is one statement, as before, and numbers its new versions inside that
    statement.

## Dependencies

- None blocking: the issue has no links.
- BIL-75 (units, To Do): its plan is stale (old migration numbers, a unit snapshot). It touches
  `items`, `item_versions` and the item queries; re-plan it with `_write-plan` after this merges.
- BIL-85 (done): its open question 1, an optional `current_item_versions` view, is moot:
  `items.version` replaces the latest-version subqueries.
- BIL-90 (seller summary) and BIL-87 (front-end tests): no overlap.

## Step 0: Setup

- Done: branch `BIL-124-items-seller` in Biller, with the several-users wording in `CLAUDE.md`,
  `REVIEW.md`, README.md and docs/README_lt.md. `_sync-repos`, then the same branch in the three
  siblings.
- Jira: add `Plan: docs/plans/BIL-124-items-seller.md` to the description.

## Step 1: BillerContracts 7.0.0

Done on BillerContracts branch `BIL-124-items-seller`, PR aldisadom/BillerContracts#24. Build 0
warnings, 92 tests pass. Published as `7.0.0-preview.20`; Biller references it.

- `Requests/Item/ItemAddRequest`: `CustomerId` → `Guid SellerId`; add `bool CustomersOnly`.
- `Requests/Item/ItemUpdateRequest`: add `bool CustomersOnly`.
- `Requests/Item/ItemGetRequest`: add `Guid? SellerId`. `CustomerId` stays (decision 10 says what
  it now means).
- New `Requests/Item/ItemCustomerRequest`: `decimal? Price`.
- `Responses/Item/ItemResponse`: `CustomerId` → `Guid SellerId`; add `bool CustomersOnly` and
  `List<ItemCustomerResponse> Customers = []`.
- New `Responses/Item/ItemCustomerResponse`: `Guid CustomerId`, `decimal Price` (the price the
  customer gets, decision 10).
- `Responses/Item/ItemVersionResponse`: add `Guid? CustomerId`.
- `IItemClient` / `ItemClient`:
  - `Task SetCustomer(Guid id, Guid customerId, ItemCustomerRequest request)` → `PUT {id}/customers/{customerId}`.
  - `Task RemoveCustomer(Guid id, Guid customerId)` → `DELETE {id}/customers/{customerId}`.
  - `Task<ItemVersionListResponse> GetVersions(Guid id, Guid customerId)` → `GET {id}/versions?CustomerId=`,
    an overload, as `Get(id, version)` is, so `GetVersions(id)` calls and mocks stay.
- `Clients.Tests/ItemClientTest.cs`: `SetCustomer_GivenIdsAndPrice_PutsToCustomerUrl` (method, URL
  and body), `RemoveCustomer_GivenIds_DeletesCustomerUrl`,
  `GetVersions_GivenIdAndCustomer_SendsCustomerAsQuery`; tests that build `ItemAddRequest` or
  `ItemResponse` use `SellerId`.
- README.md and docs/README_lt.md: checked, nothing becomes wrong (they list the clients, not their
  methods). Check again against the final diff.
- Publish `7.0.0-preview.<run>` from the branch for the other repos; 7.0.0 from master at the end
  ("Order of work").

## Step 2: Migration 042 (`_add-db-migration`)

Done: written as below (042 was the next free number). Not yet run on the test stack.

`migrations/sql/042-Alter-table-items_seller_id_version_item_customers.sql` (the next free number
when it is written):

```sql
--liquibase formatted sql

-- changeset Aldis:42
-- comment: Items belong to their seller (BIL-124). items.seller_id comes from the item's customer, and items.customer_id is dropped. items.version is the default version (was the highest version). item_versions.customer_id marks a customer's own-price version; NULL, as for every existing version, is a default. items.customers_only limits an item to the customers in item_customers, where version is the customer's own price, NULL for the default. One transaction: a failure leaves the tables as they were. The rollback gives each item a listed customer, else its seller's first customer, not the old one; it fails while a seller has items and no customers. It first makes each item's default its newest version, so the highest version shows the default price again, and it loses which versions were a customer's own.
ALTER TABLE item_versions
    ADD COLUMN customer_id uuid,
    ADD CONSTRAINT uq_item_versions_item_id_version_customer_id UNIQUE (item_id, version, customer_id);

CREATE TABLE item_customers (
    item_id uuid NOT NULL,
    customer_id uuid NOT NULL,
    version integer,

    PRIMARY KEY (item_id, customer_id),
    CONSTRAINT fk_item_customers_item_id
      FOREIGN KEY (item_id) REFERENCES items(id) ON DELETE CASCADE,
    CONSTRAINT fk_item_customers_customer_id
      FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE,
    CONSTRAINT fk_item_customers_own_version
      FOREIGN KEY (item_id, version, customer_id) REFERENCES item_versions (item_id, version, customer_id)
);

CREATE INDEX idx_item_customers_customer_id ON item_customers (customer_id);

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

-- rollback INSERT INTO item_versions (item_id, version, name, price) SELECT i.id, (SELECT MAX(version) FROM item_versions WHERE item_id = i.id) + 1, v.name, v.price FROM items i JOIN item_versions v ON v.item_id = i.id AND v.version = i.version WHERE i.version < (SELECT MAX(version) FROM item_versions WHERE item_id = i.id);
-- rollback ALTER TABLE items ADD COLUMN customer_id uuid;
-- rollback UPDATE items i SET customer_id = COALESCE((SELECT customer_id FROM item_customers WHERE item_id = i.id ORDER BY customer_id LIMIT 1), (SELECT id FROM customers WHERE seller_id = i.seller_id ORDER BY id LIMIT 1));
-- rollback ALTER TABLE items ALTER COLUMN customer_id SET NOT NULL, ADD CONSTRAINT fk_invoice_customers_id FOREIGN KEY (customer_id) REFERENCES customers(id);
-- rollback CREATE INDEX idx_items_user_id ON items (customer_id);
-- rollback DROP TABLE item_customers;
-- rollback ALTER TABLE items DROP COLUMN seller_id, DROP COLUMN version, DROP COLUMN customers_only;
-- rollback ALTER TABLE item_versions DROP COLUMN customer_id;
```

The `UNIQUE (item_id, version, customer_id)` adds nothing to the primary key's uniqueness; a
three-column FK needs a unique key on exactly those columns. When `item_customers.version` is NULL
the key isn't checked. Dropping columns drops their keys and indexes with them; `item_customers`
goes before `item_versions.customer_id`, whose unique key it uses. The rollback keeps the customers'
price versions in `item_versions`: invoice items may name them.

## Step 3: Domain and Infrastructure

Done, with the SQL below. The list's `countSql` shares the data query's whole `FROM … WHERE`.

- `Domain/Entities/ItemEntity`: `CustomerId` → `SellerId`; add `bool CustomersOnly` and
  `List<ItemCustomerEntity> Customers = []` (filled by `Get(id, version)` only).
- New `Domain/Entities/ItemCustomerEntity`: `Guid CustomerId`, `decimal Price`.
- `Domain/Entities/ItemVersionEntity`: add `Guid? CustomerId`.
- `IItemRepository`:
  - `Get(Guid? sellerId, Guid? customerId, int page, int pageSize)` replaces `Get(Guid? customerId, …)`.
  - `GetVersions(Guid itemId, Guid? customerId)`.
  - `GetIdsNotForCustomer(Guid[] itemIds, int?[] versions, Guid customerId)` replaces
    `GetIdsForCustomer`: the item id of each invoice item the customer can't use, in request order.
  - New `SetCustomer(Guid id, Guid customerId, decimal? price)` and `RemoveCustomer(Guid id, Guid customerId)`.

`ItemRepository`, each write one statement:

```sql
-- Get(id, version): the default version, or the one asked for
SELECT i.id, i.seller_id, i.quantity, i.customers_only, v.version, v.name, v.price
FROM items i
JOIN item_versions v ON v.item_id = i.id AND v.version = COALESCE(@Version, i.version)
WHERE i.id = @Id;

-- then, only when the item was found (as InvoiceRepository.Get loads its invoice items)
SELECT ic.customer_id, own.price
FROM item_customers ic
JOIN customers c ON c.id = ic.customer_id
LEFT JOIN item_versions own ON own.item_id = ic.item_id AND own.version = ic.version
WHERE ic.item_id = @Id
ORDER BY c.company_name, c.id;
```

```sql
-- Get(sellerId, customerId, page, pageSize); countSql uses the same FROM and WHERE
SELECT i.id, i.seller_id, i.quantity, i.customers_only, v.version, v.name, v.price, COUNT(*) OVER() AS total_count
FROM items i
LEFT JOIN item_customers ic ON ic.item_id = i.id AND ic.customer_id = @CustomerId
JOIN item_versions v ON v.item_id = i.id AND v.version = COALESCE(ic.version, i.version)
WHERE (@SellerId IS NULL OR i.seller_id = @SellerId)
  AND (@CustomerId IS NULL OR (i.seller_id = (SELECT seller_id FROM customers WHERE id = @CustomerId)
                               AND (NOT i.customers_only OR ic.customer_id IS NOT NULL)))
ORDER BY v.name, i.id
LIMIT @PageSize OFFSET @Offset
```

```sql
-- GetVersions(itemId, customerId): with a customer, the default versions and its own (decision 16)
SELECT * FROM item_versions
WHERE item_id = @ItemId
  AND (@CustomerId IS NULL OR customer_id IS NULL OR customer_id = @CustomerId)
ORDER BY version
```

```sql
-- GetIdsNotForCustomer(itemIds, versions, customerId): an invoice item fails when its item is
-- unknown, of another seller, or customers-only without this customer listed, or when it names
-- another customer's version. A version the item doesn't have passes here and fails
-- fk_invoice_items_item_id_version on save, as now.
SELECT ii.item_id
FROM unnest(@ItemIds::uuid[], @Versions::int[]) WITH ORDINALITY AS ii(item_id, version, ord)
LEFT JOIN items i ON i.id = ii.item_id
WHERE i.id IS NULL
   OR i.seller_id IS DISTINCT FROM (SELECT seller_id FROM customers WHERE id = @CustomerId)
   OR (i.customers_only
       AND NOT EXISTS (SELECT 1 FROM item_customers ic WHERE ic.item_id = i.id AND ic.customer_id = @CustomerId))
   OR EXISTS (SELECT 1 FROM item_versions v
              WHERE v.item_id = ii.item_id AND v.version = ii.version AND v.customer_id <> @CustomerId)
ORDER BY ii.ord
```

```sql
-- Add: the item and its version 1
WITH new_item AS (
    INSERT INTO items (seller_id, quantity, customers_only, version)
    VALUES (@SellerId, @Quantity, @CustomersOnly, 1)
    RETURNING id)
INSERT INTO item_versions (item_id, version, name, price)
SELECT id, 1, @Name, @Price FROM new_item
RETURNING item_id
```

```sql
-- Update: quantity and customers_only; a new default version when name or price differs; on a
-- rename, also a new version for each customer with its own price (decision 6)
WITH item AS (
    SELECT i.id, v.name, v.price,
           (SELECT MAX(version) FROM item_versions WHERE item_id = i.id) AS last_version
    FROM items i
    JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
    WHERE i.id = @Id),
new_default AS (
    SELECT id, last_version + 1 AS version FROM item
    WHERE (name, price) IS DISTINCT FROM (@Name::varchar, @Price::numeric)),
new_customer AS (
    SELECT ic.customer_id, own.price,
           item.last_version + 1 + ROW_NUMBER() OVER (ORDER BY ic.customer_id) AS version
    FROM item
    JOIN item_customers ic ON ic.item_id = item.id AND ic.version IS NOT NULL
    JOIN item_versions own ON own.item_id = ic.item_id AND own.version = ic.version
    WHERE item.name IS DISTINCT FROM @Name::varchar),
added AS (
    INSERT INTO item_versions (item_id, version, name, price, customer_id)
    SELECT id, version, @Name, @Price, NULL::uuid FROM new_default
    UNION ALL
    SELECT @Id, version, @Name, price, customer_id FROM new_customer),
customers_moved AS (
    UPDATE item_customers ic SET version = nc.version
    FROM new_customer nc
    WHERE ic.item_id = @Id AND ic.customer_id = nc.customer_id)
UPDATE items i
SET quantity = @Quantity, customers_only = @CustomersOnly,
    version = COALESCE((SELECT version FROM new_default), i.version)
WHERE i.id = @Id
```

A rename always changes the default too, so the default takes `last_version + 1` and the customers
the numbers after it.

```sql
-- SetCustomer(id, customerId, price): list the customer; with a price, its own version (decision 5)
WITH item AS (
    SELECT i.id, v.name,
           (SELECT MAX(version) FROM item_versions WHERE item_id = i.id) AS last_version,
           ic.version AS own_version, own.price AS own_price
    FROM items i
    JOIN item_versions v ON v.item_id = i.id AND v.version = i.version
    LEFT JOIN item_customers ic ON ic.item_id = i.id AND ic.customer_id = @CustomerId
    LEFT JOIN item_versions own ON own.item_id = ic.item_id AND own.version = ic.version
    WHERE i.id = @Id),
added AS (
    INSERT INTO item_versions (item_id, version, name, price, customer_id)
    SELECT id, last_version + 1, name, @Price, @CustomerId FROM item
    WHERE @Price::numeric IS NOT NULL AND own_price IS DISTINCT FROM @Price::numeric
    RETURNING version)
INSERT INTO item_customers (item_id, customer_id, version)
SELECT id, @CustomerId,
       CASE WHEN @Price::numeric IS NULL THEN NULL ELSE COALESCE((SELECT version FROM added), own_version) END
FROM item
ON CONFLICT (item_id, customer_id) DO UPDATE SET version = EXCLUDED.version
```

```sql
-- RemoveCustomer(id, customerId)
DELETE FROM item_customers WHERE item_id = @Id AND customer_id = @CustomerId
```

- `Delete`: SQL unchanged; the comment adds that its `item_customers` rows go with it.
- `InvoiceRepository.Add`: the version of an invoice item without one (decision 8); the comment
  above it says so. `item_customers.version` is always the customer's own (its key, decision 3).

```sql
COALESCE(ii.version,
    (SELECT ic.version FROM item_customers ic WHERE ic.item_id = ii.item_id AND ic.customer_id = @CustomerId),
    (SELECT i.version FROM items i WHERE i.id = ii.item_id)),
```

## Step 4: Application

Done.

- `Models/ItemModel`: `CustomerId` → `SellerId`; add `CustomersOnly` and
  `List<ItemCustomerModel> Customers = []`. New `Models/ItemCustomerModel` (`CustomerId`, `Price`).
  `Models/ItemVersionModel`: add `CustomerId`.
- `MappingProfiles/ItemMappingProfile.cs`, every property by hand: `ItemEntity.ToModel`,
  `ItemModel.ToEntity` (without `Version`, with `Customers`, decision 16), `ItemAddRequest.ToModel`
  (`SellerId`, `CustomersOnly`), `ItemUpdateRequest.ToModel` (`CustomersOnly`),
  `ItemModel.ToResponse` (`SellerId`, `CustomersOnly`, `Customers`), `ItemVersionEntity.ToModel`
  and `ItemVersionModel.ToResponse` (`CustomerId`), and new `ItemCustomerEntity.ToModel`,
  `ItemCustomerModel.ToEntity`, `ItemCustomerModel.ToResponse`.
- `IItemService` / `ItemService` (constructor takes `ICustomerService` too; no cycle:
  `CustomerService` needs only `ISeriesService`):
  - `Get(ItemGetRequest? query)` passes `SellerId` and `CustomerId`.
  - `GetVersions(Guid id, Guid? customerId)`: 404 when there are none, as now (an item always has
    default versions).
  - `CheckForCustomer(List<InvoiceItemModel> invoiceItems, Guid customerId)`: passes the items' ids
    and versions to `GetIdsNotForCustomer` and throws "Items id {ids} is invalid for customer id
    {customerId}" when it returns any.
  - `SetCustomer(Guid id, Guid customerId, decimal? price)`: `Get(id, null)` (404), then
    `_customerService.GetForSeller(customerId, item.SellerId)` (400), then the repository.
  - `RemoveCustomer(Guid id, Guid customerId)`: `Get(id, null)` (404), then the repository.
- `InvoiceService.Validate`: `CheckForCustomer(invoiceData.Items, invoiceData.CustomerId)`; its
  comment says the check covers versions too, and that an empty version becomes the customer's own
  price version, else the item's default, in `InvoiceRepository.Add`.

## Step 5: Validators

Done.

- `ItemAddValidator`: the `CustomerId` rule becomes `SellerId` NotEmpty, "Please specify seller Id".
- `ItemGetValidator`: add `SellerId` NotEqual(`Guid.Empty`), "Please specify valid seller Id".
- New `Item/ItemCustomerValidator`: `Price` > 0 when not null, "Please provide price that must be > 0"
  (the add and update message). Register it in `DependencyInjection.AddValidations`.
- `GET {id}/versions?customerId=` gets no validator, as now: an id that is no customer of the item
  matches no version, so it lists the default versions only.

## Step 6: WebAPI

Done.

- `ItemController`: inject `IValidator<ItemCustomerRequest>`.
  - `GetVersions(Guid id, [FromQuery] Guid? customerId = null)`.
  - `[HttpPut("{id}/customers/{customerId}")] SetCustomer(Guid id, Guid customerId, ItemCustomerRequest request)`:
    validate, `_itemService.SetCustomer(id, customerId, request.Price)`, 204. Produces 400 and 404;
    `SwaggerRequestExample` `ItemCustomerRequestExample`.
  - `[HttpDelete("{id}/customers/{customerId}")] RemoveCustomer(Guid id, Guid customerId)`: 204; 404.
  - XML docs: `GET {id}` shows the default version and the listed customers; `GET` with a customer
    shows the items it can use at its prices, and lists leave `Customers` empty; `GET {id}/versions`
    with a customer lists the default versions and that customer's own.
- Swagger examples: `ItemAddRequestExample` (`SellerId`, `CustomersOnly`),
  `ItemUpdateRequestExample` (`CustomersOnly`), `ItemResponseExample` (`SellerId`, `CustomersOnly`,
  two customers, one with a price and one without), `ItemListResponseExample` (`SellerId`,
  `CustomersOnly`), `ItemVersionListResponseExample` (one version with a `CustomerId`), new
  `ItemCustomerRequestExample` (`Price` 45).

## Step 7: Rules, skills and READMEs

Done; READMEs checked against the diff, nothing became wrong.

- `CLAUDE.md`, "Conventions", after "a name or price edit adds a row to `item_versions`": "An item
  belongs to a seller. `items.version` is its default version; a customer's own price is a version
  too, with the customer on it (`item_versions.customer_id`) and the default's name, so a rename
  adds a version for the default and one for each customer with its own price, in one statement. A
  customer sees and uses only the default versions and its own."
- `REVIEW.md` failure list: "A customer gets another customer's price: on a version list, on an
  invoice item saved without a version, or through a version it was sent. Or a customer not listed
  on a customers-only item can use it."
- `.claude/skills/_test-stack/scripts/test-stack.sh` `seed` (line 136): post the item with
  `sellerId` instead of `customerId`.
- README.md and docs/README_lt.md: the several-users wording is done; nothing else becomes wrong
  (no command, setting, port, endpoint group, package or project layout changes). Check again
  against the final diff.

## Step 8: Unit tests (`_write-tests`)

Done: 963 pass. Different from below: `ItemEntity` is a record whose `Customers` list compares by
reference, so `ItemServiceTest` matches the add and update entities with a `SameAs` helper that
compares everything else (as `InvoiceServiceTest.Saved` does), and the mapping tests check
`Customers` with `BeEquivalentTo` (the helper needs the same property type on both sides). Coverage
measured with the temporary ProjectReference, Contracts left out: line 94.3%, branch 90.5%; measure
again on the preview package before the PR.

- `Application/Services/ItemServiceTest`: a strict `Mock<ICustomerService>` in the constructor.
  - `Get` returns the customers the repository gives; `Get(query)` passes `SellerId` and
    `CustomerId` (theory: neither, seller only, customer only, both).
  - `GetVersions` passes the customer id (theory: null, a customer).
  - `CheckForCustomer`: the repository gets the invoice items' ids and versions in order; it
    returning none passes; it returning ids throws the message naming each.
  - `SetCustomer`: unknown item throws `NotFoundException` and calls neither the customer service nor
    the repository; a customer of another seller throws the customer service's
    `ValidationException` and the repository isn't called; a valid one calls
    `SetCustomer(id, customerId, price)` once (theory: price null, price 45).
  - `RemoveCustomer`: unknown item throws `NotFoundException`, repository not called; valid one
    calls it once.
  - The add and update tests set `SellerId` and `CustomersOnly`.
- `Application/Services/InvoiceServiceTest`: the `CheckForCustomer` setups and verifies take the
  invoice items (the `ItemIds` matcher becomes one on item id and version); no new cases.
- `WebAPI/Controllers/ItemControllerTest`: `GetVersions` passes the customer id; `SetCustomer`
  returns 204 and calls the service with the route ids and the price; a failing validator throws
  and the service isn't called; `RemoveCustomer` returns 204.
- `Application/MappingProfiles/ItemMappingProfileTest`: every new property and the three new
  methods, through `MappingTestHelper`.
- Validators: `ItemAddValidatorTest` (empty `SellerId`), `ItemGetValidatorTest` (`SellerId` =
  `Guid.Empty`), new `ItemCustomerValidatorTest` (null and 0.01 pass; 0 and -1 fail with the message).
- `Validators/DependencyInjectionTests`: `IValidator<ItemCustomerRequest>` → `ItemCustomerValidator`.
- `WebAPI/Swagger/ItemSwaggerExampleTest`: the new example, and the changed fields of the others.
- Coverage: `run-coverage.sh` (Release) after the last code change; compare with 93.1 / 89.4 + 1
  (`CLAUDE.md`, "Coverage never goes down").

## Step 9: Integration tests (BillioIntegrationTest, same branch name)

Done on 7.0.0-preview.20: `run-integration.sh --repeat 3`, 290 passed, 0 failed in each run.
Different from below: the tests that add their own user, seller and customers wait for
`Invoice_BeforeTests_DBEmpty` (it waits for every count test), and `ItemGetAllForCustomer_Valid_Success`
stays next to the new `ItemGetAllForSeller_Valid_Success`, checking the customers-only rule on the
shared items after `ItemUpdate_Valid_Success` turns it over. `CustomerDelete_WhenHaveSeller_Fail`
(not in the list below) is removed: it expected `invoice_customers_id` for a customer with items,
and with items on the seller it deleted a shared customer. `CustomerDelete_WhenListedOnItem_Success`
checks Alfa's version list (`GetVersions(id, Beta)` of the deleted Beta would still list Beta's own
version). The series' next number isn't checked in the failing invoice tests; they check that no
invoice was added and that an updated invoice is unchanged.

Package `BillerContracts.Clients` 7.0.0 (the preview while working). Tests that add items or users
run after the tests that count them (`[DependsOn]`, `docs/review-evals.md` 15).

`Tests/ItemTest.cs`:
- `Models/ItemModel`: `CustomerEmail` → `SellerEmail` (`SellerTestDataSources.Emails()`), add
  `CustomersOnly`. `AddData`: the two items under the two sellers, the second one customers-only.
- `AddDataInvalid` "No customer" → "No seller": "Key does not exist: items_seller_id".
- `ItemAdd_Valid_Success`, `AssertItemPageOfOne`, `ItemUpdate_Valid_Success` (also flips
  `CustomersOnly`) and `ItemVersions_Valid_Success` (every version has a null `CustomerId`): assert
  `SellerId`, `CustomersOnly` and empty `Customers` (lists) instead of `CustomerId`.
- `ItemGet_EmptyCustomerId_Fail` stays; add `ItemGet_EmptySellerId_Fail` ("Please specify valid
  seller Id"). `ItemGetAllForCustomer_Valid_Success` → `ItemGetAllForSeller_Valid_Success`.
- A helper that adds a user, seller, series and two customers (Alfa, Beta) that no other test reads.
- New `ItemCustomerPrice_Success`, with the "How it works" steps: after each, `GET /items/{id}`
  (`Customers`), `GET /items?customerId=` for Alfa and Beta (version, name, price) and the version
  lists: `GetVersions(id)` (every version, with Alfa on v2 and v5), `GetVersions(id, Alfa)` (v1–v5)
  and `GetVersions(id, Beta)` (v1, v3, v4). Setting Alfa's 45 twice adds one version.
- New `ItemCustomersOnly_Success`: Beta doesn't see the item in `GET /items?customerId=` until it
  is listed, then sees it at the default price.
- New errors: `ItemSetCustomer_UnknownItem_Fail` (404 "Item:{id} not found"),
  `ItemSetCustomer_CustomerOfAnotherSeller_Fail` (another user's customer; 400 "Customer id {c} is
  invalid for seller id {s}"), `ItemSetCustomer_PriceZero_Fail` (400 "Please provide price that must
  be > 0"), `ItemRemoveCustomer_UnknownItem_Fail` (404).
- New `SellerDelete_WhenHasItems_Fail`: a seller with one item and no customers gets 400 "Can not
  delete (please clear all dependants) or update (item not found): items_seller_id"; after the item
  is deleted the seller can be.
- New `CustomerDelete_WhenListedOnItem_Success`: a customer without invoices, listed with its own
  price, can be deleted; the item's `Customers` is empty after, and `GetVersions(id, Beta)` doesn't
  show the deleted customer's version.

`Tests/InvoiceTest.cs`:
- Setup (line 1297): add each item under the seller with `CustomersOnly = true`, then
  `SetCustomer(item, customer, new())`. The keys stay `Item×Customer×Seller×User`, so the cases
  "Invalid items id" and "Item of another customer" still get 400 with the same message.
- `AddInvoiceWithOwnData`, `AddOwnItem` and the numbering test: items by `SellerId`.
- `CustomerDelete_WhenHasItemAndInvoice_Fail` → `CustomerDelete_WhenHasInvoice_Fail`: expects
  "…: invoices_customer_id"; drop the `item.CustomerId` check (line 2436).
- New `InvoiceAdd_CustomerPrice_Success`: with Alfa's own price, Alfa's invoice item sent without
  a version gets Alfa's version and 45, Beta's the default version and price.
- New `InvoiceAdd_OtherCustomersVersion_Fail` and `InvoiceUpdate_OtherCustomersVersion_Fail`: Beta's
  invoice item naming Alfa's version gets 400 "Items id {id} is invalid for customer id {Beta}";
  the series' next number doesn't move, and the updated invoice is unchanged. Alfa's invoice can
  still name Alfa's older own version.
- New `InvoiceAdd_CustomersOnlyUnlisted_Fail` and `InvoiceUpdate_CustomersOnlyUnlisted_Fail`: the
  same 400 for an unlisted customer.
- The cases "Add/Update line with a version the item doesn't have" keep "Key does not exist:
  invoice_items_item_id_version".
- READMEs: checked, nothing becomes wrong.

## Step 10: BillerFrontEnd (its own `CLAUDE.md`; no comments or hint text without asking first)

Done on 7.0.0-preview.20, as below. Build 0 warnings in changed files, 8 tests pass. Rendered against
the test stack (seeded item with Winterfell's own price 8, a second customer Riverrun, a
customers-only item listed for Winterfell): the item page lists Winterfell at 8 with Remove, the set
row (customer select, price, Set) and v2 named Winterfell in the versions; the seller page's Items
grid lists both items; Winterfell's page shows 8 and the customers-only item, Riverrun's only the
default 10; the invoice update page offers v1 and v2 and "Refresh". The Set and Remove clicks
weren't clicked in a browser (render-page.sh can't click); the endpoints behind them are covered by
the integration tests. The item price in the customers table is the price the customer gets (the
response always sets it).

- `FrontEnd.csproj`: `BillerContracts.Clients` 7.0.0 (the preview while working).
- `Items/Items_add.razor`: the `CustomerId` box becomes `SellerId`, filled from `?sellerId=`; a
  "Customers only" checkbox.
- `Items/Items_update.razor`: a "Customers only" checkbox. `ItemMappingProfile.ToUpdateRequest`
  maps `CustomersOnly`; its test sets `SellerId`, `CustomersOnly` and `Customers`.
- `Items/Items_id.razor`: show "Customers only"; a customers table from `item.Customers` with names
  from `GetAllForSeller(item.SellerId)`, each customer's own price (or the default price), and a
  Remove button (`RemoveCustomer`, then reload); a row to set one: a customer `<select>` of the
  seller's customers, a price box (empty for the default) and a Set button (`SetCustomer`, then
  reload). The versions table gets a Customer column (the customer's name on its own versions).
  "Add invoice" goes to `/invoices/add?sellerId={item.SellerId}`.
- `Seller/Sellers_id.razor`: an "Items" grid (`GET /items?sellerId=`) with Add
  (`/items/add?sellerId=`), Edit and Delete, its own `GridPaging` in the page's `PagedGridsUrl`
  (`itemPage`, `itemPageSize`).
- `Customer/Customers_id.razor`: the items grid stays (now the items this customer can use, at its
  prices); its Add goes to `/items/add?sellerId={customer.SellerId}`.
- `Invoice/Invoices_add.razor`: no change. `GetAllForCustomer` now returns the items the customer
  can use at its prices, and lines go without a version, so they get the customer's (decision 8).
- `Invoice/Invoices_update.razor`: load each item's versions with
  `GetVersions(item.Id, invoice.CustomerId)`, so the version list and `CanSave` know only the
  default versions and this customer's own. `IsOutdated` becomes `line.Version != current`: a
  customer's current version can now be lower than a line's (Alfa back to the default: v4 after v5).
- `CLAUDE.md` and READMEs: checked, nothing becomes wrong ("a newly picked item gets its current
  version" is still right; the current one is now the customer's).

## Verification

1. `bash .claude/skills/_test-coverage/scripts/build.sh` and `run-coverage.sh`: build and unit tests
   pass; coverage per step 8.
2. `_test-stack` from the branch: `test-stack.sh up --seed`, give the seeded customer an own price
   on the seeded item, then `test-stack.sh rollback-check --table items`: after the rollback `items`
   has `customer_id`, `item_versions` has no `customer_id`, and the item's newest version is its
   default; after the update again `items` has `seller_id`, `version` and `customers_only`, and
   `item_customers` is back (empty). Then `run-integration.sh --repeat 3`.
   Done 2026-11-29 (integration run: step 9): seeded, customer price 8 set twice
   (one version), price 0 gave 400, rename added v3 (default) and v4 (customer); the rollback copied
   v3 as v5, `items` got `customer_id` back; the update brought `seller_id`, `version` (5) and
   `customers_only` back, with `item_customers` empty.
3. On a copy of production: save `GET /items`, `GET /invoices` (all pages) and every invoice PDF as
   text; migrate; save again and diff. Expected: items show `SellerId`, `CustomersOnly` false and
   empty `Customers` instead of `CustomerId`, versions a null `CustomerId`; invoices and PDFs
   unchanged.
4. Browser, against the throwaway stack with the front end: set and remove a customer price on the
   item page; the invoice add page shows the customer's price; the invoice update page lists only
   the default versions and this customer's, and offers "Refresh" after the customer's price
   changes; a customers-only item is missing for an unlisted customer; the seller page lists the
   seller's items.
5. `_pre-pr` in each repo.

## Out of scope

- Merging same-name items after the move (issue).
- Getting back an item's old customer on rollback (issue; decision 15 says what the rollback does).
- After a rollback, which versions were a customer's own is lost: a later re-apply marks them all as
  defaults, so every customer of that seller can pick them.
- A saved invoice whose item the customer can no longer use (unlisted, or `customers_only` turned
  on later): it reads and prints as before, but a `PUT` that keeps that line gets 400 until the
  customer is listed again or the line is removed.
- A customer's own name or quantity for an item: only the price.
- Moving an item to another seller.
- Concurrent edits of one item (decision 18).
- Lists without filters (`GET /items`, as `GET /sellers` and `GET /customers` now) return every
  user's rows: there is no authentication, and this issue doesn't add it.

## Order of work

1. Jira gets the `Plan:` line; step 0.
2. BillerContracts step 1; PR; publish `7.0.0-preview.<run>` from the branch.
3. Biller steps 2–8 and BillioIntegrationTest step 9 on the preview (Biller's CI runs the
   same-named integration branch); BillerFrontEnd step 10.
4. Merge BillerContracts and publish 7.0.0; set 7.0.0 in Biller, BillerFrontEnd and
   BillioIntegrationTest.
5. Verification 1–4; `_pre-pr` for each repo; merge Biller with BillioIntegrationTest, then
   BillerFrontEnd.
6. Deploy Biller and BillerFrontEnd together (`make update` takes the backup first): the old front
   end can't add items to 7.0.0's API.
