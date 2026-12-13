# AFTERLIFE: queue for the models (batch 11)

Built 13 December 2026 from the owner's backlog (the Nexus forum post and video of RyzhikID on beta.9, the final check of batch 10, the handover of F12). What waits for the owner is in [UKOLY.md](UKOLY.md); the results of A24–A45 are not in yet and nothing there blocks this batch except F14, which waits for B15.
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Every helper works in its own worktree started from the **local** `main` and named after the package (`git worktree add ../wt/b11-f13 -b b11-f13 main`); the production session collects the patches in one work branch `batch-11`. The local `main` may be ahead of GitHub: never start from `origin/main`.
Checks: `dotnet test tests/Afterlife.Tests` and `dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true`. The owner's PC has no .NET 10 SDK: push `batch-11` and run `gh workflow run build.yml --ref batch-11` once for the whole batch.
Skills: alt, kohn, afterlife, ukoly-a-fronty (sources in `D:/_AI/_skills/<skill>/SKILL.md`; code rules in `D:/_AI/_skills/kohn/references/kod.md`; workflows in `D:/_AI/_skills/kohn/references/github.md`; claiming a package in `D:/_AI/_skills/ukoly-a-fronty/references/prevzeti-balicku.md`; production in `D:/_AI/_skills/ukoly-a-fronty/references/vyroba-jednim-vlaknem.md`).

## Rules for every package

- `CLAUDE.md` holds the standing rules (English only, journaled deployment untouched, file size limits, logs, tokens from `App.xaml`). They are not repeated here.
- **A package marked `▶ running` is done by nobody else.** The production session claims all the packages it starts with one commit of this file to `main` before the first helper runs (`▶ running: batch 11 production, <model>, <date hh:mm>`).
- Helpers do not commit and do not write to `FRONTA.md`, `UKOLY.md`, `CHANGELOG.md` or `docs/HOW-IT-WORKS.md`. Each returns its changelog line and map lines in its report. A helper that finds changes in its worktree it did not make stops and reports it.
- `MainViewModel.cs` and `MainWindow.xaml` take no new code: new logic goes to a partial file next to them; only a call may change or go (O47 moves code out of `MainViewModel.cs`, nothing else touches it).
- What cannot run outside Windows (the window, the real game) goes to the handover as "not verified" with steps for an A item. Every A item names full paths (the test build as `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe`) and a click path.
- No package pushes `main` (C12: `main` is pushed only with a release). Version: the production session bumps to `1.0.0-beta.10` once for the batch.

## Packages

| Package | Runs as | What | Status |
|---|---|---|---|
| F13 | sub-Fable | Conflicts: chosen winner in the three-mod case; "keep this" for the mod already in the game | ☐ waits |
| O46 | sub-Opus | New-version check: only `v*` tags (beta.9 offers the OAuth test build) | ☐ waits |
| S6 | sub-Sonnet | Two misleading texts: the conflict note after a move, the snapshot error | ☐ waits |
| O47 | sub-Opus | Clean-up: old previews, unused `using`, `MainViewModel.cs` under 600 lines | ☐ waits |
| F14 | sub-Fable | Mod versions per profile and "Remove from this profile" (RyzhikID) | ☐ waits for B15 |
| F-check | sub-Fable | Final check of the batch | ☐ waits for the others |

F13, O46, S6 and O47 can run side by side. Near misses: S6 changes `MainViewModel.Blocks.cs` and F13 may read `FlipText` there (step 1 of F13 decides the winner `FlipText` sees): run S6 after F13, or in the same session. O47 moves code out of `MainViewModel.cs` only; if F13 needs a call there, join it after O47. F14 starts only after the owner answers B15; if B15 is still open when the rest is done, the batch closes without it and F14 moves to the next batch.

## F13. Conflicts: the chosen winner in the three-mod case, "keep this" for the mod already in the game (`src/Afterlife.Infrastructure/Overview.cs`, `OverviewLookup.cs`, `ConflictGroups.cs`; `src/Afterlife.App/ViewModels/ConflictsVm.cs`, `MainViewModel.Library.cs`, `Views/Conflicts.xaml`)

