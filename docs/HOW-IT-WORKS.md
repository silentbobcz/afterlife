# How AFTERLIFE works

A short tour under the hood, for the curious and for contributors.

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
3. The layout is recognised by `ImportAnalyzer` (archive mods, CET, RED4ext, redscript, TweakXL, ArchiveXL, REDmod, `bin/x64` plugins, FOMOD and so on). Archives with several variants or with a FOMOD installer ask you first.
   `ImportAnalyzer.Analyze` runs its phases in order: `CheckLimits` → `ParseEntries` → `MapFomodChoice` → `PutBareRedmodUnderMods` → root (forced, or `DetectRoot` / `MapLooseArchives`) → `MapUnderRoot` → `Finish`. `SnapshotBuilder.Build` (what goes into the game): `CollectCandidates` → `ExcludeBlocked` (orphan layers, missing requirements, file conflicts, repeated until nothing changes) → `AddOverrideWarnings` → `DesiredFiles` → `BuildModlist`. `ExcludeBlocked` returns the path groups of its last round (nothing excluded in it, so they cover exactly the included mods) and `DesiredFiles` reuses them instead of grouping again.
4. Files are stored under `packages/<id>` with an XXH128 hash each. Executables and scripts inside archives are stored as data and never run.
   `LibraryLeftovers` finds `pkg-…` folders in `packages/` that nothing in the store refers to (record, profile, ledger, recent generation, collection) and deletes them from Settings › Game & library (`MainViewModel.Leftovers.cs`, `SettingsVm.Leftovers.cs`). It lists nothing when the store is missing, unreadable or describes none of the folders, while an operation waits for recovery or the install lock is held, for folders changed in the last 10 minutes and for folders holding a link; delete re-checks each folder and opens every file exclusively first, and logs every result to `ActivityLog`.

Files AFTERLIFE takes out of the game go to `removed/<batch>` (`Quarantine`): the manifest is written first, nothing is overwritten and restore never overwrites. A file that leaves the game for good goes by one rename on the same volume (`SameVolumeMove.TryRename`: no copy, no replace, under a deny-write handle after a size and write-time check); any refusal falls back to copy, verify and delete. `keepInGame` (changed files saved during apply) always copies. Restore goes back by the same rename when the stored file has the size the manifest lists (no read), otherwise by copy, hash check and no-overwrite move; an occupied target is skipped unless it already holds the removed content, which settles the entry (this finishes a restore cut short). The manifest is flushed to disk before its rename; an occupied place inside the batch skips that file instead of aborting the removal. Restore returns a reason per skipped file (`RemovalResult.SkippedWhy`, text in `RestoreMessage`) and rewrites the manifest every 200 files. `SafeTree.cs` measures and deletes library folders without entering junctions or links (used by `PackageLibrary`, `Quarantine`, `Storage`). `PackageLibrary.Delete` renames the folder to `packages/.deleting-<id>`, deletes the record, then the folder; an import whose record fails moves its folder back to staging; `LibraryLeftovers` lists `.deleting-` folders whose record is gone.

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

`LibraryMover` (`LibraryMove.cs`) moves the whole library folder while no coordinator has it open (`CoordinatorHost.MoveLibraryAsync` closes it, moves, opens it where it is afterwards). Nothing in the game depends on where the library is (deployed files are copies, the ledger holds game paths), so mods may be deployed during a move. Same drive: one rename. Another drive: copy under a temporary name, size check, hash check of the database, then `settings.json` switches and only then the old files go (exactly those found in the new folder). `%APPDATA%AFTERLIFEibrary-move.json` records the move; at start `RecoverLibraryMoveAsync` (`MainViewModel.LibraryMove.cs`) finishes a move that only missed its last step and asks about a copy cut off half-way (continue or undo). `FolderRules.Overlap` is the one check that the game and the library do not lie in each other.

## The FIXER drop box

FIXER (a quest editor) hands its quests to AFTERLIFE through a folder in the library instead of copying them into the game. `FixerService` (`Fixer.cs`) owns it; it is off until switched on in Settings (`fixer.enabled` in the meta table) and a library that never used it gets no folder.

