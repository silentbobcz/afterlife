# AFTERLIFE: queue for the models (batch 12)

Built 16 December 2026 from the owner's backlog: a version of a mod per profile and "Remove from this profile" (the follow-up of F14 the owner planned for 16 December, case of RyzhikID), and the findings of the final check of batch 11. What waits for the owner is in [UKOLY.md](UKOLY.md); the results of A24–A47 are not in yet.
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Every helper works in its own worktree started from the **local** `main` and named after the package (`git worktree add ../wt/b12-f15 -b b12-f15 main`); the production session collects the patches in one work branch `batch-12`. The local `main` may be ahead of GitHub: never start from `origin/main`.
Checks: `dotnet test tests/Afterlife.Tests` and `dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true`. The owner's PC has no .NET 10 SDK: push `batch-12` and run `gh workflow run build.yml --ref batch-12` once for the whole batch.
Skills: alt, kohn, afterlife, ukoly-a-fronty, for O48 and O51 also grafika-cyberpunk (sources in `D:/_AI/_skills/<skill>/SKILL.md`; code rules in `D:/_AI/_skills/kohn/references/kod.md`; workflows in `D:/_AI/_skills/kohn/references/github.md`; claiming a package in `D:/_AI/_skills/ukoly-a-fronty/references/prevzeti-balicku.md`; production in `D:/_AI/_skills/ukoly-a-fronty/references/vyroba-jednim-vlaknem.md`).

## Rules for every package

- `CLAUDE.md` holds the standing rules (English only, journaled deployment untouched, file size limits, logs, tokens from `App.xaml`). They are not repeated here.
- **A package marked `▶ running` is done by nobody else.** The production session claims all the packages it starts with one commit of this file to `main` before the first helper runs (`▶ running: batch 12 production, <model>, <date hh:mm>`).
- Helpers do not commit and do not write to `FRONTA.md`, `UKOLY.md`, `CHANGELOG.md` or `docs/HOW-IT-WORKS.md`. Each returns its changelog line and map lines in its report. A helper that finds changes in its worktree it did not make stops and reports it.
- `MainViewModel.cs` and `MainWindow.xaml` take no new code: new logic goes to a partial file or a view next to them; only a call or a reference may change.
- What cannot run outside Windows (the window, the real game) goes to the handover as "not verified" with steps for an A item. Every A item names full paths (the test build as `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe`) and a click path.
- No package pushes `main` (it is pushed only with a release). Version: the production session bumps to `1.0.0-beta.11` once for the batch.
- `docs/HOW-IT-WORKS.md` has 29.4 kB of the 30 kB limit: when the map lines of this batch take it over, the production session moves one area to `docs/mapa/<area>.md`.

## Packages

| Package | Runs as | What | Status |
|---|---|---|---|
| O48 | sub-Opus | Static preview: version per profile, one row per mod, Remove from this profile (design, no code) | ✅ checked |
| F15 | sub-Fable | Data: which version a profile uses, choosing a version, removing from one profile | ✅ checked |
| O49 | sub-Opus | Updates: UPDATE badge of another profile's version, switched-off mods stay off, stale offers | ✅ checked |
| O50 | sub-Opus | A mod with nothing of its own to add is not "PENDING"; texts of KEEP THIS MOD | ✅ checked |
| F-check | sub-Fable | Final check of F15, O49 and O50 | ✅ checked |
| O51 | sub-Opus | The window for version per profile and Remove from this profile | carried over to batch 13 (B16 is open) |

O48, F15 and O50 run side by side; O49 starts from the result of F15 (same files). Near miss: O50 changes `Classify` in `Overview.cs`, F15 adds its flag to `ModOverview` in the same file; different places, the production session joins them.

## O48. Static preview: version per profile and Remove from this profile (`docs/previews/profile-versions.html`)

Can start now. Design, no code in `src`. Model for the look and the tokens: `docs/previews/settings-tabs.html`; today's window: the MOD DETAILS panel in `src/Afterlife.App/MainWindow.xaml` (~1040–1204, footer with DELETE EVERYWHERE), the row template in the same file, the bulk bar `docs/previews/bulk-bar.html`. The window keeps its present look; only the new parts are designed.

