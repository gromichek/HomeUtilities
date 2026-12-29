# Workflow

## Roles
- **Project lead** (Claude, planning session): architecture, data model, task files, PR review, merge.
  A new lead session starts from `docs/LEAD_HANDOVER.md`.
- **Coding session** (Claude Code): implements one task, tests, opens a PR with a report. Rules: `CLAUDE.md`.
- **Owner** (Sergej): passes tasks to coding sessions, pulls `main`, tests the app manually, decides on
  functionality.

## Cycle of one task
1. Lead writes `docs/tasks/T-NNN-name.md` and sets the task to `Ready` in `docs/PROGRESS.md`.
2. Owner starts a coding session with the prompt:
   > Implement task `docs/tasks/T-NNN-name.md` following `CLAUDE.md`.
3. Coding session works on branch `task/T-NNN-...`, opens a PR; the PR description is the report.
4. CI runs (Linux + Windows). Owner tells the lead "T-NNN ready" (or sends the PR link).
5. Lead reviews code + CI + the session's "Checked by me" part and its screenshots. Either:
   - requests changes (a comment on the PR, which the owner passes to the coding session), or
   - squash-merges and tells the owner what to test manually.
   The review includes the user guide (`docs/user-guide/en.md` + `ru.md`): both updated, consistent, readable.
6. Owner pulls `main` in Visual Studio, tests, reports results. Bugs become new tasks;
   a broken merge is reverted.

## Coding sessions on the owner's PC (owner 2026-12-29; after the owner tested T-059)
- They work in a **second clone** (not the owner's own folder, not in OneDrive). GitHub stays for PRs, CI and history.
- Set up once in that clone: `New-Item src\HomeUtilities.App\testonly.marker`. Builds of the clone then refuse to start on
  the real data. No `secrets.json` and no `signing.props` there; releases are built in the owner's folder.
- Start the app **only** with `scripts\run-test-app.ps1` (`-Sample -Language ru` = invented data, `-NoBuild` = last build,
  `-Reset` = start over). The window shows TEST.
- Timing runs (T-060): `scripts\run-test-app.ps1 -DataFolder .testdata\perf -Data large -Perf -Repeat 5`, about 3 minutes each, the PC must not be used.
- `gh` is not installed there: push the branch and save the PR text as `.testdata\reports\T-NNN.md`; the lead opens the PR.
- Never open, copy or change `%LocalAppData%\HomeUtilities.App`. Screenshots are taken only of the TEST window.
- The session checks its work itself (CLAUDE.md, "Check your work yourself"): runs the steps, takes screenshots, looks at them.
- Screenshots go to `.testdata\screenshots\T-NNN\` (git-ignored, the lead can read them there) and are never committed. Capture the TEST
  window only, not the whole desktop.
- Controlling mouse and keyboard: only the TEST window. Close only programs you started yourself (by process id); never the owner's own
  HomeUtilities.
- **Android: only an emulator.** Never install a build on the owner's phone or tablet: it has the same application id and would replace the app with
  his real data. Only the virtual device `HomeUtilitiesTest` (T-064, `scripts\run-test-android.ps1`), named in every `adb` command (`-s`); the
  owner's other emulators may hold his data. **Every task that changes a screen or navigation is checked there too**, once T-064 is merged.
- The owner cannot use the PC during UI checks: say beforehand roughly how long they take.
- Python is installed on the owner's PC and may be used for helper scripts; the app, its tests and `scripts/` do not depend on it.

## Who fixes what (owner decisions 2026-10-24, 2026-11-02)
- **Trivial blockers** of a PR (missing `using`, a test broken by merging two parallel PRs, a typo): the lead
  fixes them directly on the PR branch.
- **Urgent breakage** on `main` (the app does not start, data loss): the lead fixes it at once as a hotfix PR.
- **Everything else** (bugs from the owner's tests, anything that needs analysis and tests):
  - PR still open → the lead writes a review comment; the owner tells the same session
    "Fix the review comments on the PR";
  - already merged → the lead **collects** the findings (PROGRESS "Collected for the next session task") and, once
    a batch is ready, writes **one** fix task (`T-NNNx`) for a session — owner decision 2026-11-02: do not fix
    findings one by one;
  - helper agents only when the owner asks; **helpers always run on Sonnet** (the worker is cheaper than the lead).

## Owner troubleshooting
- **Android shows boxes instead of icons** (or other resources look old) although `main` is fine: a stale local
  build. Build → Clean Solution, close Visual Studio, delete `src/HomeUtilities.App/bin` and `obj`, rebuild. If that
  is not enough, a fresh clone helps (2026-10-27). Data on the device is kept unless the app is uninstalled — make a
  backup first (Settings → Backup).

## CI duration
Code changes: ~4 min (tests ~25 s; Android build ~3 min and Windows MAUI install + build ~3 min run in
parallel). Docs-only changes (`docs/**`, `*.md`): builds skipped, checks pass in seconds.

## Diagnosing CI failures
Failed tests appear as check-run annotations (`report_trx.py`):
`gh api repos/gromichek/HomeUtilities/check-runs/<id>/annotations`. Compiler errors appear there too.

## Task file template
```
# T-NNN: Title
Phase: N · Depends on: T-xxx · Size: S/M/L

## Goal
## Context (links to ARCHITECTURE / DATA_MODEL sections)
## Scope — do
## Scope — do NOT
## Acceptance criteria
## Tests required
## Manual test steps for the owner (if UI)
```