| Path in the library | Written by | What |
|---|---|---|
| `fixer/status.json` | AFTERLIFE | `schema`, `enabled`, edition, version. Written on start and when the switch changes. |
| `fixer/inbox/<id>-<version>.zip` | FIXER | Game folder layout plus `fixer.json` (`schema`, `kind` quest or tool, `id`, `name`, `version`, `requires`). Written as `.zip.part` and renamed; a `.part` is never read. |
| `fixer/inbox/remove-<id>-<time>.json` | FIXER | `kind: remove`: the quest is switched off in every profile. |
| `fixer/outbox/<file>.result.json` | AFTERLIFE | `status`: `imported`, `applied`, `removed` or `rejected`, with a message. |
| `fixer/done/` | AFTERLIFE | Files taken from the inbox; the newest 20 are kept (the same in `outbox`). |

`Process` imports a package through the ordinary import (so paths are validated the same way), gives it the mod id `fixer-<id>`, adds the requirements FIXER listed (origin `fixer`, kept by `RefreshRequirements`), puts it into the category FIXER and switches it on in the selected profile. A new build replaces the previous one with `ReplaceVersion`; the old build is deleted once the game no longer has it. Nothing here touches the game: that is still APPLY, after which `AfterApply` rewrites the result to `applied`. The window (`MainViewModel.Fixer.cs`) looks into the inbox every three seconds while the switch is on and never takes anything over a running operation, an open dialog or a pending recovery. The contract is schema 1; the same description lives in the FIXER repository, and both sides raise `schema` together.

## The list and the load order

The window keeps the mod rows twice (`MainViewModel.Sorting.cs`): `_loadOrdered` in load order, which every reordering, block move and `SyncSortedOrderAsync` reads through `CurrentOrder()`, and `Mods` as shown. Sorting for viewing (`ModSort`, pure) only changes the second, inside each block, so a sort can never reach the profile or `modlist.txt`; rows cannot be dragged while it is on. The filter panel (`ModFilter`, `FilterPanelVm`) and the search are conditions of the view and do not touch the order either. Inside MODS and every category the rows follow the profile's entries (`MainViewModel.LoadOrder.cs` over the pure `LoadOrder`: `Arrange`, `MoveGroup`, `SortSection`); layers ("└ name") follow their mod and have no place of their own. A profile in the game's default order (no `modlist.txt`) is shown by name until a mod is dragged, and every profile of a library from before the free order is shown by name once more (`order.takeover` in the meta table) before its own order counts, so nothing moves after an update. The number on a row counts `CurrentOrder()` after CORE MODS, the same list `Reorder` turns into `modlist.txt`. The grouped list draws every row unless `AppSettings.VirtualizeList` is on (bound to `VirtualizingPanel.IsVirtualizingWhenGrouping`). Checked rows stay checked when the search, a filter or a folded section hides them; `MainViewModel.Selection.cs` counts them for the bulk bar through the pure `CheckedRows` (Infrastructure) on every `UpdateChecked` and chapter rebuild, and clears the selection on Esc.

NEW (`MainViewModel.NewBlock.cs`) is a block like a collection: key `new` in `BlockLayout.Blocks` (first when an older layout does not know it), members in `BlockLayout.NewIds`, stored in `ui.layout` only while it has any, so an empty NEW changes no section and no order. Only the user's imports set it (`ImportFilesCoreAsync(intoNew: true)` from + ADD MOD, a drop, Mod Manager Download, Download history); `Assign` (drag into MODS or a category, MOVE TO CATEGORY, IMPORT ORDER), MOVE ALL TO MODS and `Prune` take mods out, and an update copies the old version's membership in `ReplaceOlderAsync`. An empty NEW has no group, header or arrow step but keeps its place in `Blocks`; EXPORT ORDER writes its mods under `@mods`.

