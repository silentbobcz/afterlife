# How AFTERLIFE works

A short tour under the hood, for the curious and for contributors.

## Languages

The first-run picker and Settings share a local [language catalog](../tools/Review/README.md). XAML resolves stable IDs with `TrExtension`. C# uses `I18n.Text` or `I18n.Format` before inserting user data. `AppSettings.StartupLanguage` recognizes existing and portable installs. Windows read their texts once, so `LanguageSelectionVm` saves the choice and `MainViewModel.RestartAsync` restarts the app. It refuses while `IsBusy`, `IsOperating`, the open Settings or a running page queue has work, waits for the running library call (`CoordinatorHost.CloseAsync`) and `App.OnExit` starts the new process after the single-instance lock is released. [Translator guide](guide/languages.md).

## Three places

| Place | What lives there | Who writes it |
|---|---|---|
| **Library** | every imported mod (files plus manifest with hashes), profiles, decisions, journal, downloads, removed files | AFTERLIFE only |
| **Profile** | a list: which mods are on, which mod wins each conflicting file, archive load order | you, through the app |
| **Game folder** | what is really deployed | AFTERLIFE only on *Apply*, and only its own files |

The game folder is never the source of truth for a mod. Mods are imported into the library first; applying a profile turns the profile into a plan, and the plan into files in the game.

## Import

1. The archive (`.zip`, `.7z`, `.rar` via SharpCompress, or a single `.archive`) is extracted into `staging` in the library.
2. Every path is validated: no absolute or drive paths, no `.` or `..` segments, no control or invalid characters, no alternate data streams, no reserved Windows names (`CON`, `NUL`, …), length limits. While deploying, AFTERLIFE also refuses to write through symbolic links or junctions.
3. The layout is recognised by `ImportAnalyzer` (archive mods, CET, RED4ext, redscript, TweakXL, ArchiveXL, REDmod, `bin/x64` plugins, FOMOD and so on). Archives with several variants or with a FOMOD installer ask you first. FOMOD picks are kept by the position of the step and the group (`FomodPicks`, `Fomod.cs`); a stored, name-only `FomodChoice` maps back by order (`FomodConfig.ChoiceFor`: the n-th group with the same names takes the n-th choice).
   `ImportAnalyzer.Analyze` runs its phases in order: `CheckLimits` → `ParseEntries` → `MapFomodChoice` → `PutBareRedmodUnderMods` → root (forced, or `DetectRoot` / `MapLooseArchives`) → `MapUnderRoot` → `Finish`. `SnapshotBuilder.Build` (what goes into the game): `CollectCandidates` → `ExcludeBlocked` (orphan layers, missing requirements, file conflicts, repeated until nothing changes) → `AddOverrideWarnings` → `DesiredFiles` → `BuildModlist`. `ExcludeBlocked` returns the path groups of its last round (nothing excluded in it, so they cover exactly the included mods) and `DesiredFiles` reuses them instead of grouping again.
4. Files are stored under `packages/<id>` with an XXH128 hash each. Executables and scripts inside archives are stored as data and never run.
   `LibraryLeftovers` finds `pkg-…` folders in `packages/` that nothing in the store refers to (record, profile, ledger, recent generation, collection) and deletes them from Settings › Game & library (`MainViewModel.Leftovers.cs`, `SettingsVm.Leftovers.cs`). It lists nothing when the store is missing, unreadable or describes none of the folders, while an operation waits for recovery or the install lock is held, for folders changed in the last 10 minutes and for folders holding a link; delete re-checks each folder and opens every file exclusively first, and logs every result to `ActivityLog`.

