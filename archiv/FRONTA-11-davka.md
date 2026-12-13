# AFTERLIFE: queue for the models (batch 11)

Built 13 December 2026 from the owner's backlog (the Nexus forum post and video of RyzhikID on beta.9, the final check of batch 10, the handover of F12). What waits for the owner is in [UKOLY.md](UKOLY.md); the results of A24–A45 are not in yet and nothing there blocks this batch.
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
| F13 | sub-Fable | Conflicts: chosen winner in the three-mod case; "keep this" for the mod already in the game | ✅ checked |
| O46 | sub-Opus | New-version check: only `v*` tags (beta.9 offers the OAuth test build) | ✅ checked |
| S6 | sub-Sonnet | Two misleading texts: the conflict note after a move, the snapshot error | ✅ checked |
| O47 | sub-Opus | Clean-up: old previews, unused `using`, `MainViewModel.cs` under 600 lines | ✅ checked |
| F14 | sub-Fable | A setting: an update changes every profile or only the active one (RyzhikID) | ✅ checked |
| F-check | sub-Fable | Final check of the batch | ✅ done |

F13, O46, S6, O47 and F14 can run side by side. Near misses: S6 changes `MainViewModel.Blocks.cs` and F13 may read `FlipText` there (step 1 of F13 decides the winner `FlipText` sees): run S6 after F13, or in the same session. O47 moves code out of `MainViewModel.cs` only; if F13 needs a call there, join it after O47. F14 and F13 both touch `MainViewModel.*` partials but different ones (`Updates.cs` against `Library.cs`).

## F13. Conflicts: the chosen winner in the three-mod case, "keep this" for the mod already in the game (`src/Afterlife.Infrastructure/Overview.cs`, `OverviewLookup.cs`, `ConflictGroups.cs`; `src/Afterlife.App/ViewModels/ConflictsVm.cs`, `MainViewModel.Library.cs`, `Views/Conflicts.xaml`)

Can start now. Why Fable: it changes what the conflict overview reports as the winner of a file; a wrong change shows the user a different file than the game loads (same area as F12).

1. **Chosen winner that is not deployed yet, three mods on one path.** F12 made a held-back file show its chosen winner (`ChosenWinner`, `ConflictInfo.WinnerHeldBack/Undecided`). When mod A is deployed for a path, the user chose mod B, and a third mod C also brings the file (two different disputes on one path), B's row lands under "‹A› wins" with a USE THIS MOD button that changes nothing. Show B's row as "is chosen · in the game once you APPLY" in this case too, and drop the no-op button. Check `FlipText` (`MainViewModel.Blocks.cs`) and `ConflictGrouping` with the new state.
2. **"Keep this" for the mod already in the game.** On the Conflicts tab of a mod that is deployed for a disputed path, there is no button to keep it; a newly added mod with the same file stays in Conflict until it wins or is switched off. Give the deployed mod's row a button (text e.g. KEEP THIS MOD; one for the group, like WIN ALL n) that records it as the chosen winner (`WithWinner`, `profile.PathWinners`), so both mods leave the Conflict state.
3. **Tests** (`ConflictGroupingTests.cs` with `TestEnv`, `SnapshotBuilderTests.cs`): three mods A deployed, B chosen, C → B's row is "chosen", no USE THIS MOD; after APPLY B is in the game. Two mods, A deployed, KEEP THIS on A → neither mod in Conflict, the snapshot unchanged. Both with a loose file and a same-named `.archive`.

Done when: checks pass. A item for the owner: the three-mod case and KEEP THIS on the deployed mod, with the click path. Not verifiable outside Windows: the window and the real game.

