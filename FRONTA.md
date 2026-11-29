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
| F12 | sub-Fable | Conflicts: the Conflict filter is empty while MODS shows conflicts; USE THIS MOD needs several clicks | ☐ waits |
| O45 | sub-Opus | `RefreshCommand` with no binding; the first-run setup overwrites the result of the version check | ☐ waits |
| S5 | sub-Sonnet | CI: GitHub actions off Node.js 20 | ☐ waits |
| F-check | sub-Fable | Final check of the batch | ☐ waits for F12, O45, S5 |

All three packages can run side by side; they touch different files. Near miss: F12 may need a call in a `MainViewModel.*.cs` partial and O45 changes `MainViewModel.cs` and `MainViewModel.Settings.cs`; if F12 needs `MainViewModel.cs` itself, join it after O45.

## F12. Conflicts: empty Conflict filter, USE THIS MOD that does not take (`src/Afterlife.App/ViewModels/FilterPanelVm.cs`, `Rows.cs`, `ConflictsVm.cs`, `MainViewModel.Library.cs`, conflict code in `Afterlife.Core`/`Afterlife.Infrastructure`)

Can start now. Why Fable: two bugs without a known cause from real libraries with hundreds of mods; the conflict state, the winners in the profile and the refresh after a change all meet here, and a wrong fix changes which file goes into the game.

Both reports came from users of 1.0.0-beta.4; the conflict tab was regrouped in batch 7 (O34). First find out whether each bug still exists in the current code, then fix it.

1. **Conflict filter empty.** Report: after switching all mods off at once, deleting the game's `r6/cache`, letting the game fill the missing files and switching the mods on again, FILTERS → NEEDS ATTENTION → Conflict shows no mods, while the MODS list shows the conflict mark on rows. Find what the filter `ModFilter.Conflict` matches and what the conflict mark in the row (`HasConflicts`, `ModState.Conflict`) is built from; find where they can disagree (a state counted once and not refreshed after a bulk switch, a cached count, a filter evaluated before the overview is rebuilt, files that appear in the game later). Make both read the same source so they cannot disagree.
2. **USE THIS MOD does not take on the first click.** Report: with a conflicting mod (a translation, typically `.archive` files plus redscript or tweak files), USE THIS MOD often has to be clicked several times. Look at `SetWinnerAsync`/`SetWinnersAsync` (`MainViewModel.Library.cs`), `RunUiAsync` (does a click while a refresh runs get dropped?), how a winner of an `.archive` file relates to the load order (does `WithWinner` change anything for archives, or does the row only update after a second refresh?), and whether the rebuilt `ConflictsVm` still points to the old state. Fix the cause; if the cause is that archives are decided by the load order, the button must do what the user expects in one click (or say clearly what it did), and say in the handover which way you chose and why.
3. If a bug cannot be reproduced in the current code, say so in the handover with what you tried, and add a test that pins the behaviour that would have caused it.
4. Tests: a library where switching all mods off and on again keeps the Conflict filter and the row marks equal; one click of USE THIS MOD (and of the group buttons) on a loser of a loose file and of an archive file makes it the winner in the next overview.

Done when: checks pass; the handover lists A item steps for the owner (the filter after the bulk off/on, one click of USE THIS MOD on a translation mod). Not verifiable outside Windows: the real game and `r6/cache`.

## O45. Loose ends in the view model: `RefreshCommand`, first-run setup and the version check (`src/Afterlife.App/ViewModels/MainViewModel.cs`, `MainViewModel.Settings.cs`, the first-run setup view model, `SettingsVm.cs`)

Can start now.

