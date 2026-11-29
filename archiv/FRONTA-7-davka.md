# AFTERLIFE: queue for the models (batch 7)

Built 29 November 2026 from the owner's backlog (decisions B12, B13, B14 and the findings of batch 6) plus O33 carried over from batch 6. What waits for the owner is in [UKOLY.md](UKOLY.md).
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).
B14 was answered on 29 November with all recommended options: chapters as in section 3 of `docs/plans/guide-split.md`, the look as in `docs/previews/guide-pages.html`, on a phone the side menu is a full block above the text, the current chapter shows its `##` and `###` sections.

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Every helper works in its own worktree started from the **local** `main` and named after the package (`git worktree add ../wt/b7-o34 -b b7-o34 main`); the production session collects the patches in one work branch `batch-7`.
Checks: `dotnet test tests/Afterlife.Tests` and `dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true`. The owner's PC has no .NET 10 SDK: push `batch-7` and run `gh workflow run build.yml --ref batch-7` once for the whole batch. The website: `cd site && npm ci && npm run build` (Node is installed).
Skills: alt, kohn, afterlife, ukoly-a-fronty, grafika-cyberpunk (sources in `D:/_AI/_skills/<skill>/SKILL.md`; code rules in `D:/_AI/_skills/kohn/references/kod.md`; claiming a package in `D:/_AI/_skills/ukoly-a-fronty/references/prevzeti-balicku.md`).

## Rules for every package

- `CLAUDE.md` holds the standing rules (English only, journaled deployment untouched, file size limits, logs, tokens from `App.xaml`). They are not repeated here.
- **A package marked `▶ running` is done by nobody else.** The production session claims all the packages it starts with one commit of this file to `main` before the first helper runs (`▶ running: batch 7 production, Opus, <date hh:mm>`); a second session that finds the marks starts nothing and tells the owner.
- Helpers do not commit and do not write to `FRONTA.md`, `UKOLY.md`, `CHANGELOG.md` or `docs/HOW-IT-WORKS.md`. Each returns its changelog line and map lines in its report. A helper that finds changes in its worktree it did not make stops and reports it.
- `MainWindow.xaml` (1336 lines) and files near 600 lines (`Rows.cs`, `MainViewModel.cs`) take no new code: new templates go to a resource dictionary in `Views/`, new view models to a file of their own.
- What cannot run outside Windows (the window, the real game, two disks) goes to the handover as "not verified" with steps for an A item.

## Packages

| Package | Runs as | What | Status |
|---|---|---|---|
| O33 | sub-Opus | Split the user guide into eight web pages | ✅ checked |
| O34 | sub-Opus | Conflicts tab grouped by the winning mod (B12, variant 1) | ✅ checked |
| F7 | sub-Fable | Leftover folders of the library: find, show in Settings, delete after one question (B13, variant 1) | ✅ checked |
| F8 | sub-Fable | Removed: restore by rename on the same disk, safer manifest, occupied target | ✅ checked |
| O35 | sub-Opus | Snapshot sorts and groups the files once instead of twice (E11) | ✅ checked |
| O36 | sub-Opus | Leftovers of O29: links during the first scan, the reason a key was refused | ✅ checked |
| S3 | sub-Sonnet | A 404 page for the website | ✅ checked |
| F-check | sub-Fable | Final check of the batch | ✅ checked |

O33, O34, F7, F8, O35 and O36 touch different files and can run side by side. S3 changes `site/` like O33: start it after O33 is committed. O34 returns its text for the guide; the production session puts it into the Conflicts section of the right chapter after O33.

## O33. Split the user guide into eight web pages (`docs/USER-GUIDE.md`, `docs/guide/`, `site/`)

B14 answered (all recommended, see the header). The whole plan, with the table of chapters, the build changes, the links to update and the acceptance checklist, is [docs/plans/guide-split.md](docs/plans/guide-split.md); it is part of this package.

