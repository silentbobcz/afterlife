<p align="center">
  <img src="branding/out/github-social-1280x640.png" alt="AFTERLIFE · mod manager for Cyberpunk 2077" width="100%">
</p>

<p align="center">
  <b>AFTERLIFE</b> · a safe, open-source mod manager for <b>Cyberpunk 2077</b> on Windows<br>
  <a href="https://afterlife.silentbob.cz">Website</a> ·
  <a href="docs/USER-GUIDE.md">User guide</a> ·
  <a href="docs/FAQ.md">FAQ</a> ·
  <a href="docs/HOW-IT-WORKS.md">How it works</a> ·
  <a href="CHANGELOG.md">Changelog</a> ·
  <a href="PRIVACY.md">Privacy</a>
</p>

---

# AFTERLIFE 1.0.2

Keep one profile for your main playthrough and another for trying new mods. Each can use a different version of the same mod. AFTERLIFE stores the files in a library outside the game and shows what will change before you apply a profile.

[Download the full edition on GitHub](https://github.com/silentbobcz/afterlife/releases) or [get AFTERLIFE Offline on Nexus Mods](https://www.nexusmods.com/cyberpunk2077/mods/36204). Both editions include the five features below.

## Changes since 1.0.0

Version 1.0.2 keeps a locked version selected when you switch a mod off and back on, even after a restart. Copies of restored profiles keep their saved archive order. AFTERLIFE also checks quest files before confirming a FIXER request and retries interrupted replies after a restart. See the [changelog](CHANGELOG.md#102) for details.

## Protect your setup

- **[Restore Points](docs/guide/troubleshooting.md#restore-points)** protect the versions, edits, conflict choices and order of a working profile. Restore into a copy before applying it.
- **[Compare](docs/guide/troubleshooting.md#compare-profiles)** shows what differs between two profiles and lets you try selected changes in a new copy.
- **[Version Locks](docs/guide/the-window.md#version-locks)** keep one profile on a known version while you update the others.
- **[Library Doctor](docs/guide/troubleshooting.md#library-doctor)** checks stored files and can repair missing or damaged ones from a matching archive.
- **[Crash Hunter](docs/guide/troubleshooting.md#crash-hunter)** helps you test groups of mods in a separate profile while keeping their requirements together.

Back up your game saves before testing. A restore point depends on the files in your library. Keep an independent backup of that folder too.

![AFTERLIFE 1.0.0 with a sample library, profiles, tools and version controls](site/screenshots/library-1-0-1664x1070.png)

### Inside AFTERLIFE 1.0.2

These examples use sample profiles. Select an image to see the full dialog.

| Compare Profiles | Library Doctor |
|---|---|
| [![Main and Photo Mode differ in the version and lock for Haze, two other mods and the load order](site/screenshots/compare-profiles-1224x482.png)](site/screenshots/compare-profiles-1224x482.png) | [![Library Doctor reports one missing archive and one changed file in Night Shift 3.5](site/screenshots/library-doctor-1224x522.png)](site/screenshots/library-doctor-1224x522.png) |
| **Restore Points** | **Crash Hunter** |
| [![Restore Points with Before update selected and 2.4 GB protected across two points](site/screenshots/restore-points-1224x688.png)](site/screenshots/restore-points-1224x688.png) | [![Crash Hunter round one with ten mods enabled and The issue did not happen selected](site/screenshots/crash-hunter-1224x612.png)](site/screenshots/crash-hunter-1224x612.png) |

## What it does

| | |
|---|---|
| **Library outside the game** | Mods are imported into the AFTERLIFE library first (`.zip`, `.7z`, `.rar`, `.archive`, REDmod folders, FOMOD installers). Review a new profile before you apply it. |
| **Load to deck** | *Apply changes* shows exactly what goes in and out, then writes with a crash-safe journal: temp file → hash check → intent record → rename → verify. A power cut can be finished or rolled back. |
| **Profiles** | Choose a version for each profile or use the built-in **Mods off**. Selecting a profile leaves the game unchanged until you apply it. |
| **Core mods** | CET, RED4ext, redscript, ArchiveXL, TweakXL, Codeware, Input Loader and friends are recognised, shown in their own block and tracked as requirements of the mods that need them. |
| **Requirements** | Read from the mod files and from the Nexus Mods page. Missing ones are flagged in the list, with *Open page* to get them. Switching a mod on offers to switch on what it needs; switching it off offers to switch off what depends on it. |
| **Conflicts and load order** | File conflicts are shown per mod; pick the winner for one file or the whole mod. Archive load order (`modlist.txt`) by dragging: any mod up or down inside MODS and its categories, whole blocks and categories, with the position number on every row. |
| **Find and sort** | A filter panel next to the list (state, what needs attention, block, tags) and sorting by name, newest, state or size. Both change only what you see, never the load order. Built for libraries of several hundred mods. |
| **Nexus Mods** *(full edition)* | *Mod Manager Download* links go straight into the library, and mods added from files are linked to their Nexus page when Nexus confirms them. Update checks at start and every hour that respect the request limit of Nexus Mods. *Update all*: Premium downloads directly, other accounts get the Nexus download pages one after another (one click on *Slow download* each). Choose which profiles change and lock versions you want to keep. |
| **Collections** *(full edition)* | Add a Nexus collection: AFTERLIFE compares it with your library, downloads what is missing (Premium directly, free accounts page by page), keeps the curator's load order, and lets you switch the whole collection on or off. Core mods are never touched. |
| **REDmod and FOMOD** | REDmods are deployed with `redMod.exe` before launch; FOMOD installers get a step-by-step wizard. Installers and scripts inside archives are never run. |
| **Scan manual mods** | Finds mods you installed by hand, groups them by name and folder, and moves them into the library on request (always reversible). Settings, logs and caches that mods write themselves are not listed. |
| **Export** | Copy or save the list of active mods with versions (text or CSV), for bug reports and for hunting the mod that breaks things. |

## Download

Get the latest release from **[Releases](https://github.com/silentbobcz/afterlife/releases)** or from **[Nexus Mods](https://www.nexusmods.com/cyberpunk2077/mods/36204)**:

| Where | File | What it is |
|---|---|---|
| GitHub | `AFTERLIFE-<version>-win-x64-Setup.exe` | **The full edition, installer** (recommended): installs for your Windows user without admin rights, with a Start menu shortcut and an uninstaller. Neither the installer nor the uninstaller touches your library or settings. |
| GitHub | `AFTERLIFE-<version>-win-x64.zip` | **The full edition, zip**: a folder `AFTERLIFE` with `AFTERLIFE.exe` and its libraries, .NET included. Unzip it anywhere. |
| GitHub and Nexus Mods | `AFTERLIFE-Offline-<version>-win-x64.zip` | **AFTERLIFE Offline**: the same app without the connection to Nexus Mods, as a folder in a zip. |

With your Nexus Mods key the **full edition** downloads, updates and adds collections (rows marked *full edition* above). **AFTERLIFE Offline** does not use the Nexus API. Features that require it are marked with a lock. It is the only edition on Nexus Mods until Nexus Mods has registered AFTERLIFE as an application. Both editions use the same library and settings, so you can switch between them.

You need 64-bit Windows 10 or 11 and Cyberpunk 2077 2.x from Steam, GOG or Epic. No admin rights are required. See the [FAQ](docs/FAQ.md#windows-says-it-protected-my-pc) if Windows warns you about the unsigned executable.

## Quick start

1. Run the installer and start AFTERLIFE from the Start menu, or unzip the folder `AFTERLIFE` anywhere you like (not inside the game folder), keep its files together and run `AFTERLIFE.exe` in it. Coming from an older version? Read [Updating AFTERLIFE](docs/guide/getting-started.md#updating-afterlife) first: your mods may live inside the old folder.
2. Pick the game folder (the one with `bin\x64\Cyberpunk2077.exe`) and a library folder.
3. Optional, full edition: in **Settings → Nexus Mods**, paste your Nexus Mods personal API key and turn on *Open Mod Manager Download links in AFTERLIFE*.
4. Drop archives into the window or use **+ ADD MOD** (in the full edition also *Mod Manager Download* on a Nexus mod page).
5. Press **APPLY CHANGES**, check the list, **LOAD TO DECK**.
6. **JACK IN** starts the game. After a successful session, close the game and select **TOOLS → RESTORE POINTS** to save that setup.

Full walkthrough: **[User guide](docs/USER-GUIDE.md)**, also on the web at **[afterlife.silentbob.cz](https://afterlife.silentbob.cz/guide.html)**.

## Privacy in one paragraph

AFTERLIFE has no telemetry, analytics or automatic installer for updates. The full edition uses your Nexus credentials for Nexus features and stores them encrypted for your Windows user. The optional GitHub release check is on by default in the full edition and off in Offline. Logs filter personal details before writing to disk. See [Privacy](PRIVACY.md) for what each request sends.

## Building from source

.NET 10 SDK on Windows:

```
dotnet build Afterlife.sln -c Release
dotnet test tests/Afterlife.Tests -c Release
```

Publishing and the project layout: **[docs/BUILDING.md](docs/BUILDING.md)**. Contributions are welcome, see **[CONTRIBUTING.md](CONTRIBUTING.md)**.

## Support and contact

- Bugs and ideas: [GitHub Issues](https://github.com/silentbobcz/afterlife/issues) (please attach *Settings → Copy diagnostics* and the exported mod list).
- Security issues: see [SECURITY.md](SECURITY.md).
- Contact: silentbob@silentbob.cz
- If AFTERLIFE saved your run, you can buy the author a drink at the Afterlife via [GitHub Sponsors](https://github.com/sponsors/silentbobcz). Entirely optional; nothing is locked behind it.

## License and credits

© 2026 Silentbobcz · [MIT License](LICENSE) · free and open source.
Bundled fonts Chakra Petch and JetBrains Mono are under the SIL Open Font License 1.1 (see `src/Afterlife.App/Assets/Fonts`). Third-party libraries: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

AFTERLIFE is an unofficial fan work and is not approved or endorsed by CD PROJEKT RED. It uses no game files or game artwork.
Cyberpunk 2077 is a trademark of CD PROJEKT S.A. Nexus Mods is a trademark of Black Tree Gaming Ltd. This project follows the [CD PROJEKT RED fan content guidelines](https://www.cdprojektred.com/en/fan-content).
