# Plan: simplify Biller, part 2: the bug and fewer database round trips (no Jira issue)

Findings of `/simplify` on the whole Biller repo (2026-12-16). Part 2 of 3, branch
`simplify-2-bug-and-queries`. Part 1 (cleanup, done): `simplify-1-cleanup`. Part 3 (behaviour and
design changes): `simplify-3-design`.

## Bug
- [x] S12 PDF line numbers use `Model.Items.IndexOf(invoiceItem)` on a record: two identical
      invoice items both get number 1 (`InvoiceDocumentADA.cs:108`, `InvoiceDocumentSF.cs:114`).
      Number by loop index; a test that fails without the fix.
      Done: `Model.Items.Index()`. No unit test: the tests can't read text from a PDF without a
      new package. Checked by hand: an invoice and an act with two identical lines number them 1, 2.

## Fewer database round trips
- [x] S13 `InvoiceService.GetEach`: users, sellers and customers in one `WHERE id = ANY(@Ids)`
      query per table instead of one call per id (up to 75 per page).
      Done: `Get(List<Guid> ids)` in the user, seller and customer repositories and services; an
      empty page makes no query.
- [x] S14 New changeset: indexes on `invoices.customer_id`, `seller_id`, `user_id` (026 dropped the old one).
      Done: `043-Create-indexes-invoices_user_id_seller_id_customer_id.sql`.
- [x] S15 Invoice Update/UpdateStatus/Delete load the invoice items and drop them; `ItemService`
      runs 3 queries to check an item exists. Read only what is needed.
      Done: invoice UpdateStatus/Delete and item Update/Delete return whether a row was found, and
      the service throws 404 when none was. `SetCustomer` takes the seller from `GetCustomerPrice`.
      Invoice Update keeps its read: it needs the stored invoice.
- [x] S16 `InvoiceService.Add:80`: drop `_userService.Get`, `GetForUser` already checks
      (unknown user: 404 becomes 400).
