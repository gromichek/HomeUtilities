# T-066: What the markup costs — measure, then keep only what helps
Phase: 9 · Depends on: T-062 (#372), T-067 merged · Size: M · Owner 2026-12-30 · Runs on the owner's PC

## Why
After T-062 the database is not the reason for slow screens: the heaviest queries of a contract take about 1–3 ms in SQLite, a section shown again runs 0 SQL and still needs 50–230 ms, and the meter editor (9 commands,
little data) needs about 200 ms. The rest is building and laying out the screen. The owner asked how much of it is our markup. The lead's review of the XAML (2026-12-30):

- Not the problem here: no `CollectionView` inside a `ScrollView` on the big pages, no `Shadow`, no `FlexLayout`, compiled bindings, hardly any layout with a single child.
- **Suspect 1, shared card outline.** `SectionCard` / `ListCard` set `StrokeShape` in a `Style`, so (to be confirmed) all cards share one shape object. In the MAUI source every `Border` adds it as
  its logical child and listens to it: when one card gets its `BindingContext`, the shape changes and **every** card using it raises `StrokeShape` again. The work would grow with the square of the number of cards, and since T-061
  the pages of all sections stay alive. Same pattern as dotnet/maui #18925.
- **Suspect 2, `AdaptiveFieldGrid.Arrange`** clears and rebuilds all rows and columns for every added child and every `IsVisible` change: n children = n rebuilds, again while the data arrives.
- **Suspect 3, hidden parts are built too.** `ContractEditPage` has about 260 elements and 52 `IsVisible` bindings, `BillEditView` about 230 and 62. A hidden element is not laid out but still created with its native control.
- **Suspect 4, page transition** of Shell on Windows: may be part of the constant ~200 ms of every editor.
- **Option:** `MauiXamlInflator=SourceGen` (Microsoft: inflation about 25 % faster in Release; default today is XamlC).

**The techniques of T-039 are allowed again (owner 2026-12-30), its effects are not.** T-039 changed many things at once, without numbers and without anybody seeing the screen, and was reverted because the app felt jerkier. Read its
row in PROGRESS and `docs/PERF_AUDIT_2026-11-09.md` first. What must never be seen again, whatever the technique:
- a page that appears empty or half filled and is completed afterwards, or whose fields jump after the first frame;
- a tap without a reaction: if the page comes later than about 100 ms, the tapped row or button must show at once that it was pressed;
- a double tap that opens two editors;
- a field that loses typed input, or a save that can run twice.

**First priority: opening a contract from the property page** (owner 2026-12-30: the delay he feels most). When time or numbers force a choice, choose for this step.

## Before you start (from T-067, 2026-12-30)
- **Confirm the crash fix #378 on `HomeUtilitiesTest`:** open a contract, go back, switch the system to dark and back, also after several editors. If the app still dies, fix it in a small PR of its own first (stack trace in the PR).
- **Contracts became slower with T-067:** equalized contract warm 499 / 530 ms before (`b68681e`), 696 / 599 ms after. Part 1 explains it first: `PressFeedback.Attach` (on Windows eight event subscriptions per row and a background brush), the extra row grid, the
  chevron label. Ideas: attach the drawing parts only at the first hover or press. The effect itself and the chevrons stay. The result must be at least as fast as before T-067.

## Scope — do
### Part 1: measure (no change of the app's behaviour)
1. For the contract with most bills, the bill with lines and the meter editor, cold and warm, split the time into: reading data · creating the page (constructor / `InitializeComponent`) · setting the `BindingContext` · native controls and first layout ·
   navigation / transition · rest. Test mode only (like `PerfRunner`); say how each part was taken and what cannot be separated. A `dotnet-trace` / Visual Studio profile of the warm step is welcome in addition.
2. Counters for the same steps and for Bills and Readings: `StrokeShape` notifications per card, calls of `Arrange`, elements and hidden elements in the visual tree. This confirms or refutes suspects 1–3.
3. **Smoothness, not only time.** The timing run did not exist when T-039 failed, and "ready" alone would not have shown the problem. For the contract, the bill and the meter editor also record the screen from the tap to the finished page
   (frame by frame: first reaction, first frame of the page, first **complete** frame), and on `HomeUtilitiesTest` (Release build) the frame statistics (`dumpsys gfxinfo`). The emulator only compares before / after, its absolute numbers say nothing about the phone.
### Part 2: one experiment per suspect, each **alone** against the same base, same data, 3 runs each
4. **E1** every card gets its own shape object (style or small `Border` subclass); **E2** `Arrange` once per batch: do nothing when the resulting rows, columns and cells are the same, and build once after the children are there (synchronously before the first
   measure, not posted to later); **E3** the largest rarely shown block of the contract and bill editor is created only when it is needed (as `CollapsibleCard` does), complete before the page appears; **E4** transition off, only to learn its price; **E5** SourceGen.
5. **Keep** an experiment only when the warm or cold *ready* or the longest block of at least one step gets better by **20 ms or 10 %** clearly outside the spread of the runs, no step gets worse, and nothing looks different. Revert the others. E4 is
   never kept in this task: report the number, the owner decides. If nothing helps, the result is the report alone; that is a valid result.

### Part 3: the T-039 techniques, first alone, then combined — **own branch and own PR** `task/T-066b-…` on top of part 2
6. **E6** arrange the grid once after all children and values are there, before the first frame. **E7** read the data off the UI thread **and show the page only when it is complete**, with an immediate reaction to the tap (a plain "load first, then open" without that
   reaction was rejected by the owner before). **E8** build what the first opening needs in advance, in small pieces while the app is idle (cold numbers only; report the extra memory and check that start and scrolling do not suffer).
7. Then the combinations that make sense from the numbers (at most three, e.g. E1 + E2 + E7), each against the base and against its best single part. A combination stays only when it beats that part.
8. Rule for keeping as in item 5, **plus** the four forbidden effects above checked in the recordings on Windows and the emulator, for: first and second opening, quick double tap, tap and at once Back, save, Undo. Part 3 is a proposal: the lead merges it separately and the
   owner decides on his phone; it must be possible to revert it without losing part 2. When part 1 shows that reading is only a small share, say so and leave E7 out.

## Not in this task
Redesign of screens, rewriting pages into other layouts, fewer cards, database, Overview cards, lists beyond E1, package updates.

## Tests
E2: unit-testable part (which cell each visible child gets, for 1–3 columns, `FullRow`, hidden children) as a pure function with tests that give the same result as today. Existing tests stay green.

## Check it yourself (CLAUDE.md)
For everything kept: screenshots before / after of the contract, bill, meter and payment editor, Bills, Readings and Charges (Russian, light and dark, wide and narrow window), Windows and `HomeUtilitiesTest`; show and hide fields that change the grid (one-off
bill, equalized contract, reading window); switch the theme with the page open. Tell the owner before the runs: **about 60–90 minutes in total, in blocks of at most 15 minutes**, he cannot use the PC during a block.

## Acceptance criteria
`docs/perf/T-066.md`: the split of part 1, the counters, a table with every experiment (also the reverted ones and the combinations) and one paragraph "what the time is made of". Tests green, zero warnings, CI green on both platforms. User guide n/a.
PR text as `.testdata\reports\T-066.md`, branch pushed.

## Manual test steps for the owner
1. After each of the two PRs, phone: open Bills, Readings and the biggest contract: looks as before, not slower. (Speed on the phone cannot be measured by the session.)
