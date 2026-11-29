# AFTERLIFE: queue for the models (batch 9)

Built 29 November 2026 from the owner's backlog (the final check of batch 8 and the handovers of F9, F10 and O39). What waits for the owner is in [UKOLY.md](UKOLY.md); nothing there blocks this batch.
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Every helper works in its own worktree started from the **local** `main` and named after the package (`git worktree add ../wt/b9-f11 -b b9-f11 main`); the production session collects the patches in one work branch `batch-9`. The local `main` is ahead of GitHub (batches 6 to 8 are not pushed): never start from `origin/main`.
Checks: `dotnet test tests/Afterlife.Tests` and `dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true`. The owner's PC has no .NET 10 SDK: push `batch-9` and run `gh workflow run build.yml --ref batch-9` once for the whole batch. The website: `cd site && npm ci && npm run build` (Node is installed).
Skills: alt, kohn, afterlife, ukoly-a-fronty (sources in `D:/_AI/_skills/<skill>/SKILL.md`; code rules in `D:/_AI/_skills/kohn/references/kod.md`; claiming a package in `D:/_AI/_skills/ukoly-a-fronty/references/prevzeti-balicku.md`; production in `D:/_AI/_skills/ukoly-a-fronty/references/vyroba-jednim-vlaknem.md`).

## Rules for every package

- `CLAUDE.md` holds the standing rules (English only, journaled deployment untouched, file size limits, logs, tokens from `App.xaml`). They are not repeated here.
- **A package marked `▶ running` is done by nobody else.** The production session claims all the packages it starts with one commit of this file to `main` before the first helper runs (`▶ running: batch 9 production, Opus, <date hh:mm>`); a second session that finds the marks starts nothing and tells the owner.
- Helpers do not commit and do not write to `FRONTA.md`, `UKOLY.md`, `CHANGELOG.md` or `docs/HOW-IT-WORKS.md`. Each returns its changelog line and map lines in its report. A helper that finds changes in its worktree it did not make stops and reports it.
- `MainViewModel.cs` (614 lines) and `MainWindow.xaml` take no new code: new logic goes to a partial file next to them; only a call may change in `MainViewModel.cs`.
- What cannot run outside Windows (the window, the real game, a file held open by another program) goes to the handover as "not verified" with steps for an A item.
- Every A item names full paths: the test build as `D:/_AI/afterlife/sestaveni/AFTERLIFE/AFTERLIFE.exe`, each file or folder the steps open (the library as "your library folder, shown in Settings → 01 Game & library"), and a click path for places in the window.
- No package pushes `main`: a push publishes the website (C12: `main` is pushed only with a release). Version: the production session bumps to `1.0.0-beta.8` once for the batch.

## Packages

| Package | Runs as | What | Status |
|---|---|---|---|
| F11 | sub-Fable | Library delete: a crash after the rename, a refused delete after the profile entries went | ✅ checked |
| O40 | sub-Opus | Waiting Nexus links start also when a library opens another way | ✅ checked |
| O41 | sub-Opus | Split `MainViewModel.Collections.cs` under the size limit | ✅ checked |
| O42 | sub-Opus | Guide search on the Pagefind Component UI | ✅ checked |
| O43 | sub-Opus | FOMOD: groups with the same name share one choice | ✅ checked |
| O44 | sub-Opus | Check for a new AFTERLIFE version (GitHub), switch and CHECK NOW in Settings, mark next to CORE MODS | ✅ checked |
| F-check | sub-Fable | Final check of the batch | ✅ done (29 Nov, CI green, 617 tests) |

All six packages can run side by side; O44 and O40 both touch the view model of Settings (O40 `MainViewModel.Settings.cs`, O44 `SettingsVm.cs` and a call in `MainViewModel.Settings.cs`): join O44 after O40 there. Near misses to watch when the patches are joined: F11 and O40 both may touch the code that runs when a library opens; F11 only inside `Afterlife.Infrastructure` (the library check on open), O40 only in the view model (`MainViewModel.Import.cs`, `MainViewModel.Settings.cs`). If F11 needs a call in the view model, it goes into `MainViewModel.Library.cs`, and is joined after O40.

## F11. Library delete: crash after the rename, refused delete (`src/Afterlife.Infrastructure/Library.cs`, `LibraryService.cs`, `LibraryLeftovers.cs`)

Can start now. Why Fable: both points are about a mod's record and its folder getting out of step after a crash or a refused delete; a wrong fix loses a mod's files or the user's profile entries.

