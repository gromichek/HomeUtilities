# T-066: What the markup costs — measure, then keep only what helps
Phase: 9 · Depends on: T-062 (#372) · Size: M · Owner 2026-12-30 · Runs on the owner's PC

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

**T-039 must not come back:** no off-thread editors, no preloading, no layout coalescing, no page that appears empty and fills afterwards.

## Scope — do
### Part 1: measure (no change of the app's behaviour)
1. For the contract with most bills, the bill with lines and the meter editor, cold and warm, split the time into: reading data · creating the page (constructor / `InitializeComponent`) · setting the `BindingContext` · native controls and first layout ·
   navigation / transition · rest. Test mode only (like `PerfRunner`); say how each part was taken and what cannot be separated. A `dotnet-trace` / Visual Studio profile of the warm step is welcome in addition.
2. Counters for the same steps and for Bills and Readings: `StrokeShape` notifications per card, calls of `Arrange`, elements and hidden elements in the visual tree. This confirms or refutes suspects 1–3.
### Part 2: one experiment per suspect, each **alone** against the same base, same data, 3 runs each
3. **E1** every card gets its own shape object (style or small `Border` subclass); **E2** `Arrange` once per batch: do nothing when the resulting rows, columns and cells are the same, and build once after the children are there (synchronously before the first
   measure, not posted to later); **E3** the largest rarely shown block of the contract and bill editor is created only when it is needed (as `CollapsibleCard` does), complete before the page appears; **E4** transition off, only to learn its price; **E5** SourceGen.
4. **Keep** an experiment only when the warm or cold *ready* or the longest block of at least one step gets better by **20 ms or 10 %** clearly outside the spread of the runs, no step gets worse, and nothing looks different. Revert the others. E4 is
   never kept in this task: report the number, the owner decides. If nothing helps, the result is the report alone; that is a valid result.

## Not in this task
Redesign of screens, rewriting pages into other layouts, fewer cards, database, Overview cards, lists beyond E1, package updates.

## Tests
E2: unit-testable part (which cell each visible child gets, for 1–3 columns, `FullRow`, hidden children) as a pure function with tests that give the same result as today. Existing tests stay green.

## Check it yourself (CLAUDE.md)
For everything kept: screenshots before / after of the contract, bill, meter and payment editor, Bills, Readings and Charges (Russian, light and dark, wide and narrow window), Windows and `HomeUtilitiesTest`; show and hide fields that change the grid (one-off
bill, equalized contract, reading window); switch the theme with the page open. Tell the owner before the runs: **about 30–40 minutes in total, in blocks**, he cannot use the PC during a block.

## Acceptance criteria
`docs/perf/T-066.md`: the split of part 1, the counters, a table with every experiment (also the reverted ones) and one paragraph "what the time is made of". Tests green, zero warnings, CI green on both platforms. User guide n/a.
PR text as `.testdata\reports\T-066.md`, branch pushed.

## Manual test steps for the owner
1. Phone: open Bills, Readings and the biggest contract: looks as before, not slower. (Speed on the phone cannot be measured by the session.)
