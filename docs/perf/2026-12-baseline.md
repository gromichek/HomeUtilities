# Performance baseline, December 2026 (T-060)

Numbers recorded **before** any speed fix, on commit `8d0770e`. Compare later runs only with runs made the same way on the same PC.

## Setup

- PC: Intel Core i5-8600K, 16 GB RAM, Windows 11. Window 1440 x 753, display scale 100 %, language and theme of a new test folder.
- Data (`-Data large`): 3 properties, 7 contracts, 1 890 bills (567 bill lines), 1 888 payments, 4 meters, 1 350 readings,
  136 tariff rates. No attachments, no stored calculation snapshots on the bills.
- 9 runs with `-Perf -Repeat 5`: three of each build, alternating publish and ReadyToRun; the three normal-build runs followed
  after them. No step failed.

```powershell
scripts/run-test-app.ps1 -DataFolder .testdata/perf -Data large -Perf -Repeat 5
```

**How to read:** *cold* is the first run of a step, *warm* the median of the other four. A cell `a (b–c)` is the median of the
three runs with the lowest and highest. *Ready* runs from just before the action until the page is loaded and two frames were
rendered. *Block* is the longest time the UI thread did not answer. SQL and context counts were identical in all 9 runs.

## Release build

Process start to first Overview: **3815 ms** (runs: 3928, 3815, 3808).

| Step | Cold ready ms | Warm ready ms | Cold block ms | Warm block ms | SQL cold / warm | Contexts cold / warm |
|---|---:|---:|---:|---:|---:|---:|
| Overview (back to it) | 454 (431–482) | 466 (429–476) | 182 | 152 | 39 / 39 | 4 / 4 |
| Bills | 538 (537–541) | 400 (392–435) | 238 | 217 | 10 / 10 | 7 / 7 |
| Payments | 272 (243–286) | 268 (238–273) | 127 | 143 | 7 / 7 | 4 / 4 |
| Readings | 359 (354–363) | 215 (210–225) | 124 | 86 | 13 / 13 | 10 / 10 |
| Charges | 372 (355–627) | 242 (238–250) | 109 | 60 | 25 / 25 | 10 / 10 |
| Charges, next month | 158 (144–386) | 132 (102–133) | 15 | 12 | 16 / 16 | 5 / 5 |
| Reports | 626 (620–678) | 528 (519–557) | 185 | 168 | 14 / 14 | 1 / 1 |
| Properties | 123 (109–206) | 98 (86–103) | 56 | 41 | 2 / 2 | 1 / 1 |
| Contract with most bills | 766 (764–781) | 612 (599–620) | 585 | 367 | 61 / 61 | 34 / 34 |
| Equalized contract | 1175 (849–1260) | 762 (760–854) | 954 | 553 | 91 / 91 | 38 / 38 |
| Bill with lines | 627 (613–642) | 440 (418–447) | 463 | 205 | 26 / 26 | 11 / 11 |
| Payment | 458 (410–506) | 347 (307–358) | 304 | 216 | 9 / 9 | 5 / 5 |
| Meter | 313 (304–369) | 259 (243–321) | 215 | 132 | 9 / 9 | 5 / 5 |
| Save a bill unchanged, back to the list | 835 (823–845) | 498 (495–512) | 321 | 112 | 16 / 16 | 10 / 10 |
| Save a changed comment, back to the list | 677 (601–817) | 796 (709–817) | 221 | 330 | 28 / 28 | 17 / 17 |

## Published builds: ReadyToRun off and on

Both are self-contained `win-x64` publish outputs with the arguments of `publish-release.ps1`, differing only in
`PublishReadyToRun`. The script itself (ReadyToRun off) was not changed. Medians of three runs, ms.

| Step | Cold ready: publish | Cold ready: ReadyToRun | Warm ready: publish | Warm ready: ReadyToRun |
|---|---:|---:|---:|---:|
| Process start to first Overview | 3788 | 2355 | | |
| Overview (back to it) | 462 | 439 | 478 | 450 |
| Bills | 564 | 485 | 399 | 449 |
| Payments | 296 | 249 | 244 | 247 |
| Readings | 410 | 313 | 222 | 210 |
| Charges | 370 | 297 | 245 | 228 |
| Charges, next month | 144 | 134 | 137 | 138 |
| Reports | 871 | 600 | 550 | 719 |
| Properties | 167 | 154 | 95 | 93 |
| Contract with most bills | 780 | 694 | 613 | 608 |
| Equalized contract | 844 | 808 | 816 | 791 |
| Bill with lines | 640 | 467 | 428 | 413 |
| Payment | 467 | 414 | 337 | 344 |
| Meter | 419 | 280 | 228 | 235 |
| Save a bill unchanged, back to the list | 771 | 736 | 509 | 516 |
| Save a changed comment, back to the list | 888 | 658 | 680 | 670 |

- Start: ReadyToRun saves about **1432 ms** (3788 → 2355).
  The first launch of each new build was slower (publish 6226 ms, ReadyToRun 3090 ms) than the later two.
- Cold steps are mostly faster with ReadyToRun; warm steps are about the same. Exceptions: warm **Reports** (and, less, **Bills**) were slower with
  ReadyToRun than the publish medians. The cause was not examined.
- App DLL size: 4.5 MB → 14.4 MB.

## What the numbers say

The five findings of the lead's code review (LEAD_HANDOVER, 2026-12-29):

1. **Contract editor loads everything twice — confirmed.** `OnAppearingAsync` repeats the tariff, bills, equalized and tax loads
   that `LoadAsync` just did, and opening a contract takes 61 SQL commands / 34 contexts (equalized: 91 / 38), far more than any
   other editor (9–26 / 5–11). It also has the longest UI blocks. How much of this the second pass costs was not measured
   separately, nor how often the bills are read within one pass.
2. **Overview builds the cards for compact and wide — not measurable** by this run. The XAML does contain both sets (one of them
   hidden); the run has no way to price one set.
3. **`ItemsSync` replaces unchanged rows — not measurable.** The code assigns every row that has the same key; no step isolates
   the row updates from the rest of a reload.
4. **Charges builds the details of collapsed cards — not measurable** at this window size: in the wide layout the cards are
   expanded. The details are hidden with `IsVisible`, so they are built either way.
5. **Two image buttons per bill row — not measurable.** The row template contains both; no step isolates their cost.

Also seen, not in the list:

- **Every switch to a menu section builds a new page and view model** (seen during development: different object each visit), so
  the reload gate of T-028h does not skip anything on a section switch: warm SQL counts equal the cold ones in every section
  (Overview 39, Charges 25, Reports 14, Readings 13, Bills 10).
- A large part of the time is cold code: for most steps cold is well above warm, and the start drops with ReadyToRun.
- The equalized contract is the slowest step to open when warm (about 0.8 s, about 0.55 s of it one UI block).

## Limits of the method

- The steps call the same commands as the screens, without mouse input; click handling and pressed-state animations are not included.
- "Overview (back to it)" is never really cold: the Overview was already shown at start.
- A step ends after two frames once nothing is loading; work started later without blocking the UI thread is not in *ready ms*.
- The counters add a little overhead, the same in every run.
