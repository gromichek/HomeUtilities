# Lead handover

Written by the project lead on 2026-10-30 so that a **new project-lead session** can take over with a clean
context. Read this file first, then `docs/PROGRESS.md`, `docs/ROADMAP.md`, `docs/WORKFLOW.md`, `CLAUDE.md`,
`docs/ARCHITECTURE.md` (incl. §11 decision log), `docs/DATA_MODEL.md`, `docs/UI_GUIDELINES.md`.
The lead keeps this file up to date when the owner makes a new standing decision.

Prompt for a new lead session:
> You are the project lead of HomeUtilities (github.com/gromichek/HomeUtilities). Read `docs/LEAD_HANDOVER.md`
> and the documents it lists, then continue.

## 1. People and communication
- **Owner: Sergej** (Latvia, hobbyist C# developer, used to WinForms). Chat with him **in Russian**; everything in
  the repo (code, comments, commit messages, docs, task files) **in English**. The only exception is
  `docs/user-guide/ru.md` and `AppResources.ru.resx`.
- He tests on **Windows (wide window)** and the **Android emulator**; a real phone/tablet pass comes later (T-028a).
- He runs coding sessions himself in the browser (cloud Claude Code) and **always picks Sonnet** for them.
  He starts a session with: "Implement task `docs/tasks/T-NNN-name.md` following `CLAUDE.md`."
- When a session is done he writes "T-NNN готова" (or sends the PR link). Then the lead reviews, fixes trivial
  blockers, merges and answers in Russian: what changed (short, plain words) + numbered **manual test steps** +
  open questions that need his decision.
- He reports bugs with screenshots and short descriptions. When he says "просто зафиксируй / пока ничего не
  делай", only record it (PROGRESS → Known issues), do not start work. When he says "дай задачу", write a task file.
- Keep answers short and concrete; explain technical causes in one or two plain sentences, no jargon dumps.
- He likes being asked before larger decisions, with a recommended option.

## 2. What the lead does (and does not do)
- Writes task files `docs/tasks/T-NNN-*.md` (template in WORKFLOW.md), with concrete synthetic numbers and
  manual test steps. One task = one coding session. Sets status in PROGRESS.
- Reviews PRs: code against the task, CLAUDE.md rules, licences of new packages (transitive too), tests with
  concrete numbers, `SampleDataGenerator` extended for new entities, user guide EN + RU updated and consistent,
  no personal data. Then CI must be green on **linux**, **windows** and **changes** jobs.
- **Squash-merges** (REST, see §2 commands), then a small docs PR that updates PROGRESS
  (Current → Done with a one-line note, Known issues, Manual test log). Coding sessions never edit PROGRESS.
- Maintains ROADMAP, PROGRESS, WORKFLOW, UI_GUIDELINES, DATA_MODEL, ARCHITECTURE decision log, CLAUDE.md.
- **Who fixes what** (owner decisions 2026-10-24 and 2026-11-02, WORKFLOW.md): trivial PR blockers (CI build errors,
  merge conflicts) and real breakage on `main` → the lead fixes directly; **owner findings are collected and handed over
  together as one task** (not fixed one by one); small fixes after the owner's tests → the lead may start **helper agents, always
  `model: sonnet`** (never the lead's own model — "the worker is cheaper than the lead"); everything else → a task
  file for a session.
- The lead's own sandbox cannot restore NuGet packages → **CI is the only build and test** for the lead.
  Coding sessions can run `dotnet test HomeUtilities.Tests.slnf` (Linux) but not the Windows App target.

### Practical commands
- Repo clone: `/home/claude/homeutilities` (the session's cwd `/home/claude` itself is not a git repo).
- `gh` works only through the **REST API** in these sessions (GraphQL is blocked, so `gh pr create/merge/checks`
  fail). Create a PR: `gh api repos/gromichek/HomeUtilities/pulls -f title=… -f head=<branch> -f base=main
  -F body=@body.md`; squash-merge: `gh api -X PUT repos/gromichek/HomeUtilities/pulls/<n>/merge
  -f merge_method=squash`. Deleting remote branches through the API is blocked by the proxy — leave them
  (the owner can clean up on GitHub).
- CI status: `gh api repos/gromichek/HomeUtilities/commits/<sha>/check-runs`; failed tests/compiler errors as annotations:
  `gh api repos/gromichek/HomeUtilities/check-runs/<id>/annotations` (written by `report_trx.py`).
- Code PR CI ≈ 4 min; docs-only PRs (`docs/**`, `*.md`) skip the builds.
- **Helper worktree:** `git worktree add .claude/worktrees/<name> -b fix/<name> origin/main` inside the repo
  (`.claude/worktrees/` is git-ignored — never commit it; a gitlink slipped in once, removed in #77). Give the
  helper the absolute worktree path, the task text and "follow CLAUDE.md, push the branch, open a PR".
  After merging: `git worktree remove …` and delete the local branch.
- **resx conflicts:** `.gitattributes` has `*.resx merge=union`, but GitHub's web merge ignores it. Resolve
  locally: merge `origin/main` into the PR branch, keep **both** sides, check for duplicate keys, push.
- **Parallel PRs** often break each other (missing `using`, new constructor arguments, lost
  `[ObservableProperty]` attribute after a merge) — check the merge result, not only each PR alone.
- **Flaky performance tests:** limits must catch gross slowdowns only (CI machines vary). Current limits:
  `LargeDataTests` 5 s, `ListPerformanceTests` 3 s.
- Wait for **all** checks (incl. windows) before merging — once a PR was merged before the Windows job ended.
- Commit/PR attribution lines are given by the environment; PR bodies from a file (`-F body=@file`).

## 3. Standing owner decisions (keep them in every task)
| Date | Decision |
|---|---|
| 2026-10-19 | .NET MAUI (.NET 10); Android mandatory, Windows (unpackaged), Android tablet; iOS later (T-033). |
| 2026-10-19 | Public repository → **no personal data** in the repo (names, addresses, account/customer numbers, meter serials, IBANs, logins, real bills, the owner's Excel workbook). Examples and fixtures are invented. |
| 2026-10-19 | Supplier portal passwords are never stored; links open in the system browser. |
| 2026-10-19 | UI languages EN + RU (extensible); all UI text in `.resx`. |
| 2026-10-19 | Bills entered as a total, lines optional; the app compares with its own calculation. |
| 2026-10-20 | Startup order rules (CLAUDE.md) after the two startup crashes. |
| 2026-10-23 | Stay in the editor after Save (no auto-close). |
| 2026-10-24 | Fix delegation as in §2; helpers only on Sonnet. |
| 2026-10-24 | Bilingual **user guide** `docs/user-guide/en.md` + `ru.md`, updated by every task with visible changes; shown in the app (Help, "?" opens the section). Diagrams: `.mmd` → `.svg` via `scripts/render-guide-diagrams.sh`. |
| 2026-10-24 | Every task with new entities extends `SampleDataGenerator` (Debug sample data is the owner's test bed). |
| 2026-10-24 | Menu always opens the section root; unsaved-changes dialog on every exit (menu, Back, window ✕). |
| 2026-10-25 | Only **free, permissive open-source** dependencies (MIT/Apache/BSD/MS-PL), transitive ones too (one exception, see 2026-11-02). `SixLabors.*` stays at 1.x. Charts are drawn with Microsoft.Maui.Graphics; Excel via ClosedXML. |
| 2026-10-25 | VAT is computed from the **rounded net**. |
| 2026-10-26 | VAT on the bill total by default (`Contract.VatCalculation = OnTotal`, PerLine optional) — matches his heating bill. |
| 2026-10-26 | Quantity from the bill (heating) with an optional **line amount from the bill** (the supplier multiplies the unrounded quantity, so 0.233 × price ≠ printed amount). |
| 2026-10-26 | Bills and Payments have a period filter: all years / year / month. |
| 2026-10-29 | Choice dialogs per UI_GUIDELINES §3a (title top-left, mark before text, Cancel/OK bottom-right, full screen on phones). No animated spinners — text "Calculating…/Loading…". |
| 2026-10-29 | **Reminders:** Android with minimal battery use — no foreground service, no exact alarms, no periodic background work; Windows: an in-app summary when the app opens is enough. |
| 2026-10-29 | A later phase does memory and battery optimisation (T-028b) and a real-device polish pass (T-028a); the owner collects findings for T-028a first. |
| 2026-10-29 | Tariff components get **no validity dates** (old imported data is for information). |
| 2026-10-29 | A month is equalized iff an equalized plan covers it; months before the first plan are "by consumption". Equalized months still count the real (tariff) cost in reports. |
| 2026-10-29 | Export "like my workbook" (T-027a) — one sheet per contract from the import profile. |
| 2026-10-30 | Closing the remainder of a bill **without a payment** is not planned. Workaround: such months are treated as "by consumption" (plan starts later). |
| 2026-10-30 | Meter–contract links start at the meter's installation (not "today"); link dates are editable; repair under Settings → Imports. |
| 2026-10-31 | Reminders: **no quiet hours** — the configured time of day is used exactly. Inexact alarms (≈1 min late) are fine. |
| 2026-11-01 | A window **lower than 480 dp** (phone in landscape) uses the phone layout (single pane, ✓ Save at the top), whatever its width (T-028a). |
| 2026-11-01 | **One content pane everywhere** (variant A): no list + editor split on tablet/Windows; editors are pages with ✓ at the top on every device; lists in 2–3 columns on wide windows; period filter as a drop-down (T-028f). Owner tests speed only in **Release** builds. |
| 2026-11-02 | Owner registered the Google Cloud project (Drive API, consent screen External + In production, scopes openid/email/drive.appdata, Desktop client, Android client with the debug-keystore SHA-1). Permanent signing key planned as T-034 (with the real app icon). |
| 2026-11-03 | Restore / JSON import / delete-all switch sync off on that device; re-joining offers "replace this device's data with the cloud" or "replace the cloud data with this device's data" (C9). |
| 2026-11-02 | Sync first join on a device with data: **replace this device's data with the cloud data** (backup first) is the recommended, preselected choice; merge stays possible with a duplicate warning (T-031). |
| 2026-11-04 | Google OAuth app goes **In production**: branch `gh-pages` (only `index.html`, `privacy.html`, `.nojekyll`, **no personal data** — owner) serves `https://gromichek.github.io/HomeUtilities/` and `/privacy.html`; Branding: home page + privacy link + authorized domain `gromichek.github.io`, no logo (a logo triggers verification). Pages enabling via API is blocked by the proxy — the owner enables it in the repo settings. |
| 2026-11-02 | **Licence exception:** Google Play services on Android (MIT bindings `Xamarin.GooglePlayServices.*`) only for Google sign-in (T-030). README and CLAUDE.md updated. |
| 2026-11-02 | Sync storage replaceable (`ISyncStorage`); Google Drive first; one provider per user; OneDrive/Dropbox/WebDAV later if needed (T-032a). |
| 2026-11-05 | iOS dropped (no Mac); Windows + Android only. Second cloud provider postponed (OneDrive declined: needs an Azure tenant; Dropbox possible later). Contract templates (T-025b) dropped. |
| 2026-11-05 | UI_GUIDELINES revision 1 (UI review): date lists one column; compact-by-height Android only; Delete only as red button at the end of the form; single delete with Undo snackbar instead of a confirmation — snackbar ≥ 56 dp, action ≥ 48 dp (owner: easy to hit); Material icons on both platforms. Review split into T-036a/b/c. |
| 2026-11-07 | T-039 (performance: editors off the UI thread, grid arrange coalescing, Windows photos, ReadyToRun) reverted — the previous version felt smoother to the owner. New performance work only in small steps the owner tests one by one. |
| 2026-11-09 | Performance audit 2026-11-09 accepted with lead notes: speed stays as it is (owner), only defects fixed in small steps — T-041 robustness, T-042 photos; M-2 not reproduced; R-3 deferred; no `MediaPickerOptions` switch. |
| 2026-11-09 | Android landscape keyboard: no full-screen (extract) keyboard only for **number** fields (decimal separator was dropped there); text fields keep the standard big keyboard (owner). Flag set in `FieldBorder` after MAUI's mappings + focus guard (#289, #290). Number fields accept both `.` and `,` on Android (own key listener, #295) — `DecimalInput` parses both. |
| 2026-11-10 | **Price date = first day of the service month for every tariff line** (meter lines no longer by end reading date): the owner's supplier bills price all lines of a bill by the service month (T-045, DATA_MODEL §5). After T-045 the lead corrects the owner's backup (rate dates of the heating contract, 44 duplicate hot-water readings from the Siltums import, heating window 25 – 28) — the backup is personal data: scratchpad only, never in the repo. |
| 2026-11-14 | **Charges screen = month of payment** (owner): each contract shows its service month by its billing timing (after the period / in the service month / in advance); reports, Overview and bills stay by service month (T-054). |
| 2026-11-14 | **PDF bill layouts are user data** (owner): stored only in the database (JSON file written by the lead from the owner's PDFs, imported in the app), never in the public repository — supplier names would reveal the owner's town. The owner's PDFs stay in the lead's scratchpad; real-PDF tests only in the git-ignored `tests/LocalData/`. Staying on public GitHub (CI minutes; private repo would exceed the free quota) (T-055). |
| 2026-12-29 | **Coding sessions move to the owner's PC** (a second clone, GitHub stays for PRs, CI and history) so they can start the app and check the UI. **Not before T-059** (test mode) is merged and tested: the database is shared by all builds. Speed findings of the lead's code review, not measured yet, one PR each: (1) `ContractEditViewModel` loads everything in `LoadAsync` and again in `OnAppearingAsync`, reading all bills of the contract 3-4 times per pass; (2) `OverviewPage` builds the cards for compact and wide; (3) `ItemsSync` replaces unchanged rows; (4) Charges builds the details of collapsed cards; (5) two image buttons per bill row, at most one visible. Do not repeat T-039. Order agreed so far: test mode, move, measure, then 1 and 2. |
| 2026-12-29 | **Sessions check their work themselves** (owner): run the test app, go through the steps, take and look at screenshots; he grants the accesses they ask for. He gets at most 3 short steps, only what a session cannot do (real data, phone, sync, feel). |
| 2026-12-29 | **Speed work by numbers** (T-060): order T-061 (section pages stay) → T-062 (contract reads once) → ReadyToRun for the Windows release (start −1.4 s, larger files; **owner agreed 2026-12-29**, switched on in `publish-release.ps1`; it was part of the reverted T-039 but never tested alone). Findings 2–5 of the code review could not be priced; look again after T-061 / T-062. |
| 2026-12-30 | **The techniques of T-039 may be tried again** (owner: the sessions can now see and measure the app), only in T-066 part 3: each alone first, then combined, in a PR of its own that can be reverted. The effects that made him revert it stay forbidden (page seen incomplete, tap without reaction, double opening). |
| 2026-12-30 | **Result of T-066:** the markup suspects of the lead (shared card outline, grid rebuilds) were measured and cost nothing noticeable; do not try them again. The T-039 techniques were tried with numbers and not merged. After T-068 the remaining time is the price of native controls: further speed only with fewer elements per screen. The page transition on Windows (about 200 ms) **stays**, owner's decision. |
| 2026-11-02 | **Do not fix findings one by one.** Collect the owner's findings (PROGRESS "Collected for the next session task") and hand them over together as one task file for a session. Only real breakage (crash, data loss, app unusable) is fixed at once. |

## 4. The owner's data (private — never in the repo)
- He keeps ~20 years (2004–2026) of history in an Excel workbook: one sheet per supplier, one row per month,
  3 properties, ~15 contracts. The lead analysed it locally only; task files use invented numbers of the same
  shape. Never copy values, names, serials or the file itself into the repo, an artifact or a PR.
- Meaning of the date column differs per sheet (details in T-027): water = reading date (1st → previous month in
  early years, later the 26th with a window 25–28); heating = 1st of the month after the service month;
  electricity = 1st = readings of the previous month; fixed-amount sheets = payment date on the 2nd for the
  previous month; internet became prepaid in 2023 (first prepaid row = two months + connection fee).
- Meter replacements (≈6 per position) appear in four patterns (T-027 §Background).
- Advice already given to him: set the **reading window 28–5** on the gas and electricity contracts (readings
  on the 1st belong to the previous month), use the meter-link repair, re-import gas after fixing plans.
- He also shared a real heating bill (PDF) — used only to verify the T-020a rules; never commit it.

## 5. Current state (2026-11-04)
- Merged up to **T-032b** (#217: restore of any older copy on a syncing device → re-join with both replace directions;
  three first-join choices; readable choice dialog) on top of T-032 (#213). Owner tests OK; snackbar fix #220 (host was never visible since T-019) OK.
- Google OAuth app is **In production** (branding pages on `gh-pages`). The owner keeps a personal step-by-step Google
  Cloud registration guide (a Claude doc, Russian) — not in the repo.
- Next: T-034 release identity (permanent key + its SHA-1 as a new Android client, real icon, house notification icon);
  T-035 release builds / Windows installer (Ready).
- Phone Android 16, tablet Android 13.

## 6. Next steps (ROADMAP)
1. **T-034** merged (#222) and tested OK (2026-11-05): the owner's builds use his own key; no open task. Next by the
   **T-035** merged (#227) and tested OK; releases via `scripts/publish-release.ps1` (docs/RELEASE.md). UI review 2026-11-05 done (review/ui-2026-11-05 branch → `docs/UI_REVIEW_2026-11-05.md`); UI_GUIDELINES revision 1
   adopted with the owner's decisions; T-036a tested OK; T-036b (#258) and T-037a (#260) merged and tested OK 2026-11-06; T-036c merged (#263) and tested OK — the UI review 2026-11-05 is complete. The ROADMAP is done except the postponed
   T-032a; T-038 merged and tested. T-039 (#273, #275) **reverted** in #278 by the owner's decision (felt jerkier); **T-040 guide review merged (#277)**, owner test pending (lead audit 2026-11-07: editors await SQLite on the UI
   thread — Microsoft.Data.Sqlite async is synchronous; WinUI decodes full-size thumbnails). Owner fills real data; next tasks
   come from his findings (scope in ROADMAP). R-21 confirmed by the owner: catalog
   lists show one column on Windows (`ListColumns` broken there) → T-036b. Old branches deleted by the owner. **T-037** (database clean-up) merged (#248), owner test pending —
   the owner fills data on one device, cleans, then brings it to the others (backup restore or sync replace). iOS (T-033) and contract templates
   (T-025b) dropped; second cloud (T-032a) postponed. T-032b and the snackbar fix (#220) passed the owner's tests.
3. **T-032a** postponed (Dropbox possible later; OneDrive declined — needs an Azure tenant).
5. ~~T-033 iOS~~, ~~T-025b~~ dropped (owner, 2026-11-05).
6. Collected owner findings go into one batch task when the owner asks (PROGRESS "Collected …").

## 7. Pitfalls learned (details in UI_GUIDELINES §6a and PROGRESS)
- **Read the framework source/issues before guessing** (owner, 2026-11-02): three blind theme workarounds failed; the real
  cause (unpackaged Windows `FontImageSource` needs a bundled font file) was found in MAUI's `FontImageSourceService.Windows.cs`.
  The MAUI repo can be sparse-cloned from GitHub in the sandbox (`git sparse-checkout`); raw.githubusercontent is blocked.
- Shell re-applies plain query dictionaries on Back → editors must apply a query once (`EditorPageBase._queryApplied`).
- Never sync-over-async on the UI thread (restore deadlock #66) — use `Task.Run(...).GetAwaiter().GetResult()` where
  a synchronous call is unavoidable at startup.
- Windows: CommunityToolkit Toast unsupported in unpackaged apps → the in-app snackbar (`ISnackbarService`).
- Selection highlight needs an explicit base stroke; FlexLayout clips items on Android; `MaximumHeightRequest` in a
  `*` row centres lists on Android.
- Ambiguous types on Windows builds (`Window`, `Grid.SetRow`) — CI windows job catches them, the lead's sandbox cannot.
- Android "boxes instead of icons" = stale local build (Clean, delete bin/obj, or fresh clone) — WORKFLOW.md.
- Long lists: never create more than ~100 row views at once; load off the UI thread.
