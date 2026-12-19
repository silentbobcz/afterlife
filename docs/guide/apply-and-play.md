# Profiles, apply and play

## Profiles

A profile records which versions you use, which mods are on, their [version locks](the-window.md#version-locks), conflict winners, requirement exceptions and archive load order. To try selected differences in a copy, select your starting profile, click [COMPARE](troubleshooting.md#compare-profiles) beside **PROFILES** and choose a second profile.

- **+ New profile** creates one as a copy of the selected profile (an empty one when *Mods off* is selected).
- Clicking a profile **selects** it. Selecting changes nothing in the game; the list just shows that profile. Applying makes it the one in the game.
- **Mods off** is built in: applying it takes out every file AFTERLIFE put in the game. Manually installed mods stay. Handy to test whether a problem comes from a mod at all.
- **Rename** and **Delete profile** are under the list for every own profile (double-click a name also renames it). *Mods off* cannot be renamed or deleted. Deleting the profile that is in the game first switches the game to *Mods off* (**MODS OFF, THEN DELETE**), then deletes the profile. The mods stay in the library.

## Apply changes: load to the deck

**APPLY CHANGES** (or **Preview changes** to just look) shows what will happen: how many mods go in and out, mods held back because a core mod they need is off, the load order, and files that need a decision. **LOAD TO DECK** writes it.

**Preview changes** lists the changes **by mod** (how many files each mod adds, replaces or removes, and why: switched off, held back because ArchiveXL or another core mod is off, new content); **BY FILE ›** shows every file. When something blocks the apply, the reason is shown above APPLY CHANGES and **SHOW MOD ›** jumps to the mod it concerns.

How the write works:

1. every file is written to a temporary name next to its target,
2. its hash is checked against the library,
3. the intent is recorded in a journal,
4. the file is renamed into place,
5. at the end every file is verified.

Files that AFTERLIFE did not put there are never overwritten or deleted. If a step fails, nothing is left half done: the game stays in the previous state, and a crash or power cut in the middle is offered as **FINISH** or **RETURN TO PREVIOUS** the next time you start AFTERLIFE.

When an apply takes a core mod out of the game, the files that mod created itself (logs, settings) are moved into the library as *Leftovers of …*, so they can be restored.

## Jack in: starting the game

**JACK IN** starts Cyberpunk 2077 with `--launcher-skip`. If the profile contains REDmods, AFTERLIFE first runs the game's `redMod.exe deploy` (only when the REDmod list changed) and starts the game with `-modded`. If the REDmod DLC is missing, the game starts without the REDmods and AFTERLIFE tells you how to add it.

JACK IN asks you to apply first when the game does not match the selected profile.

### Script mods did not load (redscript error)

When the game cannot compile redscript, **no** script mod runs, and you usually only notice that some other mod misbehaves. The game writes the reason to `r6\logs\redscript_rCURRENT.log`. When you come back to AFTERLIFE after the game (and at start, when the game ran without AFTERLIFE), it reads that log; if the compilation failed, an orange banner **SCRIPT MODS DID NOT LOAD** appears above the list. **Dismiss** hides it until the game writes a new log.

Click **ANALYZE** on the banner or use **TOOLS → ANALYZE REDSCRIPT ERROR** at any time. The **REDSCRIPT ERROR** window groups the results by source.

- **From your library**: the mods the log names, with their version and error lines. Mods that are on in the selected profile are checked; **SWITCH OFF n MODS** switches the checked ones off through the normal switch-off (the usual dialog follows when other mods need them). Nothing is deleted and nothing changes in the game until you **APPLY CHANGES**; then launch the game again.
- **Not in your library**: scripts AFTERLIFE did not install. It does not switch them off; **Open folder** shows where they are, so you can update the mod or move its folder out of `r6\scripts` while the game is closed. [Scan manual mods](adding-mods.md#scan-manual-mods) can help you move them out of the game.
- **Ask an AI**: a ready text with the game version, the mods, the errors and your frameworks. **COPY** puts it on the clipboard for an AI chat or a forum post. Nothing is sent anywhere, and your user name is removed from the paths.

When the last compilation was fine, the log is missing or it is older than the last launch, the analysis says so in the notice line instead.

## Files changed outside AFTERLIFE

Mods often change their own files after you play: settings, databases (AMM's `db.sqlite3`), caches. AFTERLIFE tells the two cases apart by where the file is:

- **In the mod's own folder** (a CET mod folder, a RED4ext plugin folder, a redscript module folder): the mod is at work. Nothing is reported and nothing blocks. When the mod is switched off, deleted or updated, a copy of the changed files goes to *Removed* as *Changed files of …* (restorable in **TOOLS → SCAN MANUAL MODS**) before they are removed or replaced.
- **Directly in a shared folder** (`archive/pc/mod`, `r6/scripts`, `r6/tweaks`, …): that is your edit. While the mod stays, the row says **CHANGED OUTSIDE** and nothing else is held back. When AFTERLIFE is about to replace or remove the file, **APPLY** asks once **per mod**: **Keep my edits** saves the changed files in the library as *my edits* that stay with the mod; **Discard** replaces or removes them as planned. **Keep all** and **Discard all** decide for every mod at once. When you delete a mod everywhere, its changed files are moved to *Removed* instead of blocking the deletion.

Files a core mod rewrites by design every time the game runs (Input Loader's `r6/cache/inputContexts.xml`, `inputUserMappings.xml` and `input_loader.ini`, Mod Settings' `user.ini`) are treated like files in the mod's own folder.

Next: [Requirements, conflicts and load order](conflicts-and-load-order.md)
