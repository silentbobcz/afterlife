# AFTERLIFE: queue for the models (batch 10)

Built 29 November 2026 from the owner's backlog (two bug reports from Nexus, the handover of O40, the final check of batch 9, the CI run of batch 9). What waits for the owner is in [UKOLY.md](UKOLY.md); the results of A24–A44 are not in yet and nothing there blocks this batch.
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Every helper works in its own worktree started from the **local** `main` and named after the package (`git worktree add ../wt/b10-f12 -b b10-f12 main`); the production session collects the patches in one work branch `batch-10`. The local `main` may be ahead of GitHub: never start from `origin/main`.
Checks: `dotnet test tests/Afterlife.Tests` and `dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true`. The owner's PC has no .NET 10 SDK: push `batch-10` and run `gh workflow run build.yml --ref batch-10` once for the whole batch.
Skills: alt, kohn, afterlife, ukoly-a-fronty (sources in `D:/_AI/_skills/<skill>/SKILL.md`; code rules in `D:/_AI/_skills/kohn/references/kod.md`; workflows in `D:/_AI/_skills/kohn/references/github.md`; claiming a package in `D:/_AI/_skills/ukoly-a-fronty/references/prevzeti-balicku.md`; production in `D:/_AI/_skills/ukoly-a-fronty/references/vyroba-jednim-vlaknem.md`).

## Rules for every package

- `CLAUDE.md` holds the standing rules (English only, journaled deployment untouched, file size limits, logs, tokens from `App.xaml`). They are not repeated here.
- **A package marked `▶ running` is done by nobody else.** The production session claims all the packages it starts with one commit of this file to `main` before the first helper runs (`▶ running: batch 10 production, Opus, <date hh:mm>`).
- Helpers do not commit and do not write to `FRONTA.md`, `UKOLY.md`, `CHANGELOG.md` or `docs/HOW-IT-WORKS.md`. Each returns its changelog line and map lines in its report. A helper that finds changes in its worktree it did not make stops and reports it.
- `MainViewModel.cs` and `MainWindow.xaml` take no new code: new logic goes to a partial file next to them; only a call may change or go.
- What cannot run outside Windows (the window, the real game) goes to the handover as "not verified" with steps for an A item. Every A item names full paths (the test build as `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe`) and a click path.
- No package pushes `main` (C12: `main` is pushed only with a release). Version: the production session bumps to `1.0.0-beta.9` once for the batch.

## Packages

| Package | Runs as | What | Status |
|---|---|---|---|
| F12 | sub-Fable | Conflicts: one source for the Conflict count, USE THIS MOD that visibly takes, no LOAD BEFORE on the tab | ✅ checked |
| O45 | sub-Opus | `RefreshCommand` with no binding; the first-run setup overwrites the result of the version check | ✅ checked |
| S5 | sub-Sonnet | CI: GitHub actions off Node.js 20 | ✅ checked |
| F-check | sub-Fable | Final check of the batch | ✅ done (29 Nov, CI green, 623 tests) |

All three packages can run side by side; they touch different files. Near miss: F12 may need a call in a `MainViewModel.*.cs` partial and O45 changes `MainViewModel.cs` and `MainViewModel.Settings.cs`; if F12 needs `MainViewModel.cs` itself, join it after O45.

## F12. Conflicts: one source for the Conflict count, USE THIS MOD that visibly takes, no LOAD BEFORE on the Conflicts tab (`src/Afterlife.Infrastructure/ModFilter.cs`, `Overview.cs`, `ConflictGroups.cs`; `src/Afterlife.App/ViewModels/MainViewModel.CollectionChapters.cs`, `MainViewModel.Library.cs`, `ConflictsVm.cs`, `Views/Conflicts.xaml`, `Views/Panels.xaml`)

Can start now. Why Fable: it changes what the conflict overview reports as the winner of a file and removes a decision path; a wrong change shows the user a different file than the game loads.

Diagnosis (29 Nov, read-only): both Nexus reports (beta.4) are fixed in the current code by `df5aafe`; what remains is below. The owner decided (29 Nov): LOAD BEFORE goes from the Conflicts tab and the texts are corrected.

