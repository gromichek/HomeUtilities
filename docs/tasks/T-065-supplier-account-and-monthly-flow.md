# T-065: Supplier account at hand, "Mark as paid" in Charges, kind of meter in the reading history
Phase: 9 · Depends on: T-063 (#368) · Size: M · Owner 2026-12-29 · Runs on the owner's PC

## Why
Every month the owner enters the bills from **Charges** and marks them as paid in **Bills**. In between, for some contracts, he signs in at the supplier's site and needs the
customer number, contract number and login. Today: Properties → flat → contracts → find the contract → copy one field, copy the other → back to Bills. He wants to do the whole month on
one screen. Also: the reading history shows only location and number, so he cannot tell a hot water meter from a cold one.

## Scope — do

### A. Dialog «Кабинет поставщика» (supplier account)
1. One reusable dialog (view model + view, opened through the existing dialog service; Back, ✕ and "Close" close it), opened with a contract id. Content, top to bottom:
   - title "Supplier account" / «Кабинет поставщика»; below it the supplier and the contract as named in Charges;
   - **customer number, contract number, portal login** (labels as in the contract editor), each with a **Copy** button of ≥ 48 dp. An empty field is not shown. The value can wrap
     and is selectable where the platform allows it;
   - **links**: all of `Contract.GetEffectiveLinks(supplier)`, in the order: customer portal, pay online, submit readings, tariffs, website, other. Name = the link's own title or its kind, plus the
     host in muted text. A tap opens the browser the same way as in the contract editor (same checks for bad addresses);
   - nothing filled in and no links: one sentence, and in every case a text button **"Open contract"**.
2. **Copy does not close the dialog**; the button shows "Copied" for about 2 s (the snackbar of the page may be hidden behind the dialog). Opening a link does not close it either: coming back from the
   browser, the dialog is still there and the next field can be copied.
3. No password field and no hint to store one: the app never stores passwords (data goes into backups and the cloud). Values are not logged.

### B. Where it opens
4. Text button **"Account" / «Кабинет»** (UI_GUIDELINES, "List rows with an action": text buttons under the text, wrapping on a phone):
   - **Charges** card: always, with and without a bill;
   - **Bills** row: on open (unpaid) bills and drafts of a contract, next to "Mark as paid" / "Confirm";
   - **bill editor**, new and existing, when a contract is chosen: in the General card near the contract. Unsaved input stays untouched.
   Not shown for a bill without a contract. Shown even when the contract has no data (the dialog explains).

### C. "Mark as paid" in Charges
5. A Charges card whose bill of the shown service month is open gets **"Mark as paid"**, with the same service, snackbar and Undo as in Bills (`QuickPayService`). Same rule for when it is offered as in Bills
   (`BillItemViewModel.CanMarkPaid`): put the rule in one place. The bill line of the card says the state in words (paid / unpaid / partially paid / overdue), as in Bills.
   After it, and after Undo, only the state changes: month, expanded cards and scroll position stay.
6. After entering a bill from Charges, the return shows the same card with the new bill line and the button.
   Result: enter bill → account → mark as paid, without leaving Charges.

### D. Kind of meter
7. **Reading history:** under the title a line with a coloured dot and the kind: «Холодная вода», «Горячая вода», «Электричество» … (existing `Enum_MeterResource_*` texts). The serial number stays where it is. The **text
   is always there**, colour alone is never the information.
8. The same dot on the meter cards in **Readings**, in the meter lists of the property and in the meter editor's header, if it fits without cutting texts; otherwise say where not.
   Colours as resources for both themes, one per `MeterResource`: cold water blue, hot water red-orange, others clearly different; ≥ 3:1 contrast to the card in both themes; not the red of errors.

### E. Performance
9. The lists must not get slower: no extra query per row (load what is needed with the existing queries), and no second image button per bill row. Compare `-Perf` for Charges and Bills with
   `docs/perf/T-061.md`: one run before and one after, on the same data, tell the owner first (about 6 minutes).

## Not in this task
Storing passwords, filling in web forms, downloading bills, the Overview rows, a change of what "Mark as paid" does.

## Tests
- Account view model: only filled fields; order of links with contract and supplier links of the same kind (contract wins, "other" kept); copy puts exactly the value into the clipboard and does not close; bad address →
  the same message as in the contract editor; empty contract.
- Charges: button offered / not offered (no bill, draft, paid, partially paid, credit note) as in Bills; mark as paid creates one payment over the open amount, dated today; Undo removes it; month and expanded cards stay; a double tap pays once.
- Bills: the account button only with a contract. Bill editor: opening the account changes nothing and asks nothing.
- History: the kind for cold and hot water, both languages, and after a language switch.
- Sample data: one contract with all three fields and links of different kinds (invented). Existing tests stay green.

## Check it yourself (CLAUDE.md)
Windows and `HomeUtilitiesTest`, Russian: the whole month flow of item 6 for two contracts; copy both fields one after the other and paste them somewhere; open a link, come back, copy again; Undo; a long customer number; phone portrait and
landscape, both themes; history of a cold and a hot water meter. Screenshots of every changed screen.

## Acceptance criteria
Tests green, zero warnings, CI green on both platforms; user guide EN + RU (Charges: the monthly routine as a short list of steps; Bills; contract: where account data is used; readings); UI checklist in the PR.
PR text as `.testdata\reports\T-065.md`, branch pushed.

## Manual test steps for the owner
1. Phone or PC, real data: Charges → a card → «Кабинет» → the right numbers and links, copy two fields in a row.
2. Next real bill: enter it from Charges and mark it as paid there.
