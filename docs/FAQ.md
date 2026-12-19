# FAQ

These answers cover AFTERLIFE 1.0.0. Both editions include Restore Points, profile comparison, Version Locks, Library Doctor and Crash Hunter.

- [Windows says it protected my PC](#windows-says-it-protected-my-pc)
- [What is AFTERLIFE Offline and why do some buttons have a lock?](#what-is-afterlife-offline-and-why-do-some-buttons-have-a-lock)
- [How do I update AFTERLIFE without losing my mods?](#how-do-i-update-afterlife-without-losing-my-mods)
- [Why is the download a folder and not one exe?](#why-is-the-download-a-folder-and-not-one-exe)
- [How do I load one mod before another?](#how-do-i-load-one-mod-before-another)
- [How do I move my load order to another PC?](#how-do-i-move-my-load-order-to-another-pc)
- [AFTERLIFE says the request limit of Nexus Mods is reached](#afterlife-says-the-request-limit-of-nexus-mods-is-reached)
- [Is it free? What do I need Nexus Premium for?](#is-it-free-what-do-i-need-nexus-premium-for)
- [Can I use it together with Vortex or Mod Organizer 2?](#can-i-use-it-together-with-vortex-or-mod-organizer-2)
- [I already have mods installed by hand](#i-already-have-mods-installed-by-hand)
- [Can I go back to a working setup?](#can-i-go-back-to-a-working-setup)
- [How do I try a change from another profile?](#how-do-i-try-a-change-from-another-profile)
- [How do I keep one mod on its current version?](#how-do-i-keep-one-mod-on-its-current-version)
- [How do I repair a damaged mod?](#how-do-i-repair-a-damaged-mod)
- [Does it change my game files?](#does-it-change-my-game-files)
- [The game crashes after I applied a profile](#the-game-crashes-after-i-applied-a-profile)
- [Script mods stopped working](#script-mods-stopped-working)
- [The power went out while it was applying](#the-power-went-out-while-it-was-applying)
- [Mod Manager Download opens Vortex instead of AFTERLIFE](#mod-manager-download-opens-vortex-instead-of-afterlife)
- [UPDATE only opens a web page](#update-only-opens-a-web-page)
- [Input Loader shows CHANGED OUTSIDE](#input-loader-shows-changed-outside)
- [How do I report a problem?](#how-do-i-report-a-problem)
- [A mod says a requirement is missing, but I have it](#a-mod-says-a-requirement-is-missing-but-i-have-it)
- [My REDmods do nothing](#my-redmods-do-nothing)
- [The library takes a lot of space](#the-library-takes-a-lot-of-space)
- [Can I move the library to another drive?](#can-i-move-the-library-to-another-drive)
- [Does it work on Steam Deck, Linux or macOS?](#does-it-work-on-steam-deck-linux-or-macos)
- [Does it send anything about me anywhere?](#does-it-send-anything-about-me-anywhere)
- [How do I report a bug?](#how-do-i-report-a-bug)

## Windows says it protected my PC

`AFTERLIFE.exe` is not code-signed yet, so Microsoft Defender SmartScreen shows *Windows protected your PC* the first time. Click **More info → Run anyway**. You can check that the file is the one from the release: every release lists the SHA-256 of the zip, and the source code is in this repository, built by GitHub Actions.

## What is AFTERLIFE Offline and why do some buttons have a lock?

AFTERLIFE Offline is the edition published on Nexus Mods. It is the same app, but it never reads an API key and never connects to Nexus Mods. A program that uses the Nexus Mods API has to be registered by Nexus Mods first, and that registration is still open; until then the download on Nexus Mods is the edition that does not use the API at all. The full edition, which downloads, updates and adds collections with your Nexus key, is on [GitHub Releases](https://github.com/silentbobcz/afterlife/releases) as an installer or a zip. Both editions use the same library and settings.

Everything that works with files on your disk is there. What needs Nexus Mods (Mod Manager Download, pictures and descriptions, updates, collections, download history) stays visible with a lock; a click explains what is waiting and what works, with links to the pages of every core mod.

## How do I update AFTERLIFE without losing my mods?

Your mods are in the library, and with a copy from a zip the library is usually the folder `AFTERLIFE Library` inside the AFTERLIFE folder. So do not delete the old folder: close AFTERLIFE and unzip the new version over it, or run the installer. Settings, profiles, load order and the Nexus key stay. The steps for every case are in [Updating AFTERLIFE](guide/getting-started.md#updating-afterlife) in the guide.

## Why is the download a folder and not one exe?

The zip contains the whole `AFTERLIFE` folder, including `AFTERLIFE.exe`, its libraries and .NET. Extract the entire folder outside the game directory, keep the files together and run `AFTERLIFE.exe`. The full edition on GitHub also offers an installer.

## How do I load one mod before another?

Only archive mods (`.archive`) have a load order; the top of the list loads first and wins. Drag the mod by its **⋮⋮** handle above the other one (inside MODS, inside a category or from one into another), then **APPLY CHANGES**. The number at the start of a row (#1, #2 …) is its place in the load order. Categories stay a way to group mods; **A→Z** in a header sorts that section by name once. The steps are in [Load order](guide/conflicts-and-load-order.md#load-order) in the guide.

## How do I move my load order to another PC?

**EXPORT ORDER** (in the **LIST & ORDER** menu below the list) saves the load order of the selected profile to a text file. On the other PC, with the mods in its library, select a profile and press **IMPORT ORDER**: a preview shows what changes before anything is written, including mods the other library does not have and mods found only by their name. Categories are shared by all profiles, so categories the list creates appear in every profile there. Nothing changes in the game until **APPLY CHANGES**. The file is plain text you can also edit in Notepad; the format is in [Save and load the order](guide/conflicts-and-load-order.md#save-and-load-the-order-export-order-import-order) in the guide. EXPORT LIST is a report for bug reports and cannot be loaded back.

## AFTERLIFE says the request limit of Nexus Mods is reached

Nexus Mods allows every key 20,000 requests a day and 500 an hour, for all programs that use the key together. AFTERLIFE stops a check a little before the limit so that downloads still work, waits until the quota is back and then goes on by itself; you do not have to do anything. If it happens often, raise the number of days between full reads in **Settings → Updates** (the line under it shows what your choice costs), or switch off the check every hour.

## Is it free? What do I need Nexus Premium for?

AFTERLIFE is free and open source (MIT). Everything works with a free Nexus Mods account. Nexus allows direct downloads through its API only for Premium members, so:

- **Premium**: UPDATE, UPDATE ALL and collections download files directly, at full speed. Updating a few hundred mods or adding a collection is one click instead of one click per mod. This is where AFTERLIFE works best.
- **Free**: AFTERLIFE opens the right Nexus download page and you click *Slow download* (or *Mod Manager Download*); the file then goes straight into the library. For UPDATE ALL and collections, AFTERLIFE opens the next page by itself when the previous file has arrived.

Without any Nexus key AFTERLIFE still works with archives you drop into the window, it just cannot show mod pages, requirements from Nexus or updates.

## Can I use it together with Vortex or Mod Organizer 2?

Not on the same game install at the same time. Two managers writing to one game folder will fight over files. AFTERLIFE never overwrites or deletes files it did not install, so it will not break Vortex's files, but it also cannot manage them.

To switch: in Vortex use *Purge* (or disable all mods and deploy), close it, then start AFTERLIFE. Files Vortex leaves behind show up in **TOOLS → SCAN MANUAL MODS**. Import your mods again into AFTERLIFE from the archives (Vortex keeps them in its downloads folder).

## I already have mods installed by hand

They keep working. AFTERLIFE shows them in **TOOLS → SCAN MANUAL MODS** and in the core mods table (as *manual*), and counts manually installed frameworks as present when it checks requirements. If you want AFTERLIFE to manage them, remove them there (they are moved into the library, not deleted) and import their archives.

## Can I go back to a working setup?

After playing successfully, close the game and select the applied profile. Use **TOOLS → RESTORE POINTS → Save … as working**. That protects its exact mod versions in this library. When you need it again, select the saved point and preview a new copy. Keep separate backups of your library and game saves. [How restore points work](guide/troubleshooting.md#restore-points).

## How do I try a change from another profile?

Select the profile you want to copy and click **COMPARE** beside **PROFILES**. Choose the second profile and review the differences. **CHOOSE CHANGES** lets you bring over specific mods or settings. Preview the result, name the copy and check it before applying. [Compare profiles](guide/troubleshooting.md#compare-profiles).

## How do I keep one mod on its current version?

In the selected profile, click **LOCK VERSION** next to the version in **MOD DETAILS**. This affects only that mod in this profile. **TOOLS → VERSION LOCKS** shows the locks you have set. **UNLOCK** takes effect immediately and **UNDO** reverses the last unlock in the dialog. You can also unlock from the **LOCKED** mark in the mod list. [Version locks](guide/the-window.md#version-locks).

## How do I repair a damaged mod?

Run **TOOLS → LIBRARY DOCTOR**. Choose the damaged version and provide the matching archive with the same installer options. If you have the full edition and the exact Nexus file is linked and still available, you can get it from Nexus. [Repair a package](guide/troubleshooting.md#library-doctor).

## Does it change my game files?

Only what you apply, and only inside the mod folders (`archive/pc/mod`, `bin/x64/plugins`, `r6/scripts`, `r6/tweaks`, `red4ext`, `mods` and the other usual places). AFTERLIFE does not patch the game executable and does not change original game archives. Every file it puts in the game is recorded with its hash, so it can always take exactly those files out again. Applying **Mods off** returns the game to the state without AFTERLIFE's mods.

## The game crashes after I applied a profile

1. Back up your saves. Check for missing requirements, unresolved conflicts and outdated core mods, especially after a game patch.
2. With the affected profile applied and the game closed, open **TOOLS → CRASH HUNTER**. Apply the separate test profile and try the same steps on a copy of your save.
3. Close the game and reopen the tool after each round to report the result. See [Crash Hunter](guide/troubleshooting.md#crash-hunter) for how to return to your original setup.

If the problem persists with **Mods off** applied, check manually installed mods and verify game files through your launcher. **Mods off** removes only the mods AFTERLIFE manages.

## Script mods stopped working

Usually redscript could not compile the scripts, often after a game update: then **no** script mod runs, not just the broken one. AFTERLIFE shows the banner **SCRIPT MODS DID NOT LOAD** when you come back from the game; otherwise open **TOOLS → ANALYZE REDSCRIPT ERROR**. The window names the mods from the game's script log; switch the checked ones off, apply and start the game again. AFTERLIFE only switches them off, nothing is deleted. Not sure which mod to update? **COPY** the text under *Ask an AI* into an AI chat or a forum post (nothing is sent by AFTERLIFE). More in [Script mods did not load](guide/apply-and-play.md#script-mods-did-not-load-redscript-error) in the guide.

## The power went out while it was applying

Start AFTERLIFE again. **FINISH** completes the interrupted operation. **RETURN TO PREVIOUS** restores the prior state. If required source files are missing, follow the recovery message and use [Library Doctor](guide/troubleshooting.md#library-doctor) to check your library once recovery is complete.

## Mod Manager Download opens Vortex instead of AFTERLIFE

Turn on *Open Mod Manager Download links in AFTERLIFE* in **Settings → Nexus Mods**. If another manager took the links back later, turn the option off and on again. Turning it off gives the links back to the app that had them before.

## UPDATE only opens a web page

On a free Nexus account, use *Slow download* on the page that opens. Wait for the requested file to arrive in AFTERLIFE. Review the selected profile and use **APPLY CHANGES** if it has pending changes. [Compare free and Premium downloads](guide/nexus-mods.md#with-nexus-mods-premium).

## Input Loader shows CHANGED OUTSIDE

Input Loader ships `r6/cache/inputContexts.xml`, `inputUserMappings.xml` and `input_loader.ini` only as a starting copy and rewrites them every time the game runs. AFTERLIFE now knows these files: they are not reported as changed, they are removed with Input Loader and replaced when it is updated. The same applies to `user.ini` of Mod Settings.

## How do I report a problem?

Turn on **Settings → Diagnostics → Log what AFTERLIFE does**, repeat what went wrong, then use **Open log folder** and attach `activity-YYYYMMDD.log` together with **Copy diagnostics** to your report on GitHub or the Nexus Mods page. The log holds what AFTERLIFE did: mod and profile names, files and results. Your Windows user name, the computer name, the folders of the game, the library and your profile, e-mail addresses and the secrets of download links are replaced by marks such as `<user>` and `<game>` before a line is written.

## A mod says a requirement is missing, but I have it

- If you installed the requirement by hand, **Refresh** (F5) so AFTERLIFE reads the game folder again.
- If it is in the library but switched off, switch it on (the requirement line says *in library · not deployed*).
- Requirements from the Nexus page are what the author listed. If the author lists something you do not really need, you can ignore the mark; it does not block anything.

## My REDmods do nothing

REDmods need the free **REDmod** DLC of the game (Steam, GOG and Epic all have it) and the game has to be started with `-modded`. Start the game with **JACK IN**: AFTERLIFE runs `redMod.exe deploy` first when the REDmod list changed and adds `-modded` for you. Starting the game from the launcher directly skips that.

## The library takes a lot of space

**Settings → Kept files** shows how much space downloaded archives and files removed from the game take. Check each group before deleting anything. To clean up old mod versions, use **Settings → Updates → DELETE OLD VERSIONS** and review the list. **DELETE EVERYWHERE** affects a mod across profiles.

[Restore points](guide/troubleshooting.md#restore-points) protect specific versions from cleanup. **TOOLS → RESTORE POINTS** shows their total size, counting shared packages once. Forget a point only when you no longer need to restore it.

## Can I move the library to another drive?

Yes: **Settings → 01 · Game & library → MOVE…**. Choose an empty or new folder; AFTERLIFE moves everything it keeps there and uses the new folder from then on. The game is not touched and your mods keep working. If the move is interrupted, the next start offers to continue it or to keep the library where it was. Do not move the folder by hand in Explorer: AFTERLIFE would not find it.

## Does it work on Steam Deck, Linux or macOS?

Not officially. AFTERLIFE is a Windows (WPF) app and is tested only on Windows 10 and 11.

## Does it send anything about me anywhere?

AFTERLIFE has no telemetry, analytics, ads or automatic installer for updates. The full edition uses Nexus Mods for features that require a Nexus account. Both editions can check GitHub for newer releases. The automatic check is off by default in Offline. See [Privacy](../PRIVACY.md).

## How do I report a bug?

Open an issue on [GitHub](https://github.com/silentbobcz/afterlife/issues/new/choose) with:

- **Settings → Diagnostics → Copy diagnostics** (paste it into the issue),
- the exported mod list (**Export list**),
- what you did and what happened,
- if possible, the latest log from `%LOCALAPPDATA%\AFTERLIFE\logs`.

Or write to silentbob@silentbob.cz.