Example data: profiles CORE 2.50 and CORE 2.51; Hotscenes 5.42.0 (used by 2.50) and 5.43.0 (used by 2.51); Hotscenes RU, a translation only 2.50 should have.

1. **Version in MOD DETAILS, two variants:** (1, recommended) a version line under the name with a drop-down of the versions in the library, each with the profiles that use it; (2) a list "VERSIONS" on the Overview tab with USE IN THIS PROFILE per version. Show also: only one version in the library (no drop-down), a mod with an update on offer, and the state after a choice that still has to be applied.
2. **One row per mod in MODS:** the row shows the version of the selected profile and a small mark when the library has others (e.g. `2 VERSIONS`). Show the same mod in both profiles side by side.
3. **Remove from this profile:** its place next to DELETE EVERYWHERE in MOD DETAILS and in the bulk bar, the confirmation text (which profile, which other profiles keep it, that the mod stays in the library and leaves the game with APPLY) and the way back: where the user finds a mod removed from this profile and ADD TO THIS PROFILE.
4. **Texts:** say that versions exist side by side only when Settings → 03 Updates → "Change it only in the selected profile" was on at the update (otherwise an update replaces the version everywhere), and that choosing a version never deletes one.
5. At the top of the page: the questions of B16 with the recommended answer (variant 1 or 2; the place of the way back; whether the versions nobody uses are offered for deletion by the existing question OLD VERSIONS IN THE LIBRARY).

Done when: the page opens by double click without a server, fits 1280 px and 1920 px without clipped text, uses only tokens from `App.xaml`. The production session checks it in the browser and opens B16 for the owner.

**Handover O48** (16 Dec, sub-Opus)
- State: done, waits for the owner (B16). New `docs/previews/profile-versions.html`. Commit 3070763.
- Verified: rendered from disk at 1280 and 1920 px, looked through, scripted check of clipped text: none. Not verified: headless Edge gives no output on this PC, so it was rendered in Chrome.
- Decided myself: question 4 (what DELETE EVERYWHERE deletes when a mod has two versions) was added; REMOVE FROM THIS PROFILE is orange and sits above DELETE EVERYWHERE, side by side they do not fit into 340 px.

## F15. Data: the version a profile uses, choosing a version, removing a mod from one profile (`src/Afterlife.Core/Model.cs`; `src/Afterlife.Infrastructure/Profiles.cs`, `ProfileUpdates.cs`, `LibraryService.cs`, `Coordinator.cs`; a new file next to them; one call in `src/Afterlife.App/ViewModels/MainViewModel.Versions.cs`; tests)

Can start now; independent of B16 (no window). Why Fable: it changes the stored profile and the rule that decides when a version may be deleted from the library.