Files AFTERLIFE takes out of the game go to `removed/<batch>` (`Quarantine`): the manifest is written first, nothing is overwritten and restore never overwrites. A file that leaves the game for good goes by one rename on the same volume (`SameVolumeMove.TryRename`: no copy, no replace, under a deny-write handle after a size and write-time check); any refusal falls back to copy, verify and delete. `keepInGame` (changed files saved during apply) always copies. Restore goes back by the same rename when the stored file has the size the manifest lists (no read), otherwise by copy, hash check and no-overwrite move; an occupied target is skipped unless it already holds the removed content, which settles the entry (this finishes a restore cut short). The manifest is flushed to disk before its rename; an occupied place inside the batch skips that file instead of aborting the removal. Restore returns a reason per skipped file (`RemovalResult.SkippedWhy`, text in `RestoreMessage`) and rewrites the manifest every 200 files. `SafeTree.cs` measures and deletes library folders without entering junctions or links (used by `PackageLibrary`, `Quarantine`, `Storage`). `PackageLibrary.Delete` renames the folder to `packages/.deleting-<id>`, deletes the record, then the folder; an import whose record fails moves its folder back to staging; `LibraryLeftovers` lists `.deleting-` folders whose record is gone. `InstallCoordinator.Open`/`Initialize` run `PackageLibrary.RestoreInterruptedDeletes`: a `.deleting-<id>` folder whose record exists and whose `pkg-<id>` is missing is renamed back; with both folders `pkg-<id>` is kept and `LibraryLeftovers` lists the `.deleting-` one. A refused delete leaves the profiles as they were: `DeleteEverywhere` probes each folder first (`PackageLibrary.FolderIsFree`) and the delete paths put the entries back (`LibraryService.PutEntriesBack`); `PackageLibrary.MoveFolder` is the rename seam for tests.

## Scan

`InstallCoordinator.Scan` walks the mod folders of the game and compares what it finds with the ledger and the library: manual mods, files in the way of a library mod, identical copies, runtime files of core mods. The walk is the expensive part, so the coordinator keeps the last result and reuses it (`CachedScan`) while only profiles change; it walks again as soon as packages or the ledger changed (`AfterlifeStore.ScanVersion`), the game root changed, or AFTERLIFE itself touched the game folder (apply, launch, REDmod deploy). The window asks for a full scan on start, on REFRESH, in *Scan manual mods* and when it comes back to the front.

## What is kept in memory

Three things are remembered between refreshes of the window, each with a clear moment when it is dropped:

- **Packages and the ledger** (`AfterlifeStore.GetPackages`, `GetLedger`): kept as read; dropped by a write to their table, by a rolled back transaction and when another connection committed to the database (`PRAGMA data_version`). `GetLedger` hands out a read-only view shared by all callers.
- **What the planner saw of each game file** (`ScanService.SeenFiles`, size and time of the last write): lives exactly as long as the cached scan, so a preview after a profile change asks the disk only about files it has not seen yet.
- **Hashes of game files** (`HashCache`, by path, size and time of the last write): spares reading a file a mod keeps rewriting on every refresh. A file written in the last two seconds is never remembered. Used for previews only: `Apply`, recovery and *Delete everywhere* empty it first, and the deployment checks every file it touches against the disk anyway.

The requirements of a package are derived from its scripts once per `FrameworkCatalog.RulesVersion` (stored in the package as `RequirementRules`); raise the version when a rule changes.

## Editions

`dotnet publish -p:Edition=Offline` builds **AFTERLIFE Offline** (`AppEdition.Offline`, compile symbol `OFFLINE`): `NexusKeyStore.Load` always returns nothing, nxm:// is never registered, mod pictures are never downloaded, and every entry point that needs the Nexus Mods API calls `LockedOffline` first, which explains the lock (`OfflineInfoVm`). The workflow builds both editions and fails when the two executables are identical. A release carries three files: the zip and the installer of the full edition (`installer/AFTERLIFE.iss`, per user, GitHub only) and the Offline zip for Nexus Mods. A copy with an uninstaller next to it never suggests a library inside its own folder (`AppSettings.SuggestLibrary`).

## Moving the library

The coordinator closes the library before `LibraryMover` runs. Same-volume moves first try a rename. Cross-volume copies verify content including existing targets on resume. The move state and its .files sidecar record progress and SHA-256 receipts. Undo removes only recorded, unchanged copies with a matching original. After switching settings, cleanup checks content again before removing each source. `RecoverLibraryMoveAsync` continues, finishes or undoes a move.

