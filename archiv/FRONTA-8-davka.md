# AFTERLIFE: queue for the models (batch 8)

Built 29 November 2026 from the owner's backlog (findings of batch 7: its final check, production, the handovers of O34, F7 and F8, and the search idea from batch 6). What waits for the owner is in [UKOLY.md](UKOLY.md); C13 there is the one question this batch leaves open.
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Every helper works in its own worktree started from the **local** `main` and named after the package (`git worktree add ../wt/b8-f9 -b b8-f9 main`); the production session collects the patches in one work branch `batch-8`. The local `main` is ahead of GitHub (batches 6 and 7 are not pushed): never start from `origin/main`.
Checks: `dotnet test tests/Afterlife.Tests` and `dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true`. The owner's PC has no .NET 10 SDK: push `batch-8` and run `gh workflow run build.yml --ref batch-8` once for the whole batch. The website: `cd site && npm ci && npm run build` (Node is installed).
Skills: alt, kohn, afterlife, ukoly-a-fronty (sources in `D:/_AI/_skills/<skill>/SKILL.md`; code rules in `D:/_AI/_skills/kohn/references/kod.md`; claiming a package in `D:/_AI/_skills/ukoly-a-fronty/references/prevzeti-balicku.md`; production in `D:/_AI/_skills/ukoly-a-fronty/references/vyroba-jednim-vlaknem.md`).

## Rules for every package

- `CLAUDE.md` holds the standing rules (English only, journaled deployment untouched, file size limits, logs, tokens from `App.xaml`). They are not repeated here.
- **A package marked `▶ running` is done by nobody else.** The production session claims all the packages it starts with one commit of this file to `main` before the first helper runs (`▶ running: batch 8 production, Opus, <date hh:mm>`); a second session that finds the marks starts nothing and tells the owner.
- Helpers do not commit and do not write to `FRONTA.md`, `UKOLY.md`, `CHANGELOG.md` or `docs/HOW-IT-WORKS.md`. Each returns its changelog line and map lines in its report. A helper that finds changes in its worktree it did not make stops and reports it.
- `MainViewModel.cs` (620 lines) and `MainWindow.xaml` take no new code: new logic goes to a partial file next to them (`MainViewModel.Import.cs`, `MainViewModel.Library.cs` or a new one); only a call may change in `MainViewModel.cs`.
- What cannot run outside Windows (the window, the real game, two disks, a junction made by hand) goes to the handover as "not verified" with steps for an A item.
- No package pushes `main`: a push publishes the website (C12 is still open).

## Packages

| Package | Runs as | What | Status |
|---|---|---|---|
| F9 | sub-Fable | Library and Removed: order of steps, no walking through junctions, restore messages, manifest written along the way | ✅ checked |
| F10 | sub-Fable | Nexus links wait while the library moves and never run against a library that did not open | ✅ checked |
| O37 | sub-Opus | Move `Lookup` out of `Overview.cs` into its own file | ✅ checked |
| O38 | sub-Opus | LOAD BEFORE finds the winning mod by id, not by name | ✅ checked |
| S4 | sub-Sonnet | One format for file sizes everywhere | ✅ checked |
| O39 | sub-Opus | Search in the guide on the website (Pagefind) | ✅ checked |
| F-check | sub-Fable | Final check of the batch | ✅ checked |

All six packages touch different files and can run side by side. Near misses to watch when the patches are joined: S4 formats sizes and must not touch `Storage.SizeOf` in `Quarantine.cs` (F9 changes how sizes are counted); F9 may touch `LibraryLeftovers.cs` only for the `.deleting-` names, S4 only for its `Mb` helper, so join S4 after F9 there. Version: the production session bumps to `1.0.0-beta.7` once for the batch.

## F9. Library and Removed: order of steps, junctions, restore messages (`src/Afterlife.Infrastructure/Library.cs`, `Quarantine.cs`, `MainViewModel.Library.cs`)

Can start now. Why Fable: every point writes or deletes in the user's library and the Removed store; a wrong order loses a mod or leaves a leftover folder, a walk through a junction deletes or counts files outside the library.

