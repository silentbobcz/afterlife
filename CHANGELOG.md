# Changelog

All notable changes. Versions follow [semantic versioning](https://semver.org/); everything before 1.0 is beta.

## 1.2.0

- Compare mod files against your game version and review requirements before applying changes. Conflicting or outdated evidence stays unverified. Offline uses local information only.
- Compare the active and planned files for your profile. In the full edition, review updates to a deployed profile before applying them.
- **Scan manual mods** now covers `r6/depot`. Back up manual files before replacing them and restore them from the scan when you remove the replacements.
- Open **Tools → Diagnostics → Review runtime logs** to trace RED4ext and Cyber Engine Tweaks errors to deployed files. Preview a summary without names, paths or raw log lines before copying it. The redscript analyzer now leaves the choice of mods to disable to you.

## 1.1.0

- Drag the dividers beside **Profiles**, **Filters** and **Mod Details** to give the mod list more or less space. AFTERLIFE remembers your widths. Double-click a divider to reset one panel, or use **Settings → 04 Display → RESET LAYOUT** to restore the window size and all panel widths.

## 1.0.2

This release includes the 1.0.1 fixes. If you are updating from 1.0.0, **Version Locks** now keep the selected version when you switch a mod off and back on, even after a restart. **New Profile** keeps the saved archive order when you copy a restored profile, even if shared categories have changed.

- **FIXER** retries interrupted replies and archive moves after restart without importing the same request twice.
- **FIXER** keeps a quest marked as imported and explains why if any file is missing or differs from the requested build. Identical files supplied by another mod count as a match.
- **FIXER** identifies the restore points protecting a quest when you try to delete all its versions. You can confirm removal from the selected profile and use APPLY CHANGES to take it out of the game. Crash Hunter and version locks remain in effect.
- The [troubleshooting guide](https://afterlife.silentbob.cz/guide-troubleshooting.html) now shows Compare Profiles, Restore Points, Library Doctor and Crash Hunter with sample data.

## 1.0.1

- **Version Locks** keep the exact version when you switch a mod off and back on, even after a restart. In older profiles with disabled backups, the lock list now shows the selected version. If several versions are active, switch off the others before locking one.
- **New Profile** preserves the archive order of a restored profile when you make another copy, even if shared categories have changed.

## 1.0.0

- Open **TOOLS** in the sidebar for Scan Manual Mods, Library Doctor, Restore Points, Version Locks, Crash Hunter and redscript error analysis. **COMPARE** sits next to **PROFILES**.
- Choose **LOCK VERSION** in Mod Details. In **TOOLS → VERSION LOCKS**, each locked mod has an **UNLOCK** button. Unlocking leaves the installed version alone. **UNDO** restores the last lock while the dialog is open.
- **Library Doctor** checks packages and repairs matching files from archives. Deployment checks source files before writing, remembers changes even when no file moves, protects an original modlist and keeps interrupted recovery available. Invalid scan paths no longer stop the scan.
- **Version Locks** keep a mod at the chosen version per profile. Updates track exact files, selected profiles and skipped downloads. Collection revisions verify replacements before switching and preserve other profiles. Separate add-ons on the same page stay independent.
- **Restore Points** protect working versions and show how much space they occupy. **Compare Profiles** previews selected differences in a new copy. Both leave the original profiles intact.
- **Crash Hunter** tests groups of mods with their requirements in a separate profile. Interrupted library moves verify copied files before resuming or undoing. FIXER respects ownership and profile choices. Duplicate cleanup preserves rules and protected versions. Deleting a mod keeps unrelated version changes pending. Locked dependencies keep their dependents enabled when deletion is blocked. Changing a lock preserves restored archive order.

## 1.0.0-beta.13

- **An update asks which profiles get it**: with *Ask which profiles get the new version* (Settings › 03 Updates, before: *Change it only in the selected profile*) an update of a mod that other profiles use too asks WHICH PROFILES GET THE UPDATE? Only the selected profile is ticked; the profiles left unticked keep the old version. UPDATE ALL and several dropped files ask once for all their mods.

## 1.0.0-beta.12

- **A version for each profile**: the list shows one row per mod, with the version the selected profile uses. When the library has more versions, choose one in the drop-down under the name in MOD DETAILS or click 2 VERSIONS in the row; only the selected profile changes and no version is deleted.
- **REMOVE FROM THIS PROFILE**: takes one or more mods out of the selected profile only; they stay in the library and in your other profiles. NOT IN THIS PROFILE at the end of the list brings them back with ADD, switched off. Importing an order, switching on a block or updating a collection does not bring them back.
- **DELETE EVERYWHERE** deletes all versions of a mod and lists each one with the profiles that use it.
- **Old versions stay in the library**: an update no longer deletes the old version. The last 3 versions before the newest one stay, so every profile can go back to one of them in MOD DETAILS; with *Change it only in the selected profile* an update deletes no version at all. The question about old versions at start is gone: Settings › 03 Updates shows how many versions nothing uses and how much space they take, and DELETE OLD VERSIONS removes them.
- **FIXER**: an older build that a profile uses is no longer cleaned up while it is switched off there.

## 1.0.0-beta.11

- **Updates with several profiles**: the UPDATE badge and UPDATE ALL count only the version the selected profile uses, a switched-off mod stays off after a downloaded update, and an older version another profile keeps is always offered the newest one in the library.
- **Reordering no longer mixes versions**: dragging a mod or switching off many mods at once no longer lists a version that only another profile uses, so old versions can be deleted after the last profile is updated. Profiles saved by older releases are read correctly.
- **Nothing to apply is no longer "PENDING"**: a mod whose every file comes from another mod, or that has no files, shows NO FILES OF ITS OWN and names the mods its files come from, instead of waiting for APPLY for ever; the KEEP THIS MOD texts are also right when there is nothing to apply.
- **Old versions in the library**: the question about deleting old versions tells the newest one by its Nexus file, not by the time it was added.
- **Groundwork**: profiles can hold their own version of a mod and remember mods removed from one profile only; the window for it follows.

## 1.0.0-beta.10

- **Update only the selected profile**: Settings › 03 Updates has a switch that makes an update change only the selected profile (off by default: every profile changes, as before). The other profiles keep the old version; it stays in the library until the last of them is updated, and UPDATE there takes the new version from the library without a download. Collections follow after the last profile.
- **KEEP THIS MOD**: on the Conflicts tab, the mod already in the game gets KEEP THIS MOD (and KEEP THIS MOD FOR THESE n FILES), which ends the conflict for a newly added mod without changing the file. A mod chosen for a file but still held back by another conflict is shown as chosen, with the mod the game uses until then, instead of as a loser with a USE THIS MOD button that did nothing.
- **New-version check reads only release tags**: only tags that start with `v` count, so a test build for Nexus Mods (`1.0.0-beta.OAUTH2.1`) is no longer offered as a newer AFTERLIFE, and one already found is hidden.
- **Clearer texts**: moving mods in the load order no longer claims that conflicting files now come from another mod (the order never decides those files); the snapshot error points to the Conflicts tab of MOD DETAILS.
- **Clean-up**: old previews that still showed LOAD BEFORE are gone, and the profile commands moved to their own file; nothing changes in the window.

## 1.0.0-beta.9

- **Conflicts tab decides by winner only**: LOAD BEFORE is gone from the Conflicts tab, because a file with the same path is decided only by the winner choice, never by the load order, and the texts say so. USE THIS MOD on a held-back file moves it to its winner at once, and the status line says how many files are still left and points to USE THIS MOD FOR ALL n FILES. The Conflict and Missing counts in the block headers always equal what the filter shows.
- **First-run setup keeps the version check**: the setup no longer overwrites the result of the new-version check that ran meanwhile, so the check no longer repeats at the next start.
- **Build**: the GitHub Actions of the build workflow run on Node.js 24; the build and its files are the same.

## 1.0.0-beta.8

- **New version notice**: AFTERLIFE tells you when a newer version is out on GitHub: a NEW VERSION mark next to the Nexus badge opens the release page; Settings › 03 Updates has the switch (on by default, off in AFTERLIFE Offline) and CHECK NOW. It only tells you and never downloads anything.
- **Deleting a mod whose folder another program holds** no longer loses its place in the profiles: the mod stays in the library, in the game and in every profile until the folder is free. A delete cut short by a crash is repaired when the library opens.
- **Waiting Mod Manager Download links start later too**: links that waited because the library could not open at start now start when it opens later (choosing the game folder again in Settings, REFRESH, Scan manual mods or coming back to the window), once.
- **FOMOD groups with the same name**: in a FOMOD installer, groups with the same or an empty name no longer share one choice; each group keeps and installs its own pick, and "choose one or none" groups get a None option.
- **Website**: the guide search uses Pagefind's Component UI, in the site's colours and fonts.

## 1.0.0-beta.7

- **Library and Removed are safer**: a failed import or delete no longer leaves a folder without a record (a folder that cannot be deleted stays as `.deleting-…` and shows up among the leftover folders), deleting and size counting never follow a junction or link, a restore says why each file was skipped (a file with the same name is in the game, or its stored copy is missing or damaged) and saves its progress every 200 files.
- **Mod Manager Download while the library moves**: a Nexus link clicked while MOVE… runs waits and starts after "Library moved" (or, after a failed or cancelled move, against the library that is open again). When the library could not be opened at start, links no longer try to download: they wait, and the message says how many wait until a library is open.
- **LOAD BEFORE finds the right mod**: LOAD BEFORE in the Conflicts tab finds the winning mod by its id, so two mods with the same name are no longer mixed up.
- **One format for file sizes**: sizes are written the same way everywhere (1.2 GB, with a dot, whatever the Windows language).
- **Guide search**: the guide chapters and the FAQ on the website can be searched (Pagefind), from a field in the guide's side menu and on the contents page.

## 1.0.0-beta.6

- **Conflicts grouped by the mod that wins**: the Conflicts tab in MOD DETAILS groups the files by the mod that wins them now. WIN ALL n AGAINST ‹MOD› makes the selected mod win exactly the files of that group in one click, LOAD BEFORE ‹MOD› appears once per group where `.archive` files are involved, big groups show five files and "show all", and the files this mod already wins are folded at the end.
- **Leftover folders in the library**: Settings › Game & library shows folders in the library that belong to no mod, with their count and size, and deletes them after one question. Each folder is checked again right before it goes; one in use by another program is kept and reported, and nothing is offered while AFTERLIFE is busy with the library or for anything changed in the last ten minutes.
- **Restoring from Removed is near instant on the same disk**: files go back by one rename each, without being read. The list of a removal is written to disk before it replaces the old one, a file whose place in Removed is taken no longer stops the whole removal (it stays in the game and is listed as skipped), and a restore cut short is finished by the next one.
- **Mod Manager Download during the first scan**: a link clicked while the library is still being scanned now waits until it is ready, so its message is no longer covered by "Ready". When the setup refuses the Nexus key, a waiting link says why first and then asks for the key.
- **Faster deployment plan**: building what goes into the game groups and sorts the files of the mods once instead of twice.
- **Website**: the user guide is eight chapter pages with a side menu, previous and next links and an "Everything on one page" version; old links to sections of the guide still lead to the right place. The home page's links to the guide, the FAQ and the screenshots stay on the site, and an unknown address gets a "Page not found" page instead of the home page.

## 1.0.0-beta.5

- **Moving files to Removed is much faster on the same disk**: when the library sits on the same disk as the game, files you take out of the game (Scan manual mods, leftovers, files of a deleted mod) are moved in one step instead of being copied and checked three times, so tens of gigabytes take a fraction of the time. On another disk, or when a file is locked or changed meanwhile, AFTERLIFE falls back to the careful copy as before; restoring works the same.
- **Mod Manager Download during the first-run setup is no longer lost**: links clicked before or while the setup is open start once it is done, and the usual start-up checks (requirements, updates, duplicates) now also run when the Nexus key was refused at setup.
- **Texts**: the last messages that said "mod(s)", "step(s)", "file(s)" or "path(s)" use the right singular or plural form.

## 1.0.0-beta.4

- **A file from a Nexus page you already have a mod of is replaced only when it is certain**: 1.0.0-beta.3 still replaced a mod without asking when an update was merely on offer for it and you downloaded that file from the page yourself, or when the author had uploaded a variant as "a new version" of another file that is still offered. Now only UPDATE and UPDATE ALL replace on your word; a download from the page replaces a mod when the old file is gone from the page's current files or the new one carries the same name, and otherwise comes in as a mod of its own. AFTERLIFE no longer asks about an old file whose newer version is on the page under the same name.
- **No update offered when it cannot be told which file is yours**: a mod added from a file that could not be matched to one file of its Nexus page was offered the newest main file of the page as its update, even on pages with several main files that belong side by side. Such a mod now gets an update only when the page has one main file.

## 1.0.0-beta.3

- **Several files of one Nexus page no longer replace each other**: a file that arrived through Mod Manager Download took the place of any other file of the same page and the old one was deleted, so a core file and its data, an optional add-on or two variants of one mod could not be installed together. Now a file replaces a mod only when it is its next version (Nexus lists it as the replacement, AFTERLIFE offered it as the update, or it is the same file under a newer version); any other file comes in as a mod of its own, under the name the file has on the page. Where Nexus does not say, AFTERLIFE asks instead of deleting.
- **Log in with Nexus Mods now uses OAuth**: the login that replaces pasting a personal API key follows Nexus Mods' current OAuth 2.0 with PKCE instead of the older single sign-on. You approve AFTERLIFE in the browser, the login comes back to AFTERLIFE on your own PC and renews itself; revoking it on nexusmods.com logs AFTERLIFE out. The button appears once Nexus Mods issues AFTERLIFE's client ID; a personal key keeps working until then, and nothing else changes in this version.
- **OAuth preview build**: a marked test build for Nexus Mods (`AFTERLIFE-OAuth-Preview`, version 1.0.0-beta.OAUTH2.1) in which the login button is always shown and the client ID is read from a text file next to the app. It is published on its own, is not part of a normal release and is not meant for normal use.

## 1.0.0-beta.2

- **Mod Manager Download no longer opens a new window**: when the running AFTERLIFE could not be reached (for example because it runs as administrator, or was still starting), each click on Mod Manager Download opened another AFTERLIFE window. Now the link always goes to the window that is open, also as administrator, and several quick clicks each become their own download; if it really cannot get there, a short message says why instead.
- **Update check no longer skipped at start**: when Nexus Mods answered the requirements question for one mod with an empty reply, reading mod pages stopped with an error in the log, and the update check at start and the hourly check never ran. Such a mod is now read without requirements and the rest goes on.
- **NEW: freshly added mods on top**: a mod you add from a file or download from Nexus yourself goes into the green block NEW, right under CORE MODS, instead of the end of MODS. Drag each mod to where it belongs or press MOVE ALL TO MODS; NEW loads where it stands, can be moved like any block, and hides when empty. Updates, collections, IMPORT ORDER downloads and FIXER quests stay out of it, and an existing library looks and loads exactly as before.
- **Texts**: messages that said "mod(s)", "file(s)" and similar now use the right singular or plural form for the number they print; the guide and the window call ticked rows "checked" (Check all, REMOVE CHECKED FROM GAME) and keep "selected" for the selected profile and the highlighted row.
- **Buttons stay locked while any action runs**: when two actions overlapped, the first one to finish unlocked the window while the other was still working; now the window waits for the last one. Talking to Nexus Mods reuses one connection instead of opening a new one for every download and check.
- **Script mods did not load? AFTERLIFE says why**: after you return from the game (and at start) a banner tells you when redscript could not compile, once per log; ANALYZE (or LIST & ORDER → ANALYZE REDSCRIPT ERROR) names the mods behind it, switches the checked ones off through the normal switch-off (nothing is deleted or applied) and has a text to COPY for an AI chat.
- **Redscript errors traced to mods (groundwork, no window yet)**: AFTERLIFE reads `r6/logs/redscript_rCURRENT.log`, ties each error to the mod of the library that deployed the script (or marks it as installed by hand), says whether that mod is on in the profile, and writes a question for an AI chat with the paths filtered like the logs.
- **IMPORT ORDER for free Nexus accounts**: missing mods that name a Nexus file are fetched page by page, as with collections: AFTERLIFE opens each file page, you click Mod Manager Download, the file comes in switched off and the next page opens; the window shows waiting, open, in library and skipped, and at the end offers to load the same list again.
- **Move the library**: **Settings → Game & library → MOVE…** takes the whole library to another folder or drive without touching the game. To another drive every file is copied and checked before the old folder is emptied, and a move that was interrupted can be continued or undone at the next start.
- A game folder written with a backslash at its end no longer slips past the check that keeps the library and the game apart, and a game folder inside the library is refused too.

## 1.0.0-beta.1

The first beta: the features are together and from here on they are mostly tuned. Everything below is new since alpha.9.

- **Optional requirements from Nexus**: a requirement whose note on Nexus Mods calls it optional anywhere, not only at the start (RedFileSystem lists RedData as "v0.9.0+ (optional, only required for JSON)"), is no longer shown as missing.
- **APPLY stays while mods are checked**: checking a mod used to replace the whole bar under the list, so APPLY CHANGES was gone and the game could not be started with changes waiting. Now only the row of small tools gives way to the bulk actions (**MOVE TO CATEGORY**, **ACTIVATE**, **DEACTIVATE**, **DELETE EVERYWHERE**); the status line, PREVIEW and APPLY CHANGES stay. The row shows how many mods are checked and how many of them the search, the filters or a folded section hide (with the reason in a tooltip), and **Esc** or **Clear (Esc)** unchecks everything.
- **LIST & ORDER menu**: the row under the list keeps **REFRESH**, **CHECK UPDATES** and **UPDATE ALL**; **EXPORT LIST**, **EXPORT ORDER**, **IMPORT ORDER** and **RESET ORDER** moved into one menu next to them, where each line says what it does. RESET ORDER is greyed out while the profile is in the game's default order.
- **EXPORT ORDER and IMPORT ORDER**: save the load order of a profile to a text file you can read and edit in Notepad (CORE MODS, collections, MODS and categories, each mod on or off) and load it back, on this PC or another. The import shows first what changes (moved, switched on and off, new categories, other versions, missing mods, mods found only by name), keeps locked collections in the curator's order unless you unlock them, and saves the previous order into the library. Categories are shared by all profiles. EXPORT LIST stays the report for bug reports.
- **Guide on the web**: the user guide, FAQ, changelog and privacy notes are now also a website at [afterlife.silentbob.cz](https://afterlife.silentbob.cz). **Guide & website ↗** in the footer of the window, a **WEBSITE** button in **About** and a link at the top of the quick guide open it. The quick guide also covers EXPORT / IMPORT ORDER, LOAD BEFORE and the Ctrl+arrow moves.
- **FILTERS and SORT buttons**: violet instead of cyan so they no longer pass for links, lit when a filter is on or the list is sorted; the sort button now reads **SORT · LOAD ORDER**, **SORT · NAME** and so on.
- **Free load order**: drag any mod up or down inside MODS and inside a category (several checked mods move together), not only into another category; local edits stay below their mod. Every row shows its place in the load order (#1, #2 …), **A→Z** in a header sorts that section by name once, new mods go to the end of MODS and each profile keeps its own order. Existing lists keep the order they had.
- **Keyboard moves, LOAD BEFORE and dimmed numbers**: **Ctrl+Up** / **Ctrl+Down** move the checked mods (or the selected row) by one place in the load order inside their section, **Ctrl+Home** / **Ctrl+End** to its start or end. In the Conflicts tab a conflicting `.archive` file that another mod wins gets **LOAD BEFORE ‹mod›**, which puts the mod just before that one. The number of a mod without any `.archive` in `archive/pc/mod` is dimmed: the load order does not affect it.
- **Nothing personal in the logs**: the activity log and the error log are filtered before a line is written. The Windows user name, the computer name, the folders of the game, the library and your profile, network shares, e-mail addresses and the secrets of a download link are replaced by marks such as `<user>` and `<game>`. The logs hold what AFTERLIFE did, so they are safe to attach to a report.
- **Update checks for large libraries**: a check now reads every mod that is due instead of 60 per hour, core mods and the mods in the profile first, and stops only when Nexus Mods says its request limit is reached. **CHECK UPDATES** asks Nexus which mods changed and reads only those, instead of every mod. As a safety net each mod is read in full once in a while, the mods taking turns so about the same number is read every day.
- **Request limit of Nexus Mods**: AFTERLIFE knows the limit of your key (20,000 requests a day, 500 an hour, for every program together), stops a check a little before it so downloads still work, rests until the quota is back and then goes on by itself, also with a *Check every mod now* that did not fit into one hour. Settings show what the chosen days cost for your library and warn when it is too often, and the message at the limit says where to change it.
- **Settings → UPDATES**: switch the check at start and the check every hour on or off separately (core mods are always checked), limit it to the mods switched on in the profile, set the days between full reads (7 by default, 0 = never), and *Check every mod now*.
- **Sort the list for viewing**: the button next to FILTERS walks through load order, name, newest, state and size. Sorting stays inside each block, core mods keep their place and a line above the list says that the load order is unchanged. Dragging mods is off while the list is sorted; *Back to load order* returns.
- **Draw only the visible rows** (Settings → 05 · DISPLAY, experimental, off by default): with hundreds of mods the list opens and scrolls faster because rows off screen are not drawn.
- **Mods added from files find their Nexus page**: a mod you add from an archive on disk is linked to its page on Nexus Mods when Nexus confirms it, first by the checksum of the archive, then by its file name. It then shows its description, picture, requirements and updates like a mod that came through Mod Manager Download. *Link all unlinked mods…* in the details and in Settings → Nexus Mods does the same for every mod already in the library: one list of what Nexus confirmed, one question. A mod Nexus does not confirm is left as it is. Needs a Nexus key; locked in AFTERLIFE Offline.
- **Filter panel next to the mod list**: filter by state (on, off, not applied yet), by what needs attention (update, conflict, missing requirement), by block (core mods, collections, my mods) and by tags, each with a count. A click means "must match", a second click "must not match", a third turns it off; MATCH ALL or MATCH ANY. The panel can be open, collapsed to a strip with quick filters, or hidden (the FILTERS button next to the search brings it back); AFTERLIFE remembers the choice. Filtering never changes the load order, and Select all takes only what the filter shows.
- **Overlays use a bigger window**: lists in overlays (Scan manual mods, download history, collection management, plan preview, FOMOD, settings, guide and others) keep their size at the smallest window and grow with it, so a maximised window shows more rows instead of empty space.
- **Switching a mod off shows both directions**: besides the switched-on mods that need it, the dialog lists the mods only it needed (with their own checkbox, unticked by default) and, to read only, what it needs that stays on because another mod uses it. Core mods are never offered. A mod without such links still goes off without a question.
- **Clearer switch-off dialog**: it is titled **SWITCH OFF ‹mod›?** and has three parts, each with a sentence under its title: **WILL STOP WORKING** (the mods that need it, ticked to go off too), **NOT NEEDED ANY MORE** (unticked) and **STAYS ON**. The last two now follow what really goes off: untick the mods that need it and what they still use moves to STAYS ON. A collection asks **SWITCH OFF UNUSED MODS?** with the box unticked, and its Cancel leaves the collection on.
- **Start position on small screens**: the window is fitted to the work area before it is shown, so it starts centred instead of sticking out of a 1536 × 824 work area (1920 × 1080 at 125 %).
- **Settings in tabs**: the settings are no longer one long column. Tabs on the left (Game & library, Nexus Mods, Updates, Display, Kept files, Diagnostics, FIXER) and the chosen tab on the right, in one fixed size; the settings open on the tab used last. The tabs show short facts: the size of the kept files and a green dot when the Nexus key works. *Remove AFTERLIFE from this PC…* sits apart at the bottom. New: **Show** opens the folder of each kind of kept file before you delete it, and the FIXER tab says what FIXER is and that it is not out yet. In AFTERLIFE Offline the Updates tab is visible with a lock.
- **Documentation for the beta**: the user guide, the FAQ and the README describe the two editions, the folder in the zip, the filter panel, sorting, the settings in tabs, linking mods to Nexus Mods, the update checks with the request limit and what Nexus Mods Premium changes. The quick guide in the window explains FILTERS and ⇅ SORT. The folder `site` builds the same texts into a small website.
- **The full edition and an installer on GitHub**: a release on GitHub now carries three files, each with its SHA-256. `AFTERLIFE-<version>-win-x64-Setup.exe` installs the full edition for your Windows user without admin rights, with a Start menu shortcut and an uninstaller; `AFTERLIFE-<version>-win-x64.zip` is the same full edition as a folder; `AFTERLIFE-Offline-<version>-win-x64.zip` is AFTERLIFE Offline, the only edition on Nexus Mods. Neither the installer nor the uninstaller touches your library or settings, and an installed copy never suggests a library inside its own folder.
- **Updating AFTERLIFE** in the user guide and the FAQ: how to move to a newer version from a zip or with the installer, and why the old folder must stay when the library is inside it.
- **A tidier folder**: the zip no longer carries thirteen language folders (`cs`, `de`, `fr` …). They held translations of .NET itself, not of AFTERLIFE, which is in English.

Older versions (1.0.0-alpha.9 and before) are in the [changelog archive](https://github.com/silentbobcz/afterlife/blob/main/CHANGELOG-archiv.md).