## The FIXER drop box

When DELETE EVERYWHERE targets a single FIXER mod, `DeleteManyAsync` checks every version using `RestorePoints.ExplainProtection`. If a restore point depends on a version, the existing confirmation offers removal from the selected profile only. Version locks and Crash Hunter block that shortcut. APPLY CHANGES remains a separate action. The delete service still checks protected IDs under the install lock.

FIXER (a quest editor) hands its quests to AFTERLIFE through a folder in the library instead of copying them into the game. `FixerService` (`Fixer.cs`) owns it; it is off until switched on in Settings (`fixer.enabled` in the meta table) and a library that never used it gets no folder.

| Path in the library | Written by | What |
|---|---|---|
| `fixer/status.json` | AFTERLIFE | `schema`, `enabled`, edition, version. Written on start and when the switch changes. |
| `fixer/inbox/<id>-<version>.zip` | FIXER | Game folder layout plus `fixer.json` (`schema`, `kind` quest or tool, `id`, `name`, `version`, `requires`). Written as `.zip.part` and renamed; a `.part` is never read. |
| `fixer/inbox/remove-<id>-<time>.json` | FIXER | `kind: remove`: the quest is switched off in every profile. |
| `fixer/outbox/<file>.result.json` | AFTERLIFE | `status`: `imported`, `applied`, `removed` or `rejected`, with a message. |
| `fixer/done/` | AFTERLIFE | Files taken from the inbox; the newest 20 are kept (the same in `outbox`). |

`Process` uses ordinary import and path validation, assigns mod id `fixer-<id>` and category FIXER, and adds requirements (origin `fixer`, kept by `RefreshRequirements`). A new build uses `ReplaceVersion`. An `imported` result confirms library acceptance. Mods off, version locks and manual choices can keep the build inactive. Only APPLY changes game files. The window (`MainViewModel.Fixer.cs`) polls every three seconds while enabled and waits for operations, dialogs and recovery to finish.

`FixerDelivery.cs` records the file, manifest id and SHA-256 of the entire request with its result in the same SQLite transaction as the library and profile changes. An outstanding reply wakes the poll even with an empty inbox. Restart retries the atomic publication or the move to `done`, preserving the original time. Pending files survive cleanup. A replay cannot replace a newer request. Use a unique filename for each new request.
A schema 1 `removed` receipt acknowledges the profile request. It cannot certify absence from a completed generation. FIXER retains the last confirmed history (see `FixerDeliveryTests`).

`Process` and `AfterApply` call `Sweep` under the install lock. For the latest request (file, id, packageId), schema 1 allows `applied` when the last completed generation includes that package and every target in its nonempty manifest matches a winner by `GamePath`, size and content hash. Another owner can supply identical bytes. `ContentProblem` also checks the game files at confirmation time. A mismatch leaves `imported` with a reason. A later APPLY can confirm the same request once (see `FixerTests`). This receipt records a point in time and cannot establish what the game loaded.

## The list and the load order

`MainWindow.Panels.cs` resizes the main panes. `PanelWidths` stores preferred widths in `panel-widths.json` next to the app settings. Fitting a smaller window or collapsing Filters leaves the saved widths alone. Settings → Display resets the window and widths together.