1. Crash between the rename and the record delete (`Library.Delete`, `Library.cs` around line 365): the record stays, the files sit in `packages/.deleting-<id>`, and the mod looks broken until the user deletes it again. When the library opens (find the step that already checks the library on open; `LibraryLeftovers` knows the `.deleting-` names), a `.deleting-<id>` folder whose record still exists and whose `pkg-<id>` folder is missing is moved back to `pkg-<id>`, with one line through `ActivityLog`. When both folders exist, keep `pkg-<id>` and leave the `.deleting-` one as a leftover (say so in the handover).
2. Refused delete after the profile entries went (`LibraryService.RemoveFromLibrary`, line 138): it removes the disabled entries from every profile and only then calls `Packages.Delete`, which since F9 can refuse ("in use by another program"). The mod then stays in the library without its entries. Make the refusal leave everything as it was: either take the folder out of the way (the rename of step 2 in `Delete`) before the entries are dropped, or save the profiles before and put them back when `Delete` throws. Choose the one with fewer moving parts and say why in the handover. `Fixer.cs:274` and `Coordinator.cs:332` must keep working.
3. Check every other caller of `Packages.Delete` (`rg "Packages.Delete|\.Delete\(packageId"`) for the same pattern (something changed before a delete that can now refuse); fix what is the same bug, list the rest in the handover.
4. Tests: a library with a record and only a `.deleting-` folder opens with the mod whole; with both folders the `pkg-` one is kept; `RemoveFromLibrary` with a folder that refuses the rename keeps every profile entry and the record (through the `IFileOps` seam or a held file handle where the runner allows it; a held file on Linux does not block a rename, so say what really ran).

Done when: checks pass; the handover lists the A item steps (delete a mod while a file in its folder is open in another program: it stays in the library with its place in every profile). Not verifiable outside Windows: a real locked file.

**Handover F11** (29 Nov, sub-Fable; checked by the production session and the final check)
- State: done (branch `b9-f11`), merged in `e29b64f`.
- Changed: `Library.cs` (`MoveFolder` seam, `FolderIsFree`, `RestoreInterruptedDeletes`), `Coordinator.cs` (repair on `Open`/`Initialize`, under `InstallLock`, never stops an open), `LibraryService.cs` (`PutEntriesBack`, fixes in `RemoveFromLibrary`, `DeleteFromLibrary`, `DeleteEverywhere`, `Import`), `LibraryLeftovers.cs`; 11 tests in `InterruptedDeleteTests.cs`.
- Decided itself: point 2 option B (profiles saved and put back on a refusal); `DeleteEverywhere` probes every folder before anything changes; `Import` keeps a second copy when the duplicate cannot go; a `.deleting-` folder next to its `pkg-` folder is a leftover.
- Verified: CI (Windows runner, a real held handle in one test). Not verified: a folder held by a real program → A38.
- For the owner: C15 (a mod grabbed after the probe comes back switched on).

## O40. Waiting Nexus links start when a library opens another way (`src/Afterlife.App/ViewModels/MainViewModel.Import.cs`, `MainViewModel.Settings.cs`)

Can start now. Background: since F10, when the library failed to open at start, the waiting links (`LinkGate`, `src/Afterlife.Infrastructure/LinkGate.cs`) start only after a successful library move or the first-run setup. A user who fixes the problem by choosing the game folder again in Settings (`ChangeGameFolderAsync`, `MainViewModel.Settings.cs:120`) or by REFRESH still sees "n Nexus links wait until a library is open".

1. Find every path that can make the library usable after a failed start: the game folder change in Settings, REFRESH, any other `_host.OpenAsync` call (`rg "OpenAsync\(" src/Afterlife.App`). List them in the handover.
2. On each such path, when it succeeds and `_links.IsOpen` is false, go through the same `LibraryOpenedAsync` path as the start does (the checks after opening, then the waiting links, the link stays the last message). Never run it twice for a library that is already open (`_links.IsOpen` true): a normal REFRESH must not start the after-open checks again.
3. When the path fails, the links keep waiting and the message stays as today.
4. Tests on `LinkGate` and, where the view model can be driven without a window, on the path itself: failed start → game folder changed successfully → the waiting links start once; a second REFRESH starts nothing new.

Done when: checks pass; the handover lists the A item steps (start AFTERLIFE with a game folder that does not exist, click Mod Manager Download, then set the right folder in Settings: the download starts). Not verifiable outside Windows: the window.