1. `Library.Store` and `Library.CaptureLayer` (`Library.cs:242`, `:274`): today the staging folder is moved into `packages/` and only then `store.AddPackage` runs; when `AddPackage` throws, the folder stays in `packages/` without a record (a leftover, as F7 shows them). Make the failure undo the move: on an exception after the move, move the folder back to staging (or delete it) before rethrowing. Keep one place in `packages/` per record at any moment the store can see.
2. `Library.Delete` (`Library.cs`, after `CaptureLayer`): today the record goes first and the folder after; a failed folder delete leaves a leftover. New order: rename the package folder to a name the store never uses (for example `packages/.deleting-<id>`), delete the record, then delete the renamed folder; a folder that cannot be deleted stays under the `.deleting-` name. `LibraryLeftovers` must list such folders as leftovers (check how it treats names that are not `pkg-…`, change it only if needed and say so).
3. `TryDeleteTree` (in `Library.cs` and `Quarantine.cs`) and `Storage.SizeOf` (`Quarantine.cs:261`): never follow a junction or symbolic link. A reparse point found inside is removed as a link (its target untouched) when deleting, and not counted when measuring. One shared helper is fine if both files use it.
4. Restore from Removed (`Quarantine.Restore`, `RestoreOne`): today a skipped file is always reported as "a file with the same name is in the game now", also when the stored copy is missing or fails its hash. Return the reason per skipped file (place taken by another file; stored copy missing or damaged) in `RemovalResult`, keeping every caller working.
5. The message in `MainViewModel.Library.cs:377`: name both kinds, with up to three paths each, for example "Restored 120 files. Skipped 2 because a file with the same name is in the game now: … Skipped 1 because its stored copy is missing or damaged: …". The batch stays in the list as today.
6. Manifest along the way: today `Restore` writes the manifest only at the end (in `finally`). For a large batch write it also every 200 files (and at the end as now), through the same flushed `WriteManifest`, so a crash in the middle loses at most the last 200 entries' state; the occupied-target check already tells a file that went back from a new one.
7. Tests: AddPackage failing after the move leaves no folder in `packages/`; Delete with a locked file leaves only a `.deleting-` folder and no record; a junction inside a package or a removed batch is not followed by delete or size (create it where the test runner allows, otherwise test through the `IFileOps` seam and mark the real junction "not verified"); a restore with a missing stored copy reports the right reason; the manifest is written during a restore of more than 200 files.

Done when: checks pass; the handover lists the A item steps (restore with a damaged stored copy: the message says so; deleting a mod while a file in its folder is open in another program). Not verifiable outside Windows: real junctions, a locked file.

**Handover F9** (29 Nov, sub-Fable; production session)
- State: done. Changed: Library.cs, Quarantine.cs, LibraryLeftovers.cs (IdPattern, PackageOf), MainViewModel.Library.cs (one call); new SafeTree.cs, PackageFolderTests.cs, RestoreReportTests.cs.
- Checked: CI green (559 tests, again after the check fixes); real junctions made with `mklink /J` on the Windows runner (the tests now fail when that cannot be done).
- Not verified: a file held open by another program, the message in the window → A38.
- Decided itself: a rename refused because a file is open throws "in use by another program" and changes nothing; a `.deleting-` folder whose record still exists is not a leftover; the manifest is rewritten every 200 files only if something went back; PurgeAll and Storage.Empty also delete through SafeTree.
- Check found: callers caught only InvalidOperationException, so a refused delete stopped deleting the other mods (LibraryService twice, Fixer); fixed.

## F10. Nexus links during a library move and when the library did not open (`src/Afterlife.App/ViewModels/MainViewModel.Import.cs`, `MainViewModel.LibraryMove.cs`, call in `MainViewModel.cs`)

Can start now. Why Fable: a download that starts while MOVE… copies the library can write into the folder being moved; this is the timing between the link handler and the move.

1. While MOVE… runs (`MainViewModel.LibraryMove.cs:21`, `_host.MoveLibraryAsync`), a link that arrives (`HandleExternalAsync`) goes into `_pendingLinks` instead of starting; set the guard before the move begins and clear it in `finally`.
2. After a successful move the waiting links start through `HandlePendingLinksAsync`, after the move's own message (the same "link is the last word" rule as after the first-run setup). After a failed or cancelled move they start against the library that is open again; if no library is open, they stay waiting and the message says so once ("n Nexus links wait until a library is open").
3. Normal start (`MainViewModel.cs:221–231`): when `_host.OpenAsync` or the first scan fails, `LibraryOpenedAsync` must not run: no `AfterOpenAsync`, no link drain. Links keep waiting; they start when a library opens later (Settings, the first-run setup, a successful move). Only the call in `MainViewModel.cs` may change; the logic goes to `MainViewModel.Import.cs` or a new partial file.
4. The recovery of an interrupted move at start (`RecoverLibraryMoveAsync`) runs before any link can start; check that and say so in the handover.
5. Tests for the pieces that can run without the window (for example a small gate class deciding "queue or start" that the view model uses): link during a move waits and starts after it; failed move with no open library keeps the links; failed open at start runs no drain.

Done when: checks pass; the handover lists steps for an A item (click Mod Manager Download while MOVE… runs: the download starts only after "moved"; start AFTERLIFE with the library folder renamed, click a link: no download, the message asks for the library). Not verifiable outside Windows: the window, a real move.

