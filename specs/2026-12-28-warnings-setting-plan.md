# Warnings Setting Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let users turn off damage warnings, and move the settings to a JSON file that no version change can destroy.

**Architecture:** `SettingsFile<T>` reads and writes JSON instead of XML. A new `UserSettingsStore` in `app/core` decides between the JSON file, a one-time import of the old XML file, and defaults. The main window always records damage and checks the setting only when drawing.

**Tech Stack:** C#, .NET Framework 4.8, Windows Forms, Newtonsoft.Json 13.0.3, `XmlSerializer` for the import only, xUnit v2

**Spec:** `specs/2026-12-28-warnings-setting-design.md`

## Global Constraints

- Never write, rename or delete `UserSettings.xml`.
- `ShowWarnings` is on by default, including after an import and when missing from the JSON file.
- `app/core` does not reference `System.Windows.Forms`. All types use the `TIFPDFCounter` namespace.
- `pfc-tool.exe`, its protocol and all counts are unchanged.
- Never run a build of the app or an installer without first copying `%LocalAppData%\ProFile Counter` aside: the app writes to the user's real settings folder when it closes.
- Work on a new branch from `develop`. Do not commit `installer/download-warnings.md` or the `app/pfc-tool/mupdf` change, which were there before.

## Review Focus

- The old XML file is locked during the first start after an upgrade: the import is tried again next time. (Task 2)
- The JSON file has no page sizes, or null: the standard ones are used and nothing crashes. (Task 2)
- The user's page sizes are imported without the standard ones being added to them. (Task 2)
- The computer uses a comma as the decimal separator: page sizes and color threshold survive. (Task 1)
- Warnings are turned off with a damaged page selected: selection and scroll position stay, and turning them on again restores every mark. (Task 3, checked by hand because no tests cover the GUI)

---

### Task 1: Read and write settings as JSON

**Files:**
- Modify: `app/core/SettingsFile.cs`, `app/core/ProFileCounter.Core.csproj`
- Test: `app/tests/SettingsFileTests.cs`

**Interfaces:**
- Produces: `SettingsFile<T>` with its public members unchanged (`Load`, `Save`, `Unreadable`, `BackupPath`), now using JSON. A type keeps unknown settings by declaring `[JsonExtensionData] private IDictionary<string, JToken> unknown;`.

- [ ] **Step 1: Write the failing tests**

Change the file name in `SettingsFileTests` to `UserSettings.json`. Add to `Sample`: `bool OnByDefault` (initialized to true), `decimal Number` and the `unknown` field above. The cases of `AnUnreadableFileIsBackedUpBeforeItCanBeOverwritten` become: an empty string, `null`, `[]`, `{"Name":"mi`, and `{"OnByDefault":"maybe"}`. The other existing tests stay as they are. Add:

```csharp
[Fact]
public void SettingsFromANewerVersionAreKept()
{
    File.WriteAllText(path, "{\"Name\":\"mine\",\"Later\":{\"When\":\"2026-01-02T03:04:05Z\",\"Size\":1.10}}");
    var file = new SettingsFile<Sample>(path);

    var settings = file.Load();
    Assert.False(file.Unreadable);
    settings.Name = "changed";
    file.Save(settings);

    string saved = File.ReadAllText(path);
    Assert.Contains("\"changed\"", saved);
    Assert.Contains("\"2026-01-02T03:04:05Z\"", saved);
    Assert.Contains("1.10", saved);
}

[Fact]
public void ASettingMissingFromTheFileKeepsItsDefault()
{
    File.WriteAllText(path, "{\"Name\":\"mine\"}");
    Assert.True(new SettingsFile<Sample>(path).Load().OnByDefault);
}
```