Can start now. Why Fable: it changes what the conflict overview reports as the winner of a file; a wrong change shows the user a different file than the game loads (same area as F12).

1. **Chosen winner that is not deployed yet, three mods on one path.** F12 made a held-back file show its chosen winner (`ChosenWinner`, `ConflictInfo.WinnerHeldBack/Undecided`). When mod A is deployed for a path, the user chose mod B, and a third mod C also brings the file (two different disputes on one path), B's row lands under "‹A› wins" with a USE THIS MOD button that changes nothing. Show B's row as "is chosen · in the game once you APPLY" in this case too, and drop the no-op button. Check `FlipText` (`MainViewModel.Blocks.cs`) and `ConflictGrouping` with the new state.
2. **"Keep this" for the mod already in the game.** On the Conflicts tab of a mod that is deployed for a disputed path, there is no button to keep it; a newly added mod with the same file stays in Conflict until it wins or is switched off. Give the deployed mod's row a button (text e.g. KEEP THIS MOD; one for the group, like WIN ALL n) that records it as the chosen winner (`WithWinner`, `profile.PathWinners`), so both mods leave the Conflict state.
3. **Tests** (`ConflictGroupingTests.cs` with `TestEnv`, `SnapshotBuilderTests.cs`): three mods A deployed, B chosen, C → B's row is "chosen", no USE THIS MOD; after APPLY B is in the game. Two mods, A deployed, KEEP THIS on A → neither mod in Conflict, the snapshot unchanged. Both with a loose file and a same-named `.archive`.

Done when: checks pass. A item for the owner: the three-mod case and KEEP THIS on the deployed mod, with the click path. Not verifiable outside Windows: the window and the real game.

## O46. New-version check reads only release tags `v*` (`src/Afterlife.Infrastructure/AppUpdateCheck.cs`, tests)

Can start now. Seen in the video of RyzhikID (12 Dec): beta.9 shows "NEW VERSION 1.0.0-beta.OAUTH2.1". That release is a test build for Nexus Mods (tag `1.0.0-beta.OAUTH2.1`, without `v`) and must stay on GitHub; by semver `beta.OAUTH2.1` > `beta.9` (words sort after numbers).

1. In the GitHub source (`ParseReleases` around line 137, or in `Newest`), take only tags that start with `v` followed by a version (`v1.0.0-beta.9`); other tags are skipped. Say in the doc comment why.
2. `KnownNewer` (line ~79) shows a version found earlier and stored in the settings. A user who already stored `1.0.0-beta.OAUTH2.1` must not see it until the next daily check: skip a stored version that the new rule would skip (it has no `v` tag, or compare the stored URL/tag), so the mark goes at the next start.
3. Tests: a list with `v1.0.0-beta.9`, `1.0.0-beta.OAUTH2.1` and `v1.0.0-beta.10` gives `beta.10`; with only the first two, beta.9 is the newest; stored `1.0.0-beta.OAUTH2.1` is not shown.

Done when: checks pass. A item: after the release of beta.10, beta.9 offers beta.10, not the OAuth build (fold it into A44 if that is still open).

## S6. Two misleading texts (`src/Afterlife.App/ViewModels/MainViewModel.Blocks.cs`, `src/Afterlife.Core/SnapshotBuilder.cs`, `docs/guide/conflicts-and-load-order.md`)

Run after F13 or in the same session (F13 may touch `FlipText`).

