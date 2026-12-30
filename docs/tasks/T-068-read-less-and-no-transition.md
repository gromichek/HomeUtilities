# T-068: Payment and equalized contract read less; no page transition on Windows
Phase: 9 · Depends on: T-066 (#380) · Size: M · Owner 2026-12-30 · Runs on the owner's PC

## Why
T-066 measured where the time goes (`docs/perf/T-066.md`). Two editors spend much of it before the page is even built, warm: **payment 129 of 281 ms, equalized contract 205 of 606 ms** (a bill needs 22 ms). And on Windows the finished page slides in
for another 200 ms.
- `PaymentEditViewModel.LoadAsync` reads **every bill and every payment of the database** (`_bills.ListAsync()`, `_payments.ListAsync()`) to know the open amounts, though the editor shows a few bills of one property. This grows every month.
- `EqualizedSettlementService.LoadAsync` calculates the charge of **every month since the first plan** at every opening.

## Scope — do
### A. Payment editor (own commit)
1. Read only what the editor can use: the bills it is allocated to, the bills that can still be allocated (with an open amount), and the sums allocated to them by other payments, summed without loading all payments. New store methods with tests; the money sums stay `decimal` and
   exact (SQLite has no decimal: sum in memory over the few needed rows, no `SUM` or `ORDER BY` on money in SQL). Nothing may change in what is shown or chosen: fully paid bills that belong to this payment, overpaid bills, credit notes, archived property, preset bills, drafts excluded,
   "Distribute automatically", the validation messages. When a rule really needs a paid bill later (another property chosen), read it at that moment.
### B. Equalized contract (own commit)
2. First split the 205 ms: SQL, building the inputs, calculating, the rest of the contract's load. Then remove the largest avoidable part. Ideas, not orders: read tariffs, readings and residents once for the range; no repeated lookups per month; no work for months that cannot count.
   **No stored or cached results** that could become stale after a changed reading, tariff or bill. Exactly the same numbers: compare the report of every equalized contract of the sample and the large data set before / after, field by field, as a test or a script.
### C. Windows: page transition off (own commit, easy to revert)
3. Pages pushed on the Shell stack open and close without the slide on **Windows only** (Android keeps its animation). Check that Back keeps the scroll position, no flash of an empty or white page appears, also in the dark theme, and dialogs are unchanged. The owner decides after trying it.

## Not in this task
Reading off the UI thread (T-066 E7: Back lost the scroll position), warm-up (E8), grid changes (E2), other editors.

## Tests
A: open amounts and the choice list for part payment, two payments on one bill, overpaid bill, credit note, payment over two contracts, deleted allocation, new payment from a bill / a contract / a property; the number of rows read does not grow with unrelated bills. B: item 2. Existing tests stay green.

## Check it yourself (CLAUDE.md)
Windows test app, large data, and `HomeUtilitiesTest`: open, change and save an old and a new payment, "Distribute automatically", change the property, delete and Undo; the equalized contract before / after side by side. C: screen recording of opening and Back, light and dark. Three `-Perf` runs before and after, interleaved
(tell the owner first: about 20 minutes, in blocks of at most 15): payment and equalized contract clearly faster, no step slower.

## Acceptance criteria
Numbers in `docs/perf/T-068.md`; tests green, zero warnings, CI green on both platforms; user guide n/a. PR text as `.testdata\reports\T-068.md`, branch pushed.

## Manual test steps for the owner
1. PC: open a contract and go back a few times: is it better without the slide?
2. Phone: open one of your payments and the contract with the equalized payment: the same numbers as before.
