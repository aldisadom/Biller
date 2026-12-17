# Plan: simplify Biller, part 3: behaviour and design changes (no Jira issue)

Findings of `/simplify` on the whole Biller repo (2026-12-16). Part 3 of 3, branch
`simplify-3-design`. Part 1 (cleanup, done): `simplify-1-cleanup`. Part 2 (the bug and fewer
database round trips): `simplify-2-bug-and-queries`. Each item changes behaviour or a design
choice: decide first.

- [ ] S6 `InvoiceService.Update:107-110`: drop the 4 field copies (status, series id and name,
      number) the repository never reads. Moved from part 1: `InvoiceServiceTest.cs:573` pins
      that the stored values reach the repository, so dropping them loosens that assert and the
      guard that keeps an invoice's series and number if `InvoiceRepository.Update` ever writes them.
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