1. `RefreshCommand` (`[RelayCommand] Refresh` in `MainViewModel.cs`, near the end of the file) is bound nowhere (O40 found it). Check XAML, code-behind and key bindings (`rg "RefreshCommand|Refresh\b"`); if nothing uses it, remove it; if a visible REFRESH button should use it, bind it. Say which in the handover.
2. On the very first start, the first-run setup saves its settings over the result of the new-version check that ran meanwhile (the time of the check and the version found, added in O44); the check then runs again at the next start. Make the setup save only the fields it owns (e.g. build the new settings from the current ones with `with`, read right before saving), so the check result stays.
3. Look for other places that save the whole settings object from an old copy while something else may have changed it (the version check, the setup, Settings pages); fix the same bug where it is the same, list the rest in the handover.
4. Tests: the first-run setup saved after a version check keeps the check time and the found version.

Done when: checks pass; nothing visible changes for the owner (no A item needed unless step 1 binds a button).

## S5. CI: GitHub actions off Node.js 20 (`.github/workflows/build.yml`)

Can start now.

1. The CI run of batch 9 warned that `actions/checkout@v4`, `actions/setup-dotnet@v4` and `actions/upload-artifact@v4` run on Node.js 20. Find the current major version of each action used in `build.yml` (also `actions/download-artifact@v4` and `softprops/action-gh-release@v2`) on its GitHub releases page (`gh release list -R actions/checkout` and so on), and move each to the newest major that runs on a newer Node.js.
2. Read the release notes of every new major for breaking changes that touch this workflow (artifact names and paths, `retention-days`, merging of artifacts, `dotnet-version` input) and adjust the steps so the jobs do the same thing as before.
3. Change nothing else in the workflow (rules in `D:/_AI/_skills/kohn/references/github.md`: one build per version, artifact retention as it is).

Done when: the CI run of the batch (`gh workflow run build.yml --ref batch-10`, started once by the production session) is green, makes the same artifacts as before (Offline zip, `AFTERLIFE-full-test`) and shows no Node.js 20 warning.

## F-check

Go through the commits of the batch against these packages and their handovers, most of all "not verified" and "decided myself"; run the checks and the CI once; fix what you find and write it down. Then merge into the local `main`, bump to `1.0.0-beta.9`, write the A items into `UKOLY.md` and close the batch (`D:/_AI/_skills/ukoly-a-fronty/references/uzavreni-davky.md`); `archiv/` keeps three batches, so `archiv/FRONTA-7-davka.md` goes.

## Not in this batch

- D7 / A29: waits for the Client ID from Nexus.
- C14 (translation), C15 (a mod grabbed during DELETE EVERYWHERE): wait for the owner's answer.
- Results of A24–A44: not in yet; what fails becomes a package of the next batch, or of this one if the owner says so before it runs.

## How to start

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty
povolej sub-agenty a proveď: Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a vyrob 10. dávku. Balíky:
- F12 (sub-Fable): filtr Conflict prázdný, i když MODS konflikty ukazuje, a USE THIS MOD, které nezabere napoprvé (FilterPanelVm.cs, Rows.cs, ConflictsVm.cs, MainViewModel.Library.cs, kód konfliktů); hotovo, když projdou testy filtru po hromadném vypnutí a zapnutí a testy jednoho kliknutí.
- O45 (sub-Opus): RefreshCommand bez vazby smazat nebo napojit a průvodce prvním startem nepřepíše výsledek kontroly verze (MainViewModel.cs, MainViewModel.Settings.cs, SettingsVm.cs); hotovo, když projde test uložení průvodce po kontrole verze.
- S5 (sub-Sonnet): akce v .github/workflows/build.yml na verze bez Node.js 20; hotovo, když je běh CI dávky zelený bez varování a se stejnými artefakty.
Pořadí: všechny tři vedle sebe; když F12 potřebuje změnit MainViewModel.cs, spoj ho až po O45. Vynech A29 (čeká na D7), C14 a C15 (čekají na odpověď).
Nakonec nech sub-agenta Fable zkontrolovat, co ostatní sub-agenti provedli, oprav nálezy, zapiš předávky a dávku uzavři.
```

Model: Claude Opus 5.5, medium reasoning.
