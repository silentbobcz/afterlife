# AFTERLIFE: queue for the models (batch 6)

Built 29 November 2026 from the owner's backlog (five lines) and from the handover of O28. What waits for the owner is in [UKOLY.md](UKOLY.md).
Next free numbers: the counter is in the header of `UKOLY.md` (the one in `main` counts).
From this batch on, `FRONTA.md` and `UKOLY.md` are written in English (owner's decision, 29 November 2026).

Clone: `D:/_AI/afterlife/repo`, stays on `main`. Every helper works in its own worktree started from the **local** `main` (`git worktree add <folder> -b <branch> main`); the production session collects the patches in one work branch `batch-6`.
Checks: `dotnet test tests/Afterlife.Tests` and `dotnet build src/Afterlife.App -p:EnableWindowsTargeting=true`. The owner's PC has no .NET 10 SDK: push `batch-6` and run `gh workflow run build.yml --ref batch-6` once for the whole batch. The website: `cd site && npm ci && npm run build` (Node is installed).
Skills: alt, kohn, afterlife, ukoly-a-fronty, grafika-cyberpunk (sources in `D:/_AI/_skills/<skill>/SKILL.md`; code rules in `D:/_AI/_skills/kohn/references/kod.md`).

## Rules for every package

- `CLAUDE.md` holds the standing rules (English only, journaled deployment untouched, file size limits, logs, tokens from `App.xaml`). They are not repeated here.
- Helpers do not commit and do not write to `FRONTA.md`, `UKOLY.md`, `CHANGELOG.md` or `docs/HOW-IT-WORKS.md`. Each returns its changelog line and map lines in its report; the production session writes them (otherwise every patch collides in the same lines).
- A refactor is one step per commit with green tests and no change in behaviour; tests are not edited in a refactor.
- A visible change of the window or the website starts as a static preview in `docs/previews` and waits for the owner (B item). No code for it in the same package.
- What cannot run outside Windows (the window, the pipe, the real game) goes to the handover as "not verified".

## Packages

| Package | Runs as | What | Status |
|---|---|---|---|
| S2 | sub-Sonnet | Five log messages with "(s)" get proper singular and plural | ✅ checked |
| O29 | sub-Opus | Links that arrived during the first-run setup start after it | ✅ checked |
| O30 | sub-Opus | Split `ImportAnalyzer.Analyze` and `SnapshotBuilder.Build` (refactor) | ✅ checked |
| F6 | sub-Fable | Move to Removed by rename when the library is on the same disk | ✅ checked |
| O31 | sub-Opus | Previews: Conflicts tab per mod, leftover folders of the library (design, no code) | ✅ checked |
| O32 | sub-Opus | Preview: the guide as several web pages (design, no code) | ✅ checked |
| O33 | sub-Opus | Split the user guide into eight web pages | ☐ waits for B14 |
| F-check | sub-Fable | Final check of the batch | ✅ done (no bugs; nits fixed) |

S2, O29, O30, F6, O31 and O32 touch different files and can run side by side.

## S2. Singular and plural in five log messages (`Deploy.cs`, `Deployment.cs`)

Can start now. Reason for touching the journaled deployment: text only, no logic. The diff must contain nothing but the five strings and one test line.

1. Replace each "(s)" with `Plural.Of(count, "word")` from `src/Afterlife.Core/Plural.cs` (gives "1 mod", "3 mods"):
   - `src/Afterlife.Infrastructure/Deploy.cs:75` `{…IncludedPackages.Count} mod(s) included`
   - `Deploy.cs:85` `after {exec.StepsApplied} step(s)`
   - `Deploy.cs:130` `saved {r.Moved} file(s) to the library`
   - `Deploy.cs:205` `REDmod deployed {mods.Count} mod(s)`
   - `src/Afterlife.Infrastructure/Deployment.cs:334` `{unknown.Count} path(s) with unknown content`
2. `tests/Afterlife.Tests/PreviewTests.cs:62` expects `"Verified after 1 step(s)"`: change it to `"Verified after 1 step"`.
3. Search `src` and `tests` once more for `(s)` inside string literals and for code that reads these texts back (nothing should parse them). Report what you found.

Done when: `grep -rn '(s)"\|(s) ' src --include=*.cs` shows no message text, and the checks pass. Changelog line: none needed (log wording), unless the production session wants one.

## O29. Links from the first-run setup (`ViewModels/MainViewModel.cs`, `MainViewModel.Import.cs`)

Can start now. Full edition only. Carried over from the handover of O28.

Today `MainViewModel.HandleExternalAsync` queues `nxm://` links in `_pendingLinks` while the library is not open, and `HandlePendingLinksAsync()` starts them at the end of the normal start (`MainViewModel.cs:228`). When the first-run setup is shown instead, the start returns early (line 218) and `InitializeAsync(FirstRunVm)` (line 341) never starts the queue, so a Mod Manager Download clicked before or during the setup is lost without a word.

1. After a successful setup (library opened, overlay closed, first refresh done) start the waiting links the same way the normal start does. Mind the early `return` when the Nexus key is refused (line 361): the library is open there too, so the links must start on that path as well, and `AfterOpenAsync()` is skipped there today; decide whether that is a bug, fix it if it is, and say so.
2. `MainViewModel.cs` has 620 lines and takes no new code: put the shared tail ("the library is open now") into a small method in `MainViewModel.Import.cs` or another partial file and call it from both places; `MainViewModel.cs` may grow by the call only.
3. Without a key a link cannot download; check what `HandleNxmAsync` says in that case and that the message is still visible after the setup closes (it must not be overwritten at once by "Ready. …"). Order the two messages sensibly.
4. If any part can be tested without the window (for example the order of queued links), add a test; otherwise say why not.

Done when: checks pass and the handover has the steps for A31 (fresh settings, click Mod Manager Download while the setup is open, finish the setup, the download starts). Not verifiable outside Windows: all of it in the window.

## O30. Split two long methods (`src/Afterlife.Core/ImportAnalyzer.cs`, `SnapshotBuilder.cs`)

Can start now. Refactor, no change in behaviour. Asked for by the code review of 19 November: `ImportAnalyzer.Analyze` (lines 46–206, about 160) and `SnapshotBuilder.Build` (from line 45, about 159) are the two methods worth splitting.

1. `ImportAnalyzer.Analyze`: extract private static methods along its phases (limits and rejects, choice of the root, mapping of entries, REDmod handling, …; follow the comments in the code). Same inputs, same results, same order of warnings. One commit-sized step; the tests in `ImportAndRulesTests.cs` stay untouched and green.
2. `SnapshotBuilder.Build`: the same, as a second, separate step. The snapshot decides what goes into the game, so: extract only, do not reorder operations, do not change any comparer, sort or grouping (the double sort noted by the review as E11 stays; mention it in the report if you see a safe way, do not do it). `DeploymentTests.cs`, `PreviewTests.cs`, `CrashRecoveryTests.cs` stay untouched and green.
3. Remove the dead code at `ImportAnalyzer.cs:109` named by the review only if it is provably unreachable; say what it was.
4. Return the two steps as two patches (or one patch and a clear note where to cut) so they can be committed separately.

Done when: no method in the two files is longer than about 60 lines, the public signatures are the same, no test file changed, checks pass.

## F6. Move to Removed by rename on the same disk (`src/Afterlife.Infrastructure/Quarantine.cs`)

Can start now. Why Fable: files leave the game folder here, so the order of steps, a crash in the middle and a file changing under the hand decide whether a user loses data.

Today `Quarantine.Remove` (lines 60–105) hashes every file, copies it to `<batch>/…tmp`, hashes the copy and the source again, renames the copy and deletes the source: four full reads. Taking over tens of GB of manual mods takes long although the library usually sits on the same disk as the game (review finding E10).

1. When `keepInGame` is false and source and target are on the same volume, move the file with one atomic rename instead of copy, hash, hash, delete. At most one full read per file (the hash for the manifest). When the rename fails for any reason (other volume, mount point, locked file), fall back to today's copy path for that file.
2. `keepInGame: true` (the call in `Deploy.cs:130`, part of the journaled deployment) keeps today's copy path byte for byte. Do not change `Deploy.cs` or `Deployment.cs`.
3. Keep the guarantees and state in the report how each one holds: the manifest never lists a hash the stored file does not have (a file changed between hashing and the move: detect it cheaply, for example size and last write time taken with the hash, and fall back or skip); nothing is overwritten (`File.Move` without overwrite); a crash at any point leaves every file either in the game or in the batch, and `Restore` copes with a manifest that lists files which never arrived; empty folders are pruned as today; `EnsureNoReparsePoints` stays.
4. Tests: rename path, forced fallback (make the choice injectable so a test can force the copy path), file changed between hash and move, target already there, crash-like state (manifest written, half of the files moved) followed by `Restore`.

Done when: checks pass; the report says how many reads a file costs on each path; the handover has steps for A32 (take over a large manual mod in Scan manual mods, it should be near instant; restore it). Not verifiable outside Windows: the speed on a real disk, two different drives.

## O31. Previews: Conflicts tab per mod, leftover folders (`docs/previews/`, design, no code)

Can start now. Two static HTML files in the look of the app (tokens from `src/Afterlife.App/App.xaml`; follow the existing files in `docs/previews`, for example `settings-tabs.html`). Read `D:/_AI/_skills/grafika-cyberpunk/SKILL.md` first.

**A. `docs/previews/conflicts-per-mod.html`** (wish from Nexus Mods: win against one particular mod for all its files at once). Today (`MainWindow.xaml:1189–1215`, `DetailsVm` in `ViewModels/Rows.cs:254–267`, `ConflictInfo` in `src/Afterlife.Infrastructure/Overview.cs:33`): a flat list of files, each with USE THIS MOD and LOAD BEFORE ‹mod›, and on top USE THIS MOD FOR ALL n FILES, shown only from two lost files and always against every mod.

1. Variant 1 (recommended): files grouped by the mod that wins them now. Each group has a header "‹Mod› wins n files" with WIN ALL n AGAINST ‹MOD› and, where it applies, one LOAD BEFORE ‹MOD› for the group instead of one per row; more than five files fold behind "show all n". A last group "This mod wins n files", folded. On top stays USE THIS MOD FOR ALL n FILES, shown as soon as there is more than one group or more than one file.
2. Variant 2: today's flat list with a row of chips on top, one per winning mod with its count; a chip filters the list and offers WIN ALL n AGAINST ‹MOD›.
3. Show each variant with real-looking data: three winning mods and 14 files (some `.archive`, some not), then the small cases (one mod and one file; the winner "nobody (held back)"). At the width of the details panel in the window. Under each variant three lines: what it brings, what it costs, what changes in the code.
4. Write the exact English texts (buttons, group headers, the message after the click, tooltips) into the preview.

**B. `docs/previews/library-leftovers.html`** (review finding S5: folders in `packages/` of the library without a record, left after a crash during import or a delete blocked by another program; they only take space).

5. Find the Settings tab that shows the library folder (`docs/previews/settings-tabs.html`, `Views/Panels.xaml`) and draw there a line "Leftover folders in the library: 3 folders · 1.2 GB" with what they are in one sentence. Three variants of what can be done: (1, safe default, recommended) SHOW opens the folder and DELETE LEFTOVERS… asks once with the list and deletes; (2) only SHOW, deleting stays manual; (3) AFTERLIFE deletes them itself at start and writes it to the activity log. Include the confirm dialog of variant 1 and the state "none found" (the line is hidden).
6. Report for the production session: text for B12 and B13 (what to open, what to decide, the recommended variant first).

Done when: both files open by double click without errors, use only the app's tokens and fonts, and every variant is labelled. No change outside `docs/previews`.

## O32. Preview: the guide as several web pages (`docs/previews/guide-pages.html`, design, no code)

Can start now. Read [docs/plans/guide-split.md](docs/plans/guide-split.md) (sections 3 and 5), `site/build.mjs` and `site/style.css`.

1. One static HTML file that looks like the website (take the rules from `site/style.css`, fonts from `src/Afterlife.App/Assets/Fonts` by relative path) and shows three screens under each other: the contents page `guide.html` (eight chapters, each with a one-line summary and its sections); a chapter page (*Requirements, conflicts and load order*) with the new side menu (all chapters, the current one open with its sections, *Everything on one page* at the bottom) and previous and next at the end; the same chapter at 375 px width.
2. Use the real chapter titles and section names from the plan and a few real paragraphs of the guide.
3. New styles only where today's are not enough (current chapter in the side menu, nested sections, previous and next, chapter cards on the contents page); list them at the end of the file as the CSS to add to `site/style.css`.
4. Report for the production session: text for B14 (the owner approves the list of chapters in section 3 of the plan and the look).

Done when: the file opens by double click, nothing scrolls sideways in the 375 px frame, and the CSS to add is listed. No change under `site/` or `docs/guide`.

## O33. Split the user guide into eight web pages (`docs/USER-GUIDE.md`, `docs/guide/`, `site/`)

Waits for B14. The whole plan, with the table of chapters, the build changes, the links to update and the acceptance checklist, is [docs/plans/guide-split.md](docs/plans/guide-split.md); it is part of this package. Take over whatever the owner changed in B14 (list of chapters, look) before starting.

1. `site/legacy-anchors.json` from the untouched guide (plan 5.5, 7.1).
2. Move the sections into `docs/guide/*.md`, shrink `docs/USER-GUIDE.md` to the contents, run the lost-text check (plan 3, 7.2).
3. Headings without numbers, "section N" references as named links, links in `docs/FAQ.md`, `README.md`, `site/home.md` and the other files of plan 6.
4. `site/build.mjs` and `site/style.css`: chapter pages, side menu, previous and next, the redirect script on `guide.html`, `guide-all.html`, image paths (plan 5.1–5.8), with the CSS approved in B14.
5. `site/check-links.mjs` and the `build` script in `site/package.json` (plan 5.9).
6. Go through the acceptance checklist (plan 8) and return it filled in, line by line.

Done when: every line of the checklist is ticked or marked "not verified" with a reason, and nothing changed under `src/` or `tests/`. Do not push `main` as part of this package: the push publishes the website; the owner gets A33 (look at the published pages and old links) right after it.

## F-check

A fresh sub-Fable (not the one that did F6) goes through the commits of the batch against the packages and the helpers' reports, most of all "not verified" and "decided myself": S2 diff holds nothing but texts; O30 changed no test and no behaviour (read the diff of `SnapshotBuilder.cs` line by line); O29 covers both exits of the setup; previews use only the app's tokens. F6 was written by Fable, so the production session checks it by diff and tests, not Fable again. Run the checks, return findings; the production session fixes them, writes the handovers, fills A31, A32, B12, B13 and B14 in `UKOLY.md`, and closes the batch per `D:/_AI/_skills/ukoly-a-fronty/references/uzavreni-davky.md` (O33 stays open under its number if B14 is not answered yet; `archiv/` then holds four batches, the owner was told that `FRONTA-2-davka.md` can go).

## Not in this batch

- Code for the Conflicts tab and for the leftover folders: after B12 and B13, in the next batch (lines are in the backlog).
- Client ID for the Nexus login (D7) and trying A24, A28, A29, A30: wait for the owner.
- A search box for the guide, a `404.html` for the website: backlog.

## How to start

A new session with Claude Opus, medium reasoning:

```
/alt:alt /kohn:kohn /afterlife:afterlife /ukoly-a-fronty:ukoly-a-fronty /grafika-cyberpunk:grafika-cyberpunk
povolej sub-agenty a proveď: Přečti D:/_AI/afterlife/repo/CLAUDE.md a D:/_AI/afterlife/repo/FRONTA.md a vyrob 6. dávku. Balíky:
- S2 (sub-Sonnet): pět hlášek s „(s)“ v Deploy.cs a Deployment.cs na správné jednotné a množné číslo přes Plural.Of, jeden řádek testu v PreviewTests.cs; hotovo, když rozdíl obsahuje jen texty a testy projdou.
- O29 (sub-Opus): odkazy nxm, které přišly během úvodního nastavení knihovny, se po jeho dokončení spustí (MainViewModel.Import.cs, v MainViewModel.cs jen volání); hotovo, když projdou kontroly a jsou kroky pro A31.
- O30 (sub-Opus): rozdělit ImportAnalyzer.Analyze a SnapshotBuilder.Build na kratší metody beze změny chování, dva oddělené kroky; hotovo, když se nezměnil žádný test a testy projdou.
- F6 (sub-Fable): přesun do Removed přejmenováním na stejném disku v Quarantine.cs, cesta keepInGame beze změny, nové testy; hotovo, když projdou testy a zpráva popisuje záruky a kroky pro A32.
- O31 (sub-Opus): statické náhledy docs/previews/conflicts-per-mod.html (výhra nad jedním modem) a docs/previews/library-leftovers.html (osiřelé složky knihovny), bez kódu; hotovo, když jdou otevřít dvojklikem a jsou texty pro B12 a B13.
- O32 (sub-Opus): statický náhled docs/previews/guide-pages.html podle docs/plans/guide-split.md (obsah, kapitola s bočním menu, šířka 375 px), bez kódu; hotovo, když jde otevřít dvojklikem a je text pro B14.
Pořadí: všech šest vedle sebe (každý v jiných souborech); CHANGELOG.md a docs/HOW-IT-WORKS.md píše řídicí vlákno, ne agenti. Pracovní kopie agentů zakládej z místního main, ne z origin/main. Vynech O33 (rozdělení návodu), čeká na B14.
Nakonec nech sub-agenta Fable zkontrolovat, co ostatní sub-agenti provedli, oprav nálezy, zapiš předávky a dávku uzavři.
```

One package by hand: "Read `D:/_AI/afterlife/repo/FRONTA.md` and do package O33."

## Handovers (29 November, production session)

All six packages were made by helpers in worktrees from the local `main`, collected in `batch-6`, CI run 46240329479 green (build and tests on Windows), merged into `main` as 1.0.0-beta.5 (not pushed, not released).

**S2** (sub-Sonnet) · commit dbeb353 · Done: five strings through `Plural.Of`, `PreviewTests.cs:62` now "Verified after 1 step". No other "(s)" literal in `src`/`tests`; nothing parses these texts. Verified: CI.

**O29** (sub-Opus) · commit 5898b0a · Done: `LibraryOpenedAsync` in `MainViewModel.Import.cs` (after-open checks, setup message, then queued links), called from the normal start and both exits of the setup. Decided: the skipped `AfterOpenAsync` on the refused-key path was a bug, fixed. No test: the queue lives in the WPF view model, which the test project does not reference. Not verified: everything in the window (A31). Known: with a refused key and a waiting link the refusal reason is replaced by the link's no-key message; a link arriving during the first scan is not queued (backlog).

**O30** (sub-Opus) · commits bca390e (ImportAnalyzer), d59b388 (SnapshotBuilder) · Done: extract only; `Analyze` 47 lines, `Build` 27; no test file changed. Removed an unreachable FOMOD reject and a dead store (the review's line 109 is live). E11 (double sort) unchanged; a safe way is noted in the backlog. Note: the helper's worktree was written by a second writer during the work; the commits use the helper's clean patches built against `fcfef42`. Verified: F-check line by line, CI.

**F6** (sub-Fable) · commit ef83fad · Done: `SameVolumeMove.TryRename` (`QuarantineMove.cs`): `MoveFileExW` without copy or replace, under a deny-write handle after a size and write-time check; any refusal takes the old copy path. Reads per file: rename 1, copy 4 (as before). `keepInGame: true` unchanged. 8 tests in `QuarantineMoveTests.cs`. Residual risk: a change that keeps size and write time is not caught on the rename path. Checked by the production session (diff, CI). Not verified: speed on a real disk, two drives (A32).

**O31** (sub-Opus) · commit 83993dd · Done: `conflicts-per-mod.html`, `library-leftovers.html`; recommended variant 1 in both. F-check nits fixed in 41087c1. B12, B13.

**O32** (sub-Opus) · commit b6b3851 · Done: `guide-pages.html`, 375 px frame without sideways scroll (headless Edge and built-in browser). Decided: `###` sections in the side menu, numbers 01–08 as decoration, "CHAPTER N OF 8" kicker. For O33: hard line break between chapter title and summary in the contents (plan 4.3). B14.

**F-check** (sub-Fable, not the F6 author): no bugs; 3 risks (O29 above) and 5 preview nits, nits fixed. `/code-review` of the batch: no blocking findings; changelog wording fixed.