1. `FlipText` (`MainViewModel.Blocks.cs` ~141) says after a move in the order that "n conflicting files now come from another mod". Since F12 the order never decides files with the same path (only the chosen winner does), so the sentence is wrong. Remove `FlipText` and `Winners()` and their use in the move message; if F13 left a case where a move really changes a winner, say so in the handover instead of keeping the text.
2. Guide `docs/guide/conflicts-and-load-order.md` line 53: the sentence that AFTERLIFE tells you when a conflict changes after a move; rewrite to say that moving changes the load order only, conflicts are decided on the Conflicts tab.
3. `SnapshotBuilder.cs` lines 171 and 181: "choose a winner in Priority & conflicts" names a tab that does not exist; write "choose a winner on the Conflicts tab of MOD DETAILS". Adjust asserted texts in tests (`rg "Priority & conflicts" tests`).

Done when: checks pass, `rg "Priority & conflicts|come from another mod"` finds nothing in `src`, `tests`, `docs`. No A item (texts).

## O47. Clean-up (`docs/previews/`, `src/Afterlife.App/ViewModels/MainViewModel.OrderKeys.cs`, `MainViewModel.cs`, a new `MainViewModel.*.cs` partial)

Can start now.

1. Delete the old previews that still show LOAD BEFORE: `docs/previews/conflicts-per-mod.html`, `guide-pages.html`, `new-category.html` and `new-category.md`, after `rg` shows nothing links to them (if something does, fix or drop the link).
2. Remove the unused `using` in `MainViewModel.OrderKeys.cs` (and any other unused `using` the build warns about in `MainViewModel*.cs`).
3. `MainViewModel.cs` has 616 lines, over the 600 limit in `CLAUDE.md`. Move one coherent group of members (e.g. the start-up or status helpers) to a new partial file named after it, with no change of behaviour; aim under 550 lines.

Done when: checks pass, `MainViewModel.cs` under 600 lines. No A item (nothing visible changes).

## F14. Mod versions per profile, "Remove from this profile" (waits for B15)

Waits for the owner's answer to B15 in `UKOLY.md`. Why Fable: it changes the data of profiles and the library (one mod in several versions at once), a migration of stored profiles.

From the Nexus forum (RyzhikID, beta.9, video youtu.be/gEdhSBhV8oU, 12 Dec): one profile per game patch (CORE 2.50 in the game, new CORE 2.51 copied from it). In 2.51 he wanted to drop Hotscenes RU (a translation for 5.42.0; Hotscenes waits for 5.43.0) only for that profile; the only way was DELETE EVERYWHERE, which took it from Street, 2.50, 2.51 and the game. Today `ReplaceVersion` changes the version in all profiles and a mod can only be deleted everywhere.

The steps are written once B15 is decided (variant 1: UPDATE only in the active profile, the old version stays in the others and in the library while a profile uses it, plus REMOVE FROM THIS PROFILE; variant 2: only REMOVE FROM THIS PROFILE). The production session writes them here before it starts F14.

## F-check. Final check of the batch

After the other packages. Goes through the batch commits against the packages and the handovers, mostly "Not verified" and "Decided myself"; runs the checks; fixes and notes what it finds. Then the batch is closed (`D:/_AI/_skills/ukoly-a-fronty/references/uzavreni-davky.md`).

## How to start

One production session (Opus 5.5, medium) with this sentence:

```
Načti skilly alt, kohn, afterlife a ukoly-a-fronty (zdroje D:/_AI/_skills/<skill>/SKILL.md).
Přečti D:/_AI/afterlife/repo/FRONTA.md, povolej sub-agenty a proveď dávku 11:
- F13 sub-Fable: konflikty (vybraný vítěz u tří modů, KEEP THIS u modu ve hře); hotovo = testy z bodu 3
- O46 sub-Opus: kontrola nové verze jen z tagů v*; hotovo = testy z bodu 3
- O47 sub-Opus: úklid náhledů, using, MainViewModel.cs pod 600 řádků
- S6 sub-Sonnet: hlášky FlipText a snapshot, řádek 53 návodu; až po F13
- F14 vynech, pokud B15 v UKOLY.md není rozhodnuté
Na konci F-check novým sub-Fable, CI přes gh workflow run build.yml --ref batch-11, předávky a uzavření dávky. Do main slučuj až po mém „sloučit“.
```
