# Turning damage warnings off, and moving the settings to JSON

Approach agreed in conversation on 2026-12-28. Small change.

## Intent

Files in the wild may trigger more damage warnings than some users want. They can turn the
warnings off in Settings. Installing a newer or older version over this one must never cost
anyone their settings.

## Goals

- A "Show warnings for damaged pages" checkbox in the settings window, **on by default**,
  including for people upgrading.
- When off, the ⚠, the highlight, the damage tooltips and the status bar count are hidden.
- Changing it updates the results already on screen, without analyzing again and without
  losing the selection or scroll position.
- Upgrading keeps every setting. Going back to an older version causes no reset and no error.
- Settings can be added later without any version rejecting the file.

## Non-goals

- Changing how damage is detected, any count, or `pfc-tool.exe`.
- Hiding files that fail. They are still reported.
- Different levels of warning, or hiding warnings per file.
- Carrying changes between old and new versions after the upgrade.

## Constraints

- Every version from 3.2.1 to the 3.4 published on 2026-12-28 rejects a `UserSettings.xml`
  containing any element it does not know, and falls back to defaults. 3.3 and 3.2.1 then
  overwrite the file on close, losing custom page sizes. Those versions cannot be changed.
- `app/core` must not reference Windows Forms.

## Approaches

1. **Picked: move to `UserSettings.json` and leave `UserSettings.xml` behind.** One settings
   file and no lasting rules about its contents. After going back, an older version has the
   settings as they were on upgrade day, and changes made there are ignored by the next
   upgrade. That affects only someone who goes back *and* has changed settings since.
2. **Keep the XML file and put new settings in a second file.** Changes carry over both ways,
   but every new setting has to go in the second file for as long as going back to 3.3 matters.
3. **Write every setting to both files.** Unmerged branch `feature/user-settings` (612d5d6)
   does this, using whichever file was written last. It keeps two copies of every setting and
   depends on file times to choose between them.
4. **Only make the XML reader tolerant.** Does nothing for versions already released.

## Design

What happens when the program starts:

| `UserSettings.json` | `UserSettings.xml` | Result |
| --- | --- | --- |
| Readable | Ignored | Use the JSON file |
| Damaged | Ignored | Back it up as `.bad`, use defaults, tell the user. The XML file is not imported, because that would quietly bring back old settings |
| None | Readable | Import it. The JSON file is written at the next save |
| None | Damaged | Use defaults and tell the user. The XML file is still there |
| None | Cannot be opened, such as when locked | Use defaults, tell the user, and save nothing this session, so that the next start tries again |
| None | None | First run: use defaults and say nothing |

- **`UserSettings.xml` is never written, renamed or deleted** by this version.
- **Older formats:** 3.2.0 called the page size list `PageStore`, which is imported. 3.0 and 3.1
  described a page size differently, so their file counts as damaged.
- **Unknown settings** in the JSON file are kept and written back on save, so a later version's
  settings survive a visit to this one. This applies at the top level only: an unknown property
  inside a page size is ignored and not kept.
- **Missing settings** get their defaults, including the standard page sizes. An empty list of
  page sizes is the user's choice and is left alone.
- **Uninstalling** already deletes the whole settings folder, so the installer needs no change.
  It already ships `Newtonsoft.Json.dll`. As before, uninstalling before installing another
  version loses the settings; installing over the top does not.

## Decided by the builder

- `UserSettings` and its defaults move from the GUI to `app/core`, where tests can reach them.
  Its window state becomes an enum with the same names as the Windows Forms one.
- Enums are saved as names rather than numbers, so that the file can be read by a person.

## Release

This is released as a replacement 3.4. Anyone who already has the 3.4 published on
2026-12-28 is not offered the replacement, because the version numbers match.
