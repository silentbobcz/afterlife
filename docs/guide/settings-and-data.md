# Settings and your data

## Settings

The settings have tabs on the left and the chosen tab on the right. They open on the tab you used last. Under the tabs are the version and **Remove AFTERLIFE from this PC…** ([Removing AFTERLIFE](#removing-afterlife)).

| Tab | |
|---|---|
| **01 · Game & library** | The game folder: **CHANGE…** moves AFTERLIFE to another install (it asks to take the mods out of the old one first). Where the library is, with **Open in Explorer** and **MOVE…** to take it to another folder or drive ([Updating AFTERLIFE](getting-started.md#updating-afterlife)). |
| **02 · Nexus Mods** | *Account*: your key and account type (a green dot on the tab means the key works). *Link mods*: **Link all unlinked mods…** ([Adding mods](adding-mods.md#adding-mods)). *Download links*: open `nxm://` links in AFTERLIFE. Locked in AFTERLIFE Offline. |
| **03 · Updates** | *AFTERLIFE itself*: your version, **Tell me when a new version of AFTERLIFE is out** (asks GitHub at most once a day at start; on by default, off in AFTERLIFE Offline) and **CHECK NOW** with its result ([Updating AFTERLIFE](getting-started.md#updating-afterlife)). *Your mods on Nexus Mods*: when AFTERLIFE looks for newer versions of your mods and what it reads, and the cost in requests to Nexus Mods ([Nexus Mods: key, downloads, updates](nexus-mods.md#nexus-mods-key-downloads-updates)); this part is locked in AFTERLIFE Offline. *When a mod is updated*: **Ask which profiles get the new version** ([What an update does](nexus-mods.md#what-an-update-does)). *Old versions in the library*: how many old versions nothing uses and how much space they take, with **DELETE OLD VERSIONS** ([Versions and profiles](the-window.md#versions-and-profiles)). |
| **04 · Display** | **RESET LAYOUT** restores the default window size and [panel widths](#resize-the-panels). **Reduce motion** stops the background, glitches, scans and the breach animation. **Draw only the visible rows** (experimental, off by default) makes a list of hundreds of mods open and scroll faster. Switch it off again if the list jumps while scrolling or dragging. |
| **05 · Kept files** | Copies AFTERLIFE keeps so you can undo: *Removed* files, downloaded archives and temporary files. Each line shows its size and has **Show** (opens the folder, so you can look first) and **Delete**; **DELETE ALL KEPT FILES** clears all three. The tab shows the total. Deleted kept files can no longer be restored; the game, the mods in the library and the profiles stay. |
| **06 · Diagnostics** | **Log what AFTERLIFE does** (off by default) writes switches, imports, every planned file change with its reason, blockers and results into `activity-YYYYMMDD.log`, one file per day; **Open log folder** shows `%LOCALAPPDATA%\AFTERLIFE\logs`. **Copy diagnostics** copies the mod list, versions and the last errors to the clipboard for a bug report, without your key or paths. Nothing is sent anywhere. |
| **07 · FIXER** | Off by default. FIXER is not released yet, so for now this switch has nothing to receive. For FIXER, a quest editor for Cyberpunk 2077: while this is on, AFTERLIFE takes the quests FIXER leaves in the `fixer\inbox` folder of the library. They arrive in the category **FIXER**, switched on in the selected profile, and go into the game with **APPLY CHANGES** like any other mod. A new build of a quest takes the place of the previous one; a quest FIXER withdraws is switched off in every profile. |
| **08 · Languages** | [Choose the interface language](languages.md), see translation credits or export a copy for review. |

### Resize the panels

Drag the dividers beside **Profiles**, **Filters** and **Mod Details**. The mod list fills the remaining space. On narrow screens Filters becomes a strip until there is room again. On short screens, scroll down for the bottom controls.

AFTERLIFE remembers your widths. Double-click a divider to reset that panel. With the keyboard, Tab to a divider, use ← or → to move it and press Home to reset it. **Settings → 04 · Display → RESET LAYOUT** restores the default window size and all panel widths, including the width of hidden filters. Active filters and other settings stay as they are.

## Export the mod list

**EXPORT LIST** (in the **LIST & ORDER** menu below the list) gives the active mods with their versions and Nexus links:

- **In game now** or **Selected profile after apply**,
- **Copy** to the clipboard, or save as **.txt** or **.csv**.

Attach it to a bug report or keep a record of what you tested with [Crash Hunter](troubleshooting.md#crash-hunter).

EXPORT LIST is a report and cannot be loaded back. To save the load order and load it again (a backup, another PC), use **EXPORT ORDER** and **IMPORT ORDER** ([Save and load the order (EXPORT ORDER, IMPORT ORDER)](conflicts-and-load-order.md#save-and-load-the-order-export-order-import-order)).

## Where AFTERLIFE keeps its data

| What | Where |
|---|---|
| Settings | `%APPDATA%\AFTERLIFE` |
| Library (default) | `%LOCALAPPDATA%\AFTERLIFE\Library`, or the folder you chose. A folder named `AFTERLIFE Library` next to `AFTERLIFE.exe` is used automatically (portable use); a copy from the zip suggests that place on first run, an installed copy the default. |
| Inside the library | `afterlife.db` (including profiles, version locks and restore points), `packages` (mods), `downloads`, `removed`, `staging`, `backups`, `locks`, `cache/images`, `exports` (the order saved before each IMPORT ORDER), and `fixer` once the FIXER drop box was switched on |
| Logs | `%LOCALAPPDATA%\AFTERLIFE\logs` |
| Nexus key | encrypted with Windows DPAPI for your user, in the settings folder |

## Removing AFTERLIFE

Keep a separate backup of your library before removing it. [Restore points](troubleshooting.md#restore-points) rely on packages in this library and cannot recover it after deletion.

1. Apply **Mods off** if you want the game without AFTERLIFE's mods.
2. **Settings → Remove AFTERLIFE from this PC…**: gives `nxm://` links back to the previous app, deletes the saved key and the settings, and the library too if you tick it.
3. Delete the folder `AFTERLIFE`, or, if you used the installer, uninstall AFTERLIFE in Windows *Settings → Apps → Installed apps*. The uninstaller removes only the app's own files; the library and the settings stay until step 2 removes them.

Next: [Troubleshooting](troubleshooting.md)