1. **Bug: reordering puts every mod of the library into the profile.** `ProfileService.Reorder` (`Profiles.cs` ~102) makes an entry (off) for every id it gets, and the window passes every row (`CurrentOrder`, `MainViewModel.Blocks.cs` ~110). After an update of profile 1 only and one drag, the old version is listed in profile 1 again: `ProfilesUsing(old)` names profile 1 for ever, so the old version is never deleted, and in profile 2 `ProfileUpdates.Waits` is false because the new version is listed there too. Found while building this batch by reading the code; first write the test that shows it. Reorder must not add a version of a mod the profile has in another version, nor a mod removed from the profile (point 3). Other mods that are not in the profile yet keep getting an entry as today, the order needs it.
2. **One rule for "the profile uses this version".** Today `Has`, `ProfilesUsing` and `Waits` mean "any entry". Stored profiles already carry the extra entries from point 1, so the rule must read them correctly without a migration: a version that is on is always used; an entry that is off does not count when the profile has another version of the same `ModId` on. Decide the case with all versions off (suggestion: the first in the order) and write it in the doc comment. Two files of one Nexus page kept side by side have different `ModId`s and never compete. Use the rule in `ProfilesUsing`, `Waits`, the clean-up after an update and `CheckOldVersionsAsync`. When in doubt a version stays in the library.
3. **Remove from one profile.** New operation `RemoveFromProfile(profileId, packageIds)`: the entry, `PathWinners` and `Overrides` of the mod leave that profile, its captured edits (`LayerOfModId`) too; other profiles, collections, categories and the library do not change, also when no other profile has the mod. The list shows every package of the library, so the profile must remember the removal: a new `init` property of `ProfileState` (default empty, an older stored profile loads without it), by `ModId`. `ModOverview` gets a flag for it, which nothing in the window uses until O51. Way back: `AddToProfile` (comes back switched off); `SetEnabled`/`SetEnabledMany` to on also ends the removal. A copy of the profile keeps the removals. Mods off refuses.
4. **Choose a version.** New operation `UseVersion(profileId, packageId)`: the chosen version takes the place of the version the profile uses now (position, on/off, winners, overrides), older or newer. It never deletes a version and never changes another profile or a collection. Share the body with `ReplaceVersion(…, profileId)`, do not copy it. After choosing an older version the update offer for it must point to the newer one in the library (`KeepOrEndOffer` does it in the window project; say in the handover what O49 or O51 has to call).
5. **Tests** (`ProfileUpdateTests.cs` and a new file): the bug of point 1 (update in one profile, reorder, update in the other: the old version can go); stored profiles with the extra entries; use v1, then v2 again: same place and on/off, nothing deleted; remove in one profile: the other keeps it with the same position, APPLY takes it out of the game only for the deployed profile, reorder does not bring it back, add back = off; a profile stored without the new property loads.

Done when: checks pass, today's tests unchanged except where the rule of point 2 changes the meaning (name them in the handover). Deployment files are not touched.

**Handover F15** (16 Dec, sub-Fable)
- State: done. Changed: `Model.cs` (`RemovedMods`), `ProfileUpdates.cs`, `Profiles.cs`, `LibraryService.cs`, `Coordinator.cs`, `Overview.cs` (flag), `MainViewModel.Versions.cs`, `MainViewModel.LoadOrder.cs` (outside the list: without it every refresh would reorder); tests `ProfileUpdateTests.cs`, `ProfileVersionTests.cs`. Commits 2ea9535, a2a7edd.
- Verified: CI green (673 tests, run 49901235750). No existing test changed its meaning. Not verified: the window, a real library of beta.10 (A47, A48).
- Decided myself: with all versions off every listed one counts as used (safer than "the first in the order"); a removal takes every version of the mod and its captured edits; switching off does not end a removal; `AddToProfile` adds nothing when another version is listed.

## O49. Updates with several profiles: badge, on/off, stale offers (`src/Afterlife.Infrastructure/OverviewLookup.cs`, `ProfileUpdates.cs`; `src/Afterlife.App/ViewModels/MainViewModel.ProfileUpdates.cs`, `MainViewModel.Import.cs`, `MainViewModel.Updates.cs`; tests)

Waits for F15 (its rule "the profile uses this version", the same files). All three found by the final check of batch 11.

