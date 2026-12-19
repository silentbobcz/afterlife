# Adding mods

## Adding mods

Three ways, all ending up in the library:

1. **Drag and drop** `.zip`, `.7z`, `.rar` or `.archive` files into the window, or use **+ ADD MOD** (Ctrl+O).
2. **Mod Manager Download** on a Nexus Mods page, once AFTERLIFE handles those links (Settings → Nexus Mods). The file is downloaded and imported; you see it in *Download history*.
3. **+ ADD COLLECTION** for a whole Nexus collection ([Collections](nexus-mods.md#collections)).

**NEW: where a freshly added mod lands.** A mod you add from a file or folder, or download from Nexus yourself (Mod Manager Download, or again from *Download history*), goes into the green block **NEW**, right under CORE MODS until you move the block. Drag each mod from there into MODS or a category (a row or the header), check several and use **MOVE TO CATEGORY**, or press **MOVE ALL TO MODS** in the NEW header: the mods go to the end of MODS without a category, in their order. A mod in NEW loads where NEW stands, like every block, so on top it loads first until you move it; installing never changes the order of your other mods among themselves. Inside NEW you order the mods like in MODS (drag, Ctrl+arrows), but nothing can be dragged into NEW. Move the whole block with its arrows or by its icon; when the last mod leaves, NEW is hidden and keeps its place for the next one. An update of a mod you have keeps the old version's place (in NEW only if the old one was there); mods of a collection, mods downloaded for IMPORT ORDER, FIXER quests and files taken over by Scan manual mods never go to NEW.

Every archive is checked before it is accepted: paths are validated, the layout is recognised (archives, CET, RED4ext, redscript, TweakXL, REDmod, `bin/x64` plugins and so on) and the files are stored with their hashes. AFTERLIFE never runs `.exe`, `.bat` or script files from an archive.

What you may see after an import:

- **Imported** · the mod is in the library and switched on in the selected profile. Apply to put it in the game.
- **Choose a variant** · the archive contains several variants (for example different colours). Pick one and **INSTALL THIS VARIANT**.
- **FOMOD wizard** · the archive has an installer with options ([FOMOD installers and REDmods](#fomod-installers-and-redmods)).
- **Newer version of a mod you have?** · the file is a newer download of a mod already in the library. **REPLACE OLD VERSION** puts it in place of the old one (see *Updates* in [Nexus Mods: key, downloads, updates](nexus-mods.md#nexus-mods-key-downloads-updates)); **Add as a separate mod** keeps both. Several such files dropped at once are shown as one list: **REPLACE ALL** or **Add all as separate mods**.
- **Another version is on** · switching on a second version of a mod offers to switch the other one off (**SWITCH THE OTHER OFF**), to **Keep both**, or to **Cancel** (the new one stays off; Escape does the same). Rows show **2 VERSIONS ON** while both are on.
- **Old versions in the library** · an update leaves the old version in the library, so a profile can go back to it. The ones nothing uses are deleted in **Settings → Updates → DELETE OLD VERSIONS** ([Versions and profiles](the-window.md#versions-and-profiles)).
- **Duplicate mods in the library** · copies with exactly the same files (made by older AFTERLIFE versions) are found after start; **MERGE** keeps one with its place in profiles, collections, categories and the load order.
- **Already in the library** · AFTERLIFE reuses the matching package. A matching archive can repair missing or damaged files. To check the entire library, use [Library Doctor](troubleshooting.md#library-doctor).
- **Not accepted** · the archive is damaged, empty, or its layout is unknown. The message says why.

**Mods added from files find their Nexus page** (full edition, needs a key). A mod you add from an archive on disk is linked to its page on Nexus Mods when Nexus confirms it, first by the checksum of the archive, then by its file name. From then on it shows its description, picture, requirements and updates like a mod that came through Mod Manager Download. A mod Nexus does not confirm is left as it is; AFTERLIFE never guesses from the name. **Link all unlinked mods…** in the mod details and in **Settings → Nexus Mods** does the same for every mod already in the library: one list of what Nexus confirmed, one question.

## FOMOD installers and REDmods

**FOMOD**: archives with `fomod/ModuleConfig.xml` open a wizard with the author's steps, groups, descriptions and pictures. Your choices are saved with the mod and reused when you import a newer version. AFTERLIFE reads the XML only; it never runs C# scripts.

**REDmod**: archives with a `mods/<name>/info.json` layout are recognised. They are deployed with the game's own `tools\redmod\bin\redMod.exe` before the game starts ([Jack in: starting the game](apply-and-play.md#jack-in-starting-the-game)). The REDmod DLC must be installed (free on every store).

## Scan manual mods

Open **TOOLS → SCAN MANUAL MODS** above **Settings** on the left. When AFTERLIFE finds manual mods, a count and a shortcut appear below **TOOLS**. The scan lists files in the game’s mod folders that AFTERLIFE does not manage.

- mods installed by hand, grouped by name and folder, core mods marked,
- **RESCAN** reads the folders again,
- check mods and **REMOVE CHECKED FROM GAME** moves their files into the library (into *Removed*), so they can always be restored,
- **Removed earlier · kept in the library** lists what was moved out before, with **RESTORE**.

Files that mods in the library create on their own (logs, settings, caches, lock files in their own folder, `red4ext/config.ini`) are not reported, also while the mod is switched off, and identical leftovers from an earlier manual install of the same mod are ignored. A core-mod group that holds only such files says so instead of *installed manually*. The **Address Library** database (`bin/x64/plugins/address_library/version-….bin`), which native plugins write when the game starts, belongs to the game: it is never reported and never moved. A mod folder that holds nothing its loader would load (no `init.lua`, `.reds`, `.dll`, tweak, archive or REDmod `info.json`), only files a removed mod left behind (lock files, logs, saved settings), is not a mod and is not listed either.

Next: [Profiles, apply and play](apply-and-play.md)