1. `site/legacy-anchors.json` from the untouched guide (plan 5.5, 7.1).
2. Move the sections into `docs/guide/*.md`, shrink `docs/USER-GUIDE.md` to the contents, run the lost-text check (plan 3, 7.2).
3. Headings without numbers, "section N" references as named links, links in `docs/FAQ.md`, `README.md`, `site/home.md` and the other files of plan 6.
4. `site/build.mjs` and `site/style.css`: chapter pages, side menu, previous and next, the redirect script on `guide.html`, `guide-all.html`, image paths (plan 5.1–5.8), with the CSS listed at the end of `docs/previews/guide-pages.html`.
5. `site/check-links.mjs` and the `build` script in `site/package.json` (plan 5.9).
6. In the plan, section 4.3: the hard line break between the linked chapter title and its summary in the contents (the card CSS expects `<br>`); section 5.2: the side menu lists the `##` and `###` sections of the current chapter (B14).
7. Go through the acceptance checklist (plan 8) and return it filled in, line by line.

Done when: every line of the checklist is ticked or marked "not verified" with a reason, and nothing changed under `src/` or `tests/`. Do not push `main` as part of this package: the push publishes the website; the owner gets A33 (look at the published pages and old links) right after it.

## O34. Conflicts tab grouped by the winning mod (`ViewModels/Rows.cs`, `Views/`, `src/Afterlife.Infrastructure/Overview.cs`)

Can start now. The approved design is variant 1 of `docs/previews/conflicts-per-mod.html` (shots 1A–1D and the table of exact texts at the end). Today: `ConflictInfo(Path, WinnerName, ThisModWins, Providers)` in `Overview.cs:33`, `ConflictVm` and the losing list in `Rows.cs:195` and `254–267`, the template in `MainWindow.xaml:1189–1215`.