**Handover O40** (29 Nov, sub-Opus)
- State: done. Paths that can open the library after a failed start: game folder in Settings, REFRESH/F5, Scan manual mods → RESCAN, window activation (only when already open); move and first-run setup were handled before. `RefreshCommand` in `MainViewModel.cs` is bound nowhere (backlog).
- Changed: `LinkGate.cs` (`NoLibrary`, `OpensLater`), `MainViewModel.Import.cs` (`ReopenAfterFailedStartAsync`, `OpenedLaterAsync`), `MainViewModel.Settings.cs`, 4 call lines in `MainViewModel.cs`; 3 tests in `LinkGateTests.cs`.
- Decided itself: REFRESH and the game folder also retry opening the library; activation does not; a REFRESH that opens the library skips its own Nexus checks (the after-open checks run them).
- Verified: CI, the final check traced "never twice". Not verified: the window → A43.

## O41. Split `MainViewModel.Collections.cs` (`src/Afterlife.App/ViewModels/MainViewModel.Collections.cs`)

Can start now. The file has 650 lines, over the ~600 limit.

1. Move the chapter part (`BuildCollectionChapters`, `ShowInChapter`, `SetPlainEnabledAsync`, `SetChapterEnabledAsync`, `ToggleFold`, `SetCoreEnabledAsync`, `MembersOf`, lines ~360–527) into a new partial file `MainViewModel.CollectionChapters.cs`. Pick a different cut only if it gives a cleaner seam, and say why.
2. The diff is only a move: no renamed member, no changed body, the same `using` lines where needed.
3. Both files end under 450 lines; add one line to the map in your report.

Done when: checks pass and `git diff --stat -M` shows the move.

**Handover O41** (29 Nov, sub-Opus)
- State: done. `MainViewModel.Collections.cs` 650 → 438 lines, new `MainViewModel.CollectionChapters.cs` 221 lines; the moved block is byte-identical (checked with `cmp`).
- Decided itself: the cut also takes the chapter fields, `ScrollToSelected` and `SetCollectionEnabledAsync` (the chapter methods alone left 482 lines).

## O42. Guide search on the Pagefind Component UI (`site/build.mjs`, `site/style.css`)

Can start now. O39 added search with the Pagefind Default UI (`pagefind-ui.js`, `pagefind-ui.css`, `site/build.mjs:44–52`, `:201`); Pagefind recommends its Component UI now. Pagefind stays at the version in `site/package.json` (1.6.0) unless the Component UI needs a newer one; then take the newest version that is at least two weeks old and say so.

1. Read the Pagefind documentation of the Component UI for the version in use and replace the Default UI with it: the same place on the page (above the side menu, a full block on a phone), the same behaviour (hidden until the index loads, results link to the section).
2. Colours and fonts from the site's variables in `style.css`, not Pagefind's defaults; light and dark as the rest of the site.
3. `npm run build` passes, including `check-links.mjs`; a search for "conflict" in the built site finds the Conflicts section (check with the Pagefind Node API or by opening `dist/guide.html` through a local static server).

Done when: the build passes and the handover says how the search was checked. Not verified: the look on a real phone → A item.

**Handover O42** (29 Nov, sub-Opus)
- State: done, Pagefind stays 1.6.0. Changed `site/build.mjs`, `site/style.css`.
- Verified: `npm run build` with `check-links.mjs` (0 broken); a local server and a browser: "conflict" finds "Conflicts and load order" and opens the section; 375 px width without sideways scroll.
- Decided itself: results stay a list under the field (the side menu is too narrow for a dropdown); dark only (the site has no light theme); 16 px field so a phone does not zoom.
- Not verified: a real phone → A41.

## O43. FOMOD: groups with the same name share one choice (`src/Afterlife.App/ViewModels/Overlays/FomodVm.cs`, `src/Afterlife.Core/Fomod.cs`)

Can start now. A report from Nexus: in the installer of a body mod, a step shows several options but only one can be picked. The installer file of that mod is not at hand. Probable cause: the choices are kept by the names of the step and the group (`FomodVm._picked` keyed by `(Step, Group)`, `FomodVm.cs:19`; the radio buttons share `GroupKey => step + "|" + group.Name`, `:178`), so two groups with the same or an empty name share one choice and their buttons switch each other off.