**Handover F10** (29 Nov, sub-Fable; production session)
- State: done. New `LinkGate` (Infrastructure) and LinkGateTests (7); Import.cs (`OpenLibraryAtStartAsync`, `LinksAfterMoveAsync`), LibraryMove.cs (guard), MainViewModel.cs (one call; 614 lines).
- Point 4: `RecoverLibraryMoveAsync` runs before the open; the gate is closed until then (read in the code).
- Not verified: the window, a real move → A39.
- Decided itself: the guard starts right after the busy check (covers the plan and the question too); a successful move after a failed start counts as the opening; a failed move with no library adds "n Nexus links wait…" to the Settings message.
- Check found: an unexpected exception during the move lost the waiting links; now they start in the catch.

## O37. Move `Lookup` out of `Overview.cs` (`src/Afterlife.Infrastructure/Overview.cs`, new `OverviewLookup.cs`)

Can start now. `Overview.cs` has 680 lines, over the 600-line rule. `Lookup` is the private nested class at `Overview.cs:362`.

1. Move `Lookup` to a new file `OverviewLookup.cs`: either make `Overview` a `partial` class and keep `Lookup` nested and private, or make it an `internal sealed class` in the same namespace; choose the one that changes fewer lines and say which.
2. No behaviour change, no renames of public members, no other refactoring.
3. `Overview.cs` ends under 600 lines; the map in `docs/HOW-IT-WORKS.md` gets one line about the new file (returned in the report).

Done when: checks pass and the diff is a move only (same lines, other file).

**Handover O37** (29 Nov, sub-Opus): done. `OverviewBuilder` is `partial`, `Lookup` nested and private in `OverviewLookup.cs` (95 lines unchanged); Overview.cs 584 lines. CI green.

## O38. LOAD BEFORE finds the winner by id (`src/Afterlife.App/ViewModels/MainViewModel.OrderKeys.cs`, `ViewModels/ConflictsVm.cs`)

Can start now. Today `LoadBeforeTarget(modId, winnerName)` (`MainViewModel.OrderKeys.cs:41`) picks the first mod whose name equals the winner's name; two mods with the same name get mixed up. `ConflictInfo` already carries `WinnerId` (the winning package id, null for a held-back winner) since O34.

1. `LoadBeforeTarget(modId, winnerId)`: match on the package id; keep every other condition as it is. A null id gives null (no button), as a held-back winner has none today.
2. `ConflictsVm.cs:62` and any other caller pass the group's or row's winner id instead of the name; the button text keeps the name.
3. Tests: two mods with the same name, the button moves before the one that really wins; a held-back winner offers no LOAD BEFORE.

Done when: checks pass; the handover has a step for an A item (two mods with the same name in MODS, LOAD BEFORE in the Conflicts tab moves before the right one). Not verifiable outside Windows: the window.

**Handover O38** (29 Nov, sub-Opus): done. Pure `LoadBeforeRule.Target` (Infrastructure) with tests; `LoadBeforeTarget(modId, winnerId)`; ConflictsVm passes `g.WinnerId`. A row can no longer be its own target. CI green. Not verified: the window → A40.

## S4. One format for file sizes (new `src/Afterlife.Infrastructure/ByteSize.cs`, `Rows.cs`, `SettingsVm.cs`, `InboxVm.cs`, `LibraryMove.cs`, `LibraryLeftovers.cs`)

Can start now. Today sizes are formatted in five places, three of them with the Windows language (a Czech Windows shows "1,2 GB"): `Rows.cs:362`, `Overlays/SettingsVm.cs:276`, `Overlays/InboxVm.cs:135` (two decimals for GB), `LibraryMove.cs:330` (`Gb`), `LibraryLeftovers.cs:245` (`Mb`, invariant).

1. New `public static class ByteSize` with `Format(long bytes)`: invariant culture (a dot), units B, KB, MB, GB in steps of 1024, one decimal from KB up ("512 B", "3.4 KB", "1.2 GB").
2. Replace all five with `ByteSize.Format`. Where a place deliberately shows only GB (the move plan) keep the unit by calling the helper and say so if the text changes.
3. Tests for the helper (0, 1023, 1024, a GB value, a large value) and a check that the text does not change with `CultureInfo.CurrentCulture` set to cs-CZ.
4. Search the code for other `GB"`/`MB"` strings and list any left in the report.

Done when: checks pass and no size string depends on the Windows language.

**Handover S4** (29 Nov, sub-Sonnet): done. `ByteSize.Format` in all five places, tests incl. cs-CZ; no other size strings left. Decided itself: 1023.95 KB rounds up to "1.0 MB"; the move plan's free-space message shows MB/KB for small sizes; Inbox KB and GB now have one decimal. Production removed a stray BOM. CI green.