EXPORT ORDER and IMPORT ORDER (`MainViewModel.LoadList.cs`, preview `LoadListPreviewVm`; both sit with EXPORT LIST and RESET ORDER in the LIST & ORDER menu under the list, `Views/ToolsMenu.xaml` and `MainViewModel.ToolsMenu.cs`) write and read a load list (`LoadList` in Core, format in `docs/previews/load-list-format.md`). `LoadListPlanner` (pure) finds each line in the library (Nexus file, archive MD5, archive name, name and version, Nexus mod, name only) and builds one `LoadListPlan` that the preview shows and the import writes: on/off through `SetEnabledMany`, categories, blocks and order through `ApplyLayoutAsync`. Before writing, the current order is saved as `exports/before-import-<time>.txt` in the library (newest 10 kept).

Switching mods off (`MainViewModel.Library.cs`, `WithRelatedOffAsync`) asks in one `ConfirmVm` with three parts: `OverviewBuilder.ActiveDependents`, then `SwitchOffPlanner.Parts` (Infrastructure, pure) for NOT NEEDED ANY MORE and STAYS ON, computed from the set that really goes off (with or without the dependents) and recomputed through `ConfirmVm.OptionChanged` when the first box changes.

## Logs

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

`DeploymentExecutor` uses a write-ahead protocol. For every step:

1. copy the library file to a temporary file next to the target,
2. hash the temporary file and compare with the manifest,
3. record the step as *prepared* in the database (durable),
4. rename into place (or delete),
5. record the step as *applied* and update the ledger, in one transaction.

At the end every file is verified against its hash. Only then the operation is marked as verified and a new *generation* (what is in the game) is stored.

If the process dies at any point, the next start finds an unfinished operation and offers **FINISH** (continue from the last durable step) or **RETURN TO PREVIOUS** (undo the applied steps from the recorded baseline). The test suite kills the apply at every single step of a fake install and checks that both ways end in a consistent state.

## Requirements and core mods

`FrameworkCatalog` knows the common frameworks (CET, RED4ext, redscript, ArchiveXL, TweakXL, Codeware, Input Loader and others): how to recognise them in the game and in a mod's files, and their Nexus mod IDs. Requirements come from two sources, the files (`.reds` → redscript, `.xl` → ArchiveXL, and so on) and the Nexus page of the mod, and are merged. A framework counts as present when it is deployed by AFTERLIFE, installed by hand, or in the library.

## Nexus Mods