The window keeps the mod rows twice (`MainViewModel.Sorting.cs`): `_loadOrdered` in load order, which every reordering, block move and `SyncSortedOrderAsync` reads through `CurrentOrder()`, and `Mods` as shown. Sorting for viewing (`ModSort`, pure) only changes the second, inside each block, so a sort can never reach the profile or `modlist.txt`; rows cannot be dragged while it is on. The filter panel (`ModFilter`, `FilterPanelVm`) and the search are conditions of the view and do not touch the order either. Inside MODS and every category the rows follow the profile's entries (`MainViewModel.LoadOrder.cs` over the pure `LoadOrder`: `Arrange`, `MoveGroup`, `SortSection`); layers ("└ name") follow their mod and have no place of their own. A profile in the game's default order (no `modlist.txt`) is shown by name until a mod is dragged, and every profile of a library from before the free order is shown by name once more (`order.takeover` in the meta table) before its own order counts, so nothing moves after an update. The number on a row counts `CurrentOrder()` after CORE MODS, the same list `Reorder` turns into `modlist.txt`. The grouped list draws every row unless `AppSettings.VirtualizeList` is on (bound to `VirtualizingPanel.IsVirtualizingWhenGrouping`). Checked rows stay checked when the search, a filter or a folded section hides them; `MainViewModel.Selection.cs` counts them for the bulk bar through the pure `CheckedRows` (Infrastructure) on every `UpdateChecked` and chapter rebuild, and clears the selection on Esc.

NEW (`MainViewModel.NewBlock.cs`) is a block like a collection: key `new` in `BlockLayout.Blocks` (first when an older layout does not know it), members in `BlockLayout.NewIds`, stored in `ui.layout` only while it has any, so an empty NEW changes no section and no order. Only the user's imports set it (`ImportFilesCoreAsync(intoNew: true)` from + ADD MOD, a drop, Mod Manager Download, Download history); `Assign` (drag into MODS or a category, MOVE TO CATEGORY, IMPORT ORDER), MOVE ALL TO MODS and `Prune` take mods out, and an update copies the old version's membership in `ReplaceOlderAsync`. An empty NEW has no group, header or arrow step but keeps its place in `Blocks`; EXPORT ORDER writes its mods under `@mods`.

EXPORT ORDER and IMPORT ORDER (`MainViewModel.LoadList.cs`, preview `LoadListPreviewVm`; both sit with EXPORT LIST and RESET ORDER in the LIST & ORDER menu under the list, `Views/ToolsMenu.xaml` and `MainViewModel.ToolsMenu.cs`) write and read a load list (`LoadList` in Core, format in `docs/previews/load-list-format.md`). `LoadListPlanner` (pure) finds each line in the library (Nexus file, archive MD5, archive name, name and version, Nexus mod, name only) and builds one `LoadListPlan` that the preview shows and the import writes: on/off through `SetEnabledMany`, categories, blocks and order through `ApplyLayoutAsync`. Before writing, the current order is saved as `exports/before-import-<time>.txt` in the library (newest 10 kept).

Switching mods off (`MainViewModel.Library.cs`, `WithRelatedOffAsync`) asks in one `ConfirmVm` with three parts: `OverviewBuilder.ActiveDependents`, then `SwitchOffPlanner.Parts` (Infrastructure, pure) for NOT NEEDED ANY MORE and STAYS ON, computed from the set that really goes off (with or without the dependents) and recomputed through `ConfirmVm.OptionChanged` when the first box changes.

## Logs

[Runtime log review](diagnostics.md) separates path attribution from mentions and previews a minimal summary.

`ActivityLog` (optional, Settings) and the error log of the window both pass every line through `LogPrivacy.Scrub` before it is written: user name, computer name, the folders of the game, the library and the profile, network shares, e-mail addresses and link secrets become marks. New log output goes through the same two writers, never straight to a file.

The redscript log of the game (`r6/logs/redscript_rCURRENT.log`) is read by `RedscriptLog` (Core, pure: verdict, errors with file, line and column, the "caused by" list). `RedscriptDiagnosis.AnalyzeRedscript` (Infrastructure) ties each error to a mod, first by the exact path in the ledger (only read), then by its folder in `r6/scripts`, and calls everything else installed by hand; a log older than the last apply is stale. `RedscriptPrompt` writes the question for an AI chat through `LogPrivacy.Scrub`. The window side is `MainViewModel.Redscript.cs` (ANALYZE REDSCRIPT ERROR, overlay `RedscriptVm`, `Views/Redscript.xaml`): at start and when the window comes back after the game it checks only the log's write time and parse (`RedscriptDiagnosis.Analyze`, no scan) and shows a banner for a failed log newer than the one stored under the meta key `redscript.handled` (`RedscriptHandled`); switching culprits off goes through `WithRelatedAsync` like any switch-off.