1. `ConflictInfo` gets the id of the winning package (every caller keeps working); a winner held back has no id and forms the group "Nobody (held back)".
2. A new view model in its own file groups the conflicts of the selected mod by winner: header "‹Mod› wins n files", WIN ALL n AGAINST ‹MOD› (the same action as today's USE THIS MOD, for exactly the files of that group), one LOAD BEFORE ‹MOD› per group where `.archive` files are involved (one-file groups keep it on the row), groups over five files folded behind "show all n", and a last folded group "This mod wins n files". USE THIS MOD FOR ALL n FILES stays on top when there is more than one group or a group with more than one file.
3. The template goes into a new resource dictionary in `Views/` merged by `MainWindow.xaml`; only the reference changes in `MainWindow.xaml`. Texts exactly as in the preview table; mod names in buttons upper-cased (new).
4. WIN ALL writes its decisions through the same path as USE THIS MOD today (no new storage). Tests for the grouping (three winners, held-back group, one mod and one file, more than five files) in a new test file, without the window.
5. Return a short English text for the Conflicts section of the guide (what the groups mean, WIN ALL against one mod, why LOAD BEFORE only matters for `.archive` files).

Done when: checks pass; the handover has steps for A35 (a mod losing to three mods: one click per mod, Apply, the files of the chosen mod win). Not verifiable outside Windows: the window.

## F7. Leftover folders of the library (new `src/Afterlife.Infrastructure/LibraryLeftovers.cs`, Settings)

Can start now. Why Fable: this deletes folders in the user's library; a wrong "no record" check deletes a real mod with no way back. The approved design is variant 1 of `docs/previews/library-leftovers.html` (line in Settings › 01 GAME & LIBRARY › LIBRARY, dialog 1B, the texts table).

1. `LibraryLeftovers` (new file; `Library.cs` only gains a call if needed): find folders in `packages/` that have no package record in the store. Skip everything when the store did not load; skip folders younger than 10 minutes; never while an import or a deployment runs (take the same install lock they take). Return a name (from what the folder holds, if anything can be read; otherwise "no name found"), size and date; claim no cause the code cannot know.
2. Delete only on the user's word, folder by folder, re-checking each one right before it goes (still no record, not locked); a folder that fails stays and is reported. Every deletion goes to the activity log through `ActivityLog`.
3. Settings (`Views/SettingsView.xaml`, `SettingsVm` or a new partial file): the line "Leftover folders in the library: n folders · size" with Show in Explorer and DELETE LEFTOVERS…, hidden when none are found; the confirm dialog as in the preview, saying the deletion is for good. Texts as in the preview, minus causes the code cannot know.
4. Tests: a folder with a record is never listed; a young folder is skipped; store not loaded gives nothing; delete re-checks (a record added between the list and the click keeps the folder); a locked folder is reported and kept.

Done when: checks pass; the report says how each safety rule holds; the handover has steps for A36. Not verifiable outside Windows: the window, Explorer, a real library.

## F8. Removed: restore by rename, safer manifest (`src/Afterlife.Infrastructure/Quarantine.cs`, `QuarantineMove.cs`)

Can start now. Why Fable: files return into the game folder; the order of steps and a crash decide whether a user loses data. Follows F6 (move to Removed by rename), written by another helper; read `QuarantineMoveTests.cs` first.

1. `Restore` (`Quarantine.cs:122`): on the same volume put a file back with one rename (no copy, no replace, the same refusal rules as `SameVolumeMove.TryRename`), otherwise the copy path as today. Never overwrite a file in the game.
2. `WriteManifest` (`Quarantine.cs:164`): flush the manifest to disk before its rename, so a power loss cannot leave a manifest that lists less than what left the game.
3. Copy path in `Remove` with an occupied target: today `File.Move(tmp, dst)` throws, leaves the `.tmp` and aborts the whole removal. Skip that file instead (it stays in the game, listed as skipped), delete the `.tmp`, go on.
4. Keep every guarantee of F6 (manifest hash = stored file, nothing overwritten, a crash leaves each file in exactly one place, `keepInGame: true` unchanged byte for byte). Tests: restore by rename, forced fallback, occupied target in the game, occupied target in the batch, a crash half way through a restore.

Done when: checks pass; the report says reads per file on each path; the handover has steps for A37 (restore a large batch on the same disk: near instant). Not verifiable outside Windows: speed on a real disk, two drives.

## O35. Sort and group the files once (`src/Afterlife.Core/SnapshotBuilder.cs`)

Can start now. Review finding E11. After O30, `Build` runs `ExcludeBlocked` (orphan layers, missing requirements, `ExcludeFileConflicts`, repeated until nothing changes) and then `DesiredFiles` groups and sorts the files of `included` a second time.

1. In the last round of the exclusion loop (nothing changed) the groups built by `ExcludeFileConflicts` are the ones `DesiredFiles` needs: keep them as a list and hand them over instead of grouping and sorting again. Rounds that changed something still regroup.
2. Same output: the same desired files in the same order, the same issues in the same order, the same comparers (`StringComparer.Ordinal` over `Target.ToUpperInvariant()`).
3. A new test builds snapshots of a varied fake library (conflicts, held-back mods, requirements, archives) and compares them with the old way (the old grouping kept as a private helper in the test). Existing tests stay untouched.

Done when: checks pass, no existing test changed, the report says how many groupings a typical build saves.

## O36. Leftovers of O29 (`ViewModels/MainViewModel.Import.cs`; `MainViewModel.cs` only calls)

Can start now. Full edition only.

1. `HandleExternalAsync` (`MainViewModel.Import.cs:19–24`) decides by `_host.IsOpen`, which turns true before the first scan after the setup; a link arriving during that scan runs at once and its message is covered by "Ready. …". Queue links until `LibraryOpenedAsync` has run (a flag set there), on the normal start too.
2. When the key is refused at setup and a link waits, the link's "paste your personal API key" message replaces the reason the key was refused. Show both in one message (reason first), or keep the reason and let the link only open Settings; say which.
3. `MainViewModel.cs` (618 lines) may only gain calls.

Done when: checks pass; the steps of A31 still hold (return new steps if the messages change). Not verifiable outside Windows: the window.

## S3. A 404 page for the website (`site/`)

Waits for O33 (same folder). Today Cloudflare Pages answers an unknown address with the home page.

1. `site/build.mjs` writes `dist/404.html` in the look of the site (header, the short text "This page does not exist", links to Home, the guide contents and the FAQ). Cloudflare Pages serves `404.html` for unknown paths by itself.
2. `npm run build` writes the file and `site/check-links.mjs` (from O33) passes.

Done when: the build writes the page and the link check passes. No change outside `site/`.

## F-check

A fresh sub-Fable (not one that did F7 or F8) goes through the commits of the batch against the packages and the helpers' reports, most of all "not verified" and "decided myself": O34 grouping and that WIN ALL writes exactly the files of its group; O35 output identical (read the diff line by line); O36 both paths; O33 the acceptance checklist; S3. F7 and F8 were written by Fable, so the production session checks them by diff and tests. The production session fixes findings, writes the handovers, fills A35, A36 and A37 in `UKOLY.md`, and closes the batch per `D:/_AI/_skills/ukoly-a-fronty/references/uzavreni-davky.md`.

## Not in this batch

- When `main` is pushed (C12): waits for the owner.
- A search box for the guide (Pagefind): backlog, after O33.
- One button that wins against a mod and moves the load order at the same time: not wanted (a click must not change the load order silently).

## How to start

A new session with Claude Opus, medium reasoning:

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty /grafika-cyberpunk:grafika-cyberpunk
povolej sub-agenty a proveď: Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a vyrob 7. dávku. Balíky:
- O33 (sub-Opus): rozdělení návodu na osm stránek podle docs/plans/guide-split.md a odpovědi na B14; hotovo, když je kontrolní seznam z plánu vyplněný řádek po řádku.
- O34 (sub-Opus): záložka Conflicts seskupená podle vítězného modu (B12, varianta 1), nová šablona ve Views/, testy seskupení; hotovo, když projdou kontroly a jsou kroky pro A35 a text do návodu.
- F7 (sub-Fable): osiřelé složky knihovny podle B13 (najít, ukázat v Nastavení, smazat po jednom dotazu), nový LibraryLeftovers.cs, testy; hotovo, když projdou testy a zpráva popisuje bezpečnostní pravidla a kroky pro A36.
- F8 (sub-Fable): obnova z Removed přejmenováním na stejném disku, manifest zapsaný na disk před přejmenováním, obsazený cíl nepřeruší odebrání (Quarantine.cs); hotovo, když projdou testy a jsou kroky pro A37.
- O35 (sub-Opus): snapshot třídí a seskupuje soubory jednou místo dvakrát (SnapshotBuilder.cs, E11), stejný výsledek ověřený novým testem; hotovo, když se nezměnil žádný stávající test a testy projdou.
- O36 (sub-Opus): odkaz během prvního skenu do fronty a důvod odmítnutého klíče neztracený (MainViewModel.Import.cs); hotovo, když projdou kontroly a kroky A31 platí.
- S3 (sub-Sonnet): stránka 404 na webu (site/build.mjs); hotovo, když ji sestavení vyrobí a kontrola odkazů projde.
Pořadí: nejdřív převezmi všechny balíky značkou ▶ running v main; O33, O34, F7, F8, O35 a O36 vedle sebe, S3 až po commitu O33. CHANGELOG.md a docs/HOW-IT-WORKS.md píše řídicí vlákno, ne agenti; text O34 do návodu vloží řídicí vlákno po O33. Pracovní kopie agentů zakládej z místního main a pojmenuj podle balíku.
Nakonec nech sub-agenta Fable zkontrolovat, co ostatní sub-agenti provedli (F7 a F8 zkontroluj sám rozdílem a testy), oprav nálezy, zapiš předávky a dávku uzavři.
```

One package by hand: "Read `D:/_AI/afterlife/repo/FRONTA.md` and do package O34."

## Handovers (29 November, production session)

Checks for the whole batch: CI on `batch-7` (`dotnet test`, build of both editions); the first two runs failed on O34 (plural, test data, see O34), the third is the reference. `/code-review` found two things (an upper-case plural on the F7 dialog button, conflict paths parsed twice), both fixed.

**O33** (sub-Opus) — done. Commits 0395ced, a6e5832 (Conflicts text from O34). Checklist of plan 8 all ticked: build 0 broken (15 pages with S3, 540 links, 33 old anchors), redirects tried on a local server, no sideways scroll at 375 px, chapters under 12 kB, nothing under `src/` or `tests/`. Decided: the contents lists only `##` sections (to stay near 3 kB; it is 3090 B), "section N" became named links, three FAQ lines reworded, a `Next: [Contents]` line in the last chapter, an `h4` rule, a size rule for chapters in `CLAUDE.md`. Found outside: home page links to the guide, FAQ and screenshots were GitHub blob links (404) on `main`; fixed in `build.mjs` and guarded by the link check. Not verified: Cloudflare (`/guide` vs `/guide.html`), the old pages.dev address → A33.

**O34** (sub-Opus) — done, fixed in production. Commits a232fd9, f526a05, 3 later fixes. The grouping, texts, WIN ALL path and XAML bindings passed the final check. CI and the production session found that the overview only listed files with identical content plus the one path that blocked a mod, so a file lost to a chosen winner vanished and the groups could hardly form: `OverviewBuilder.Conflicts` now lists every path an enabled mod shares with another enabled mod, with the snapshot's owner as winner; the collection chapter counts a mod as a conflict only by its state. Also: `FILEs` in two labels, and the end-to-end test used tweak files, which need TweakXL. Decided by the helper: biggest group first, line under the header only for groups over one file, "show all" opens once, LOAD BEFORE per group needs an archive. Not verified: the window → A35. `Overview.cs` is 680 lines (over the 600 rule; split in the backlog).

**F7** (sub-Fable) — done; checked by the production session by diff and CI. Commit 174c996 + plural fix. Safety: only `pkg-` + 12 hex folders; id matched without case against records and every reference (profiles, ledger, last 3 generations, collections); nothing listed without a readable store, with an unfinished operation, under the install lock, for anything changed in 10 minutes or holding a link; delete re-checks each folder and opens every file exclusively first, deletes non-recursively, logs to `ActivityLog`. Gap: `PackageLibrary.Import` takes no install lock (the coordinator runs one call at a time; 10 minutes and the re-check cover it). Not verified: the window, Explorer, a real library → A36.

**F8** (sub-Fable) — done; checked by the production session by diff and CI. Commit a9664e6. Restore by one rename on the same volume (size checked, no read), else copy, hash, no-overwrite move; a target that already holds the removed content settles the entry (finishes a restore cut short); manifest flushed before its rename; an occupied place in the batch skips that file; a path given twice is stored once. Production fix: the junction check now runs before the occupied-target check. Two F6 tests and one scan test adapted to the new behaviour. Reads per file: restore by rename 0, by copy 2. Not verified: speed on a real disk, two drives → A37.

**O35** (sub-Opus) — done. Commit 15fab85. Output identical (final check traced it line by line); one grouping and sort fewer per build; new `SnapshotBuilderTests`, no existing test changed.

**O36** (sub-Opus) — done. Commit ad64ac7 + f526a05. Links wait until `LibraryOpenedAsync`; a refused setup key: one message, reason first. Final check found that a failing first scan after the setup left links queued for the session; fixed. Not verified: the window → A31 (steps updated).

**S3** (sub-Sonnet) — done. Commit 1ec72cb. `dist/404.html` with root-absolute links and noindex; the link check enforces both. Not verified: Cloudflare serving it → A33.
