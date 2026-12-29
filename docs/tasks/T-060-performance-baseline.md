# T-060: Performance baseline — large invented database and an automatic timing run
Phase: 9 · Depends on: T-059 (#355) · Size: M · Owner 2026-12-29 · **Runs on the owner's PC** (first local session)

## Why
The lead's code review found places that should slow the UI down (LEAD_HANDOVER, 2026-12-29), but nothing was measured. T-039
was reverted because it "felt" worse, and there were no numbers to compare. This task builds the measuring tool and records the
numbers **before** any fix. **It must not make anything faster and must not change normal mode.**

First observation (test mode, small sample, owner's PC, Release): Overview load 1288 ms and start 3853 ms with **3 properties**. So
part of the time is not the amount of data but cold code (JIT, the first EF Core query). The run must separate the two.

## Before you start (local session)
Read `docs/WORKFLOW.md`, "Coding sessions on the owner's PC". Check that `src/HomeUtilities.App/testonly.marker` exists; if not,
stop. Start the app only through `scripts/run-test-app.ps1`.

## Scope — do

### A. Large invented database
1. `-Data none|sample|large` in `run-test-app.ps1`; `-Sample` stays as a short form of `-Data sample`. Like the sample it fills only an
   empty test database, before the first window. Not reachable in normal mode and not in the UI.
2. Content, everything invented and the same on every run (fixed seed, dates relative to the clock): 3 properties, 7 contracts with
   270 monthly bills each (1 890 bills, one payment per bill), 2-4 tariff lines per contract with price changes over the years, meters with
   270 monthly readings, one equalized contract, the last bill of two contracts unpaid. Every 10th bill has 3 lines. Insert in batches.
   It lives next to `SampleDataGenerator`; no attachments.

### B. Timing run inside the app
3. `run-test-app.ps1 -Perf [-Repeat 5]` → environment variable → after the first screen the **app itself** goes through the
   scenarios, writes the result and quits. No mouse or keyboard automation. Works only in test mode. The code is in the App project behind
   one entry point; normal mode does not even create the object.
4. Scenarios (each opened and left `Repeat` times): Overview (switch away and back), Bills, Payments, Readings, Charges (also
   next month), Reports, Properties; the contract with most bills, the equalized contract, a bill with lines, a payment, a meter; save
   a bill **without changing its content** and return to the list; change the comment of one bill, save and return.
5. For every step record:
   - **ready ms**: from just before the navigation (or the save) until the page is loaded and two frames were rendered after that;
   - **longest block ms**: the longest time the UI thread did not answer (a heartbeat posted to the dispatcher);
   - **SQL commands** and **DB contexts** opened in the step (EF Core interceptor, registered only in this mode). These counts do not
     depend on the speed of the PC and prove double reads.
   Report the **first** run of a step apart from the **median of the others** (cold / warm). Also: process start → first Overview.
6. Output: `<test folder>\perf\<yyyy-MM-dd-HHmmss>.json` and a readable `.md` table next to it, with the app version, commit, build
   configuration, window size, display scale and row counts. The script prints the `.md` path. A failed step is recorded with its error; the
   run goes on; exit code non-zero. A stuck run ends itself after 5 minutes.

### C. Measure and record
7. Release build, large data: three complete runs. Then the same with `-p:PublishReadyToRun=true` and self-contained **publish output**
   next to an identical publish without it — **only to compare**; `publish-release.ps1` is not changed. If a published build cannot be started
   by the script, add `-ExePath`; it must still refuse to run without test mode.
8. Commit `docs/perf/2026-12-baseline.md`: table of the scenarios (cold, warm median, longest block, SQL, contexts), spread between the three runs,
   the ReadyToRun comparison, and a short list "what the numbers say" for each of the five findings in LEAD_HANDOVER: confirmed / not
   confirmed / not measurable. No user name, no local paths, no PC name; CPU model and RAM are fine.

## Not in this task
Any speed fix, any change of view models, pages or queries beyond what is needed to observe them; Android; new packages.
If a scenario cannot be driven without changing production code, leave it out and say why.

## Using the owner's PC
He cannot use the PC during a run. Tell him before the **first** run how many runs follow and roughly how long they take, and run
them together at the end, not one by one during development. One complete run should take less than 5 minutes.

## Tests
- Large data generator (Data tests, SQLite file or in-memory): the counts above; second call changes nothing; two runs with the same clock give
  the same totals; bills have Net + VAT = Gross. Keep the test under ~10 s (a parameter for the number of months is fine).
- Result maths (median, cold / warm split, table) as pure code with concrete numbers: 900, 210, 190, 250, 200 → cold 900, warm
  median 205.
- Normal mode: the interceptor and the runner are not registered (test the rule if it is in testable code, otherwise show it in the PR).
- Existing tests stay green.

## Acceptance criteria
`dotnet test HomeUtilities.Tests.slnf` green, zero warnings; CI green on both platforms; `docs/perf/2026-12-baseline.md` with real numbers from
the owner's PC. User guide: n/a.
PR as usual. If `gh` is not available: push the branch and save the PR text as `.testdata\reports\T-060.md`; the lead opens the PR.

## Manual test steps for the owner (short)
1. The normal app starts and works as before (the only thing to check by hand).
