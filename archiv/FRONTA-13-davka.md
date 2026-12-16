# AFTERLIFE: queue for the models (batch 13)

Opened 16 December 2026 when batch 12 was closed: it holds O51, the window for the version per profile, carried over from batch 12. B16 is decided (16 December), so O51 can start. Add packages from the owner's backlog when the batch is built. What waits for the owner is in [UKOLY.md](UKOLY.md).
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Every helper works in its own worktree started from the **local** `main` and named after the package (`git worktree add ../wt/b13-o51 -b b13-o51 main`); the production session collects the patches in one work branch `batch-13`. The local `main` may be ahead of GitHub: never start from `origin/main`.
Checks: `dotnet test tests/Afterlife.Tests` and `dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true`. The owner's PC has no .NET 10 SDK: push `batch-13` and run `gh workflow run build.yml --ref batch-13` once for the whole batch.
Skills: alt, kohn, afterlife, ukoly-a-fronty, grafika-cyberpunk (sources in `D:/_AI/_skills/<skill>/SKILL.md`; code rules in `D:/_AI/_skills/kohn/references/kod.md`; production in `D:/_AI/_skills/ukoly-a-fronty/references/vyroba-jednim-vlaknem.md`).

## Rules for every package

- `CLAUDE.md` holds the standing rules (English only, journaled deployment untouched, file size limits, logs, tokens from `App.xaml`). They are not repeated here.
- **A package marked `▶ running` is done by nobody else.** The production session claims all the packages it starts with one commit of this file to `main` before the first helper runs (`▶ running: batch 13 production, <model>, <date hh:mm>`).
- Helpers do not commit and do not write to `FRONTA.md`, `UKOLY.md`, `CHANGELOG.md` or `docs/HOW-IT-WORKS.md`. Each returns its changelog line and map lines in its report. A helper that finds changes in its worktree it did not make stops and reports it.
- `MainViewModel.cs` and `MainWindow.xaml` take no new code: new logic goes to a partial file or a view next to them; only a call or a reference may change.
- What cannot run outside Windows (the window, the real game) goes to the handover as "not verified" with steps for an A item. Every A item names full paths (the test build as `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe`) and a click path.
- No package pushes `main` (it is pushed only with a release). Version: the production session bumps to `1.0.0-beta.12` once for the batch.

## Packages

| Package | Runs as | What | Status |
|---|---|---|---|
| O51 | sub-Opus | The window for version per profile and Remove from this profile | ✅ checked |
| F-check | sub-Fable | Final check of O51 | ✅ done |

## O51. The window for version per profile (`src/Afterlife.App/Views/`, new `MainViewModel.*.cs` and `Rows` partials, `docs/guide/`)

Can start now. B16 was decided on 16 December as recommended, 1a 2a 3a 4a in `docs/previews/profile-versions.html` (the approved look and texts):

- 1a: the version is chosen in a drop-down under the mod name in MOD DETAILS.
- 2a: removed mods are in a folded section NOT IN THIS PROFILE at the end of the list, with ADD on each row.
- 3a: OLD VERSIONS IN THE LIBRARY offers versions no profile uses and remembers "Keep them".
- 4a: DELETE EVERYWHERE deletes all versions of the mod; the question lists them with the profiles that use them.

The data are done; the rules are in `docs/HOW-IT-WORKS.md`, "Profiles and versions".

1. The version choice in MOD DETAILS in the approved variant, through `UseVersion`; the status line says what changed and that APPLY puts it into the game.
2. One row per mod in MODS: versions the selected profile does not use are not rows of their own. Check what counts rows or passes all rows on: search, filters, select all, the numbers in the headers, `CurrentOrder`, EXPORT ORDER and IMPORT ORDER. Two versions that are both on stay two rows with `VERSIONS ON`.
3. REMOVE FROM THIS PROFILE in MOD DETAILS and the bulk bar with the approved confirmation, and the way back.
4. Guide: a section in `docs/guide/the-window.md` or `nexus-mods.md` (12 kB per chapter).
5. After `UseVersion` call `KeepOrEndOffer(c, older, newer)` with the two versions by age (`ProfileUpdates.Newest` tells which is newer), not by which was chosen; skip it when the profile had no version before.
6. After a choice the plan gives the new version PENDING and the old one PENDING REMOVAL; the one row shows `↻ PENDING · APPLY` with "The game still has ‹old›…".
7. A profile saved by an older release can list two versions of a mod, both off, and both count as used (`ProfileUpdates.UsedVersions`): decide which is the row and let the choice settle it.
8. Rows without an entry (a removed mod, another profile's version) must not be numbered by `NumberRows` (`MainViewModel.LoadOrder.cs`), or the numbers differ from `modlist.txt`; a bulk switch-on (`MainViewModel.Library.cs`) must not switch on another version or end a removal.
9. For 3a: a small stored list of versions the owner keeps, so OLD VERSIONS IN THE LIBRARY does not ask again.
10. `Sweep` in `Fixer.cs` would delete an older FIXER build a profile chose while it is off; keep a version that is in use.

Done when: checks pass. A item: the case of RyzhikID from start to end (two profiles, two versions, the translation removed from one profile only).

**Handover O51** (16 Dec, sub-Opus, fixes by the production session)
- State: done, all 10 points. New: `ModRows.cs`, `OverviewVersions.cs`, `VersionChoice.cs`, `CollectionSwitch.cs`, `MainViewModel.ProfileVersions.cs`, `Rows.Versions.cs`, `Views/ModVersions.xaml`, `ModRowsTests.cs`; guide: "Versions and profiles" in `the-window.md`. Commits 2953099, 9843681.
- Verified: CI green (692 tests, run 49918336118). Not verified: the window and the real game (A49).
- Decided: no version choice in Mods off, for a removed mod or while two versions are on; select all skips removed mods; Esc in OLD VERSIONS asks again at the next start; no import, block switch or collection brings a removed mod back; a new FIXER build replaces an older one in the selected profile; the apply question counts "↻ N mods in another version".

## F-check. Final check of the batch

After O51, by a new helper: the commits against the package and the approved preview, the counts and orders named in points 2 and 8, the checks. Fixes and notes what it finds.

**Result of the F-check** (16 Dec, sub-Fable, a new helper, by reading the code)
- No way found to delete a version some profile uses; DELETE EVERYWHERE deletes exactly what its question lists.
- Fixed (9843681): adding or updating a collection brought back removed mods and could switch on a second version; rows without an entry had no number in the default order; ADD did not say which version came back; a switched-off second version left without a word; tooltips, ADD while the profile cannot be edited, Shift+click, a button moved out of `MainWindow.xaml`.
- Not changed, in the backlog: a collection mod used in another version leaves the collection's section; removing a mod that others need gives no warning; smaller things.

## How to start

One production session (Opus 5.5, medium) with this sentence:

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty /grafika-cyberpunk:grafika-cyberpunk
povolej sub-agenty a proveď: Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a vyrob 13. dávku. Balíky:
- O51 (sub-Opus): okno pro verzi modu podle profilu a „Remove from this profile“ podle náhledu docs/previews/profile-versions.html a rozhodnutí B16 (1a 2a 3a 4a); hotovo = body 1 až 10 a kontroly.
Nakonec nech nového sub-agenta Fable zkontrolovat O51 (F-check), oprav nálezy, pusť CI přes gh workflow run build.yml --ref batch-13, zapiš předávky a dávku uzavři.
```
