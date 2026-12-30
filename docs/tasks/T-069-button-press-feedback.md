# T-069: Buttons show that they were pressed
Phase: 9 · Depends on: T-067 (#377) · Size: S · Owner 2026-12-30 · Runs on the owner's PC

## Why
Owner: "the text «Кабинет» is not highlighted" when he taps it. T-067 gave rows and cards a press effect and left buttons out, because the lead assumed that buttons already have one. All styles except `PrimaryButton` and `FabButton` set `BackgroundColor="Transparent"`
(about 200 buttons: `TextButton`, `SecondaryButton`, `IconButton`, `DestructiveButton`, `DestructiveIconButton`). Probable cause, to be confirmed: MAUI replaces the native background, so on Android the ripple is missing or light on a light card, and on Windows the hover and pressed brushes
become the same transparent brush.

## Scope — do
1. **First look:** every button style × Windows and `HomeUtilitiesTest` × light and dark: normal, hover (Windows), pressed. A small table in the PR with what is visible today.
2. **Give every style a visible pressed state** (hover too on Windows), in one place: handler mapping or style, not per button. It should look like the effect of T-067 (same tones), rounded like the button; for text on a filled button (`PrimaryButton`, `FabButton`) a tone that is visible on the accent colour.
   - Android: do **not** use `native.Touch` / `PressFeedback.Enabled` on a `Button`: MAUI's button has its own touch listener. A button presses itself, so a ripple as foreground or a ripple colour on its background is enough. The effect must be visible for a short tap and go on while the next page is built.
   - Windows: keyboard focus ring and disabled look stay as they are.
3. **`TextButton`** ("Кабинет", "Отметить оплаченным", "Внести счёт", histories): it has no horizontal padding, so the effect would end exactly at the letters. Let the effect reach about 8 dp beyond the text on both sides **without moving the text**: it still lines up with the labels above it (R-07), and two text buttons side by side do not overlap.
   If that is not possible cleanly, the effect ends at the text; say so.
4. **A tap on a button that opens a page or dialog** shows the pressed state before the work starts, as rows do (`ShowPressedAsync` already runs in the common opening step; check that it is enough here).
5. Check the other things that are tapped and are neither a row nor a `Button`: toolbar icons, `ImageButton`, switches, the menu. Only list what has no effect; fix it when it is the same one-line cause.

## Not in this task
New colours, sizes or texts of buttons, other places for buttons.

## Tests
Existing tests stay green. Where the tones become shared resources, a contrast test like the one for the meter colours is welcome.

## Check it yourself (CLAUDE.md)
Windows (mouse: hover, hold, click; keyboard: Tab and Space) and `HomeUtilitiesTest`, Russian, light and dark: "Кабинет" in Charges, Bills and the bill editor; "Отметить оплаченным" with Undo; a secondary, a destructive, an icon, a primary and the round "+" button; buttons inside a tappable card (the card itself must not light up when its button is
pressed). Screenshots while the button is held. After Back no button stays highlighted. One `-Perf` run before and after (about 6 minutes, tell the owner): no step slower.

## Acceptance criteria
Tests green, zero warnings, CI green on both platforms; UI_GUIDELINES text for buttons proposed in the PR; user guide n/a. PR text as `.testdata\reports\T-069.md`, branch pushed.

## Manual test steps for the owner
1. Phone and PC: press «Кабинет», "＋" and an outlined button: each reacts at once.
