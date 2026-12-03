# Package limits

Every Biller repo has these limits. Keep them when updating packages. CI's `Package limits` step
(`.github/workflows/CI.yaml`) checks only the `*.csproj` files, and fails on AutoMapper, FluentAssertions,
AutoFixture, a Moq not pinned exactly as `[4.18.4,4.20.0)` and plain `xunit.v3`. Other mapping libraries are banned too (`CLAUDE.md`), by review.

- Target `net10.0`. A package whose newest version needs a newer .NET stays on the last version that
  supports `net10.0`, until all four repos move .NET together.
- QuestPDF: Community licence only (`LicenseType.Community`). Before an update, check that the
  business still qualifies (under USD 1M revenue, not public sector or publicly traded) and read the
  new version's licence.
- Assertions: AwesomeAssertions (Apache 2.0). Don't add FluentAssertions back: v8+ needs a paid
  licence for commercial use.
- Moq: below 4.20.0, pinned as `[4.18.4,4.20.0)` (4.20.0 added SponsorLink build-time telemetry).
- xUnit: `xunit.v3.mtp-off`, not `xunit.v3`. The .NET 10 SDK's `dotnet test` doesn't run xUnit's
  default Microsoft.Testing.Platform runner through VSTest, and the test scripts rely on VSTest.
- Before taking a new major version, read its release notes and check its licence.
- This repo only: PDFs are strict. `AddPdfGenerator` sets QuestPDF to use only the registered fonts
  and to throw on a missing font family or a character the font can't draw; keep it that way, and
  look for new such settings in the release notes. For a major update, compare `swagger.json` and the
  LT/EN invoice and act PDFs before and after (BIL-94 plan, step 6).