## O39. Search in the guide on the website (`site/`)

Can start now. The guide is now eight chapter pages (O33); search across them is the next step.

1. Add Pagefind as a dev dependency in `site/package.json` and run it after `build.mjs` on `site/dist` in the `build` script (before `check-links.mjs`, so links to its files are checked too). The Cloudflare build command (`npm ci && npm run build`) must keep working unchanged.
2. Index only the guide chapters and the FAQ (`data-pagefind-body` on their main text); not the changelog, privacy page or start page.
3. A search field at the top of the guide's side menu and on the contents page, using Pagefind's own UI restyled with the tokens already in `site/style.css` (no new colours or fonts). On a phone it sits above the side menu block.
4. The site must still open from `dist/index.html` without a server where it did before; if Pagefind needs a server for search, say so in the handover and make the field hide itself when search cannot load.
5. Pagefind is MIT: add it to the list of third-party software where the site credits what it uses (create a short line in the site footer or `site/README.md` if there is no list).
6. `site/README.md`: one paragraph on search and how it is built.

Done when: `npm run build` passes with search built; a search for "conflict" finds the Conflicts section; nothing changed under `src/` or `tests/`. Not verifiable before the push: the published site (A item after the push).

**Handover O39** (29 Nov, sub-Opus): done. Pagefind 1.6.0 (production moved it to `dependencies` so Cloudflare installs it whatever NODE_ENV is); `npm run build` = build.mjs, pagefind, check-links; 9 pages indexed; "conflict" finds "Conflicts and load order" (Node API check and a local server). The field hides itself on `file:`. Default UI (Pagefind recommends its Component UI since 1.5). Not verified: the published site → A41.

## F-check. Final check of the batch

Runs after all packages are committed to `batch-8`, as a new sub-Fable that wrote none of them. Go through the commits against this file and the handovers, most of all "not verified" and "decided myself"; run the checks and the website build; fix what is wrong and write it down. F9 and F10 were written by Fable: check them against their tests and the code paths, not by rewriting them. Then close the batch as in `D:/_AI/_skills/ukoly-a-fronty/references/uzavreni-davky.md` (`archiv/` already holds three batches: drop the oldest when batch 8 goes in).

**Handover F-check** (29 Nov, new sub-Fable): CI run 46259968981 green (559 tests), website build green; O37, O38, S4, O39 fine. Found and fixed in 237f2cd: a refused delete broke the loops in LibraryService and Fixer (F9); links lost on an unexpected move failure (F10); junction tests passed silently when no junction could be made. `/code-review` (low) found nothing. CI run 46260397837 after the fixes green. Ideas went to the backlog.

## Not in this queue

- C13 in `UKOLY.md` (the hint at leftover folders names possible causes; keep or shorten): one answer from the owner, a text change of one line afterwards.
- C12 (when `main` is pushed) and every A item: wait for the owner.

## How to start

Production session on Opus, medium reasoning:

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty
povolej sub-agenty a proveď: Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a vyrob 8. dávku. Balíky:
- F9 (sub-Fable): pořadí kroků v Library.Store/CaptureLayer/Delete, žádné procházení junctionů v TryDeleteTree a Storage.SizeOf, důvody přeskočení a průběžný manifest u obnovy z Removed (Library.cs, Quarantine.cs, MainViewModel.Library.cs); hotovo, když projdou testy z bodu 7.
- F10 (sub-Fable): odkazy z Nexusu čekají během přesunu knihovny a neběží proti knihovně, která se neotevřela (MainViewModel.Import.cs, MainViewModel.LibraryMove.cs, volání v MainViewModel.cs); hotovo, když projdou testy z bodu 5.
- O37 (sub-Opus): Lookup z Overview.cs do OverviewLookup.cs; hotovo, když je Overview.cs pod 600 řádků a rozdíl je jen přesun.
- O38 (sub-Opus): LOAD BEFORE hledá vítěze podle id (MainViewModel.OrderKeys.cs, ConflictsVm.cs); hotovo, když projde test se dvěma mody stejného jména.
- S4 (sub-Sonnet): jednotný formát velikostí ByteSize.Format na pěti místech; hotovo, když testy projdou i s češtinou Windows.
- O39 (sub-Opus): hledání v návodu na webu (Pagefind) v site/; hotovo, když npm run build projde a hledání „conflict“ najde oddíl Conflicts.
Pořadí: všech šest vedle sebe (různé soubory), pak jeden běh CI pro batch-8. Vynech C13 (čeká na odpověď v UKOLY.md).
Nakonec nech sub-agenta Fable zkontrolovat, co ostatní sub-agenti provedli, oprav nálezy, zapiš předávky a dávku uzavři.
```
