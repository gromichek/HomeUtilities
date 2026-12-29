# CLAUDE.md — rules for coding sessions

You are a coding session working on **HomeUtilities**, a .NET MAUI app (Windows + Android)
for tracking utility meters, bills, payments and property taxes across several properties.

The project is run by a project lead (a separate Claude session) who writes tasks and reviews PRs,
and by the owner (Sergej) who tests the app manually. You implement **exactly one task** per session.

## Before you start

1. Read, in this order: `docs/PROGRESS.md`, the task file you were given (`docs/tasks/T-NNN-*.md`),
   `docs/ARCHITECTURE.md`, and the sections of `docs/DATA_MODEL.md` the task references.
2. If the task contradicts these documents, or something is unclear enough that you would have to
   guess an architectural decision, **stop and write the question into the PR description**
   (section "Open questions") instead of guessing. Small, local decisions you make yourself and list
   them under "Decisions made".

## Workflow

- Branch: `task/T-NNN-short-name` from the latest `main`. If your environment assigns a branch name
  (e.g. `claude/...`), use it — but the PR title must start with `T-NNN:`.
- Commit in small logical steps. Commit messages in English, imperative mood
  (`Add meter register entity`).
- When done: push the branch and open a PR titled `T-NNN: <task title>`.
  Fill the PR description using `.github/pull_request_template.md` — that description **is your report**.
- **Do not edit `docs/PROGRESS.md`** — the project lead maintains it (avoids merge conflicts). Put notes and
  known issues into the PR description instead.
- **Never merge** your own PR and never push to `main`. The project lead merges.

## Scope discipline

- Do only what the task asks. No drive-by refactoring, no renaming outside the task, no new
  dependencies unless the task allows them. If you see something worth fixing, list it under
  "Suggestions" in the PR.
- Do not edit `docs/ARCHITECTURE.md`, `docs/DATA_MODEL.md`, `docs/PAYMENT_TYPES.md`, `docs/ROADMAP.md`,
  `docs/PROGRESS.md` or other task files.
  Propose changes in the PR description instead.

## Code rules

- **All code, comments, identifiers, log messages, commit messages and docs are in English.**
  User-facing UI text goes only into resource files (`.resx`), never hard-coded in XAML or C#.
- C# latest, nullable reference types enabled, warnings as errors (see `Directory.Build.props`).
- Money is always `decimal`. Never `double`/`float` for money, quantities of readings or tariffs.
- Dates: `DateOnly` for business dates (reading date, bill date, valid-from), `DateTimeOffset` (UTC)
  for technical timestamps (`CreatedAt`, `UpdatedAt`).
- Every persisted entity derives from `SyncEntity` (GUID id, UTC timestamps, soft delete).
  Never hard-delete user data; set `IsDeleted = true`.
- `HomeUtilities.Core` must not reference EF Core, MAUI or any UI/platform package.
- `HomeUtilities.ViewModels` must not reference MAUI. Platform features go through interfaces
  defined in Core/ViewModels and implemented in `HomeUtilities.App`.
- XAML pages stay thin: bindings and layout only. Logic lives in ViewModels.
- **UI tasks follow `docs/UI_GUIDELINES.md`** (platform icons, button hierarchy, dialogs, Back behaviour).
- Use CommunityToolkit.Mvvm source generators (`[ObservableProperty]`, `[RelayCommand]`).
- App startup order (bugs found by the owner, 2026-10-20): never inject pages or `AppShell` into the `App`
  constructor — resolve them in `CreateWindow`, after `InitializeComponent()` has loaded the resource
  dictionaries. Services with startup side effects (language/culture, theme) are resolved in the `App`
  constructor **before** anything reads localized text. CI only builds the App; it never runs it.
- Package versions are managed centrally in `Directory.Packages.props`.
- **Only free, open-source dependencies with a permissive licence** (MIT, Apache-2.0, BSD, MS-PL and similar) —
  owner decision 2026-10-25. No commercial, "community"/free-tier, non-commercial (PolyForm), dual-licensed or
  copyleft (GPL/AGPL) packages, fonts or assets (e.g. not EPPlus, Syncfusion, DevExpress, Telerik, FluentAssertions 8+;
  for Excel use ClosedXML/MiniExcel, for charts LiveCharts2/Microcharts). Name the package and its licence in the PR.
  Check transitive licences too; keep `SixLabors.*` at 1.x (2.x+ uses the non-permissive Six Labors Split License).
  **Single exception** (owner decision 2026-11-02): **Google Play services** on Android (free, closed source, Android SDK
  terms), via the MIT .NET bindings `Xamarin.GooglePlayServices.*`, **only for Google sign-in / authorization** (T-030) —
  there is no Google-supported open alternative for Drive access on Android. Nothing else from Play services.

## UI checklist (every task that changes a screen) — copy it into the PR and tick it
Collected from the owner's device tests (T-028a…T-028h) and the UI review 2026-11-05 (UI_GUIDELINES revision 1). The owner does not run a full UI pass after every task, so these
are checked by you, in the XAML and the layout code, and on the owner's PC also in the running test app:
- [ ] **One content pane**: catalog lists 1–3 columns via `ListColumns`, date lists (Bills, Payments) one column; editors
      are pages with ✓ Save at the top, Back cancels, Delete only as a red button at the end of the form (UI_GUIDELINES §3).
