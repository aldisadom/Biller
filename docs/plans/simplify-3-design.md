# Plan: simplify Biller, part 3: behaviour and design changes (no Jira issue)

Findings of `/simplify` on the whole Biller repo (2026-12-16). Part 3 of 3, branch
`simplify-3-design`. Part 1 (cleanup, done): `simplify-1-cleanup`. Part 2 (the bug and fewer
database round trips, done): `simplify-2-bug-and-queries`. Each item changes behaviour or a design
choice; the decisions (user, 2026-12-23) are under each item.

- [ ] S6 `InvoiceService.Update:107-110`: drop the 4 field copies (status, series id and name,
      number) the repository never reads. Moved from part 1: `InvoiceServiceTest.cs:573` pins
      that the stored values reach the repository, so dropping them loosens that assert and the
      guard that keeps an invoice's series and number if `InvoiceRepository.Update` ever writes them.
      Skipped: it is a guard.
- [x] S17 Series delete/add: rely on the FK and unique constraint instead of `IsInUse` and
      `CheckNameIsFree`. Done: `IsInUse` and `GetByName` are gone; a taken name answers "Key is
      already used: series", a series in use "Can not delete (please clear all dependants) …:
      customers_series_id" (or `invoices_series_id`), as seller and customer delete already do.
      `docs/api-restrictions.md` stays true. `SeriesService.Update` keeps the stored seller id on
      the entity (`SeriesServiceTest` pins it, like S6). BillioIntegrationTest's series messages
      change on its branch with the same name.
- [x] S18 `NullReferenceException` answered 500, not 404. Done: its `ErrorChecking` arm is gone.
- [x] S19 `ModelStateErrors` throws `ValidationException`, so `ErrorChecking` answers and logs it.
      Done: `ModelStateErrors.ThrowValidationException`; binding errors are now logged as warnings.
- [ ] S20 Merge the two PDF documents into one class. Skipped (user): `InvoiceDocumentSF` and
      `InvoiceDocumentADA` stay two classes.
- [x] S21 Drop the pass-through `NumberToWordsEN`/`LT` and their interface. Done: `PriceToWords`
      takes `IMillionsToWords`; the part interfaces are in `NumberToWordsInterfaces.cs`.
- [x] S22 A validator for UpdateStatus; keep only the domain rule in the service. Done:
      `InvoiceUpdateStatusValidator`, with the same "Invalid invoice status: {n}" message.
- [x] S23 Replace Newtonsoft.Json (log text only) with System.Text.Json. Done: `ErrorChecking`
      serializes with `UnsafeRelaxedJsonEscaping`, so Lithuanian letters and quotes stay readable;
      the package is gone from `Application.csproj`. `docs/package-limits.md` doesn't name it.
- [x] S24 Validator tests with FluentValidation's `TestValidate` (59 places, 22 files). Done (user):
      `ShouldHaveValidationErrorFor(...).Only()`, so each case also fails on any other error. Emoji
      email rows use a well-formed address, the `bool expected` theories are split in two, and the
      "two errors" tests keep their exact list check.
- [x] S25 Services take a non-null paged query. Done: `PagedRequest` defaults page 1 and 25 rows,
      and ASP.NET always binds a query object.
- [ ] S26 Scripts: a shared `lib.sh` for `pick()` and the `PARENT=` one-liner. Skipped: one-liners,
      and each skill's scripts stay runnable alone.
- [x] S27 `CI.yaml`: drop the VSTest `--logger trx` fallback. Done.
- [x] S28-S32 Small. Done: S28 (`ReadAllBytes` throws `FileNotFoundException` with the path
      itself), S29 (`Format4Glyph`), S31 (`ToLookup` keeps the SQL's line order). Not done: S30,
      `(totalCount + pageSize - 1) / pageSize` overflows near `int.MaxValue`, which `PagingTest`
      pins; the current form doesn't. S32 had nothing left (no `QueryMultipleAsync` in `src`).

Left as they are: the `GeneratePDF` `Enum.IsDefined` checks stay out (the validator runs first and
the factory throws), and no PDF text-reading test package for S12.