1. **One predicate for the "needs attention" facets.** Today the block header counts (`Upd/Con/Mis` in `MainViewModel.CollectionChapters.cs:32-34`) and the filter facets (`ModFilter.cs:25-26`) are written twice; Missing still differs (header `Missing.Count > 0`, filter also `State == MissingRequirement`). Add `ModFilter.NeedsUpdate/NeedsConflict/NeedsMissing(ModOverview)` in `ModFilter.cs`, use them in `Facets` and in the three header counters. Do not touch `MainViewModel.cs` (O45 works there).
2. **A held-back file shows its chosen winner.** `Overview.cs:437` takes the winner only from the deployed snapshot, so after USE THIS MOD on one row of the "Nobody (held back)" group the row stays held back while the status says "Winner chosen". Fall back to the chosen winner when nobody is deployed for the path and that winner is among the providers (`profile.PathWinners`). Check `FlipText` (`MainViewModel.Blocks.cs:131-150`) and `ConflictGrouping` with the new winner.
3. **Say what is left.** In `SetWinnerAsync` (`MainViewModel.Library.cs:168`): when the mod is still in Conflict after the refresh, the status says how many files are still undecided and points to USE THIS MOD FOR ALL n FILES (English UI text).
4. **No LOAD BEFORE on the Conflicts tab.** Same-path files are decided only by the winner choice, never by load order (`SnapshotBuilder` order fallback runs only for identical contents). Remove the row and group LOAD BEFORE buttons and their commands (`ConflictGroups.cs:25-28`, `ConflictsVm.cs`, `Views/Conflicts.xaml`); keep the load order in MODS and the `LoadBeforeRule` code if something else uses it (list what in the handover, remove it if nothing does). Correct the texts: `ConflictGroups.cs:107-110` ("load order decides …") and `:135`, and the help line in `Views/Panels.xaml` around line 482. Update the guide if it describes LOAD BEFORE in conflicts (`docs/guide/`, `docs/FAQ.md`).
5. **Tests** (`ModFilterTests.cs`, `ConflictGroupingTests.cs` with `TestEnv`, `SnapshotBuilderTests.cs`): after winner chosen, all off, apply, all on, every mod has `Facets.Contains(Conflict) == NeedsConflict`; two differing loose files held back, winner on one → that path `ThisModWins`, the other still held back, state still Conflict, second path → no Conflict; the same with two same-named `.archive` files; `Reorder` does not decide a same-path archive conflict, `WithWinner` does; a rule naming a disabled winner is ignored. Adjust the asserted texts at `ConflictGroupingTests.cs:57,66`.

Done when: checks pass. A items for the owner: the header count equals the Conflict filter after the off/on sequence; USE THIS MOD on one row moves it under "This mod wins" and the status says how many are left; USE THIS MOD FOR ALL n FILES in one click; no text on the tab says load order decides. A40 (LOAD BEFORE in conflicts) is cancelled: move it to Done with that note. Not verifiable outside Windows: the window and the real game.

**Handover F12** (29 Nov, sub-Fable; checked by the production session and the final check)
- State: done, `dee1709` on `batch-10`.
- Changed: `ModFilter.cs` (`Needs*`), `Overview.cs`/`OverviewLookup.cs` (`ChosenWinner`, `ConflictInfo.WinnerHeldBack/Undecided`), `ConflictGroups.cs` (status texts, no LOAD BEFORE), `ConflictsVm.cs`, `MainViewModel.Library.cs`, `MainViewModel.OrderKeys.cs`, `MainViewModel.CollectionChapters.cs`, `Conflicts.xaml`, `Panels.xaml`, guide chapter; `LoadBeforeRule.cs` and its tests deleted.
- Decided itself: LoadBeforeRule removed (the tab was its only user); identical shared files do not count as "left"; WIN ALL / FOR ALL add the same "still held back" sentence; the header Missing count also counts state MissingRequirement.
- Final check: three texts still said the load order decides conflicts (drag help, load list header, guide); fixed in `fbae745`. A chosen winner that is not deployed while another mod is (three-mod case) and `FlipText` after a reorder: to the backlog.
- Not verified: the window and the real game → A45; A40 cancelled.

## O45. Loose ends in the view model: `RefreshCommand`, first-run setup and the version check (`src/Afterlife.App/ViewModels/MainViewModel.cs`, `MainViewModel.Settings.cs`, the first-run setup view model, `SettingsVm.cs`)

Can start now.

