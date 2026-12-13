# Requirements, conflicts and load order

## Requirements and core mods

AFTERLIFE combines two sources:

- **from files** · what the mod's files need (for example a CET Lua mod needs CET, a `.reds` file needs redscript, an `.xl` file needs ArchiveXL),
- **from Nexus page** · what the author lists on the Nexus page.

Each requirement shows its state: **deployed** (green), **in library · not deployed**, **installed by hand**, **not in library**. For a missing one, **Open page ↗** opens its Nexus page (or **Search on Nexus ↗** by name), and **Copy name** copies it for searching. Requirements the author marked as *optional* or *recommended* do not raise warnings.

Switching a mod **on** offers to also switch on what it needs (if it is in the library). Switching a mod **off** opens the dialog **SWITCH OFF ‹mod›?** (or **SWITCH OFF 5 MODS?**) with up to three parts, each explained by a sentence under its title: **WILL STOP WORKING** lists the switched-on mods that need it (ticked: they go off with it), **NOT NEEDED ANY MORE** lists the mods nothing else switched on needs once it is off (their own checkbox, unticked) and **STAYS ON**, to read only, lists what it needs that another switched-on mod still uses. The last two parts follow the first checkbox: untick it and the mods that need it stay on, so what they use moves from NOT NEEDED ANY MORE to STAYS ON. Core mods are never offered. A mod without such links goes off without a question. The same dialog appears for checked mods, a category and whole blocks. Switching a collection off asks next **SWITCH OFF UNUSED MODS?** about the mods outside it that only it needed (unticked); Cancel there leaves the collection on.

**Core mods** are the frameworks other mods build on: Cyber Engine Tweaks, RED4ext, redscript, ArchiveXL, TweakXL, Codeware, Input Loader and, optional, Mod Settings, Native Settings UI, RedFileSystem, Audioware and Virtual Atelier. They have their own yellow block and are never changed by collections. Turning all core mods off asks about every mod that depends on them, because most mods will not run without them.

## Conflicts and load order

Two mods can bring the same file. AFTERLIFE shows **! CONFLICT · DECIDE** and holds such a mod back until every one of its files has a winner. The Conflicts tab lists the files the selected mod shares with other mods, grouped by the mod that wins each file now. Each group header says who wins and how many files, for example "Ultra Plus wins 5 files". Files whose providers are all held back and that have no winner yet are grouped under "Nobody (held back)". The files this mod already wins are in the last group, folded, because there is nothing to do there. Groups with more than five files show the first five and a "show all" link.

- **USE THIS MOD** on a row makes the selected mod win one file.
- **WIN ALL n AGAINST ‹MOD›** makes it win exactly the files of that group in one click; other mods keep theirs.
- **USE THIS MOD FOR ALL n FILES** at the top makes it win every file it shares.
- **KEEP THIS MOD** shows on the mod that is already in the game when a newly added mod brings another version of its file. It keeps the file as it is and ends the conflict for the new mod, whose other files can then go into the game. With several such files the group has **KEEP THIS MOD FOR THESE n FILES**.

A file you choose moves to the group of its winner at once. While the mod still has files without a winner it stays held back, the chosen rows say "is chosen · in the game once its other conflicts are decided", and the status line says how many files are left. If another mod has that file in the game meanwhile, the row names it ("until then from ‹mod›").

**The load order does not decide these files.** A file with the same path can exist only once in the game folder, an `.archive` too, so only the winner choice decides which mod's file is there; moving a mod up or down the list changes nothing about it. The load order matters for something else: two `.archive` files with *different* names that change the same game asset (see below). AFTERLIFE does not look inside archives, so it cannot list those.

Nothing changes in the game until you press **APPLY**.

### Load order

**Where it matters.** Only archive mods (`.archive` files in `archive/pc/mod`) have a load order. When two of them, in files with different names, change the same game asset, the one that loads first wins. The order (written to `modlist.txt`) does not affect scripts, CET, RED4ext, TweakXL and other mods, and it does not decide two files with the same path; for those only the file conflicts above count.

**How the list maps to the order.** The top of the list loads first and wins:

1. CORE MODS (always first, cannot be moved),
2. then the blocks from top to bottom (NEW, every COLLECTION and MODS),
3. inside MODS: the mods without a category first, then each category from top to bottom,
4. inside MODS and inside every category the mods load in the order you give them; inside a collection they keep the curator's order.

