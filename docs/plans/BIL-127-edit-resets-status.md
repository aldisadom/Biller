# Plan: editing an invoice sets it back to Created, except Payed; new invoices are due in 14 days (BIL-127)

Jira: [BIL-127](https://aldisadom.atlassian.net/browse/BIL-127). Epic: BIL-89 (Billeris).

Written on 2026-12-24 against master in all four repos (each on up-to-date master, checked with
`_sync-repos`; Biller at f13e3de). A first draft computed `OverDue` on read and removed the BIL-95
job. The owner kept the job and the stored status instead (2026-12-24), because a later overdue
notification will build on them, so the issue's description is rewritten (below).

**New BIL-127 text** (the caller edits Jira once the owner agrees):

- Summary: "Editing an invoice sets it back to Created (Payed stays); new invoices are due in 14 days"
- Description: "Editing an invoice (PUT /invoices) sets its status back to Created, because the
  edited invoice has to be sent again; a Payed invoice stays Payed. Moving the due date of an
  overdue invoice into the future therefore clears OverDue, which today stays until the status is
  changed by hand. A new invoice in the front end is due 14 days after its created date instead
  of 7.

  Scope: Biller, BillioIntegrationTest (same branch) and one line in BillerFrontEnd. The daily
  overdue job (BIL-95) and the stored OverDue status stay: a later overdue notification will build
  on them. BillerContracts doesn't change. Out of scope: computing OverDue on read, overdue
  notifications, a status filter on the invoice list."

## Open questions

- None. Answered 2026-12-24 (owner): editing a `Payed` invoice keeps it `Payed`; the job and the
  stored `OverDue` stay.

## Goal

- `PUT /invoices` saves `Created` as the status of a `Created`, `Send` or `OverDue` invoice: the
  edited invoice has to be sent again. A `Payed` invoice stays `Payed`.
- An `OverDue` invoice whose due date is edited to today or later shows `Created`, and the job
  leaves it alone. With its due date still past, the next run (startup or 03:00 UTC) marks it
  `OverDue` again.
- A new invoice's default due date in the front end is 14 days after its created date, not 7.

## Current state (master @ f13e3de)

| Where | What |
|---|---|
| `InvoiceService.Update` (`src/Application/Services/InvoiceService.cs:99`) | Copies the stored status onto the model: `invoiceData.Status = invoice.Status;` |
| `InvoiceRepository.Update` (`src/Infrastructure/Repository/InvoiceRepository.cs:132`) | The CTE's `UPDATE invoices` sets `created_date`, `due_date`, `comments`; not `status` |
| `InvoiceOverdueJob`, `MarkOverdue` (BIL-95) | At startup and every day at 03:00 UTC: `Created` or `Send` with `due_date < today` → `OverDue`. Stays |
| `InvoiceController.Update` | XML doc "Update invoice", no remarks |
| `InvoiceServiceTest.Update_GivenValidInvoice_KeepsStoredUserStatusSeriesAndNumberAndSavesRequestedVersions` (line 492) | Stored `Send`, request `Payed`, saved `Send` |
| `README.md:127`, `docs/README_lt.md:135` | The job's sentence; nothing about editing |
| `docs/api-restrictions.md` | Lists refusals only; the edit refuses nothing new, so it doesn't change |
| BillioIntegrationTest `InvoiceTest.InvoiceStatusUpdate_Valid_Success` (line 2112) | Cases payed→send, send→payed, send→created; then edits the invoice and expects the status to stay ("Editing keeps the status") |
| BillerFrontEnd `Invoices_add.razor:254` | `invoice.DueDate = invoice.CreatedDate.AddDays(7);` |

## Design decisions

1. **The rule lives in `InvoiceService.Update`**, in place of the stored-status copy:
   `Payed` stays `Payed`, any other status becomes `Created`. Why: the service already decides what
   an edit keeps (user, series, number), and a unit test covers it.
2. **The same statement saves it:** `InvoiceRepository.Update` writes `status=@Status` in its
   existing `UPDATE invoices`. No second call.
3. **The job and the stored `OverDue` stay** (owner): a later notification can take the invoices
   the job's `UPDATE` marks. Known gap, accepted: an invoice saved with a past due date shows
   `Created` (or `Send`) until the next run, at most until 03:00 UTC.
4. **`UpdateStatus`, its validator and BillerContracts don't change.**
5. **BillerFrontEnd: only the default due date**, `AddDays(7)` → `AddDays(14)`.
6. **Docs:** a `<remarks>` on `PUT /invoices` in Swagger, and one sentence in both READMEs, since a
   caller can't guess that an edit changes the status.

## Dependencies

- None blocking. BIL-90 (ReOpened) touches `InvoiceService` and `InvoiceRepository` too; whichever
  merges second resolves small conflicts.

## Step 1: Biller (done)

- `InvoiceService.Update`, in place of `invoiceData.Status = invoice.Status;`:

  ```csharp
  // An edited invoice has to be sent again, but a paid one stays paid
  invoiceData.Status = invoice.Status == InvoiceStatus.Payed ? InvoiceStatus.Payed : InvoiceStatus.Created;
  ```

- `InvoiceRepository.Update`: `SET created_date=@CreatedDate, due_date=@DueDate, comments=@Comments, status=@Status`,
  and `invoice.Status` in the parameters.
- `InvoiceController.Update`: `/// <remarks>Sets the status back to Created: the edited invoice has to be sent again. A Payed invoice stays Payed.</remarks>`.
- `README.md:127`, after the job's sentence: "Editing an invoice sets its status back to Created,
  except a Payed one."
- `docs/README_lt.md:135`, the same: "Redaguota sąskaita vėl tampa sukurta (Created), išskyrus
  apmokėtą (Payed)."

## Step 2: Unit tests (`_write-tests`) (done; both fail with the rule undone; coverage 95.8 / 91.5)

- Rename `Update_GivenValidInvoice_KeepsStoredUserStatusSeriesAndNumberAndSavesRequestedVersions`
  to `Update_GivenValidInvoice_SetsStatusCreatedKeepsStoredUserSeriesAndNumberAndSavesRequestedVersions`:
  stored `Send`, request `Payed`, saved `Created`.
- `Update_GivenPayedInvoice_KeepsPayed`: stored `Payed`, request `Created`, saved `Payed`.
- `revert-check.sh`: the first fails with `invoice.Status` back, the second with `InvoiceStatus.Created`
  for every invoice.
- Coverage (`run-coverage.sh`, Release): one new branch pair, both covered; compare with the
  minimums + 1 (95.8 / 91.5).

## Step 3: Integration tests (BillioIntegrationTest, same branch name) (done)

- `InvoiceStatusChangeTestModel` gets `StatusAfterEdit`: payed→send and send→created expect
  `Created`, send→payed expects `Payed`.
- `InvoiceStatusUpdate_Valid_Success`: after the edit, assert `StatusAfterEdit`; the comment becomes
  "Editing sets an unpaid invoice back to Created".

## Step 4: BillerFrontEnd (same branch name; nothing else) (done)

- `src/FrontEnd/Components/Pages/Invoice/Invoices_add.razor:254`: `AddDays(7)` → `AddDays(14)`.

## Verification (done: the add page proposes 2027-01-07 on 2026-12-24; integration 3 × 295 passed)

1. `build.sh` and `run-coverage.sh` (Release) in Biller; `build.sh BillioIntegrationTest`;
   `build.sh BillerFrontEnd`.
2. `_test-stack` from the branches: `test-stack.sh up --frontend --seed`, then
   `render-page.sh "http://localhost:8092/invoices/add?customerId=<seeded customer id>"` shows a due
   date 14 days after the created date. Then `run-integration.sh --repeat 3` and `test-stack.sh down`.

## Out of scope

- Computing `OverDue` on read, and removing the job (owner).
- Overdue notifications (a later issue).
- Showing `OverDue` right after an edit with a past due date (decision 3).
- A status filter on the invoice list.

## Order of work

1. The owner approves the plan and the new BIL-127 text. The caller updates Jira and creates the
   branch `BIL-127-edit-resets-status` in Biller, BillioIntegrationTest and BillerFrontEnd.
2. Biller steps 1–2: build, unit tests, coverage.
3. BillioIntegrationTest step 3 and BillerFrontEnd step 4.
4. Verification 2.
5. `_pre-pr` in each repo. Merge Biller and BillioIntegrationTest together (Biller first).
   BillerFrontEnd can merge any time.