1. `RefreshCommand` (`[RelayCommand] Refresh` in `MainViewModel.cs`, near the end of the file) is bound nowhere (O40 found it). Check XAML, code-behind and key bindings (`rg "RefreshCommand|Refresh\b"`); if nothing uses it, remove it; if a visible REFRESH button should use it, bind it. Say which in the handover.
2. On the very first start, the first-run setup saves its settings over the result of the new-version check that ran meanwhile (the time of the check and the version found, added in O44); the check then runs again at the next start. Make the setup save only the fields it owns (e.g. build the new settings from the current ones with `with`, read right before saving), so the check result stays.
3. Look for other places that save the whole settings object from an old copy while something else may have changed it (the version check, the setup, Settings pages); fix the same bug where it is the same, list the rest in the handover.
4. Tests: the first-run setup saved after a version check keeps the check time and the found version.

Done when: checks pass; nothing visible changes for the owner (no A item needed unless step 1 binds a button).

**Handover O45** (29 Nov, sub-Opus)
- State: done, `fb2e390`. `RefreshCommand` removed (unused; REFRESH and F5 use `RefreshLibraryCommand`); setup and library move save through `AppSettings.SaveLibraryRoot` (fresh Load + `with`); `Load/Save` take an optional file for tests.
- Decided itself: the first-run setup keeps every other saved field instead of resetting them. No A item (nothing visible).

## S5. CI: GitHub actions off Node.js 20 (`.github/workflows/build.yml`)

Can start now.

1. The CI run of batch 9 warned that `actions/checkout@v4`, `actions/setup-dotnet@v4` and `actions/upload-artifact@v4` run on Node.js 20. Find the current major version of each action used in `build.yml` (also `actions/download-artifact@v4` and `softprops/action-gh-release@v2`) on its GitHub releases page (`gh release list -R actions/checkout` and so on), and move each to the newest major that runs on a newer Node.js.
2. Read the release notes of every new major for breaking changes that touch this workflow (artifact names and paths, `retention-days`, merging of artifacts, `dotnet-version` input) and adjust the steps so the jobs do the same thing as before.
3. Change nothing else in the workflow (rules in `D:/_AI/_skills/kohn/references/github.md`: one build per version, artifact retention as it is).

Done when: the CI run of the batch (`gh workflow run build.yml --ref batch-10`, started once by the production session) is green, makes the same artifacts as before (Offline zip, `AFTERLIFE-full-test`) and shows no Node.js 20 warning.

**Handover S5** (29 Nov, sub-Sonnet)
- State: done, `83e1041`: checkout v7, setup-dotnet v6, upload-artifact v7, download-artifact v8, action-gh-release v3 (all node24); inputs unchanged. CI green; the release job runs only on a tag (first real test at the next release).

## F-check

Go through the commits of the batch against these packages and their handovers, most of all "not verified" and "decided myself"; run the checks and the CI once; fix what you find and write it down. Then merge into the local `main`, bump to `1.0.0-beta.9`, write the A items into `UKOLY.md` and close the batch (`D:/_AI/_skills/ukoly-a-fronty/references/uzavreni-davky.md`); `archiv/` keeps three batches, so `archiv/FRONTA-7-davka.md` goes.

## Not in this batch

- D7 / A29: waits for the Client ID from Nexus.
- Results of A24–A44: not in yet; what fails becomes a package of the next batch, or of this one if the owner says so before it runs.

## How to start

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty
povolej sub-agenty a proveď: Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a vyrob 10. dávku. Balíky:
- F12 (sub-Fable): konflikty podle diagnózy v balíku (jedno pravidlo pro počet a filtr Conflict, vybraný vítěz se ukáže hned, hláška kolik zbývá, LOAD BEFORE pryč ze záložky Conflicts, opravené texty); hotovo, když projdou testy z bodu 5.
- O45 (sub-Opus): RefreshCommand bez vazby smazat nebo napojit a průvodce prvním startem nepřepíše výsledek kontroly verze (MainViewModel.cs, MainViewModel.Settings.cs, SettingsVm.cs); hotovo, když projde test uložení průvodce po kontrole verze.
- S5 (sub-Sonnet): akce v .github/workflows/build.yml na verze bez Node.js 20; hotovo, když je běh CI dávky zelený bez varování a se stejnými artefakty.
Pořadí: všechny tři vedle sebe; když F12 potřebuje změnit MainViewModel.cs, spoj ho až po O45. Vynech A29 (čeká na D7).
Nakonec nech sub-agenta Fable zkontrolovat, co ostatní sub-agenti provedli, oprav nálezy, zapiš předávky a dávku uzavři.
```

Model: Claude Opus 5.5, medium reasoning.
