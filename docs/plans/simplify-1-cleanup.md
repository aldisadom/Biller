# Plan: simplify Biller, part 1: cleanup (no Jira issue)

Findings of `/simplify` on the whole Biller repo (2026-12-16): 4 agents (reuse, simplification,
efficiency, altitude), deduplicated. Part 1 of 3, branch `simplify-1-cleanup`. Part 2 (the bug and
fewer database round trips): `simplify-2-bug-and-queries`. Part 3 (behaviour and design changes,
decide first): `simplify-3-design`.

## Small, no behaviour change
- [x] S1 Delete `src/Application/Services/InvoiceTexts.cs`: all commented-out code.
- [x] S2 Remove the unused `_logger` from the 7 controllers and the logger mocks from their tests.
- [x] S3 `StartupInjection.cs:28,33`: remove the unused `AddHttpClient()`; bind `FontSettings` from
      configuration instead of `BuildServiceProvider()` (drops the null check in `AddPdfGenerator`).
- [x] S4 `StartupSwagger.cs:18-21`: remove the dead OAuth block (no caller passes `withOauth`),
      `AddMvc()` and the filter with no `[Authorize]` to act on.
- [x] S5 `InvoiceService.GeneratePDF:161-165`: drop the enum checks `InvoiceGenerateValidator` already makes.
- [ ] S6 `InvoiceService.Update:107-110`: drop the 4 field copies the repository never reads.
      Skipped: `InvoiceServiceTest` pins that the stored user, status, series and number reach the
      repository; dropping them loosens that assert and the guard that keeps series and number.
- [x] S7 `StartupInjection.cs:26`, `PasswordEncryptionService.cs:15`: `InvalidOperationException`
      instead of `ArgumentNullException(value, ...)`.
- [x] S8 PDF documents: `string.IsNullOrEmpty(invoiceItem.Comments)`.
- [x] S9 `MappingTestHelper.cs:35-77`: one loop, called with source and target swapped.
- [x] S10 Move `SetupLog`/`VerifyLog` from `InvoiceOverdueJobTest` to `tests/xUnitTests/Helpers`;
      use them in `ErrorCheckingTest` and `ModelStateErrorsTest`.
- [x] S11 `ErrorChecking.cs:48-114`: a switch expression, Postgres errors by `SqlState`
      (`PostgresErrorCodes`) instead of English message text; same answers.

Checked: Release build 0 warnings; 981 unit tests pass (3 removed with the code they tested), line
95.5%, branch 89.8%; integration 291/291 on the throwaway stack.