1. Key the choices by the position of the step and the group (index), not by their names: `_picked`, `IsPicked`, the toggle at `:80`, the count at `:121`, the jump to the first pick at `:70` and the radio `GroupKey`. Names stay only for display.
2. Check the way back to the installer (`:56` and what `Fomod.cs` does with the choices): if the install also finds groups or plugins by name, two groups of the same name or two plugins of the same name in different groups must still install what was picked; key that by position too.
3. The group type (`Fomod.cs:192`): an unknown or missing `type` falls back to `SelectAny`, which is right by the FOMOD schema; check that the parser reads `type` from the `group` element in every form the schema allows (case, whitespace) and leave the fallback.
4. Clarity in the window: a `SelectExactlyOne` or `SelectAtMostOne` group shows round buttons and the line "choose one" (or "choose one or none"); `SelectAtLeastOne` "choose at least one". Check what the window shows today and change only what is missing (`FomodVm.cs` and its view).
5. Tests: a config with two groups of the same name and one with two empty names, each `SelectExactlyOne`: picking in one does not change the other, and the install gets both picks; a plugin name used in two groups installs from the group where it was picked.

Done when: checks pass; the handover lists the A item steps (install a mod with a FOMOD installer whose step has two groups: each group keeps its own pick). Not verifiable outside Windows: the window. The changelog line names the fix, not the reporter.

**Handover O43** (29 Nov, sub-Opus)
- State: done. Picks kept by step and group position (`FomodPicks` in `Fomod.cs`), radio groups keyed by position, install looks plugins up inside their group only, group type parsed in any case. "choose one" lines were already there.
- Decided itself: the stored format (`FomodChoice`, names only) stays, so saved and Vortex collection choices keep working; a "choose one or none" group gets a None button. Two options with the same name inside one group still share a pick.
- Final check fix: a list of choices from a collection holds only the shown steps, so a later same-named group takes the last choice with its names (it fell back to defaults).
- Not verified: the window, the None button's clicks → A42.

## O44. Check for a new AFTERLIFE version (new `src/Afterlife.Infrastructure/AppUpdateCheck.cs`, `AppSettings.cs`, `SettingsVm.cs`, `Views/SettingsView.xaml`, a new small control next to the CORE MODS panel, `PRIVACY.md`, `docs/guide/`)

Can start now. The owner's order (29 Nov): AFTERLIFE tells the user when a newer AFTERLIFE is out; for now from the releases on GitHub, later from Nexus Mods. Settings get a switch whether to check and a CHECK NOW button; a mark shows at the top next to the CORE MODS panel. Only a notice: AFTERLIFE never downloads or installs itself.

1. `AppUpdateCheck` (Infrastructure, no UI): asks `https://api.github.com/repos/silentbobcz/afterlife/releases` (not `/releases/latest`: that skips pre-releases, and every release so far is a beta), skips drafts, compares the tags (`v1.0.0-beta.8`) with `AppInfo.Version` by SemVer 2.0 including the pre-release part (beta.10 is newer than beta.9; 1.0.0 is newer than 1.0.0-beta.9), and returns the newest newer release (version, page URL) or none. A User-Agent of the app name and version only, no key or token, a short timeout, any failure (no network, rate limit, odd JSON) returns "unknown" and is written to `ActivityLog` once, never shown as an error. Keep the source behind an interface so a Nexus source can be added later without touching the UI.
2. Settings (`AppSettings.cs`): `CheckAppVersion` (default **on** in the full edition, **off** in AFTERLIFE Offline) and the time of the last check. The automatic check runs at start at most once in 24 hours; CHECK NOW always runs and says the result in the panel ("AFTERLIFE 1.0.0-beta.9 is out" with a link, or "You have the newest version", or "Could not check: …").
3. Settings view: a block "AFTERLIFE itself" with the switch, CHECK NOW, the current version and the line of the last result. Put it in tab 03 Updates, but in the Offline edition this block must work (today tab 03 shows a lock in Offline for the Nexus checks): either the lock moves from the tab onto the Nexus parts only, or the block goes to the tab where the version is shown; choose and say why. `SettingsView.xaml` (451 lines) may take the block; `MainWindow.xaml` (1314 lines) takes only one line that places the new control.
4. The mark: a new small control (own `.xaml` file) next to the CORE MODS panel at the top of the window, visible only when a newer version is known: "NEW VERSION ‹version›" that opens the release page in the browser, with a tooltip of the current version. Only existing tokens and styles from `App.xaml` (no new colours; it looks like the neighbouring labels). When the mark is hidden, the layout of the top row does not move.
5. `PRIVACY.md`: a new section that AFTERLIFE, when the switch is on, asks GitHub for the list of releases (what is sent: the request and the app version in the User-Agent; nothing about the user, the game or the mods); the line "without a Nexus key AFTERLIFE calls nowhere" becomes true again only with the switch off, say it exactly. Guide: one paragraph in `docs/guide/getting-started.md` under "Updating AFTERLIFE" and one row in `docs/guide/settings-and-data.md`. The test build edition (`OAuthPreview`) does not check.
6. Tests: version comparison (beta.9 < beta.10 < 1.0.0, a tag without `v`, a broken tag skipped), drafts skipped, a newer pre-release found, a failure returns unknown, the 24-hour rule, Offline default off. No test calls the real GitHub (a fake handler).

