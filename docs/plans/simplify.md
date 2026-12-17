# Plan: simplify Biller (no Jira issue)

Findings of `/simplify` on the whole Biller repo (2026-12-16): 4 agents (reuse, simplification,
efficiency, altitude), deduplicated. Nothing applied yet. Work on a new branch from master.

## A. Small, no behaviour change
- [ ] S1 Delete `src/Application/Services/InvoiceTexts.cs`: all commented-out code.
- [ ] S2 Remove the unused `_logger` from the 7 controllers and the logger mocks from their tests.
- [ ] S3 `StartupInjection.cs:28,33`: remove the unused `AddHttpClient()`; bind `FontSettings` from
      configuration instead of `BuildServiceProvider()` (drops the null check in `AddPdfGenerator`).
- [ ] S4 `StartupSwagger.cs:18-21`: remove the dead OAuth block (no caller passes `withOauth`),
      `AddMvc()` and the filter with no `[Authorize]` to act on.
- [ ] S5 `InvoiceService.GeneratePDF:161-165`: drop the enum checks `InvoiceGenerateValidator` already makes.
- [ ] S6 `InvoiceService.Update:107-110`: drop the 4 field copies the repository never reads.
- [ ] S7 `StartupInjection.cs:26`, `PasswordEncryptionService.cs:15`: `?? throw new
      InvalidOperationException(...)` instead of `ArgumentNullException(value, ...)`.
- [ ] S8 PDF documents: `string.IsNullOrEmpty(invoiceItem.Comments)`.
- [ ] S9 `MappingTestHelper.cs:35-77`: one loop, called with source and target swapped.
- [ ] S10 Move `SetupLog`/`VerifyLog` from `InvoiceOverdueJobTest` to `tests/xUnitTests/Helpers`;
      use them in `ErrorCheckingTest` and `ModelStateErrorsTest`.
- [ ] S11 `ErrorChecking.cs:48-114`: a switch expression, Postgres errors by `SqlState`
      (`PostgresErrorCodes`) instead of English message text; same answers.

## B. Bug
- [ ] S12 PDF line numbers use `Model.Items.IndexOf(invoiceItem)` on a record: two identical
      invoice items both get number 1 (`InvoiceDocumentADA.cs:108`, `InvoiceDocumentSF.cs:114`).
      Number by loop index; a test that fails without the fix.

## C. Fewer database round trips
- [ ] S13 `InvoiceService.GetEach`: users, sellers and customers in one `WHERE id = ANY(@Ids)`
      query per table instead of one call per id (up to 75 per page).
- [ ] S14 New changeset: indexes on `invoices.customer_id`, `seller_id`, `user_id` (026 dropped the old one).
- [ ] S15 Invoice Update/UpdateStatus/Delete load the invoice items and drop them; `ItemService`
      runs 3 queries to check an item exists. Read only what is needed.
- [ ] S16 `InvoiceService.Add:80`: drop `_userService.Get`, `GetForUser` already checks
      (unknown user: 404 becomes 400).

## D. Changes behaviour or design: decide first
- [ ] S17 Series delete/add: rely on the FK and unique constraint instead of `IsInUse` and
      `CheckNameIsFree` (less specific messages; update `docs/api-restrictions.md`).
- [ ] S18 `NullReferenceException` answered 500, not 404.
- [ ] S19 `ModelStateErrors` throws `ValidationException`, so `ErrorChecking` answers and logs it.
- [ ] S20 Merge the two PDF documents (~180 of ~210 lines shared) into one class.
- [ ] S21 Drop the pass-through `NumberToWordsEN`/`LT` and their interface.
- [ ] S22 A validator for UpdateStatus; keep only the domain rule in the service.
- [ ] S23 Replace Newtonsoft.Json (log text only) with System.Text.Json (`docs/package-limits.md` first).
- [ ] S24 Validator tests with FluentValidation's `TestValidate` (59 places, 22 files).
- [ ] S25 Services take a non-null paged query (no `query?.Page ?? 1` in each).
- [ ] S26 Scripts: a shared `lib.sh` for `pick()` and the `PARENT=` one-liner.
- [ ] S27 `CI.yaml:134-140`: drop the VSTest `--logger trx` fallback.
- [ ] S28-S32 Small: `File.Exists` before `ReadAllBytes`; `ReadFormat4` nests 4 levels; last page
      by arithmetic in `PageInBounds`; `OrderBy` repeating the SQL `ORDER BY`; `QueryMultipleAsync`
      for single reads.
