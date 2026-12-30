# T-067: Every tappable row shows at once that it was pressed
Phase: 9 · Depends on: — · Size: S–M · Owner 2026-12-30 · Runs on the owner's PC · **Do it before T-066**

## Why
Owner: the longest delay is felt when he taps a **contract**, "sometimes it is not clear whether I pressed it or not". Checked in the code: tappable rows and cards are layouts with a `TapGestureRecognizer` (about 30 XAML files) and **none** has a pressed state; only
buttons have one. A contract row also has no chevron (UI_GUIDELINES §3: a row that opens a page shows `IconChevron`) and no minimum height. After the tap `OpenContractEditorAsync` reads and builds on the UI thread, so for about half a second (longer on a phone)
nothing on the screen changes.

## Scope — do
1. **One reusable press effect** (attached property or `PlatformBehavior`, no new package) for every layout that is tapped as a whole:
   - Android: the native ripple of the theme (`selectableItemBackground` as foreground), clipped to the rounded corners of a card;
   - Windows: a light pressed and hover state, as list items have it.
   Readable in light and dark theme. It must not swallow the tap, block scrolling (a drag that starts on a row shows no lasting pressed state) or stop buttons, switches and text buttons inside the row from working on their own.
2. **Apply it** to all tappable rows and cards: lists (Properties, Suppliers, Bills, Payments, templates, categories, VAT rates), the rows in the editors (contracts, meters, tariff lines, bills, payments, links, choice fields), Overview, Charges, Readings, Settings, `CollapsibleCard`,
   the choice dialogs, the supplier account dialog. A selected row keeps its own look. A layout whose tap only does something small in place (expand) gets it too.
3. **The effect is visible before the work starts.** Where a tap opens an editor, the pressed state must be on the screen before the UI thread is busy: give the platform one frame before the load begins (measure it; at most about 30 ms may be added, once, in one common place, not per page). The page itself still opens complete, as
   today; no change of threads or of the load order. On Android the ripple should go on while the page is built; say whether it does.
4. **Contract and meter rows of the property:** `IconChevron` at the end, height ≥ 48 dp, the **whole** row tappable including the empty area right of the text, on both platforms. Check the same three points for the other rows of item 2 and list in the PR where you had to correct something.
5. A quick double tap opens one editor (as today), also with the short wait of item 3.

## Not in this task
Making the opening faster (T-066), spinners or skeletons, animations between pages, `CollectionView` changes, buttons.

## Tests
The common opening step of item 3: one editor for a double tap, order "pressed → load → navigate", an error in the load frees the row again. Existing tests stay green.

## Check it yourself (CLAUDE.md)
Windows and `HomeUtilitiesTest` (Release build): record the screen while tapping a contract, a meter, a bill, a supplier, a settings card and an Overview card: the pressed state is there in the first frames, before the new page. Tap in the empty right part of the row; scroll with the finger on a row; tap a button
inside a row; double tap; Back, then the row is not left highlighted (an old defect on Windows, UI_GUIDELINES history 2026-10-24). Light and dark, Russian. One `-Perf` run before and after (tell the owner, about 6 minutes): no step slower by more than the wait of item 3.

## Acceptance criteria
Tests green, zero warnings, CI green on both platforms; no tappable layout without the effect (say how you searched); UI_GUIDELINES text for "tappable rows: press effect" proposed in the PR; user guide n/a unless a picture shows the rows. PR text as `.testdata\reports\T-067.md`, branch pushed.

## Manual test steps for the owner
1. Phone: property → tap a contract, a meter; Bills → tap a bill: you see at once that it was pressed. Scroll the lists: nothing flickers.
