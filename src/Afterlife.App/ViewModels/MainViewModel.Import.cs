using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using Afterlife.App.Services;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>Getting mods into the library: nxm links, Nexus downloads, files and folders.</summary>
public sealed partial class MainViewModel
{
    /// <summary>
    /// Decides whether a link starts or waits and holds the waiting ones in the order they came (each becomes its own
    /// download). A link waits until <see cref="LibraryOpenedAsync"/> (after the first scan and its message: the
    /// coordinator is open earlier, the scan runs on it, and "Ready" must not cover what the link says) and while
    /// the library is being moved. Only touched on the UI thread: links come through the window's dispatcher.
    /// </summary>
    private readonly LinkGate _links = new();

    /// <summary>
    /// Why the key typed at the first-run setup was refused; kept only while the waiting links start, so a link that
    /// asks for the key says the reason first instead of hiding it (<see cref="AskForNexusKey"/>).
    /// </summary>
    private string? _keyRefusedReason;

    public Task HandleExternalAsync(string message)
    {
        if (!message.StartsWith("nxm://", StringComparison.OrdinalIgnoreCase)) return Task.CompletedTask;
        switch (_links.Accept(message))
        {
            case LinkDecision.Start: return HandleNxmAsync(message);
            case LinkDecision.WaitNoLibrary: Say(I18n.Text("No library is open. ") + _links.WaitingText, Tone.Warn); break;
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// The normal start: opens the library and scans the game. Only when both worked is the library "opened"
    /// (<see cref="LibraryOpenedAsync"/>: the checks after opening, the waiting links). When either failed nothing of
    /// that runs; links keep waiting until a library opens later (the first-run setup, a successful move, or a later
    /// path that reads the library again: <see cref="OpenedLaterAsync"/>).
    /// </summary>
    private async Task OpenLibraryAtStartAsync(string lib)
    {
        var ready = false;
        await RunUiAsync(async () =>
        {
            await _host.OpenAsync(lib);
            await RefreshAsync(rescan: true);
            ScanCompleted?.Invoke();
            ready = true;
        });
        if (ready) { await LibraryOpenedAsync(); return; }
        _links.OpenFailed();
        // the failure itself was just said; add the waiting links to it instead of covering it
        if (_links.Waiting > 0) SayLines([.. NoticeLines, _links.WaitingText], Tone.Block);
    }

    /// <summary>
    /// Before REFRESH or a new game folder: when the start (or a move) could not open the library at all, tries again,
    /// so the scan that follows can tell whether it is usable now. An error goes to the caller like any other.
    /// </summary>
    private async Task ReopenAfterFailedStartAsync()
    {
        if (_host.IsOpen || !_links.NoLibrary) return;
        var lib = AppSettings.ResolveLibrary(null);
        if (AppSettings.IsInitialized(lib)) await _host.OpenAsync(lib);
    }

    /// <summary>
    /// A path that reads the library and the game again (REFRESH, a new game folder in Settings, Scan manual mods, the
    /// window coming back to the front) has just ended without an error. When the start or a move left no usable
    /// library, it is usable only now, so this is its opening: <see cref="LibraryOpenedAsync"/> with
    /// <paramref name="message"/>, the checks after opening, then the waiting links, said last. Returns false and does
    /// nothing otherwise, above all for a library that is already open: a normal REFRESH starts nothing again.
    /// </summary>
    private async Task<bool> OpenedLaterAsync(string? message = null)
    {
        if (!_links.OpensLater(_host.IsOpen)) return false;
        await LibraryOpenedAsync(message ?? I18n.Text("The library is open now: the game folder and the library could be read."));
        return true;
    }

    /// <summary>
    /// A library move ended. <paramref name="moved"/> is its own message after a move that worked, null after one
    /// that failed or was cancelled (Settings shows why). <paramref name="waiting"/> are the links the gate released;
    /// they start last, so what a link says is not covered by the move's message.
    /// </summary>
    private async Task LinksAfterMoveAsync(SettingsVm vm, string? moved, IReadOnlyList<string> waiting)
    {
        if (moved is not null)
        {
            // the library never got through its first scan at start: the move opened it, so this is its opening
            if (!_links.IsOpen) { await LibraryOpenedAsync(moved); return; }
            Say(moved, Tone.Ok);
        }
        else if (!_host.IsOpen && _links.Waiting > 0)
        {
            // the library could not be opened again: the links stay in the gate; say so once, next to the reason
            vm.Message = $"{vm.Message} {_links.WaitingText}".TrimStart();
            vm.MessageTone = Tone.Block;
        }
        await HandlePendingLinksAsync(waiting);
    }

    /// <summary>
    /// The library is open now, after the normal start or the first-run setup: starts the checks that follow opening,
    /// shows <paramref name="message"/> and only then starts the links that waited, so what a link says (a download,
    /// or that the Nexus key is missing) is the last word and is not covered by the setup's message.
    /// <paramref name="keyRefused"/>: the reason the setup's key was refused, said first by a waiting link that needs the key.
    /// </summary>
    private async Task LibraryOpenedAsync(string? message = null, Tone tone = Tone.Ok, string? keyRefused = null)
    {
        var waiting = _links.Opened();
        _ = AfterOpenAsync();
        if (message is not null) Say(message, tone);
        // A link reaches its key check before its first await, so every waiting link has asked by the time the
        // drain returns its task; links that arrive later do not repeat a reason from the setup.
        _keyRefusedReason = keyRefused;
        Task drained;
        try { drained = HandlePendingLinksAsync(waiting); }
        finally { _keyRefusedReason = null; }
        await drained;
    }

    /// <summary>The key typed at the first-run setup was refused: the library opens with the reason, waiting links say it too.</summary>
    private Task KeyRefusedAtSetupAsync(string reason)
    {
        reason = reason.TrimEnd().TrimEnd('.');
        return LibraryOpenedAsync(I18n.Format($"The Nexus key was not saved: {reason}. Add it later in Settings."), Tone.Warn, keyRefused: reason);
    }

    /// <summary>
    /// A Nexus link needs the key and there is none: says <paramref name="ask"/> and opens Settings. Right after the
    /// setup refused the key, the reason comes first in the same message.
    /// </summary>
    private void AskForNexusKey(string ask)
    {
        Say(_keyRefusedReason is { } why ? I18n.Format($"The Nexus key was not saved: {why}. {ask}") : ask, Tone.Warn);
        OpenSettings();
    }

    /// <summary>Starts every link that waited the way a link arriving now would start (a collection may wait for later ones).</summary>
    private Task HandlePendingLinksAsync(IReadOnlyList<string> links)
    {
        var started = new List<Task>();
        foreach (var link in links) started.Add(HandleNxmAsync(link));
        return Task.WhenAll(started);
    }

    /// <summary>Downloads a Mod Manager Download link into the library and imports it like a dropped archive.</summary>
    private Task HandleNxmAsync(string text) => RunUiAsync(async () =>
    {
        if (LockedOffline(I18n.Text("Mod Manager Download"))) return;
        if (CollectionLink.TryParse(text, out var collection)) { await OpenCollectionAsync(collection); return; }
        if (!NxmLink.TryParse(text, out var link)) { Say(I18n.Text("This Nexus link could not be read."), Tone.Block); return; }
        if (!link.IsCyberpunk) { Say(I18n.Format($"This link is for {link.Game}, not Cyberpunk 2077."), Tone.Block); return; }
        var key = NexusKeyStore.Load();
        if (key is null) { AskForNexusKey(I18n.Text("To download from Nexus Mods, paste your personal API key in Settings first.")); return; }
        if (link.Key is null && _nexusAccount is { IsPremium: false })
        {
            Say(I18n.Text("Free Nexus accounts download through Mod Manager Download on the website."), Tone.Warn);
            AppLinks.Open(link.ModPage);
            return;
        }
        if (await ReceiveUpdateAsync(link, key)) return;
        var got = await DownloadNexusFileAsync(link, key);
        if (got is null) return;
        var (dest, info) = got.Value;
        await ImportDownloadedAsync(link, dest, info, intoNew: true);
    });

    /// <summary>Downloads one Nexus file into library/downloads and records it in the history. Null when it failed (message shown).</summary>
    private async Task<(string Dest, NexusFileInfo Info)?> DownloadNexusFileAsync(NxmLink link, string key, Action<double>? onPercent = null)
    {
        using var client = new NexusClient(key, AppVersion);
        NexusFileInfo info;
        try { info = await client.FileInfoAsync(link); }
        catch (NexusException ex) { Say(I18n.Text("Nexus Mods: ") + ex.Message, Tone.Block); return null; }
        var folder = Path.Combine(AppSettings.ResolveLibrary(null), "downloads");
        var dest = Path.Combine(folder, info.FileName);
        Say(I18n.Format($"Downloading {info.ModName ?? info.FileName} from Nexus Mods…"), Tone.Info);
        try
        {
            var links = await client.DownloadLinksAsync(link);
            if (links.Count == 0) { Say(I18n.Text("Nexus Mods returned no download server."), Tone.Block); return null; }
            var lastShown = -1;
            var progress = new Progress<(long Done, long? Total)>(p =>
            {
                if (p.Total is not > 0) return;
                onPercent?.Invoke(p.Done * 100.0 / p.Total.Value);
                var pct = (int)(p.Done * 100 / p.Total.Value);
                if (pct / 5 == lastShown) return;
                lastShown = pct / 5;
                PhaseTitle = I18n.Format($"DOWNLOADING · {pct} %");
                PhaseTone = Tone.Info;
            });
            await client.DownloadAsync(links[0], dest, progress);
            PhaseIdle();
        }
        catch (NexusException ex) { PhaseIdle(); Say(I18n.Text("Nexus Mods: ") + ex.Message, Tone.Block); return null; }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or IOException or TaskCanceledException) { PhaseIdle(); Say(I18n.Text("Download failed: ") + ex.Message, Tone.Block); return null; }
        try
        {
            await _host.RunAsync(c => DownloadHistory.Record(c.Store, new NexusDownload(link.ModId, link.FileId, info.ModName ?? info.FileName,
                info.Version ?? info.ModVersion, info.FileName, DateTimeOffset.Now)));
        }
        catch (Exception ex) when (IsExpected(ex)) { }
        return (dest, info);
    }

    /// <summary>
    /// Imports a downloaded Nexus file; the next version of a package in the library replaces it in the profile,
    /// any other file of the same page comes in as a mod of its own (<see cref="ArrivalOfAsync"/>).
    /// <paramref name="intoNew"/>: a download the user started puts a mod that is new to the library into NEW.
    /// <paramref name="enable"/>: an update takes the on/off state of the old version all the same (<see cref="SwitchOnArrival"/>).
    /// </summary>
    private async Task<List<PackageManifest>> ImportDownloadedAsync(NxmLink link, string dest, NexusFileInfo info,
        IReadOnlyList<FomodChoice>? presetChoices = null, bool enable = true, bool quiet = false, bool intoNew = false)
    {
        if (intoNew && _collectionWaiting is { } waiting && waiting(link, dest, info)) return [];
        var forList = intoNew && ListQueueWants(link);
        if (forList) { enable = false; quiet = true; }
        var arrival = await ArrivalOfAsync(link, info, quiet);
        if (arrival.LibraryOnly) enable = false;
        var older = arrival.Replaces;
        // A load list fetches files only. It never replaces versions in the active profile.
        var replace = enable && older is not null;
        var batch = replace ? await ChooseBatchAsync([older!.PackageId]) : null;
        var imported = await ImportFilesCoreAsync([dest], new NexusSource(link.ModId, link.FileId, older?.ModName ?? arrival.Name ?? info.ModName, info.Version ?? info.ModVersion, older?.ModId),
            presetChoices ?? older?.FomodChoices, enable && (!replace || (batch is not null && SwitchOnArrival(older, false))),
            quiet || replace, intoNew && older is null && !forList);
        if (replace)
        {
            if (batch is not null && imported.Count == 1 && imported[0].PackageId != older!.PackageId)
            {
                await ReplaceOlderAsync(older, imported[0], batch);
                await FinishUpdatesAsync(batch);
            }
            else Say(imported.Count == 0 ? I18n.Text("No replacement imported.") : I18n.Text("File in library. No version replaced."), Tone.Info);
        }
        if (forList) ListFileArrived(link, imported.Count > 0);
        return imported;
    }

    /// <summary>Set while a collection downloads; returns true when it took the file.</summary>
    private Func<NxmLink, string, NexusFileInfo, bool>? _collectionWaiting;

    [RelayCommand]
    private Task AddMod() => RunUiAsync(async () =>
    {
        var d = new Microsoft.Win32.OpenFileDialog
        {
            Title = I18n.Text("Add mods"),
            Filter = I18n.FileFilter("Mod archives (*.zip;*.7z;*.rar;*.archive)|*.zip;*.7z;*.rar;*.archive|All files (*.*)|*.*"),
            Multiselect = true,
        };
        if (d.ShowDialog() != true) return;
        var rest = await ImportUpdatesFromFilesAsync(d.FileNames);
        if (rest.Count > 0) await ImportFilesCoreAsync(rest, intoNew: true);
    });

    public Task ImportFilesAsync(IReadOnlyList<string> files) => RunUiAsync(async () =>
    {
        var rest = await ImportUpdatesFromFilesAsync(files);
        if (rest.Count > 0) await ImportFilesCoreAsync(rest, intoNew: true);
    });

    /// <summary>
    /// Imports archives or folders into the library. <paramref name="intoNew"/> is set only where the user adds mods
    /// (files, folders, a Nexus download); collections, load lists, updates and the rest stay out of NEW.
    /// </summary>
    private async Task<List<PackageManifest>> ImportFilesCoreAsync(IReadOnlyList<string> files, NexusSource? nexus = null,
        IReadOnlyList<FomodChoice>? presetChoices = null, bool enable = true, bool quiet = false, bool intoNew = false)
    {
        var imported = new List<string>();
        var packages = new List<PackageManifest>();
        var failed = new List<string>();
        foreach (var file in files)
        {
            string? root = null;
            IReadOnlyList<FomodFile>? fomodFiles = null;
            IReadOnlyList<FomodChoice>? fomodChoices = null;
            while (true)
            {
                Say(I18n.Format($"Importing {Path.GetFileName(file)}…"), Tone.Info);
                var r = await _host.RunAsync(c => c.Import(new ImportRequest(file, ModName: nexus?.ModName, Version: nexus?.Version, ExistingModId: nexus?.ExistingModId,
                    Options: new ImportOptions(root) { FomodFiles = fomodFiles }, NexusModId: nexus?.ModId, NexusFileId: nexus?.FileId)
                    { FomodChoices = fomodChoices }));
                if (r.Succeeded)
                {
                    var p = r.Package!;
                    imported.Add(r.RepairedFiles > 0 ? I18n.Format($"{p.ModName} (repaired {Plural.Of(r.RepairedFiles, "file")})")
                        : r.AlreadyInLibrary ? I18n.Format($"{p.ModName} (already in the library, no second copy)") : p.ModName);
                    packages.Add(p);
                    if (!IsModsOff && enable) await _host.RunAsync(c => c.SetEnabled(p.PackageId, true));
                    if (intoNew && !r.AlreadyInLibrary) await PutIntoNewAsync([p.PackageId]);
                    await RefreshAsync();
                    SelectedMod = RowFor(p.PackageId) ?? SelectedMod;
                    break;
                }
                if (r.Analysis.Status == ImportStatus.NeedsFomod && r.Analysis.FomodConfigPath is { } cfgPath)
                {
                    // the mod's own installer
                    FomodConfig cfg;
                    try { cfg = await _host.RunAsync(c => c.ReadFomod(file, cfgPath)); }
                    catch (ImportException ex) { failed.Add($"{Path.GetFileName(file)}: {ex.Message}"); break; }
                    fomodChoices = presetChoices;
                    if (cfg.Steps.Count > 0 && presetChoices is null)
                    {
                        fomodChoices = await AskAsync(new FomodVm(Path.GetFileName(file), cfg, img => InstallCoordinator.ReadFomodImage(file, cfgPath, img)));
                        if (fomodChoices is null) { failed.Add(I18n.Format($"{Path.GetFileName(file)}: cancelled")); break; }
                    }
                    fomodFiles = cfg.Resolve(fomodChoices ?? []);
                    continue;
                }
                if (r.Analysis.Status == ImportStatus.NeedsChoice && r.Analysis.RootCandidates.Count > 0)
                {
                    root = await AskAsync(new VariantChoiceVm(Path.GetFileName(file), r.Analysis.RootCandidates, r.Analysis.Warnings));
                    if (root is null) { failed.Add(I18n.Format($"{Path.GetFileName(file)}: cancelled")); break; }
                    continue;
                }
                failed.Add($"{Path.GetFileName(file)}: {string.Join("; ", r.Analysis.Problems)}");
                break;
            }
        }
        if (imported.Count > 0)
        {
            await _host.RunAsync(c => c.RefreshRequirements());
            await RefreshAsync();
            _ = LinkImportedAsync(packages);
        }
        // one line per mod, or nothing when there is nothing to say
        var lines = new List<string>();
        if (imported.Count > 0)
            lines.Add(IsModsOff ? I18n.Format($"Added to the library ({imported.Count}) · select a profile to use them:")
                : I18n.Format($"Added to profile {SelectedProfile?.Name} ({imported.Count}) · apply to put them in the game:"));
        lines.AddRange(imported.Select(n => "  · " + n));
        if (failed.Count > 0) lines.Add(I18n.Format($"Not added ({failed.Count}):"));
        lines.AddRange(failed.Select(f => "  · " + f));
        if (lines.Count > 0 && !quiet) SayLines(lines, failed.Count == 0 ? Tone.Ok : imported.Count == 0 ? Tone.Block : Tone.Warn);
        return packages;
    }
}