The number at the start of a row (**#1**, **#2** …) is its place in that order, counted after CORE MODS; it is shown only while the list is in load order (not while it is sorted with **SORT**).
A number shown dimmer belongs to a mod without any `.archive` file in `archive/pc/mod`: the load order does not affect it (its tooltip says so).

**To load one mod before another** (for example a texture fix that must win over a bigger texture pack):

1. Drag the mod by its **⋮⋮** handle above the other one, inside MODS, inside a category or from one into another. A line shows where it lands. Several checked mods move together and keep their order.
2. **APPLY CHANGES**. The preview shows the new order before anything is written.

From the keyboard (only in the load order view, not while sorted with **SORT**): **Ctrl+Up** / **Ctrl+Down** move the checked mods (or the selected row) by one row inside their section (MODS, one category or an unlocked collection), **Ctrl+Home** / **Ctrl+End** to its start or end. They never cross into another section.

A mod's local edits (**└ name**) always stay right below the mod and move with it. Categories still group mods, and a whole category moves by its handle or the small arrows. **A→Z** in the header of MODS or a category sorts that section by name once, after a question; nothing changes in the game before you apply. Mods you add go to NEW ([Adding mods](adding-mods.md#adding-mods)); MOVE ALL TO MODS puts them at the end of MODS, without a category; an updated mod keeps the place of the old version. The order belongs to the profile: another profile can order the same mods differently (categories are shared by all profiles).

Inside an unlocked collection you can drag rows the same way ([Collections](nexus-mods.md#collections)). Moving a mod, a block or a category changes only the load order (conflicts are decided on the **Conflicts** tab of MOD DETAILS), and nothing changes in the game before you apply. AFTERLIFE writes the order to `modlist.txt` when you apply. Until you change the order of a profile, the game uses its default (alphabetical by archive name) and the list shows the mods of MODS by name. **Reset order** returns to that default. Sorting the list (**SORT**) changes only the view, never the order.

### Save and load the order (EXPORT ORDER, IMPORT ORDER)

**EXPORT ORDER** (in the **LIST & ORDER** menu below the list) saves the load order of the selected profile to a text file, `afterlife-order-<profile>-<date>.txt`: a backup, a way to move the order to another PC, to share it, or to edit it in Notepad. Every mod of the list is written, switched on or off, with CORE MODS, every collection, MODS and every category in load order. A mod's local edits are written as notes only: they exist just in the library they were made in.

The file is plain text. The first line is `AFTERLIFE LOAD LIST 1`; lines starting with `#` are notes. `@core`, `@collection <name>`, `@mods` and `@category <name>` start a section, `+ <name>` is a mod switched on and `- <name>` one switched off. After the name a line can have the version and fields separated by ` | ` (`nexus=`, `file=`, `md5=`); a hand-written `+ Better Lighting` is enough. Top loads first and wins, as in the window. You can move lines, change `+` and `-` and add `@category` lines.

**IMPORT ORDER** loads such a file into the selected profile. First a preview shows what changes: mods that change place, switched on and off, new categories, other versions, mods missing in the library, and every mod found only by its name on its own line (two different mods can share a name, so check those). A mod is found by its Nexus file, then the checksum or name of its archive, then its name and version, then its name alone. Options in the preview:

- **Also switch mods on and off as in the list** (on by default; untick it to take only the order and the categories),
- **Switch off mods that are not in the list** (off by default; tick it to restore a backup exactly). Without it those mods stay at the end of their section, on or off as they were,
- **Unlock collections and use the order from the list** (only when the list has a locked collection; otherwise the curator's order stays).

Good to know:

- **Categories are shared by all profiles.** A category the list creates, or a mod it moves into another category, changes how every profile is grouped; the order inside each profile stays its own. An import never deletes a category.
- Mods missing in the library are listed, each with a link to its page. With Nexus Mods Premium **Get from Nexus** downloads those with a Nexus file and loads the list again. Other accounts get **Get from Nexus, page by page** (Mod Manager Download links must be on in Settings): AFTERLIFE opens the file page of each such mod in turn, you click **Mod Manager Download** there and the file comes into the library switched off, then the next page opens. The window shows every mod as waiting, open on Nexus, in library or skipped; **Skip this mod** moves on, **PAUSE** and **RESUME** stop and go on (RESUME at the end opens the skipped pages again), and closing the window lets it run on (IMPORT ORDER shows it again). When the pages are done, **LOAD THE LIST AGAIN** shows the preview of the same list with the new mods, and the import puts them in place. A mod the list names without a Nexus file stays a link. Loading the same list twice gives the same result. AFTERLIFE Offline only lists them.
- A collection your library does not have becomes a category named "<name> (collection)" with the mods that are found; **Add collection from Nexus…** adds the real one (not in AFTERLIFE Offline). Which mods belong to a collection always comes from Nexus, never from the file.
- Core mods always load first; the list only switches them on or off.
- NEW is not written to the file: EXPORT ORDER writes its mods under `@mods`, first when NEW stands above MODS, last when below. Every mod IMPORT ORDER puts in place leaves NEW.
- Before an import AFTERLIFE saves the current order into the library (`exports/before-import-<date>.txt`, the newest 10 are kept).
- Nothing changes in the game until you press **APPLY CHANGES**. IMPORT ORDER is greyed out in Mods off.

Next: [Nexus Mods and collections](nexus-mods.md)