1. **UPDATE on a version of another profile.** In a profile that is already updated, the old version (it belongs to another profile) still has the UPDATE badge and counts in UPDATE ALL. `Lookup.UpdateOf` (`OverviewLookup.cs` ~147) returns no update when the selected profile uses another version of the same `ModId`; the badge, `UpdateCount` and both lists of UPDATE ALL read it from there. With Mods off selected nothing changes. The "select that profile" answer in `UpdateFromLibraryAsync` stays as a guard.
2. **A download must not switch on a mod that was off.** `ImportDownloadedAsync` (`MainViewModel.Import.cs` ~220) and `ImportUpdatesFromFilesAsync` (`MainViewModel.Updates.cs` ~515) import the new version switched on, and `ReplaceVersion` then keeps it on (`old.Enabled || new.Enabled`). When the selected profile has the old version, import the new one without switching it on, so it takes the state of the old one, as an update from the library does. A new mod and a file kept as a mod of its own are switched on as today.
3. **Stale offer.** Profile 1 goes v1 → v2 (profile 2 keeps v1), then v2 → v3: v2 is deleted but the offer of v1 still points to v2 until the next check, so UPDATE in profile 2 downloads v2. After a replace, point the offer of **every** older version of that mod still in the library to the newest version. When the new version has no Nexus file id, end the old offer instead of keeping it (`KeepOrEndOffer`, `MainViewModel.ProfileUpdates.cs` ~70). Move the decision to a pure method in `ProfileUpdates.cs` so it can be tested.
4. **Tests:** the overview of profile 1 and profile 2 after an update in one (badge only in profile 2); v1 → v2 → v3 with profile 2 on v1 (the offer is v3); a new version without a file id (no offer); the state after an update of a switched-off mod, as far as it can be tested without the window.

Done when: checks pass. A item: an off mod updated by a download stays off; the UPDATE badge per profile (fold it into A47 if that is still open).

**Handover O49** (16 Dec, sub-Opus)
- State: done. Changed: `ProfileUpdates.cs` (`Offers`, `Newest`, `SwitchOnArrival`, `OtherVersions`), `OverviewLookup.cs`, `MainViewModel.ProfileUpdates.cs`, `.Import.cs`, `.Updates.cs`, `.SamePage.cs` (outside the list), `.Versions.cs` (the newest version by its Nexus file); tests `UpdateOfferTests.cs`. Commit 4e40808.
- Verified: CI green (673 tests, run 49901235750). Not verified: the window, real downloads (A47, A48).
- Decided myself: UPDATE never switches a mod on; a file the user brings is on only when the profile has no version of the mod; a file from Nexus replaces first the version the selected profile uses; two versions on keep both badges.

## O50. A mod with nothing of its own to add is not "PENDING" (`src/Afterlife.Infrastructure/Overview.cs`, `ModSort.cs`, `ModFilter.cs`, `ConflictGroups.cs`; tests)

Can start now. Found by the final check of batch 11 (F13).

1. After KEEP THIS MOD a mod whose every file is won by another mod shows "+ PENDING · APPLY" for ever: the plan has no step for it, so APPLY does not even appear. The same happens to a mod without files and to one identical with another. In `Classify` (`Overview.cs` ~383) `PendingAdd` only when the mod really has steps; otherwise a new `ModState` with a neutral tone, a label such as `– NO FILES OF ITS OWN IN THE GAME` (shorten it so it fits the row) and an explanation that names the mods its files come from, or says the mod has no files.
2. Go through every use of `ModState` (`ModSort`, `ModFilter`: not Pending; `Export.cs`, `Rows.cs`) and give the new state its place. The number of pending changes and APPLY must not change.
3. `KeepStatus` (`ConflictGroups.cs` ~154) ends "Apply if another mod was waiting for this choice.": say it so that it is true also when there is nothing to apply.
4. `KeepTip` and `KeepAllTip` say "already has in the game" also for a mod that is only the winner and not deployed yet: word them so they are true in both cases. Adjust `ConflictGroupingTests.cs` ~185.
5. **Tests:** KEEP THIS MOD on A with B having only that file → B has the new state, no pending change; B with one more file of its own → `PendingAdd`, deployed after APPLY; a mod identical with one in the game; a normal new mod is still `PendingAdd`.

Done when: checks pass. A item: step for the new state, folded into A46 if that is still open.

**Handover O50** (16 Dec, sub-Opus)
- State: done. Changed: `Overview.cs` (`ModState.NoOwnFiles`), `OverviewLookup.cs`, `ConflictGroups.cs`, `Export.cs`, `ModSort.cs`, `MainViewModel.Apply.cs`, guide `the-window.md`; tests `NoOwnFilesTests.cs`, `ConflictGroupingTests.cs`. Commits 2ff0edd, a2a7edd.
- Verified: CI green (673 tests, run 49901235750). Not verified: the width of the label in the row (A46).
- Decided myself: the state also holds after an apply; such a mod switched off is OFF, not PENDING REMOVAL; the apply dialog does not count it.