- **REST v1** (`api.nexusmods.com/v1`): key validation, mod info, file lists, the *updated mods* feed for update checks, download links (Premium) and download links from `nxm://` keys (all accounts).
- **GraphQL v2** (`api.nexusmods.com/v2/graphql`): collections and their revisions, requirements listed on mod pages.
- Update checks use one request to the *updated in the last day/week/month* feed for all mods, then read the file list only of mods that changed. Which mods are read and in which order is decided by `UpdatePlan` (pure): never checked, changed in the feed, older than the feed reaches, or due for the full read every mod gets once in `AppSettings.FullCheckDays` days (each package on its own point of the period, from `nexus:fullread:<package>`); core mods and the mods of the profile first. The automatic check (start, hourly) follows the scope in Settings, CHECK UPDATES covers all mods through the feed, *Check every mod now* reads all. `NexusLimits` reads the remaining quota from the answers of Nexus (`x-rl-hourly-remaining`, `x-rl-daily-remaining`); a check stops at a reserve of 50 or at *rate limit reached*, stores a pause (`nexus:paused-until`, next full hour or midnight GMT) and no check asks anything until it is over. An unfinished *Check every mod now* is remembered (`nexus:fullrun`) and finished by the following checks.
- A mod added from a file is linked to its Nexus page only when Nexus confirms it (`NexusLinker`, `NexusLinking.cs`): the MD5 of the archive through `md5_search`, otherwise the file list of the mod guessed from the archive name must hold a file with that name or that upload time. The link also stores the file id, so update checks compare the exact file. A package without a match is not asked about again for a day (`nexus:linktry:<package>` in the meta table). The window does this for all unlinked mods on request and for each import from disk (`MainViewModel.Linking.cs`).
- A Nexus download from a page the library already has a file of (`MainViewModel.SamePage.cs`) replaces a package only as its next version: the user started that update (UPDATE, UPDATE ALL: `_updateAsked`, an update only on offer does not count), or `NexusSamePage.Decide` (pure) finds it in the page's `file_updates` chain (unless the old file is still offered under another name) or under the same file name. Any other file is imported as a mod of its own, named after the file; when Nexus gives no answer the window asks, and a quiet queue adds the file beside the old one. One file-list request, only when the page is already in the library.
- `nxm://` links are registered per Windows user (`HKCU\Software\Classes\nxm`); the previous handler is saved and restored.
- A second start never opens a window (`Services/SingleInstance.cs`): it hands its link to the running one over a named pipe (several clients at once, 5 s read limit) and, when the pipe refuses or stays silent (an AFTERLIFE run as administrator), as a file in `inbox` next to the settings (`LinkInbox`: only nxm links or `activate`, written atomically, read and deleted oldest first, watched and polled). Links that arrive before the library is open and its first scan is done wait in `LinkGate` (Infrastructure; `_links` in the view model), and so do links during MOVE… (`BeginMove` right after the busy check, `EndMove` in `finally`; `LinksAfterMoveAsync` starts them after the move's message). A failed open or first scan at start (`OpenLibraryAtStartAsync`, Import.cs) runs neither `AfterOpenAsync` nor the drain; `MainViewModel.LibraryOpenedAsync` (Import.cs) starts them after the normal start and after the first-run setup (also when the key was refused), after the setup message, so what a link says is shown last.
- Free accounts download only on the website, page by page (`MainViewModel.PageQueue.cs`): AFTERLIFE opens the file page (`NexusPageQueue.FilePage`), the user clicks Mod Manager Download and `ImportDownloadedAsync` hands the arriving file to whoever waits for it (a collection, or the missing mods of IMPORT ORDER). Both show the collection download view (`CollectionProgressVm`); the load list run is kept by `NexusPageQueue` (pure: waiting, page opened, downloaded, skipped), its files come in switched off and the window then offers to load the same list again.
- Mod pictures are downloaded once into `cache/images`.
- Every `NexusClient` (cheap, one per action) and the picture cache share the HTTP clients of `NexusHttp`: API 30 s, downloads 30 min, pictures 20 s, created on first use. The API key and application headers go on each request (`NexusHttp.ApiRequest`), never on a client, so CDN downloads never carry the key; AFTERLIFE Offline calls `NexusHttp.Disable()` at start and no client is ever created.
- Log in with Nexus Mods is OAuth 2.0 with PKCE (`NexusOAuth.cs`): browser approval, a one-shot `TcpListener` on `127.0.0.1:47213/callback`, tokens from `users.nexusmods.com/oauth/token`. The tokens travel as one JSON string (`NexusTokens`) through the same `NexusKeyStore` and `NexusClient` as a personal key; `NexusHttp.ApiRequest` sends them as `Authorization: Bearer`, `NexusClient` refreshes them a minute before expiry and `NexusOAuth.Refreshed` stores the new ones. The button stays hidden until `NexusOAuth.ClientId` is set (the issued ID, or `AFTERLIFE_NEXUS_CLIENT_ID` / `AFTERLIFE_NEXUS_REDIRECT_PORT` for testing).
- `-p:Edition=OAuthPreview` (`AppEdition.OAuthPreview`, symbol `OAUTH_PREVIEW`) is the full edition marked as a test build for Nexus Mods: it has its own version (`OAuthPreviewSuffix` in `Directory.Build.props`), the login button is always shown and the client ID is read from `nexus-client-id.txt` next to the exe. The workflow packs it as the artifact `AFTERLIFE-oauth-preview` (zip with `installer/OAUTH-PREVIEW.txt`); it is never part of a tagged release and is published by hand under a tag without the `v`.
- The window's `IsBusy` is a `BusyCounter` (Core): every action through `RunUiAsync` holds a `using` scope, and the window is free again only when the last overlapping action ends.

## REDmod

REDmods are deployed into `mods/<name>`. Before launch AFTERLIFE runs the game's own `tools/redmod/bin/redMod.exe deploy` when the list of REDmods changed since the last run, then starts the game with `-modded`.

## Projects

| Project | Target | Contents |
|---|---|---|
| `Afterlife.Core` | `net10.0` | Pure logic, no I/O: model, game paths, import analysis, FOMOD, frameworks, planner, snapshot builder. |
| `Afterlife.Infrastructure` | `net10.0` | SQLite store, library, file operations, deployment and recovery, Nexus client, collections, overview (`Overview.cs`, `OverviewBuilder` partial with its per-build `Lookup` cache in `OverviewLookup.cs`), export. `InstallCoordinator` is the single entry point for the app; it is a thin facade over five services that share one `InstallContext`: `ProfileService` (profiles, wants, order), `ScanService` (walk of the game folder, cached result), `LibraryService` (import, remove, rename, Nexus rows), `DeployService` (preview, apply, recovery, launch) and `BundleService` (collections). |
| `Afterlife.App` | `net10.0-windows` | WPF window (MVVM with CommunityToolkit.Mvvm), DPAPI key storage, `nxm://` registration, passing `nxm://` links to an AFTERLIFE window that is already open. `MainViewModel` is split into partial files by feature (`Updates`, `Import`, `Settings`, `Library`, `Apply`, `Ui`, `Blocks`, `Collections`, `Versions`); overlay view models live in `ViewModels/Overlays`; the overlay templates are resource dictionaries in `Views/` (`Blocks`, `Dialogs`, `CollectionViews`, `Panels`, `SettingsView`, `FilterPanel`, `Conflicts`) merged by `MainWindow.xaml`, which keeps only the layout and the one template that needs code-behind. The filter panel of the mod list is `FilterPanelVm` over the pure `ModFilter` (Infrastructure): each row has facet keys, the panel a state per key. Settings are `SettingsVm` (tab choice and kept-files folders in `SettingsVm.Tabs.cs`) with the template in `Views/SettingsView.xaml`: tabs on the left, one panel per tab shown by `Is…Tab`; a new option goes into the tab it belongs to. The Conflicts tab of MOD DETAILS is `ConflictsVm` (template `Views/Conflicts.xaml`) over the pure `ConflictGrouping` (Infrastructure); `OverviewBuilder.Conflicts` lists every path an enabled mod shares with another enabled mod, decided or not, and `ConflictGrouping` groups a mod's `ConflictInfo` by `WinnerId` (null: held back) and holds the tab's texts; LOAD BEFORE picks its target by the winner's package id through the pure `LoadBeforeRule` (Infrastructure); WIN ALL and USE THIS MOD both write through `SetWinnersAsync`. |
| `Afterlife.Tests` | `net10.0` | xUnit tests on a fake game install, including crash injection at every deployment step. |

- **Guide website** (`site/`): `build.mjs` turns `docs/USER-GUIDE.md` (contents, `guide.html`), the chapters in `docs/guide/*.md` (`guide-<chapter>.html`, in reading order in the array `guide`; all together as `guide-all.html`), `docs/FAQ.md`, `CHANGELOG.md`, `PRIVACY.md` and `site/home.md` into static pages in `site/dist`, plus `404.html` with root-absolute links (not committed; built by Cloudflare Pages, see `site/README.md`). No app code depends on it.
  `site/legacy-anchors.json` maps every anchor of the old one-page guide to its chapter; a script on `guide.html` follows it. It is never regenerated: when a heading is renamed, add its old id by hand. `check-links.mjs` runs after every build and fails it on any broken link or anchor. Between them `pagefind --site dist` indexes the chapters and the FAQ (`data-pagefind-body`) into `dist/pagefind`; the search field shows itself only when the index loads (not from `file:`).
