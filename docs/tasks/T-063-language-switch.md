# T-063: Changing the language changes every screen at once
Phase: 9 · Depends on: T-061 (#361) · Size: S · 2026-12-29 · Runs on the owner's PC

## Why
Found in T-061, older than it: after switching the language in Settings, the menu changes but sections opened later still show the old language until the app is
restarted. With the kept section pages a section now shows a mix of both languages.

Likely cause (prove it first): `LanguageService.Apply` sets `CultureInfo.CurrentCulture` / `CurrentUICulture`, which belong to the running async flow. `SetLanguage` is
called from inside an async command, so the UI thread keeps the old culture when the command ends. `DefaultThreadCurrent(UI)Culture` does not help, because the constructor
already set the culture of the UI thread explicitly at start.

## Scope — do
1. Reproduce it in the test app and prove the cause (culture of the UI thread before, inside and after the command).
2. After a switch the UI thread itself, and everything started from it later, uses the new culture: texts, numbers, dates, month names, plural forms, sorting, background
   loads, reports. For example set it from a plain dispatcher callback and send `LanguageChangedMessage` only after that. One place (`LanguageService`), no
   culture arguments added all over the code. The start order stays: the saved language is applied before anything reads a text (CLAUDE.md, "App startup order").
3. Sections already visited (kept pages, T-061) are completely in the new language when shown again: titles, rows, filters, summaries, charts, Help text. Typed but
   unsaved input stays.

## Not in this task
New languages, translations, any other behaviour of the sections.

## Tests
What can be tested without the App project, e.g. a view model that was loaded in one language and gets the message shows rows and numbers in the other one
(1 234,56 / 1,234.56). Existing tests stay green.

## Check it yourself (CLAUDE.md)
Test app, `-Data sample`: visit all 10 sections in Russian, switch to English, visit all again **without a restart**, open a bill, a contract, a report and a choice dialog; switch
back to Russian and repeat. Look for every leftover text, number and date of the other language. Screenshots of each section. Then restart: the language is kept.
The same on the Android emulator (`HomeUtilitiesTest`, T-064) when T-064 is merged; otherwise list Android under "Not checked".

## Acceptance criteria
Tests green, zero warnings, CI green on both platforms; no leftover of the old language in the check above. User guide only if it says that a restart is needed. If `gh` is not
available: push and save the PR text as `.testdata\reports\T-063.md`.

## Manual test steps for the owner
1. Phone: Settings → language → English, open two or three sections, switch back to Russian: no mixed texts.
