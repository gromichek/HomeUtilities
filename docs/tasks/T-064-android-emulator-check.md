# T-064: Android emulator for the sessions, first check of T-061
Phase: 9 · Depends on: T-061 (#361) · Size: S · Owner 2026-12-29 · Runs on the owner's PC

## Why
The owner wants the sessions to check Android themselves. T-061 changed how the section pages live, and nobody has looked at it on Android.

## Safety — first
- **Own virtual device only**, name `HomeUtilitiesTest`. The owner has used other emulators with this app: they may hold his data and be connected to his Google
  account. Do not start, change, wipe or delete them.
- The app id is the same everywhere. **Every** `adb` command names the device: `adb -s emulator-NNNN …`, after `adb -s emulator-NNNN emu avd name` answered
  `HomeUtilitiesTest`. A phone or another emulator listed by `adb devices` is never touched. No plain `dotnet build -t:Run` without the device.
- No Google account in the emulator. The clone has no `secrets.json` and no `signing.props`; it stays that way.

## Scope — do
1. Find what is installed (Android SDK of Visual Studio / Android Studio, `emulator`, `avdmanager`, a system image, hardware acceleration). Missing pieces: ask the owner
   before downloading, with name and size.
2. Create the device: phone, about 400 × 900 dp, a current API level the app supports, Russian system language.
3. Script **`scripts/run-test-android.ps1`** (Windows PowerShell 5.1): starts `HomeUtilitiesTest` when it is not running, builds **Debug** for Android in this clone, installs and starts
   the app on exactly that device, prints its serial. Refuses when the clone has no `testonly.marker`. Parameters: `-NoBuild`, `-Reset` (clears the app data on this device
   only), `-Screenshot <file>` (saves the screen of this device; binary-safe in PowerShell 5.1). Data: the sample data button that debug builds have in Settings.
4. **Check T-061 on it**, portrait and landscape, Russian:
   - all 10 sections, one after another, twice: right content, scroll position kept, no crash, no visibly slower switch;
   - Readings: type a value, leave through the menu **and** with the Back button; "Don't save" → the field is empty on return; the same with a photo from the gallery;
     "Stay" → the value is still there;
   - save a bill and a payment, delete + Undo, mark as paid on the Overview: the sections visited before show the new state;
   - Overview → bills of a property, then Bills from the menu; "?" on Bills opens the chapter about bills;
   - rotate while a section is hidden; dark theme; app to the background and back;
   - `adb logcat` of the app process and the error log in Settings: no exceptions.
5. Defects caused by T-061: fix them in this task with a test when possible. Older defects: list them in the report.

## Not in this task
UI test frameworks, a CI emulator, timing on Android (an emulator says nothing about the phone), the language switch (T-063).

## Acceptance criteria
The script works from a cold start and with the emulator running; the check above is done with screenshots in `.testdata\screenshots\T-064\`; tests and CI green when code was changed.
PR text saved as `.testdata\reports\T-064.md` (no `gh`), branch pushed. Stop only the emulator you started.

## Manual test steps for the owner
None. He grants the accesses the session asks for.