**Handover F13** (13 Dec, sub-Fable)
- State: done. Changed: `OverviewLookup.cs` (`Conflicts()` moved here), `Overview.cs` (`ConflictInfo.NowFrom`), `ConflictGroups.cs`, `ConflictsVm.cs`, `Conflicts.xaml`, guide chapter; tests `ConflictWinnerTests.cs` (new), `ConflictGroupingTests.cs`, `SnapshotBuilderTests.cs`. Commit fcd8850.
- Verified: CI green (649 tests, run 49161402445). Not verified: the window, the real game (A46).
- Decided myself: the literal three-mod case did not exist (a chosen B always wins in the snapshot); the real bug was B held back by a conflict on another path while A is in the game. The row says "in the game once its other conflicts are decided · until then from ‹A›" instead of "once you APPLY" (APPLY alone does not bring B in). The group KEEP button reuses the WIN ALL slot.
- For later: a mod whose every file is won after KEEP THIS MOD stays "+ PENDING · APPLY" (no-op plan, `Overview.cs` `Classify`); in the backlog.

## O46. New-version check reads only release tags `v*` (`src/Afterlife.Infrastructure/AppUpdateCheck.cs`, tests)

Can start now. Seen in the video of RyzhikID (12 Dec): beta.9 shows "NEW VERSION 1.0.0-beta.OAUTH2.1". That release is a test build for Nexus Mods (tag `1.0.0-beta.OAUTH2.1`, without `v`) and must stay on GitHub; by semver `beta.OAUTH2.1` > `beta.9` (words sort after numbers).

1. In the GitHub source (`ParseReleases` around line 137, or in `Newest`), take only tags that start with `v` followed by a version (`v1.0.0-beta.9`); other tags are skipped. Say in the doc comment why.
2. `KnownNewer` (line ~79) shows a version found earlier and stored in the settings. A user who already stored `1.0.0-beta.OAUTH2.1` must not see it until the next daily check: skip a stored version that the new rule would skip (it has no `v` tag, or compare the stored URL/tag), so the mark goes at the next start.
3. Tests: a list with `v1.0.0-beta.9`, `1.0.0-beta.OAUTH2.1` and `v1.0.0-beta.10` gives `beta.10`; with only the first two, beta.9 is the newest; stored `1.0.0-beta.OAUTH2.1` is not shown.

Done when: checks pass. A item: after the release of beta.10, beta.9 offers beta.10, not the OAuth build (fold it into A44 if that is still open).

**Handover O46** (13 Dec, sub-Opus)
- State: done. Changed: `AppUpdateCheck.cs` (`IsReleaseTag`, `IsSkippedTagPage`, `KnownNewer`), `AppUpdateCheckTests.cs`. Commit 47d32a8.
- Verified: CI green (649 tests, run 49161402445). Not verified: a real check against GitHub after beta.10 (folded into A44).
- Decided myself: the filter sits in the GitHub source, not in `Newest`; `V1.0.0` (capital) is not a release tag; a stored test build is only hidden, the next daily check replaces it.

## S6. Two misleading texts (`src/Afterlife.App/ViewModels/MainViewModel.Blocks.cs`, `src/Afterlife.Core/SnapshotBuilder.cs`, `docs/guide/conflicts-and-load-order.md`)

Run after F13 or in the same session (F13 may touch `FlipText`).

1. `FlipText` (`MainViewModel.Blocks.cs` ~141) says after a move in the order that "n conflicting files now come from another mod". Since F12 the order never decides files with the same path (only the chosen winner does), so the sentence is wrong. Remove `FlipText` and `Winners()` and their use in the move message; if F13 left a case where a move really changes a winner, say so in the handover instead of keeping the text.
2. Guide `docs/guide/conflicts-and-load-order.md` line 53: the sentence that AFTERLIFE tells you when a conflict changes after a move; rewrite to say that moving changes the load order only, conflicts are decided on the Conflicts tab.
3. `SnapshotBuilder.cs` lines 171 and 181: "choose a winner in Priority & conflicts" names a tab that does not exist; write "choose a winner on the Conflicts tab of MOD DETAILS". Adjust asserted texts in tests (`rg "Priority & conflicts" tests`).

Done when: checks pass, `rg "Priority & conflicts|come from another mod"` finds nothing in `src`, `tests`, `docs`. No A item (texts).

