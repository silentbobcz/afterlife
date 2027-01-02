# Getting started

## Before you start

- Windows 10 or 11, 64-bit. Cyberpunk 2077 2.x from Steam, GOG or Epic.
- Back up your save games before testing a different mod setup (`%USERPROFILE%\Saved Games\CD Projekt Red\Cyberpunk 2077`). A [restore point](troubleshooting.md#restore-points) preserves your mod choices only.
- **Use one mod manager per install.** If Vortex or Mod Organizer 2 already manages the game, either keep using it or remove its mods first (its own *purge* or *disable all*). Check for leftovers in **TOOLS → SCAN MANUAL MODS**.
- Close the game before you apply changes. AFTERLIFE refuses to write while the game is running.

### Two editions

AFTERLIFE comes in two editions built from the same code:

- **The full edition** is on [GitHub Releases](https://github.com/silentbobcz/afterlife/releases), as an installer or a zip. With your Nexus Mods key it adds what needs Nexus Mods: Mod Manager Download, pictures and descriptions, requirements from the mod page, update checks and collections.
- **AFTERLIFE Offline** is the edition on Nexus Mods (the same zip is also on GitHub). It never reads an API key and never connects to Nexus Mods. Everything that works with files on your disk is there: the library, profiles, apply, conflicts, load order, FOMOD, REDmod, scan of manual mods, export. It is the only edition on Nexus Mods until Nexus Mods has registered AFTERLIFE as an application.

Both editions share the same library and settings. In 1.0.0, both can [verify local files, save working setups, compare profiles and troubleshoot crashes](troubleshooting.md). You can also [lock a version](the-window.md#version-locks) separately for each profile.

In AFTERLIFE Offline the features of the full edition stay visible with a **lock**. A click on one opens *WAITING FOR NEXUS MODS*, which says what is waiting and what works now, with links to the pages of every core mod. In this guide, [Nexus Mods and collections](nexus-mods.md) and everything that mentions a Nexus key describe the full edition.

## First run

When AFTERLIFE starts for the first time, choose your [interface language](languages.md#choose-a-language). English is the default. If you have already used AFTERLIFE, open **Settings → Languages** to change it.

1. Put AFTERLIFE on your PC in one of two ways. Do not put it inside the game folder.
   - **Installer** (`…-Setup.exe`, full edition, on GitHub only): installs for your Windows user into `%LOCALAPPDATA%\Programs\AFTERLIFE` without admin rights, with a Start menu shortcut (a desktop shortcut if you tick it) and an entry in Windows *Installed apps*.
   - **Zip** (both editions): unzip the whole folder `AFTERLIFE` to any place you like, for example `C:\Tools\AFTERLIFE`, and keep its files together.
2. Start AFTERLIFE from the Start menu, or `AFTERLIFE.exe` in that folder. Windows may show *Windows protected your PC* because the file is not code-signed yet: click **More info → Run anyway**.
3. **Game folder**: AFTERLIFE suggests the usual Steam, GOG and Epic locations. If yours is elsewhere, **BROWSE** to the folder that contains `bin\x64\Cyberpunk2077.exe`.
4. **Library folder**: where AFTERLIFE keeps its copy of every mod. Pick a drive with free space; the library holds every version you ever imported, so it grows. It must not be inside the game folder. A copy from the zip suggests `AFTERLIFE Library` next to `AFTERLIFE.exe`; an installed copy suggests `%LOCALAPPDATA%\AFTERLIFE\Library`. Remember where it is: it holds all your mods.
5. **Nexus Mods key** (full edition only; optional, you can add it later): see [Nexus Mods: key, downloads, updates](nexus-mods.md#nexus-mods-key-downloads-updates).
6. **START AFTERLIFE**.

If AFTERLIFE finds mods installed by hand, a count and shortcut appear below **TOOLS** on the left. These mods stay in place until you choose to move them. See [Scan manual mods](adding-mods.md#scan-manual-mods).

### Updating AFTERLIFE

A newer version reads the same settings and the same library, so your mods, profiles, load order, categories and Nexus key stay. AFTERLIFE has no self-updater: you get the new version yourself.

**Knowing a new version is out**: when a newer AFTERLIFE is published on GitHub, a mark **NEW VERSION ‹version›** appears at the top of the window, next to the Nexus badge above the core mods; click it to open the release page, hover it to see your version. AFTERLIFE looks at most once a day at start; **Settings → 03 · Updates → AFTERLIFE itself** has the switch **Tell me when a new version of AFTERLIFE is out** and **CHECK NOW**, which looks at once and says the result there. The switch is on by default in the full edition and off in AFTERLIFE Offline. It only tells you: download and install the new version yourself as below. What the check sends is in [Privacy](../../PRIVACY.md#checking-for-a-new-afterlife).

**First look where your library is**: **Settings → 01 · Game & library** shows the folder, with **Open in Explorer**. With a copy from a zip it is usually the folder `AFTERLIFE Library` inside the AFTERLIFE folder itself.

> **Do not delete the old AFTERLIFE folder while your library is inside it.** Deleting it deletes every mod you imported. Delete an old folder only when Settings shows the library somewhere else.

- **Zip over zip**: close AFTERLIFE and unzip the new zip over the old folder, replacing the files. The app is replaced, `AFTERLIFE Library` stays. You can also unzip the new version to another place: it finds the library in the old folder, which then has to stay.
- **Installer over installer**: close AFTERLIFE and run the newer installer. It replaces the app in place.
- **From the zip to the installer**: run the installer. The installed AFTERLIFE keeps using the library where it is, also when that is inside the old zip folder, so keep that folder, or move the library out of it first (see below).
- **Between AFTERLIFE Offline and the full edition**: nothing to do, both read the same settings and library.

**Moving the library**: **Settings → 01 · Game & library → MOVE…** takes the whole library (mods, profiles, downloads, removed files) to another folder or drive. Choose an empty or new folder; if the folder you choose already holds something, the library goes into `AFTERLIFE Library` inside it. AFTERLIFE shows from where, to where and how much before it starts. The game folder is not touched and the mods in the game keep working. On the same drive the move takes a moment; to another drive every file is copied and checked first and the old folder is emptied only afterwards, so do not close AFTERLIFE meanwhile. If the move is interrupted, leave both folders in place. The next start offers to continue the move or keep the library where it was. Files in the old folder that AFTERLIFE did not put there stay.

Before a major update, back up your library and game saves. [Export order](conflicts-and-load-order.md#save-and-load-the-order-export-order-import-order) saves a separate text list. [Restore points](troubleshooting.md#restore-points) protect the exact packages inside the current library.

Next: [The window](the-window.md)
