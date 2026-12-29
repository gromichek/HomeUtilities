# T-059: Test mode — run the Windows app on separate data, without sync
Phase: 9 · Depends on: T-058 (#351) · Size: M · Owner 2026-12-29

## Why
Coding sessions will run on the owner's PC so that they can start the app and check the UI themselves. Today every build
uses the same database in `%LocalAppData%`, so a session would work in the owner's **real data** and sync would spread its
edits to all his devices. The app needs a mode with its own folder, invented data and no cloud. **Without test mode the app
must behave exactly as today**, on Windows and Android.

## Scope — do

### A. Switching it on (Windows only)
1. Environment variable **`HOMEUTILITIES_TEST_DATA`** = absolute path of a folder. An environment variable, not an
   argument, so a child process of the app stays in the mode. Unset → today's behaviour. The rule is one pure, tested
   function: value + "test-only build" (item 3) + real data folder → *normal* / *test (folder)* / *refuse (reason)*.
2. **Refuse to start, never fall back to the real data**, when the value is set but is empty, relative, or is the real data
   folder, lies inside it or contains it (compare normalized full paths, ignoring case and a trailing separator).
   Refusing = a line on stderr and in `%TEMP%\homeutilities-test-refused.log`, a non-zero exit code, no window, and nothing
   read or created in the real data folder.
3. **Test-only build:** when the git-ignored file `src/HomeUtilities.App/testonly.marker` exists at build time, the Windows
   build is marked (assembly metadata, like `DisplayVersion`) and **refuses to start without test mode**. The coding clone has
   this file, so an app started there by mistake (F5, double click) cannot open the real data.
   `scripts/publish-release.ps1` stops with a clear message when the marker exists.
4. Decide this **first** in `MauiProgram.CreateMauiApp`, before `AppPaths`, the error log, preferences or the pending restore
   are touched.

### B. Everything the app stores goes to the test folder
5. One place answers "where is my data" and is used by all of these (found by the lead; search for more and list them):
   - `AppPaths` (database, error log, restore, backups, attachments);
   - `DpapiSecretStore` (`secrets` folder);
   - `FileSystem.CacheDirectory` in `FileSaveService` and `BackupFileService`;
   - the `Documents\HomeUtilities` fallback of `FileSaveService`;
   - **preferences**: `PreferencesSettingsStore`, `LanguageService`, `ThemeService` use `Preferences.Default` directly. In
     test mode they use a JSON file in the test folder; in normal mode still `Preferences.Default` with the same keys, so no
     setting of the owner is lost.
   Native file dialogs stay as they are.

### C. No cloud
6. In test mode: `SyncSecrets` are not loaded (`GoogleOAuthOptions.Empty`), `ISyncStorage` is an implementation that throws
   and never opens a connection, and `App.StartSync` does not start the scheduler. This must also hold after a real backup, whose
   database says "sync on", was restored into the test folder. Settings → Sync shows the existing "not configured" state.

### D. Visible mark
7. The window title ends with ` — TEST` and a thin strip with the text **TEST** plus the folder is always visible at the top
   of the window (text in `.resx`, both languages; both themes). Neither exists in normal mode.

### E. Script `scripts/run-test-app.ps1`
8. Windows PowerShell 5.1 compatible. Parameters: `-DataFolder` (default `<repo>\.testdata\default`), `-Sample` (fill an **empty**
   test database with the existing `SampleDataGenerator` after start-up; does nothing when there are properties), `-Reset`
   (delete the test folder first), `-Configuration` (default `Release`), `-NoBuild`, `-Language ru|en`.
   - Builds the Windows target, sets the variables **for the started process only**, starts the app, prints its process id and
     the folder.
   - `-Reset` deletes only a folder that contains the marker file `.homeutilities-test-data`, which the app writes when it
     creates a test folder. Any other folder → error, nothing deleted.
   - `-Sample` and `-Language` travel as further `HOMEUTILITIES_TEST_*` variables, ignored outside test mode.
9. `.gitignore`: `.testdata/` and `testonly.marker`, with a comment.

## Not in this task
Android test mode, a large data set and timing measurements, UI automation, `AutomationId`s, any performance change, any other
change of screens. No new packages.

## Tests
- Mode rule, real folder `C:\Users\u\AppData\Local\App\Data`: unset + normal build → normal; unset + test-only build → refuse;
  `D:\t\a` → test; empty string, `t\a`, the real folder, the real folder in other case with a trailing `\`, its subfolder and
  its parent → refuse. Keep the rule in a project the Linux tests can run (plain strings, Windows rules, no file access).
- JSON preferences: round trip, remove, missing file, damaged file → defaults, no exception.
- The blocked storage throws on every member.
- Existing tests stay green.

## Acceptance criteria
`dotnet test HomeUtilities.Tests.slnf` green, zero warnings; CI green on both platforms. The PR lists **every** place that
reads or writes outside the program folder and says where it goes in test mode; anything not redirected is named. UI checklist
for the strip. User guide: n/a (developer feature). Describe the usage in the PR; the lead adds it to `docs/WORKFLOW.md`.
A cloud session cannot start the app: say what was not verified.

## Manual test steps for the owner (short)
1. Note the number of bills in the normal app and close it. Run `scripts\run-test-app.ps1 -Sample -Language ru` → window with
   **TEST**, invented properties, none of your data.
2. In the test app delete a bill and change the theme; close it. Open the normal app → same number of bills, same theme,
   sync works as before.
3. Run the script again without parameters → the test data and the changed theme are still there; Settings → Sync: not configured.