**Handover S6** (13 Dec, sub-Sonnet)
- State: done. Changed: `MainViewModel.Blocks.cs` (`FlipText`, `Winners` gone), `SnapshotBuilder.cs` (2 texts), guide chapter (one sentence, shortened by the production session). Commit 73a8729.
- Verified: the `rg` check is empty in `src`, `tests`, `docs`, `site`; CI green (649 tests, run 49161402445). No test asserted the old texts.
- Note: per F13 a move can still change the reported winner name only for identical files, no rule, none in the game; nothing changes in the game, so the text went.

## O47. Clean-up (`docs/previews/`, `src/Afterlife.App/ViewModels/MainViewModel.OrderKeys.cs`, `MainViewModel.cs`, a new `MainViewModel.*.cs` partial)

Can start now.

1. Delete the old previews that still show LOAD BEFORE: `docs/previews/conflicts-per-mod.html`, `guide-pages.html`, `new-category.html` and `new-category.md`, after `rg` shows nothing links to them (if something does, fix or drop the link).
2. Remove the unused `using` in `MainViewModel.OrderKeys.cs` (and any other unused `using` the build warns about in `MainViewModel*.cs`).
3. `MainViewModel.cs` has 616 lines, over the 600 limit in `CLAUDE.md`. Move one coherent group of members (e.g. the start-up or status helpers) to a new partial file named after it, with no change of behaviour; aim under 550 lines.

Done when: checks pass, `MainViewModel.cs` under 600 lines. No A item (nothing visible changes).

**Handover O47** (13 Dec, sub-Opus)
- State: done. Deleted the four previews; removed `using Afterlife.Infrastructure` from `MainViewModel.OrderKeys.cs`; profile commands moved verbatim to `MainViewModel.Profiles.cs`; `MainViewModel.cs` 616 → 550 lines; the one link (a comment in `Conflicts.xaml`) dropped. Commit f05be45.
- Verified: moved block compared line by line with the removed one; CI green (649 tests, run 49161402445).

## F14. A setting: an update changes every profile (default) or only the active one (`src/Afterlife.Infrastructure/LibraryService.cs`, `Coordinator.cs`, `AppSettings.cs`; `src/Afterlife.App/ViewModels/MainViewModel.Updates.cs`, `Overlays/SettingsVm*.cs`, `Views/SettingsView.xaml`; tests)

Can start now (B15 decided 13 Dec: only the setting now; choosing a version per mod and "Remove from this profile" come later, they are in the backlog). Why Fable: one mod in two versions in the library at once, and the clean-up that deletes the old version must not delete a version another profile still uses.

From the Nexus forum (RyzhikID, beta.9, video youtu.be/gEdhSBhV8oU, 12 Dec): one profile per game patch (CORE 2.50 in the game, new CORE 2.51 copied from it). In 2.51 he wanted to drop Hotscenes RU (a translation for 5.42.0; Hotscenes waits for 5.43.0) only for that profile; the only way was DELETE EVERYWHERE, which took it from Street, 2.50, 2.51 and the game. Today `ReplaceVersion` changes the version in all profiles and a mod can only be deleted everywhere.