## F-check. Final check of the batch

After F15, O49 and O50 (O48 is a static design: the owner judges it). Done by a new helper, not by the one that wrote F15. Goes through the commits against the packages and the handovers, mostly "Not verified" and "Decided myself"; for F15 above all: can any path delete a version some profile uses, and do profiles stored by beta.10 load and behave. Runs the checks, fixes and notes what it finds.

**Result of the F-check** (16 Dec, sub-Fable, a new helper)
- No path found that deletes a version some profile uses; profiles of beta.10 load and behave (by reading and by tests).
- Fixed (a2a7edd): a mod whose only file is in the game as captured edits showed NO FILES OF ITS OWN; a bulk switch-off listed the version of another profile.
- Not changed: a version kept off as a spare next to another version that is on can be deleted when another profile updates away from it (rule of F15 point 2); notes for O51 are in its package in batch 13; smaller things are in the backlog.

## O51. The window for version per profile (`src/Afterlife.App/Views/`, new `MainViewModel.*.cs` and `Rows` partials, `docs/guide/`)

Waits for B16 (the owner approves the preview O48), F15 and O49. Not part of the first production run; when B16 is still open at the closing of the batch, O51 is carried over to the next one.

1. The version choice in MOD DETAILS in the approved variant, through `UseVersion`; the status line says what changed and that APPLY puts it into the game.
2. One row per mod in MODS: versions the selected profile does not use are not rows of their own. Check what counts rows or passes all rows on: search, filters, select all, the numbers in the headers, `CurrentOrder`, EXPORT ORDER and IMPORT ORDER. Two versions that are both on stay two rows with `VERSIONS ON`.
3. REMOVE FROM THIS PROFILE in MOD DETAILS and the bulk bar with the approved confirmation, and the way back.
4. Guide: a section in `docs/guide/the-window.md` or `nexus-mods.md` (12 kB per chapter).

Done when: checks pass. A item: the case of RyzhikID from start to end (two profiles, two versions, the translation removed from one profile only).

## What does not belong here

- Results of A24–A47: the owner has not tried them yet; what comes out of them goes to the backlog.
- Nexus login (A29): waits for the Client ID (D7).

## How to start

One production session (Opus 5.5, medium) with this sentence:

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty /grafika-cyberpunk:grafika-cyberpunk
povolej sub-agenty a proveď: Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a vyrob 12. dávku. Balíky:
- O48 (sub-Opus): statický náhled verze modu podle profilu a „Remove from this profile“ v docs/previews/profile-versions.html; hotovo, když jde otevřít dvojklikem a nic není oříznuté.
- F15 (sub-Fable): data v Profiles.cs, ProfileUpdates.cs a LibraryService.cs (oprava řazení, výběr verze, odebrání z jednoho profilu); hotovo = testy z bodu 5.
- O50 (sub-Opus): mod bez vlastních souborů ve hře není PENDING, texty KEEP THIS MOD, v Overview.cs a ConflictGroups.cs; hotovo = testy z bodu 5.
- O49 (sub-Opus): značka UPDATE podle profilu, vypnutý mod zůstane po stažení vypnutý, zastaralá nabídka, v OverviewLookup.cs, ProfileUpdates.cs a MainViewModel.Import.cs; hotovo = testy z bodu 4.
Pořadí: O48, F15 a O50 vedle sebe, O49 až po F15. Vynech O51, čeká na B16.
Nakonec nech nového sub-agenta Fable zkontrolovat F15, O49 a O50 (F-check), oprav nálezy, pusť CI přes gh workflow run build.yml --ref batch-12, zapiš předávky a předlož mi náhled O48 k rozhodnutí B16. Dávku uzavři; O51 přenes dál, pokud B16 ještě nebude rozhodnuté.
```