Done when: checks pass; the handover lists the A item steps (in a test build with a lower version: the mark appears at start, opens the release page; CHECK NOW in Settings; switch off: no request, the mark gone; Offline: off by default). Not verifiable outside Windows: the window, the look of the mark → the owner judges the look in the A item; changes to the look go to the backlog.

**Handover O44** (29 Nov, sub-Opus)
- State: done. New `AppUpdateCheck.cs` (`IAppReleaseSource`, `GitHubReleaseSource`, `SemVersion`), `AppUpdateVm.cs` (one shared instance), `MainViewModel.AppUpdate.cs`, `Controls/AppUpdateMark.xaml`; `AppSettings.cs`, `SettingsVm.Tabs.cs`, `SettingsView.xaml`, one line each in `MainViewModel.cs` and `MainWindow.xaml`; `PRIVACY.md`, guide; tests in `AppUpdateCheckTests.cs`.
- Decided itself: the block sits in tab 03 and the Offline lock moved from the tab onto the Nexus parts; CHECK NOW asks GitHub even with the switch off; a failed check keeps no time (next start retries); a found version is kept between starts; only https github.com pages are opened.
- Final check: PRIVACY paragraph about mod update checks moved back above the new heading. Noted, not changed: on the very first start the check result is overwritten by the first-run setup, so it checks again next start.
- Not verified: the window and the look of the mark → A44.

## F-check. Final check of the batch

Runs after F11, O40, O41, O42, O43, O44 are joined in `batch-9`, by a new sub-Fable helper that wrote none of them. Go through the commits of the batch against these packages and their handovers, most of all "not verified" and "decided itself"; F11 and the one-run rule of O40 first. Run the checks (CI on `batch-9`), fix what is wrong, list the findings. Then the production session merges into `main`, bumps the version, writes the A items to `UKOLY.md` and closes the batch (`D:/_AI/_skills/ukoly-a-fronty/references/uzavreni-davky.md`).

**Final check** (29 Nov, a separate sub-Fable): CI green (617 tests). Found and fixed: the FOMOD collection-choice regression (O43) and the PRIVACY paragraph (O44). For the owner: C15. Low, left for the window test: None button clicks (A42). `/code-review` was not available in this session; the final check reviewed the whole diff instead.

## How to start

Production session on Opus, medium reasoning:

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty
povolej sub-agenty a proveď: Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a vyrob 9. dávku. Balíky:
- F11 (sub-Fable): mazání modu po pádu mezi přejmenováním a smazáním záznamu a odmítnuté mazání po odebrání položek profilů (Library.cs, LibraryService.cs, LibraryLeftovers.cs); hotovo, když projdou testy z bodu 4.
- O40 (sub-Opus): čekající odkazy z Nexusu se spustí i po úspěšné změně složky hry nebo REFRESH, nikdy dvakrát (MainViewModel.Import.cs, MainViewModel.Settings.cs); hotovo, když projdou testy z bodu 4.
- O41 (sub-Opus): kapitoly kolekcí z MainViewModel.Collections.cs do MainViewModel.CollectionChapters.cs; hotovo, když jsou oba soubory pod 450 řádků a rozdíl je jen přesun.
- O42 (sub-Opus): hledání v návodu na webu přes Pagefind Component UI (site/build.mjs, site/style.css); hotovo, když npm run build projde a hledání „conflict“ najde oddíl Conflicts.
- O43 (sub-Opus): FOMOD si pamatuje výběr podle pořadí kroku a skupiny, ne podle názvu, a okno říká „choose one“ (FomodVm.cs, Fomod.cs); hotovo, když projdou testy z bodu 5.
- O44 (sub-Opus): kontrola nové verze AFTERLIFE z vydání na GitHubu, volba a CHECK NOW v Nastavení, značka vedle CORE MODS nahoře, PRIVACY.md a návod (nový AppUpdateCheck.cs, AppSettings.cs, SettingsVm.cs, SettingsView.xaml, nový ovládací prvek); hotovo, když projdou testy z bodu 6.
Pořadí: všech šest vedle sebe, F11 a O44 se připojí po O40, pak jeden běh CI pro batch-9.
Nakonec nech sub-agenta Fable zkontrolovat, co ostatní sub-agenti provedli, oprav nálezy, zapiš předávky a dávku uzavři.
```