1. **The setting.** `AppSettings`: a new field (e.g. `UpdateOnlyActiveProfile`, default `false` = today's behaviour). Settings, the page with the updates: a switch "When a mod is updated: change it in every profile / only in the active profile" with one line of help. Save only this field (O45 rule: build from the current settings with `with`).
2. **Update in one profile.** `ReplaceVersion(oldId, newId, profileId?)`: with a profile id, only that profile changes (entry, `PathWinners`, `Overrides`); collections and categories follow only when no profile uses the old version any more. `ReplaceOlderAsync` (`MainViewModel.Updates.cs` ~396) passes the active profile when the setting is on; a batch of updates too. The log line says which profile.
3. **Keep the old version while a profile uses it.** The clean-up after an update (`_replacedOld`, `MainViewModel.Updates.cs` ~415–430) deletes the old version only when no profile (system profiles aside) has it; otherwise it stays in the library and the status says "‹mod› ‹old› stays in profiles ‹names›". Updating the same mod later in another profile replaces it there and then the old version goes.
4. **What the list shows.** Both versions are in the library, the MODS list of each profile shows its own entry. Check that the update check does not offer the new version as a fresh download for the profile with the old one: it offers UPDATE, which replaces it in that profile (the new version is already in the library, no download). Write in the handover what the list and MOD DETAILS show in the other profile.
5. **Tests:** setting off → every profile changes, old version deleted (today's tests unchanged). Setting on, two profiles with the mod → only the active one has the new version, the other keeps the old one with the same position and on/off, the old version is not deleted; then update in the second profile → old version gone. A collection follows only after the last profile.

Done when: checks pass. A item for the owner (the RyzhikID case): two profiles with the same mod, the switch on, UPDATE in one profile, the other keeps the old version and the game in it is unchanged; then UPDATE in the second. Not verifiable outside Windows: the window.

**Handover F14** (13 Dec, sub-Fable)
- State: done. Changed: `AppSettings.cs`, `LibraryService.cs` (`ReplaceVersion(…, profileId)`, `ProfilesUsing`), `Coordinator.cs`, `MainViewModel.Updates.cs`, `MainViewModel.Versions.cs`, `SettingsView.xaml`; new `ProfileUpdates.cs`, `MainViewModel.ProfileUpdates.cs`, `SettingsVm.Updates.cs`, `ProfileUpdateTests.cs`. Commits 5715e04, 30b4e0c (F-check fix).
- Verified: CI green (649 tests, run 49161402445). Not verified: the window, the view-model flows (UPDATE from the library, UPDATE ALL) have no unit test (A47).
- Decided myself: with Mods off selected the update changes every profile; the new version takes the old one's category; an unknown profile id throws; "leftover old versions" at start skips a version a profile still uses.
- What the other profile shows: the MODS list lists every library package, so both versions are visible; the old one keeps place and on/off with the UPDATE badge, the new one is listed off. MOD DETAILS shows "Newer on Nexus"; UPDATE there needs no download.
- For later (backlog): the UPDATE badge stays on the other profile's old version in the updated profile; the download path switches an off mod on (pre-existing); a stale offer after a second update in the first profile.

## F-check. Final check of the batch

After the other packages. Goes through the batch commits against the packages and the handovers, mostly "Not verified" and "Decided myself"; runs the checks; fixes and notes what it finds. Then the batch is closed (`D:/_AI/_skills/ukoly-a-fronty/references/uzavreni-davky.md`).

**Handover F-check** (13 Dec, new sub-Fable): no blocking bug. Fixed: Premium UPDATE ALL listed another profile's old version under "Not updated" (30b4e0c). Found and moved to the backlog: the pending state after KEEP THIS MOD, the UPDATE badge on another profile's version, an off mod switched on by a download update, a stale offer, the KEEP tooltip wording. CI green (649 tests, run 49161402445).

## How to start

One production session (Opus 5.5, medium) with this sentence:

```
Načti skilly alt, kohn, afterlife a ukoly-a-fronty (zdroje D:/_AI/_skills/<skill>/SKILL.md).
Přečti D:/_AI/afterlife/repo/FRONTA.md, povolej sub-agenty a proveď dávku 11:
- F13 sub-Fable: konflikty (vybraný vítěz u tří modů, KEEP THIS u modu ve hře); hotovo = testy z bodu 3
- O46 sub-Opus: kontrola nové verze jen z tagů v*; hotovo = testy z bodu 3
- O47 sub-Opus: úklid náhledů, using, MainViewModel.cs pod 600 řádků
- S6 sub-Sonnet: hlášky FlipText a snapshot, řádek 53 návodu; až po F13
- F14 sub-Fable: volba v nastavení, aktualizace jen v aktivním profilu; hotovo = testy z bodu 5
Na konci F-check novým sub-Fable, CI přes gh workflow run build.yml --ref batch-11, předávky a uzavření dávky. Do main slučuj až po mém „sloučit“.
```
