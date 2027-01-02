# The window

## The window

| Area | What it shows |
|---|---|
| **Header, top right** | Game version and build, and the core mods table: version and source of each framework (AFTERLIFE, manual, in library, missing). **GET ›** opens the Nexus page of a missing one. |
| **PROFILES (left)** | **DEPLOYED** marks the profile in the game. **PENDING** means it has unapplied changes. Select one of your profiles and click [COMPARE](troubleshooting.md#compare-profiles) to choose a second one. |
| **Download history, TOOLS, Settings (left)** | **TOOLS** is just above **Settings**. When the scan finds manual mods, a count and a shortcut appear below **TOOLS**. |
| **JACK IN (left, bottom)** | Starts the game. Above it, a line tells you whether the game matches the selected profile. |
| **Filters (between the profiles and the list)** | Filter the list by state, by what needs attention, by block and by tag. Open, collapsed to a strip, or hidden. |
| **Mod library (middle)** | Every mod in the library, in blocks: **CORE MODS** (yellow), each **COLLECTION** (cyan) and **MODS** (grey). |
| **Mod details (right)** | The selected mod: picture and description from Nexus, status, and the tabs Overview, Files, Requirements, Conflicts. |
| **Footer** | Progress of the current operation (Preparing, Applying, Verifying), contact and support links. |

Drag a divider to resize a panel. Double-click to reset it. [Window and panel sizes](settings-and-data.md#resize-the-panels)

### The mod list

Each block header has:

- a **checkbox** that checks every mod of the block or category for the bulk actions below (it shows a dash when only some are checked); while you search, it takes only the mods the search shows,
- an **arrow** to fold the block (the state is remembered; a search unfolds everything),
- small **marks** when something inside needs you: **▲** updates, **⚠** conflicts, **✕** missing requirements. Click a mark to jump to the first such mod,
- the number of mods switched on, for example `7 / 7 ON`,
- a **switch** for the whole block (all core mods, the whole collection, or all your other mods). It asks before it also switches related mods.

Each row has:

- a checkbox for selecting several mods (Shift and Ctrl work like in Explorer),
- its place in the load order (**#1**, **#2** …, only while the list is in load order) and the **⋮⋮** handle for dragging it,
- the name (double-click to rename it, see [Mod details](#mod-details)), tags and a pink line under the name when a requirement is missing,
- the version, with a grey **2 VERSIONS** when the library has more versions of the mod (see [Versions and profiles](#versions-and-profiles)) and **UPDATE vX** when Nexus has a newer one (core mods also show a small cyan arrow next to their version in the CORE MODS table at the top; one click updates),
- the **DEPLOYED** column: what is really in the game (**DEPLOYED**, **+ PENDING · APPLY**, **− PENDING · APPLY**, **! CONFLICT · DECIDE** and so on; **– NO FILES OF ITS OWN** means the mod is on, but all its files come from other mods or it has none, so there is nothing to apply for it),
- the **IN PROFILE** switch: whether the mod is on in the selected profile.

The **search** box above the list filters by name and tag; **✕** or Esc clears it. **Check all** (the checkbox above the list, Ctrl+A) checks exactly the mods the search shows, so you can, for example, move all found mods into a category at once.

**Filters.** The panel next to the list filters by state (on, off, not applied yet), by what needs attention (update available, conflict, missing requirement), by block (core mods, collections, your mods) and by tag; each line shows how many mods it matches. One click on a line means *must match*, a second click *must not match*, a third turns it off. **MATCH ALL** shows mods that fit every chosen line, **MATCH ANY** mods that fit at least one. **«** collapses the panel to a strip with the quick filters, **✕** hides it, and **⧩ FILTERS** next to the search brings it back; AFTERLIFE remembers how you left it. Filtering never changes the load order, and *Select all* takes only what the filter shows.

**Sorting for viewing.** The **SORT** button next to FILTERS walks through **LOAD ORDER**, **NAME**, **NEWEST**, **STATE** and **SIZE**. Sorting stays inside each block and core mods keep their place. It changes only what you see: a line above the list says that the load order is unchanged, dragging mods is off while the list is sorted, and **Back to load order** returns.

When several mods are checked, the bar at the bottom offers **MOVE TO CATEGORY**, **ACTIVATE**, **DEACTIVATE**, **REMOVE FROM THIS PROFILE** and **DELETE EVERYWHERE** for all of them. While any mod is checked, these buttons take the place of the small tools (REFRESH, CHECK UPDATES and the others); the status line, PREVIEW and APPLY CHANGES stay. The row also says how many checked mods the search, a filter or a folded section hides. Press **Esc** or **Clear (Esc)** to uncheck everything.

The list is split into blocks, each with its own icon in its colour: **CORE MODS** (yellow chip with a lock, always on top), **NEW** (green, only while it has mods), every **COLLECTION** (cyan layers) and **MODS** (light grey cube) for the rest. Drag a block by its icon or use the small arrows next to it. **+ CATEGORY** in the MODS header adds your own category: a smaller violet divider with a bookmark icon inside MODS; double-click its name to rename it. Moved mods are unchecked afterwards; a click into the column header unchecks all mods. Drag mods onto a category (a row or its header) or check them and use **MOVE TO CATEGORY**; **Rename** and **Remove** are in the category header, and removing a category never deletes its mods. Collections, MODS and categories can be moved by their **⋮⋮** handle or the small arrows; see [Conflicts and load order](conflicts-and-load-order.md#conflicts-and-load-order) for what that does to the load order and how to load one mod before another. Inside MODS and every category you set the order yourself: drag a row up or down (local edits stay right below their mod), and **A→Z** in the header sorts that section by name once; collections keep the curator's order. Profiles are sorted by name, with *Mods off* first.

Below the list: **REFRESH** (F5) reads the game folder and the library again, **CHECK UPDATES** asks Nexus now, **UPDATE ALL** (see [Updates](nexus-mods.md#updates)), the **LIST & ORDER** menu with **EXPORT LIST** ([Export the mod list](settings-and-data.md#export-the-mod-list)), **EXPORT ORDER**, **IMPORT ORDER** and **RESET ORDER**, then **PREVIEW** and **APPLY CHANGES**. The **GUIDE** tab next to CORE MODS explains columns, colours and marks; **SHOW EVERYTHING** opens the rest.

### Tools

**TOOLS** on the left opens [Scan manual mods](adding-mods.md#scan-manual-mods), [Library Doctor](troubleshooting.md#library-doctor), [Restore Points](troubleshooting.md#restore-points), [Version Locks](#version-locks), [Crash Hunter](troubleshooting.md#crash-hunter) and [Analyze redscript error](apply-and-play.md#script-mods-did-not-load-redscript-error).

![Tools menu with six library and troubleshooting commands](../../site/screenshots/tools-360x356.png)

## Mod details

- **Picture and description** come from the Nexus page (needs a Nexus key). Click the picture to open the page.
- **Rename**: double-click the name in the list. The name changes only in AFTERLIFE; files in the game stay the same. An empty name restores the original.
- **Overview** · status, version, where the files go (install map), source archive and import date. **UPDATE** when Nexus has a newer version.
- **Files** · every file grouped by folder; click a folder to open it in the game (or in the library when the mod is not deployed).
- **Requirements** · see the next section.
- **Conflicts** · see [Conflicts and load order](conflicts-and-load-order.md#conflicts-and-load-order).
- **View files** opens the library copy. **REMOVE FROM THIS PROFILE** affects only the selected profile. **DELETE EVERYWHERE** targets all versions across profiles, including those in the game. Review the affected versions and dependent mods before confirming. Packages protected by a restore point or an active Crash Hunter test stay in the library.
- For one FIXER mod, the dialog lists the restore points blocking deletion. Confirm **REMOVE FROM THIS PROFILE**, then **APPLY CHANGES** to keep those copies and remove it from play. Finish Crash Hunter and check version locks first.

## Versions and profiles

The list has one row for each mod, with the version the selected profile uses. Another profile can use another version of the same mod. An update leaves the old version in the library (the last 3 versions before the newest one), so every profile can go back to it; with *Ask which profiles get the new version* in **Settings → Updates** the profiles you do not tick stay on the old version and no version is deleted by an update ([What an update does](nexus-mods.md#what-an-update-does)).

**Choose a version.** The version under the name in **Mod details** is then a button, for example **v5.43.0 ▾**. It lists every version in the library and the profiles that use it; a click on **2 VERSIONS** in the row opens the same list. Your choice changes only the selected profile, the mod keeps its place and stays on or off, and no version is deleted. **APPLY CHANGES** puts it into the game. An orange **VERSIONS ON** means that two versions are on in this profile together; switch one of them off.

**Remove a mod from one profile.** **REMOVE FROM THIS PROFILE** leaves the mod in the library and in your other profiles. If it is in the game, APPLY CHANGES takes it out. The mod moves to **NOT IN THIS PROFILE**, a folded section at the end of the list, which is there only while the profile has such mods. **ADD** brings the mod back, switched off. It stays out until you do that: switching on a block, importing an order or adding or updating a collection does not bring it back.

**Cleaning up old versions.** **Settings → Updates → OLD VERSIONS IN THE LIBRARY** shows the space taken by unused versions. **DELETE OLD VERSIONS** lets you review the list before confirming. Cleanup skips packages needed by profiles, the game, collections, restore points or an active Crash Hunter test.

### Version locks

Select a profile and open **MOD DETAILS** for a mod in it. Click **LOCK VERSION** beside the version to keep it during updates. The row now shows **LOCKED**. Other profiles can still update the same mod. Click **LOCKED** in the row or **UNLOCK** in the details to allow updates again.

Switching the mod off keeps the same version selected for the next time you turn it on. If two versions are active, switch off the one you don’t want before locking the other. When opening an older profile with all versions off, check the displayed version before you apply it.

**TOOLS → VERSION LOCKS** lists only the locked mods in the selected profile. **UNLOCK** takes effect immediately. **UNDO** reverses the last unlock in this dialog.

![Version Locks showing an Unlock button for each locked mod in a sample profile](../../site/screenshots/version-locks-594x358.png)

## Keyboard and mouse

| | |
|---|---|
| Ctrl+O | Add mod |
| Ctrl+L | Open [Languages](languages.md#choose-a-language) |
| F5 | Refresh |
| Ctrl+A | Check all mods the search and the filters show |
| Esc | Clear the search |
| Double-click a mod, profile or category name | Rename |
| Shift+click, Ctrl+click | Check several mods |
| Ctrl+Up, Ctrl+Down | Move the checked mods (or the selected row) one row up or down in the load order, inside their section |
| Ctrl+Home, Ctrl+End | Move them to the start or end of their section |
| Drag ⋮⋮ | Move a mod up or down inside MODS, a category or an unlocked collection, or into another category; move a block or category (load order) |

Next: [Adding mods](adding-mods.md)