- [ ] **No cut texts** — every label, switch/check box text, button text and card line wraps; checked in **Russian** at
      **360 dp width** and in **landscape** (phone ~900 × 400 dp). Switch rows are `Grid Auto,*` with a wrapping label.
- [ ] **Buttons**: one primary per screen; buttons that do not fit in a row are **stacked with equal (full) width**;
      no side-by-side buttons on compact width unless both texts surely fit; never `FlexLayout`.
- [ ] Buttons/notes that are direct children of a two-column editor grid have `views:AdaptiveFieldGrid.FullRow="True"`.
- [ ] Choices use the choice field + choice dialog returning the **Id** (UI_GUIDELINES §3a), never a match by display
      text; no rows of toggle buttons.
- [ ] **Touch targets ≥ 48 dp** on Android; icons from the Material font only (§1); toolbar icons readable in both themes.
- [ ] Visible numbers/dates formatted in the ViewModel with the app culture (§9): no `DatePicker.Format` text, `—` for
      "not calculated", never `0,00`; empty / loading states per §5.2 and §10.
- [ ] **Loading** runs off the UI thread with cancellation on leaving (`RunLoadAsync`/`BeginLoad`), no `.Result`/`.Wait()`;
      lists updated in place (`ItemsSync`), never more than ~100 row views at once.
- [ ] **Light and dark theme**: colours only via styles/`AppThemeBinding`, no hard-coded colours.
- [ ] "?" opens the matching guide section (`HelpTopic`), user guide EN + RU updated.
- [ ] Manual test steps in the PR are short (what to open, what must be seen) — a few minutes for the owner.

## User guide (EN + RU)

- `docs/user-guide/en.md` and `docs/user-guide/ru.md` describe the app for the owner. **Every task that adds or
  changes something the user sees updates both files in the same PR** (new screen, field, button, rule, warning).
  Describe what the feature is for and how it relates to the other records (property – supplier – contract – meter),
  not only which buttons exist. Move items out of "Coming soon" when they are done.
- Use exactly the UI wording from `AppResources.resx` / `AppResources.ru.resx`. The Russian file is the only
  place where non-English text is allowed in `docs/`; write natural Russian, not a word-by-word translation.
- Diagrams are images: edit the source in `docs/user-guide/img/<name>.<lang>.mmd`, run `scripts/render-guide-diagrams.sh`
  and commit the `.mmd` and the rendered `.svg` (the in-app help shows the SVG; Markdown references it).
- Examples are invented (no real names, numbers or IBANs). Tasks without visible changes: write "n/a" in the PR.

## Tests

- Every piece of domain or calculation logic gets unit tests (xUnit) in the matching test project.
- When a task adds entities (tariffs, bills, payments…), it extends `SampleDataGenerator` (`HomeUtilities.Data/Sample`) and its tests.
- Calculation tests use concrete numbers with the expected result written out, e.g.
  `5 m3 * 1.41 EUR = 7.05; VAT 21% = 1.48; total 8.53`.
- All tests must pass locally before you open the PR: `dotnet test HomeUtilities.Tests.slnf`.
- In a cloud (Linux) session the UI cannot be started: list under "Not checked" what somebody still has to look at, with exact
  steps. On the owner's PC you check it yourself (see "Check your work yourself").

## Build environment

- .NET 10 SDK. If `dotnet` is missing in your environment, run `scripts/setup-dev.sh` (Linux).
- On Linux you can build and test everything except the Windows target of the MAUI app.
  The Windows target is built by CI (`.github/workflows/ci.yml`). Mention in the PR what you could not
  build locally.

- **On the owner's PC** start the app only through `scripts/run-test-app.ps1` (test mode, T-059): every other build opens the
  owner's real, synced data. Rules: `docs/WORKFLOW.md`, "Coding sessions on the owner's PC". Python is available there for
  helper scripts, but nothing in the repository may depend on it.

## Check your work yourself (owner 2026-12-29)

The owner's part in testing is kept to a minimum. On his PC, before you open the PR:
- Start the test app and **go through every "Manual test step" of the task yourself**, plus the neighbouring screens your change
  can affect. Compare with the state before the change where it makes sense.
- **Take screenshots and look at them**: every changed screen in Russian, wide and narrow window, light and dark theme, with empty and
  filled data. A screenshot nobody looked at is not a check. Fix what you find and check again.
- Read the error log of the test folder after the run: no new errors.
- Need an access or a tool (screen control, a program, a permission)? **Ask the owner for it, say what for** — he grants it. Do not skip the
  check and do not hand it to him instead.
- The PR has a section **"Checked by me"**: step, what was seen, result; and **"Not checked"** with the reason. Never write that something
  works when you did not see it.
- "Manual test steps for the owner" holds only what you cannot do (his real data, his phone, sync between devices, whether it *feels* right) —
  at most 3 short steps, or "none".
How to do it safely: `docs/WORKFLOW.md`, "Coding sessions on the owner's PC".

## Privacy — this repository is PUBLIC

- Never commit real personal data: names, addresses, customer/account numbers, meter serial numbers,
  IBANs, logins, passwords, real bills or the owner's Excel files.
- Test data must be invented. Fixture files go to `tests/**/Fixtures/` and must be synthetic.
- Never commit API keys, OAuth client secrets or tokens. Use the mechanisms described in
  `docs/ARCHITECTURE.md` (section "Secrets").