Also add `NumbersDoNotDependOnTheCulture`: under `de-DE`, set and restored as `PfcToolProtocolTests` does, saving `Number = 1.5m` writes `1.5` and loads back as `1.5m`.

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test app\ProFileCounter.sln --filter SettingsFileTests`
Expected: build errors, because `app/core` does not reference Newtonsoft.Json yet.

- [ ] **Step 3: Switch `SettingsFile<T>` to JSON**

- Add the `Newtonsoft.Json` 13.0.3 package to the core project, the same version as the GUI.
- Use one `JsonSerializerSettings` for both directions: `Formatting.Indented`, `DateParseHandling.None`, `FloatParseHandling.Decimal`, and a `StringEnumConverter`. The two parse options keep unknown values exactly as written.
- A null result is an unreadable file, as now.
- `Save` serializes to a string before it opens the file, so a failure cannot leave a half-written one.
- Update the class comment. Keep the reason for the backup.

- [ ] **Step 4: Run the tests**

Run: `dotnet test app\ProFileCounter.sln --filter SettingsFileTests`
Expected: all pass.

Do not commit yet: until Task 2, the GUI would read `UserSettings.xml` as JSON.

---

### Task 2: Import the old settings once

**Files:**
- Create: `app/core/UserSettings.cs`, `app/core/UserSettingsStore.cs`
- Modify: `app/gui/Settings.cs`, `app/gui/MainForm.cs` (`MainFormLoad`, `MainFormFormClosing`), `app/tests/ProFileCounter.Tests.csproj` (add a `System.Drawing` reference), `app/tests/PageSizeXmlTests.cs` (comment)
- Test: `app/tests/UserSettingsStoreTests.cs`

**Interfaces:**
- Consumes: `SettingsFile<T>` from Task 1.
- Produces:
  - `public enum SavedWindowState { Normal, Minimized, Maximized }`, with the same names and values as `FormWindowState`
  - `public class UserSettings`: the current properties, `public bool ShowWarnings { get; set; } = true;`, the `unknown` field, and `public static List<PageSize> DefaultPageSizes { get; }`
  - `public sealed class UserSettingsStore` with `UserSettingsStore(string folder)`, `UserSettings Load()` (never null), `void Save(UserSettings settings)` and `string Problem { get; }`, which is the message to show, or null
  - `Settings.Current`, `Settings.Load()`, `Settings.Save()`, `Settings.DefaultUserSettings` and `Settings.DefaultPageSizes` stay, so other callers do not change

- [ ] **Step 1: Write the failing tests in `UserSettingsStoreTests`**

Use a temporary folder, as `SettingsFileTests` does. `OldXml` is a constant holding a complete file as 3.3 writes it: the 11 elements in `git show v3.3:vs2017/app/Settings.cs`, with one page size named `mine` (`MinWidth` 1.5), `ColorThreshold` 0.1, `WindowState` `Maximized` and `CheckForProgramUpdates` false.

- `OldSettingsAreImported`: with only the XML file, `Load()` returns exactly one page size, named `mine`, with those values and `ShowWarnings` true. `Problem` is null.
- `TheOldFileIsNeverChanged`: after `Load()` and `Save()` of changed settings, the XML file's bytes are the same as before and `UserSettings.json` exists.
- `TheNewFileWinsOnceItExists`: after a save, rewrite the XML file with another page size name and a later write time. A new store still loads the JSON values.
- `ADamagedNewFileDoesNotBringBackOldSettings`: with the XML file present and `{` in the JSON file, `Load()` returns the standard page sizes, `Problem` contains the `.bad` path, and that backup contains `{`.
- `ADamagedOldFileIsReportedOnce`: with only `<UserSettings` in the XML file, `Load()` returns defaults and `Problem` contains the XML path. After `Save()`, a new store has a null `Problem`, and the XML file is unchanged.
- `ALockedOldFileIsTriedAgain`: with the XML file held open using `FileShare.None`, `Load()` returns defaults and `Problem` is not null. After releasing it, `Save()` creates no JSON file, and a new store imports `mine`.
- `AFirstRunUsesDefaultsAndSaysNothing`: in an empty folder, `Load()` returns the 13 standard page sizes, a `ColorThreshold` of `0.25m`, a 640 by 480 window, and true for all five `bool` settings. `Problem` is null.
- `MissingPageSizesGetTheStandardOnes`: `{}` and `{"PageSizes":null}` give 13 page sizes. `{"PageSizes":[]}` gives none.
- `WarningsStayOff`: saving `ShowWarnings = false` loads back as false.

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test app\ProFileCounter.sln --filter UserSettingsStoreTests`
Expected: build errors, because the new types do not exist.

- [ ] **Step 3: Create `UserSettings` and `UserSettingsStore`**

- Move `UserSettings` and `DefaultPageSizes` out of `Settings`, with their comments. The scalar defaults become property initializers with the values now in `DefaultUserSettings`.
- Do not initialize `PageSizes`, and say why in a comment: both serializers add to an existing list, so the standard sizes would be mixed with the user's own. The store fills it in when it is null.
- `UserSettingsStore` follows the table in the spec. Import with a plain `XmlSerializer` for `UserSettings`, opening the file with `FileAccess.Read`. An `IOException` or `UnauthorizedAccessException` while opening or reading means it could not be opened, so `Save` does nothing for that session. Any other failure means that it is damaged.
- `Problem` uses these messages:
  - JSON file: the two messages now in `Settings.Load`, unchanged.
  - Damaged XML file: `Your settings from the previous version could not be read, so the defaults are being used.\n\nYour old settings are still in:\n` followed by the path.
  - XML file that could not be opened: `Your settings from the previous version could not be opened, so the defaults are being used for now.\n\nClose the program and start it again to retry. Changes you make to the settings now will be lost when you close the program.`

- [ ] **Step 4: Run the tests**

Run: `dotnet test app\ProFileCounter.sln --filter UserSettingsStoreTests`
Expected: all pass.

- [ ] **Step 5: Use the store in the GUI**

- `Settings` keeps the folder and the message box, and leaves the rest to a `UserSettingsStore`.
- In `MainForm`, cast between `FormWindowState` and `SavedWindowState` when loading and saving.
- The comment in `PageSizeXmlTests` says that unknown content is an error. Change it to say that these element names are how the old settings file is imported.

- [ ] **Step 6: Build and run every test**

Run: `dotnet build app\ProFileCounter.sln -c Release` then `dotnet test app\ProFileCounter.sln`
Expected: the build succeeds and no test fails.

- [ ] **Step 7: Commit Tasks 1 and 2** with the message `Move the settings to JSON and leave the old file untouched`

---

### Task 3: The checkbox and the main window

**Files:**
- Modify: `app/gui/SettingsWindow.Designer.cs`, `app/gui/SettingsWindow.cs`, `app/gui/MainForm.cs`, `CLAUDE.md` (Settings section), `docs/index.html:24`

**Interfaces:**
- Consumes: `Settings.Current.ShowWarnings` from Task 2.

- [ ] **Step 1: Add the checkbox**

`chkWarnings`, at (27, 263), `AutoSize`, `TabIndex` 3, text `Show warnings for damaged pages`. Move `chkUpdates` to (27, 286). Increase the `TabIndex` of `chkUpdates`, `btnOK` and `btnCancel` by one, the `ClientSize` height from 346 to 369, and the `Y` of both buttons from 311 to 334. Tooltip:

```
Mark pages that appear to be damaged, and show how many
there are.

When turned off, these pages are still counted, but nothing
tells you that they may be blank or incomplete.
```

Load it in `SettingsWindow_Shown` and save it in `SettingsFormClosing`, beside the other checkboxes.

- [ ] **Step 2: Make the main window follow the setting**

- `Grid_FilePages_Populate`: stop adding ` ⚠` to the page number. Keep recording damaged pages whatever the setting is.
- `dgvFilePages_CellFormatting`: return at once when warnings are off. When on, also append ` \u26a0` to `e.Value` in the `Page` column of a damaged row, and set `e.FormattingApplied = true` for that cell.
- `dgvFilePages_CellToolTipTextNeeded`: return at once when warnings are off, which leaves the normal tooltip for long filenames.
- `UpdateDamagedLabel`: `Visible` also requires the setting to be on.
- `btnSettings_Click`: after `DialogResult.OK`, call `UpdateDamagedLabel()` and `dgvFilePages.Invalidate()`.

- [ ] **Step 3: Update the documentation**

- `CLAUDE.md`, Settings section: describe `UserSettings.json`, the one-time import, the rule that `UserSettings.xml` is never touched and why, and that unknown settings are kept.
- `docs/index.html:24`: `Pages that appear to be damaged are now marked with a warning, which can be turned off in the settings`

- [ ] **Step 4: Build and run every test**

Run: `dotnet build app\ProFileCounter.sln -c Release` then `dotnet test app\ProFileCounter.sln`
Expected: the build succeeds and no test fails.

- [ ] **Step 5: Check it in the running app**

Copy `%LocalAppData%\ProFile Counter` aside, and restore it afterwards. Drop `test-files\damaged` on the window, then confirm:

1. The status bar says `⚠ Warnings: 5`, and the marks and tooltips look as they did before.
2. Select a damaged page in `several damaged pages.pdf`, scroll, and turn warnings off. Every mark, damage tooltip and the count disappear. Selection, scroll position and totals do not change.
3. Turn warnings on again. All five marks and the count return, and clicking the count still steps through them.
4. Turn them off and restart. They are still off. Cancelling the settings window changes nothing.
5. The settings window has no overlapping controls, and its icon and the main window's icon still appear.

- [ ] **Step 6: Commit** with the message `Add a setting to turn off warnings for damaged pages`

---

### Task 4: Check real upgrades and downgrades

**Files:** none

This installs over the user's own copy of the app. **Ask before starting**, and before downloading the 3.3 and 3.4 installers from the project's GitHub releases. Copy `%LocalAppData%\ProFile Counter` aside first. Afterwards, restore it and reinstall the version that was there. Install each version over the last one, without uninstalling.

- [ ] **Step 1: Build the new installer**, the way `.github/workflows/build.yml` does
- [ ] **Step 2: Upgrade.** Install 3.3, add a page size named `test A`, close it, and install the new version. Expected: `test A` is there, warnings are on, and there is no message.
- [ ] **Step 3: Go back to 3.3.** In the new version turn warnings off, add `test B` and close it. Install 3.3. Expected: no "Default settings are loaded" message. `test A` is there and `test B` is not.
- [ ] **Step 4: Upgrade again.** Expected: `test A` and `test B` are there, and warnings are still off.
- [ ] **Step 5: Repeat Steps 2 to 4 with the published 3.4** in place of 3.3, after emptying the settings folder. Expected: the same, with no `.bad` file created.
- [ ] **Step 6: Report** what each step showed, including anything that was skipped.