## Plan

`Planner` builds the target state from the profile (enabled mods, conflict winners, load order) and compares it with the **ledger**, the record of every file AFTERLIFE put in the game. The result is a list of steps: add, replace, delete, and the generated `archive/pc/mod/modlist.txt`.

Before anything is written, the plan is checked against reality:

- a file in the way that AFTERLIFE did not install → the plan stops and asks (it never overwrites foreign files),
- a deployed file that changed since (a mod saved its settings) → you decide per mod: keep your edits or discard,
- files a core mod rewrites by design while the game runs (listed per core mod in `FrameworkCatalog`, for example Input Loader's `r6/cache` XMLs) → not a change: removed with the mod, replaced by its update,
- the game is running, or the install is locked by another AFTERLIFE window → nothing happens.

## Apply (the journal)

`LibraryDoctor` verifies packages against the manifest and repairs from verified archive contents. Preview checks source availability and size. Deployment verifies required sources before writing. A verified generation records membership-only changes. Returning a foreign modlist relinquishes ownership. Recovery excludes its own operation from the unfinished-operation check and retains a recoverable record across failures. Delete Everywhere rebuilds from the deployed selection, preserving an unrelated pending version change.

`DeploymentExecutor` uses a write-ahead protocol. For every step:

1. copy the library file to a temporary file next to the target,
2. hash the temporary file and compare with the manifest,
3. record the step as *prepared* in the database (durable),
4. rename into place (or delete),
5. record the step as *applied* and update the ledger, in one transaction.

At the end every file is verified against its hash. Only then the operation is marked as verified and a new *generation* (what is in the game) is stored.

If the process dies at any point, the next start finds an unfinished operation and offers **FINISH** (continue from the last durable step) or **RETURN TO PREVIOUS** (undo the applied steps from the recorded baseline). The test suite kills the apply at every single step of a fake install and checks that both ways end in a consistent state.

## Requirements and core mods

[FileReview](mapa/file-review.md) adds per-file evidence to the overview, based on the executable, local declarations and cached Nexus file metadata. It never writes to the profile.

`FrameworkCatalog` knows the common frameworks (CET, RED4ext, redscript, ArchiveXL, TweakXL, Codeware, Input Loader and others): how to recognise them in the game and in a mod's files, and their Nexus mod IDs. Requirements come from two sources, the files (`.reds` → redscript, `.xl` → ArchiveXL, and so on) and the Nexus page of the mod, and are merged. A framework counts as present when it is deployed by AFTERLIFE, installed by hand, or in the library.

## Nexus Mods

Keys, update checks, request limits, linking files to pages, `nxm://` links, downloads of free accounts, OAuth and the check for a newer AFTERLIFE: [mapa/nexus.md](mapa/nexus.md).

## Profiles and versions

`MainViewModel.ToolsMenu.cs` separates the sidebar TOOLS menu from LIST & ORDER. COMPARE sits beside PROFILES. `ProfileLocks` changes locks in the selected profile without reordering archives. `ProfileEntry.PreferredVersion` retains the chosen package among disabled backups. `CreateProfile` copies a valid restored order stamp to the new profile ID. The mod details and `VersionLocksVm` share the same lock operations. The dialog lists only locked mods and can undo the most recent unlock. `RestorePoints` stores checked profile snapshots and build metadata. `ProfileComparison` groups differences and transfers selected settings into a new profile. Restored archive order is preserved until the list changes. `CrashHunter` persists a test session, includes dependencies in trials and only accepts a result for the applied test. Its source packages and restore points are protected across cleanup. Editing the original during a hunt results in a separate return copy.

Local verification uses temporary installs, the Windows release build, tests and WPF template checks. Live Nexus downloads, real game launches, physical power loss and a real cross-drive move remain unverified.

- `ProfileUpdates` (Infrastructure, pure) holds the rules. `Uses` is the one rule for "the profile uses this version": a version that is on, or one that is off while no other version of the same `ModId` is on (all off: every listed one). `ProfilesUsing`, `Waits`, the clean-up after an update and `CheckOldVersionsAsync` read it, so it decides whether a version may leave the library; `Has` only means "lists".
- `ProfileService.UseVersion` puts another version in the place of the profile's one through `ProfileUpdates.Replace` (shared with `LibraryService.ReplaceVersion`) and never deletes. `RemoveFromProfile` and `AddToProfile` keep removals in `ProfileState.RemovedMods` (by `ModId`; `ModOverview.RemovedFromProfile`).
- `ModRows` (Infrastructure, pure) decides which packages are rows (one per mod, the version the profile uses), which are numbered and what a switch for many mods may touch; `InstallOverview.Mods` still holds every package. `OverviewVersions.cs` writes the state of a row whose other version is in the game. Window part: `MainViewModel.ProfileVersions.cs`, `Rows.Versions.cs`, `Views/ModVersions.xaml`. `CollectionSwitch` keeps removed mods and chosen versions when a collection is added or updated.
- `VersionChoice` orders two versions by age for `KeepOrEndOffer`; `OldVersions` picks the unused ones: `Surplus` is what an update deletes (`FinishUpdatesAsync` → `SurplusVersionsAsync`: unused versions more than `KeptBack` = 3 back from the newest, nothing at all while `UpdateOnlyActiveProfile` is on), `Unused` is what DELETE OLD VERSIONS in Settings › 03 Updates offers (`MainViewModel.Versions.cs`). No question at start any more; meta key `versions.kept` of older releases is only read, and an update never deletes those versions.
- `Reorder` lists only `ProfileUpdates.Reorderable`: no other version of a mod the profile has, no removed mod. `SyncSortedOrderAsync` compares the same list, or it would reorder on every refresh. Switching off a row the profile does not list adds no entry for another version.
- `MainViewModel.UpdateProfiles.cs` captures the selected revision, pending state and chosen targets in `UpdateBatch`. `UpdateQueue` groups requests by Nexus mod and file. `UpdateFinish` rechecks eligibility and offers the APPLY review when a direct update changes the deployed profile. Website batches require manual apply. A delayed skipped page offers download only in the current session.
- `CollectionRevision` keeps downloads in collection.pending metadata until verification and transactional switch. `CollectionImports` tracks interrupted archive choices. Auto-sorting omits staged additions. `ProfileState.LockedModIds` is per profile, absent on older saves. Locked packages are protected against replacement, deletion and duplicate merging.
- After a replace `KeepOrEndOffer` stores what `ProfileUpdates.Offers` decides for every version of the mod: a version still in use is offered the newest one in the library (`Newest`: Nexus file id, then import time). `Lookup.UpdateOf` hides the update of a version the selected profile does not use; `SwitchOnArrival` decides whether an arriving file is switched on.
- A mod that is on but has no step and no file of its own in the game is `ModState.NoOwnFiles` (`OverviewBuilder.NoOwnFilesText` names the mods its files come from); it never counts as pending.

## Busy state

- The window's `IsBusy` is a `BusyCounter` (Core): every action through `RunUiAsync` holds a `using` scope, and the window is free again only when the last overlapping action ends.

## REDmod

REDmods are deployed into `mods/<name>`. Before launch AFTERLIFE runs the game's own `tools/redmod/bin/redMod.exe deploy` when the list of REDmods changed since the last run, then starts the game with `-modded`.

## Projects

| Project | Target | Contents |
|---|---|---|
| `Afterlife.Core` | `net10.0` | Pure logic, no I/O: model, game paths, import analysis, FOMOD, frameworks, planner, snapshot builder. |
| `Afterlife.Infrastructure` | `net10.0` | SQLite store, library, file operations, deployment and recovery, Nexus client, collections, overview (`Overview.cs`, `OverviewBuilder` partial with its per-build `Lookup` cache in `OverviewLookup.cs`), export. `InstallCoordinator` is the single entry point for the app; it is a thin facade over five services that share one `InstallContext`: `ProfileService` (profiles, wants, order), `ScanService` (walk of the game folder, cached result), `LibraryService` (import, remove, rename, Nexus rows), `DeployService` (preview, apply, recovery, launch) and `BundleService` (collections). |
| `Afterlife.App` | `net10.0-windows` | WPF window (MVVM with CommunityToolkit.Mvvm), DPAPI key storage, `nxm://` registration, passing `nxm://` links to an AFTERLIFE window that is already open. `MainViewModel` is split into partial files by feature (`Updates`, `Import`, `Settings`, `Library`, `Apply`, `Ui`, `Blocks`, `Collections` (with the chapter headers and chapter switches in `CollectionChapters`), `Versions`, `Profiles`, `ProfileUpdates`); overlay view models live in `ViewModels/Overlays`; the overlay templates are resource dictionaries in `Views/` (`Blocks`, `Dialogs`, `CollectionViews`, `Panels`, `SettingsView`, `FilterPanel`, `Conflicts`) merged by `MainWindow.xaml`, which keeps only the layout and the one template that needs code-behind. The filter panel of the mod list is `FilterPanelVm` over the pure `ModFilter` (Infrastructure): each row has facet keys, the panel a state per key. Settings are `SettingsVm` (tab choice and kept-files folders in `SettingsVm.Tabs.cs`) with the template in `Views/SettingsView.xaml`: tabs on the left, one panel per tab shown by `Is…Tab`; a new option goes into the tab it belongs to. The Conflicts tab of MOD DETAILS is `ConflictsVm` (template `Views/Conflicts.xaml`) over the pure `ConflictGrouping` (Infrastructure); `OverviewBuilder.Conflicts` lists every path an enabled mod shares with another enabled mod, decided or not, and `ConflictGrouping` groups a mod's `ConflictInfo` by `WinnerId` (null: held back) and holds the tab's texts; a same-path file is decided only by the winner choice, so the tab has no reordering; `OverviewBuilder.Conflicts` lives in `OverviewLookup.cs`: when `Lookup.ChosenWinner` differs from the snapshot owner, the chosen mod is the winner (`ConflictInfo.WinnerHeldBack`, `NowFrom` = the mod whose file the game has until then); `ConflictGrouping.CanKeep` marks files this mod has only as the incumbent, and KEEP THIS MOD writes that choice, and `ConflictInfo.Undecided` feeds the status after USE THIS MOD (`ConflictGrouping.StillUndecided`); `ModFilter.NeedsUpdate/NeedsConflict/NeedsMissing` are the one source for the filter facets and the counts in the chapter headers; WIN ALL and USE THIS MOD both write through `SetWinnersAsync`. |
| `Afterlife.Tests` | `net10.0` | xUnit tests on a fake game install, including crash injection at every deployment step. |

- **Guide website** (`site/`): `build.mjs` turns `docs/USER-GUIDE.md` (contents, `guide.html`), the chapters in `docs/guide/*.md` (`guide-<chapter>.html`, in reading order in the array `guide`; all together as `guide-all.html`), `docs/FAQ.md`, `CHANGELOG.md`, `PRIVACY.md` and `site/home.md` into static pages in `site/dist`, plus `404.html` with root-absolute links (not committed; built by Cloudflare Pages, see `site/README.md`). No app code depends on it.
  `site/legacy-anchors.json` maps every anchor of the old one-page guide to its chapter; a script on `guide.html` follows it. It is never regenerated: when a heading is renamed, add its old id by hand. `check-links.mjs` runs after every build and fails it on any broken link or anchor. Between them `pagefind --site dist` indexes the chapters and the FAQ (`data-pagefind-body`) into `dist/pagefind`; the search is the Pagefind Component UI (`pagefind-input`, `pagefind-results`); the field shows itself only when the index loads (not from `file:`).
