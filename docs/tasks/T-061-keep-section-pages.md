# T-061: Keep the pages of the menu sections instead of building them again
Phase: 9 · Depends on: T-060 (#359) · Size: S, but check it carefully · Owner 2026-12-29 · Runs on the owner's PC

## Why
T-060 showed that every switch to a menu section builds a **new page and view model**: warm SQL counts equal the cold ones (Overview
39, Charges 25) and the reload gate (T-028h, "nothing changed → show what is there") never helps. The app was designed for pages that live as
long as the shell.

Cause (lead, MAUI source `ShellContent.cs`, 10.0.110): when a `ContentTemplate` page type is **registered in the DI container**, Shell takes it from the
container (`_createdViaService = true`) and drops it from its cache as soon as the page is unloaded and another flyout item is current
(`EvaluateDisconnect`). A page type that is **not** registered is created with `ActivatorUtilities` (constructor injection works the same) and stays
cached. It is shared code, so Android most likely behaves the same.

## Scope — do
1. First prove the cause in the test app: which of the 10 section pages are created again on return (temporary debug output, not committed).
2. Make Shell keep them. Expected fix: remove the DI registration of the 10 section **pages** (`Overview, Properties, Suppliers, Readings, Charges,
   Bills, Payments, Reports, Help, Settings`); the view models stay registered. A comment at the place says why they must not be registered.
   If this does not work as described, stop and report instead of trying a custom Shell.
3. The same page types are also opened as pushed pages (`BillsFor`, `PaymentsFor`, `ReadingsFor`, `ChargesFor`, `HelpSection`): those still get a **new**
   instance for every visit, and it is released after closing.
4. Go through every section for what relied on a fresh page. Known candidates, check each one and fix only what is really wrong:
   - **Readings, "Don't save"** in the unsaved-changes dialog: the typed values, photos and marks must be gone when the section is opened
     again. Temporary photo files are discarded as before.
   - query parameters: Overview → Bills with a status filter, then Bills from the menu; a highlighted bill / payment; Charges with a month: an old
     parameter must not be applied again later;
   - subscriptions in page constructors, and those of `OnAppearing` / `OnDisappearing` (`ReadingsPage` window activation, `SnackbarHost`, theme
     subscriptions of the charts): exactly one after several visits;
   - after a save, delete, Undo, sync or restore elsewhere, the section shows the new data on return; also after midnight (the day changes);
   - language, theme and window width changed while the section is hidden: correct when shown again;
   - an error on the first load must not leave an empty section for ever: the next visit loads again;
   - Help opens the asked section; Settings shows current summaries.
5. State that now stays (scroll position, expanded rows, a loaded report) is **wanted**. List in the PR what the user will notice.
6. **Tests independent of the PC's number format** (separate commit): 11 existing tests fail on a PC with `ru-RU` format and pass in CI (one expects `52.3`, gets
   `52,3`). Fix them in the tests (one culture setup per test project, or explicit cultures), unless one of them shows a real defect in the app: then
   report it.

## Not in this task
The contract editor (T-062), ReadyToRun, layout, loading on another thread, preloading of sections that were not opened. No visual change.

## Tests
- A test that fails when one of the 10 section page types is registered again, if it can be done without the App project; otherwise the comment is enough.
- View model tests for what item 4 changes (at least Readings "Don't save").
- All test projects green on the owner's PC **and** in CI.

## Check it yourself (CLAUDE.md)
- The list of item 4, in the test app with `-Data large`, Russian, wide and narrow window. Say for each point what you did and saw.
- Memory: Task Manager private working set after start, after visiting all sections once, and after 20 more switches. It must not keep growing.
- Timing before the change is in `docs/perf/2026-12-baseline.md`. Run `-Perf -Repeat 5` three times on the same large data and add `docs/perf/T-061.md`: before /
  after for ready ms, longest block, SQL. Expected: warm section switches without data change read almost nothing.
- The PC is busy for about 10 minutes for the three runs: tell the owner before.

## Acceptance criteria
Tests green, zero warnings, CI green on both platforms; warm SQL of a section visited again without a change is 0 or explained; no step of the baseline clearly
slower. User guide only if it describes something that changes. If `gh` is not available: push and save the PR text as `.testdata\reports\T-061.md`.

## Manual test steps for the owner
1. PC and phone, a day of normal use: switching sections feels at least as smooth as before, nothing shows old data.
2. Phone: enter a reading, leave with "Don't save", come back: the field is empty.
