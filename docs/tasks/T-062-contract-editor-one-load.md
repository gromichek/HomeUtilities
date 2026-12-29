# T-062: The contract editor reads its data once
Phase: 9 · Depends on: T-061 merged and tested · Size: S–M · Owner 2026-12-29 · Runs on the owner's PC

## Why
Baseline T-060: opening a contract is the slowest step of the app. 61 SQL commands / 34 contexts (equalized 91 / 38; other editors 9–26), warm 612 ms (762 ms),
of which the UI thread is blocked 367 ms (553 ms) in one piece. `ContractEditViewModel.LoadAsync` reads tariff, bills, equalized plan and taxes, and
`OnAppearingAsync` reads all of it again right after. Within one pass the bills of the contract (270) are read 3–4 times, and the payments bill by bill.

**T-039 must not come back:** the editor still opens **complete**, never empty and filled in afterwards. No change of threads, of the load order, of the moment the page
appears, or of the layout. Only the number of reads changes.

## Scope — do
1. **No second load on the first appearance.** `OnAppearingAsync` reloads only when something was saved since the last load (`IDataChangeNotifier.Version`, as
   `ReloadGate` does). Coming back from a child page that saved something must refresh as today: tariff line, bill, payment, meter link, settlement,
   tax bills, prepayment, Undo. A sync that brought rows counts as a change.
2. **One read per pass.** The bills of the contract are read once per load and handed to the parts that need them (recent bills, balance, equalized, tax); the
   payments of the contract are read once and grouped by bill instead of `ListByBillAsync` per bill. Watch out: a payment can be allocated to
   bills of **another** contract and the other way round; the states and the balance must stay exactly as today.
3. **The same double read in the bill editor**: `RefreshPaymentCardAsync` runs in the load and again on the first appearance. Same rule.
4. Unsaved input in the editor is never touched by a refresh (as today).

## Not in this task
Building fewer views, the Overview, lists, ReadyToRun, other editors.

## Tests
- Counting fakes: opening an existing contract reads the bills once and the payments once; the first `OnAppearingAsync` after the load reads nothing; after a change
  of the data version the next appearance reads again; without a change it does not.
- Same results as before with concrete numbers: recent bills with states, balance, equalized plan, tax years, on data that includes one payment split over
  two contracts, a partially paid bill, a deleted allocation and an open prepayment.
- Bill editor: one read of the payments on opening; refreshed after a payment was added on the child page.
- Existing tests stay green.

## Check it yourself (CLAUDE.md)
Test app with `-Data large`: open contracts (normal, equalized), compare the cards with the state before the change (screenshots before / after, same data); from the contract edit a
tariff line, a bill, a payment, go back: the cards are current; delete + Undo. Three `-Perf` runs → `docs/perf/T-062.md` (before = after T-061).
Tell the owner before: about 10 minutes.

## Acceptance criteria
Tests green, zero warnings, CI green on both platforms; SQL commands for opening a contract at most about half of the baseline, cold and warm ready ms and the longest block
clearly lower; no other step slower. If `gh` is not available: push and save the PR text as `.testdata\reports\T-062.md`.

## Manual test steps for the owner
1. PC and phone: open your contract with most bills: the same numbers as before, opens complete and not later than before.
