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

/// <summary>Nexus update checks and the update queue.</summary>
public sealed partial class MainViewModel
{
    /// <summary>
    /// Reads summary, author and requirements from the Nexus page of every linked mod, at most <paramref name="limit"/>
    /// pages in one go. False when some page is still unread (the limit, an error, or the rate limit of Nexus Mods).
    /// </summary>
    private async Task<bool> FetchNexusInfoAsync(bool onlyMissing, string? onlyPackage = null, int limit = 40)
    {
        var key = NexusKeyStore.Load();
        if (key is null || _overview is null) return false;
        var candidates = _overview.Mods.Select(m => m.Package)
            .Where(p => onlyPackage is null || p.PackageId == onlyPackage)
            .Select(NexusInfo.IdOf).Where(x => x.Id is not null && (x.Confirmed || onlyPackage is not null)).Select(x => x.Id!).Distinct().ToList();
        var ids = onlyMissing
            ? await _host.RunAsync(c => candidates.Where(id => NexusInfo.Load(c.Store, id) is not { } i || DateTimeOffset.UtcNow - i.FetchedAt > TimeSpan.FromDays(7)).ToList())
            : candidates;
        if (ids.Count == 0) return true;
        using var client = new NexusClient(key, AppVersion);
        var got = 0;
        foreach (var id in ids.Take(limit))
        {
            try
            {
                var info = await client.ModInfoAsync(id);
                await _host.RunAsync(c => NexusInfo.Save(c.Store, info));
                got++;
            }
            catch (NexusException ex) when (ex.RateLimited) { break; } // no further request gets through for now
            catch (Exception ex) when (ex is NexusException or System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { }
        }
        if (got == 0) return false;
        await _host.RunAsync(c => c.RefreshRequirements());
        await RefreshAsync();
        return got == ids.Count;
    }

    /// <summary>What started an update check.</summary>
    private enum UpdateRun
    {
        /// <summary>At start and after REFRESH, in the scope chosen in Settings (core mods always).</summary>
        Auto,
        /// <summary>Every hour while the window stays open; has its own switch in Settings.</summary>
        Hourly,
        /// <summary>CHECK UPDATES: every mod, but only the changed ones are read.</summary>
        Manual,
        /// <summary>Every mod is read, whatever the feed says.</summary>
        Full,
    }

    private Task CheckUpdatesAsync(bool force) => CheckUpdatesAsync(force ? UpdateRun.Manual : UpdateRun.Auto);

    /// <summary>
    /// Newer files on Nexus. One request to the "updated mods" feed tells which mods changed; files are read only
    /// for those, for new mods, for mods older than the feed reaches and for the mods whose full read is due
    /// (<see cref="UpdatePlan"/>). Core mods and the mods in the profile are read first. It reads everything that
    /// is due and stops only when Nexus Mods says its request limit is reached; the rest comes with the next check.
    /// </summary>
    private async Task CheckUpdatesAsync(UpdateRun run)
    {
        if (_checkingUpdates) return;
        _checkingUpdates = true;
        try { await CheckUpdatesCoreAsync(run); }
        finally { _checkingUpdates = false; }
    }

    private bool _checkingUpdates;

    private System.Windows.Threading.DispatcherTimer? _updateTimer;

    private void StartUpdateTimer()
    {
        if (_updateTimer is not null) return;
        _updateTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        _updateTimer.Tick += async (_, _) =>
        {
            if (IsBusy) return;
            try { await CheckUpdatesAsync(UpdateRun.Hourly); }
            catch (Exception ex) when (IsExpected(ex)) { }
        };
        _updateTimer.Start();
    }

    private async Task CheckUpdatesCoreAsync(UpdateRun run)
    {
        var key = NexusKeyStore.Load();
        if (key is null || _overview is null) return;
        var now = DateTimeOffset.UtcNow;
        var settings = AppSettings.Load();
        var asked = run is UpdateRun.Manual or UpdateRun.Full;
        var allowed = run == UpdateRun.Hourly ? settings.CheckUpdatesHourly : settings.CheckUpdatesAuto;
        var scope = asked ? UpdateScope.All
            : !allowed ? UpdateScope.CoreOnly
            : settings.CheckUpdatesActiveOnly ? UpdateScope.Active : UpdateScope.All;
        var fullEvery = TimeSpan.FromDays(Math.Clamp(settings.FullCheckDays, 0, 365));
        var linked = _overview.Mods.Where(m => m.Package.LayerOfModId is null && NexusInfo.IdOf(m.Package) is { Id: not null, Confirmed: true }).ToList();
        if (linked.Count == 0) return;
        var byId = linked.ToDictionary(m => m.Package.PackageId, m => m.Package, StringComparer.Ordinal);
        var (checkedAt, fullRead, pausedUntil, owedSince) = await _host.RunAsync(c =>
            (NexusUpdates.CheckedAll(c.Store), UpdatePlan.FullReadAll(c.Store), NexusLimits.PausedUntil(c.Store, now), NexusLimits.FullRunSince(c.Store)));
        if (pausedUntil is { } rest)
        {
            // the request limit of Nexus Mods was reached: nothing is asked until it is back
            if (asked) Say($"Nexus Mods reached its request limit for your key. Checks rest until {rest.LocalDateTime:t} and then go on by themselves.", Tone.Warn);
            return;
        }
        var items = linked.Select(m => new UpdateItem(m.Package.PackageId, NexusInfo.IdOf(m.Package).Id!,
                checkedAt.TryGetValue(m.Package.PackageId, out var at) ? at : null,
                fullRead.TryGetValue(m.Package.PackageId, out var full) ? full : null, m.IsCore, m.Wanted))
            .Where(i => UpdatePlan.InScope(i, scope)).ToList();
        if (items.Count == 0) return;
        using var client = new NexusClient(key, AppVersion);
        IReadOnlyList<UpdateItem> due;
        if (run == UpdateRun.Full)
        {
            // remembered, so a run cut short by the request limit is finished by the next checks
            await _host.RunAsync(c => NexusLimits.StartFullRun(c.Store, now));
            due = items.OrderBy(UpdatePlan.Priority).ToList();
        }
        else
        {
            var known = items.Where(i => i.CheckedAt is not null).Select(i => i.CheckedAt!.Value).ToList();
            var period = known.Count == 0 ? null : NexusUpdates.FeedPeriod(known.Min(), now);
            IReadOnlyDictionary<string, long>? feed = null;
            if (period is not null)
                try { feed = await client.UpdatedAsync(period); }
                catch (Exception ex) when (ex is NexusException or System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { }
            due = UpdatePlan.Due(items, feed, scope, fullEvery, now);
            if (owedSince is { } since)
            {
                // "check every mod" did not get through all of them: the rest is still owed
                var owed = items.Where(i => i.FullReadAt is not { } read || read < since).ToList();
                if (owed.Count == 0) await _host.RunAsync(c => NexusLimits.EndFullRun(c.Store));
                else due = due.Concat(owed).DistinctBy(i => i.PackageId).OrderBy(UpdatePlan.Priority).ToList();
            }
            if (feed is not null)
            {
                // the feed vouches for the rest: checked now, without a request
                var dueIds = due.Select(i => i.PackageId).ToHashSet(StringComparer.Ordinal);
                await _host.RunAsync(c => c.Store.InTransaction(() =>
                {
                    foreach (var i in items.Where(i => !dueIds.Contains(i.PackageId))) NexusUpdates.MarkChecked(c.Store, i.PackageId, now);
                }));
            }
        }
        if (due.Count == 0)
        {
            if (asked) Say("All mods from Nexus are up to date.", Tone.Ok);
            return;
        }
        var groups = due.GroupBy(i => i.ModId).ToList(); // in the order of the plan: core mods, the profile, the rest
        var profiles = await _host.RunAsync(c => c.Profiles);
        var packages = PackagesOf(_overview);
        var foundFor = new HashSet<string>(StringComparer.Ordinal);
        var unread = 0;
        var limited = false;
        for (var g = 0; g < groups.Count; g++)
        {
            var group = groups[g];
            if (asked && groups.Count > 20) { PhaseTitle = $"CHECKING UPDATES · {g + 1} / {groups.Count}"; PhaseTone = Tone.Info; }
            NexusFiles files;
            // stop a little before the limit, so downloads and other actions still get through this hour
            var reserve = NexusLimits.Observed is { } q && now - q.At < TimeSpan.FromHours(1) && DateTimeOffset.UtcNow - q.At < TimeSpan.FromMinutes(5) && NexusLimits.ReserveReached(q);
            try
            {
                if (reserve) throw new NexusException("the request reserve of Nexus Mods is reached") { RateLimited = true };
                files = await client.FilesAsync(group.Key);
            }
            catch (NexusException ex) when (ex.RateLimited)
            {
                unread += groups.Skip(g).Sum(x => x.Count()); // no further request gets through for now
                limited = true;
                break;
            }
            catch (Exception ex) when (ex is NexusException or System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                unread += group.Count();
                continue;
            }
            var results = new List<(string PackageId, NexusUpdate? Update)>();
            foreach (var i in group)
            {
                var p = byId[i.PackageId];
                var u = NexusUpdates.Find(files, p.NexusFileId, p.Version, now);
                // a newer file of this mod already in the library is not an update to offer again,
                // unless a profile still uses the old version and waits for it (an update of one profile only)
                if (u is not null && _overview.Mods.Where(m => m.Package.NexusFileId == u.FileId).Select(m => m.Package).ToList() is { Count: > 0 } have
                    && !have.Any(n => ProfileUpdates.Waits(profiles, p, n, packages))) u = null;
                results.Add((i.PackageId, u));
                if (u is not null) foundFor.Add(i.PackageId);
            }
            await _host.RunAsync(c => c.Store.InTransaction(() =>
            {
                foreach (var (id, u) in results)
                {
                    NexusUpdates.Save(c.Store, id, u, now);
                    UpdatePlan.MarkFullRead(c.Store, id, now);
                }
            }));
        }
        if (asked && groups.Count > 20) PhaseIdle();
        if (limited)
        {
            var resume = NexusLimits.ResumeAt(NexusLimits.Observed, DateTimeOffset.UtcNow);
            await _host.RunAsync(c => NexusLimits.Pause(c.Store, resume));
            if (foundFor.Count > 0) await RefreshAsync();
            var tooOften = NexusLimits.SettingsWarning(items.Count, settings.FullCheckDays, settings.CheckUpdatesHourly) is not null;
            Say($"Nexus Mods reached its request limit for your key ({NexusLimits.PerHour} an hour, {NexusLimits.PerDay:N0} a day, for every program together). "
                + $"{Plural.Of(unread, "mod")} {Plural.Word(unread, "waits", "wait")}; checks rest until {resume.LocalDateTime:t} and then go on by themselves."
                + (tooOften ? $" The full read of every mod is set to every {Plural.Of(settings.FullCheckDays, "day")}, which is too often for {items.Count:N0} mods: raise it in Settings → UPDATES." : ""),
                Tone.Warn);
            return;
        }
        if (foundFor.Count > 0 || asked)
        {
            await RefreshAsync();
            if (!asked) return;
            // as many as the list shows: an update of a version only another profile uses is offered there
            var found = Mods.Count(m => m.HasUpdate && foundFor.Contains(m.PackageId));
            var newer = found == 0 ? null : $"{Plural.Of(found, "mod")} {Plural.Word(found, "has", "have")} a newer version on Nexus";
            if (unread > 0)
                Say($"{newer ?? "No newer versions found so far"}, but {Plural.Of(unread, "mod")} could not be checked ("
                    + (limited ? "the request limit of Nexus Mods was reached; they come with the next check" : "Nexus Mods did not answer") + ").", Tone.Warn);
            else
                Say(newer is null ? "All mods from Nexus are up to date." : newer + ".", newer is null ? Tone.Ok : Tone.Info);
        }
    }

    [RelayCommand]
    private Task CheckUpdates() => LockedOffline("Checking for updates") ? Task.CompletedTask : RunUiAsync(() => CheckUpdatesAsync(UpdateRun.Manual));

    /// <summary>Reads the files of every linked mod, whatever the feed of changed mods says. One request per mod.</summary>
    [RelayCommand]
    private Task CheckUpdatesFull() => LockedOffline("Checking for updates") ? Task.CompletedTask : RunUiAsync(() => CheckUpdatesAsync(UpdateRun.Full));

    /// <summary>Premium downloads the newer file directly; free accounts open its page (Mod Manager Download comes back here).</summary>
    public Task UpdateModAsync(string packageId) => RunUiAsync(async () =>
    {
        if (LockedOffline("Updating from Nexus Mods")) return;
        var m = _overview?.Mods.FirstOrDefault(x => x.Package.PackageId == packageId);
        if (m?.Update is not { } u) return;
        // another profile was updated first: the new version is in the library already, nothing to download
        if (await UpdateFromLibraryAsync(m.Package.PackageId, u, quiet: false) is not null) return;
        ExpectUpdate(m.Package.PackageId, u);
        var key = NexusKeyStore.Load();
        // the account check may not have finished yet; without it a Premium account was sent to the website
        if (key is not null && _nexusAccount is null) await CheckNexusAsync(null);
        if (key is null || _nexusAccount is not { IsPremium: true })
        {
            // straight to the mod-manager download page; one click there and the file lands in AFTERLIFE.
            var viaManager = SafeNxmRegistered();
            AppLinks.Open(viaManager ? u.Url : u.FilesUrl);
            Say(viaManager
                ? $"The download page of {u.Name ?? "the new version"} opened in your browser. Click Slow download there (Nexus lets free accounts download only on the website); the file comes into AFTERLIFE, replaces the old version and goes into the game."
                : "Nexus lets free accounts download only on the website. Turn on Mod Manager Download links in Settings, or drop the downloaded file into this window: AFTERLIFE recognizes it as the update.", Tone.Info);
            return;
        }
        await UpdateOneAsync(u, quiet: false);
    });

    private async Task<bool> UpdateOneAsync(NexusUpdate u, bool quiet)
    {
        var key = NexusKeyStore.Load();
        if (key is null) return false;
        var link = new NxmLink(NxmLink.Cyberpunk, u.ModId, u.FileId, null, null);
        var got = await DownloadNexusFileAsync(link, key);
        if (got is null) return false;
        var done = await ImportDownloadedAsync(link, got.Value.Dest, got.Value.Info, quiet: quiet);
        return done.Count > 0;
    }

    /// <summary>Offered to every account; Premium downloads directly, others page by page through Mod Manager Download.</summary>
    public bool CanUpdateAll => UpdateCount > 1 || _updateQueue is not null;

    public string UpdateAllLabel => _updateQueue is { } q ? $"UPDATES · {q.Count + (_updateWaiting is null ? 0 : 1)} LEFT" : $"UPDATE ALL ({UpdateCount})";

    /// <summary>Pages still to open (free accounts); <see cref="_updateWaiting"/> is the update whose file is awaited.</summary>
    private Queue<(string Name, NexusUpdate Update)>? _updateQueue;

    private (string Name, NexusUpdate Update)? _updateWaiting;

    private int _updateQueueTotal;

    [RelayCommand]
    private Task UpdateAll() => RunUiAsync(async () =>
    {
        if (_overview is null || LockedOffline("Updating from Nexus Mods")) return;
        if (_updateQueue is not null) { await UpdateQueueMenuAsync(); return; }
        if (NexusKeyStore.Load() is not null && _nexusAccount is null) await CheckNexusAsync(null);
        if (_nexusAccount is not { IsPremium: true }) { await UpdateAllViaWebsiteAsync(); return; }
        var list = OfferedUpdates();
        if (list.Count == 0) return;
        var ok = await AskAsync(new ConfirmVm("UPDATE ALL?",
            $"AFTERLIFE downloads {list.Count} newer {Plural.Word(list.Count, "version")} from Nexus Mods, puts {Plural.Word(list.Count, "it", "them")} in place of the old {Plural.Word(list.Count, "one", "ones")} (profiles, collections, categories), updates the game and deletes the old versions from the library.{UpdateScopeNote}",
            "UPDATE ALL", false, list.Select(x => $"{x.ModName}   → {x.Update.Version ?? x.Update.Name}").ToList()));
        if (!ok || !await AskRunProfilesAsync(list.Select(x => x.PackageId).ToList())) return;
        var failed = new List<string>();
        var notHere = new List<string>();
        _updateBatch = true;
        try
        {
            var i = 0;
            foreach (var (name, u, id) in list)
            {
                Say($"Updating {name} ({++i}/{list.Count})…", Tone.Info);
                // a version already in the library (another profile was updated first) is not downloaded again;
                // false = the old version belongs to another profile, nothing to do here and no failure
                var fromLibrary = await UpdateFromLibraryAsync(id, u, quiet: true);
                if (fromLibrary == false) notHere.Add(name);
                if (fromLibrary is not null) continue;
                // right before its download: two versions in the list can wait for the same file
                ExpectUpdate(id, u);
                if (!await UpdateOneAsync(u, quiet: true)) failed.Add(name);
            }
        }
        finally { _updateBatch = false; }
        await FinishUpdatesAsync(quiet: false);
        SayNotInProfile(notHere, alone: notHere.Count == list.Count);
        if (failed.Count > 0) SayLines([.. NoticeLines, $"Not updated ({failed.Count}):", .. failed.Select(f => "  · " + f)], Tone.Warn);
    });

    /// <summary>Free account: one download page after another; the next opens when the previous file has arrived.</summary>
    private async Task UpdateAllViaWebsiteAsync()
    {
        if (_overview is null) return;
        var list = OfferedUpdates();
        if (list.Count == 0) return;
        if (!SafeNxmRegistered())
        {
            Say("Nexus lets free accounts download only on the website. Turn on Mod Manager Download links in Settings first; then UPDATE ALL opens the download pages one after another and the files come straight into AFTERLIFE.", Tone.Warn);
            return;
        }
        var ok = await AskAsync(new ConfirmVm("UPDATE ALL · THROUGH THE WEBSITE",
            $"Nexus lets free accounts download only on the website. AFTERLIFE opens the download page of each of the {list.Count} mods one after another: click Slow download there and the file comes into AFTERLIFE, replaces the old version and goes into the game; the old version stays in the library. The next page opens as soon as the previous file has arrived.{UpdateScopeNote}",
            "OPEN THE FIRST PAGE", false, list.Select(x => $"{x.ModName}   → {x.Update.Version ?? x.Update.Name}").ToList()));
        if (!ok || !await AskRunProfilesAsync(list.Select(x => x.PackageId).ToList())) return;
        list = await UpdateFromLibraryFirstAsync(list);
        if (list.Count == 0) return;
        foreach (var x in list) ExpectUpdate(x.PackageId, x.Update);
        _collectionUpdateChoice = null;
        _updateQueue = new Queue<(string, NexusUpdate)>(list.Select(x => (x.ModName, x.Update)));
        _updateQueueTotal = list.Count;
        OpenNextUpdatePage();
    }

    private void OpenNextUpdatePage()
    {
        if (_updateQueue is null) return;
        if (_updateQueue.Count == 0)
        {
            _updateQueue = null;
            _updateWaiting = null;
            OnPropertyChanged(nameof(CanUpdateAll));
            OnPropertyChanged(nameof(UpdateAllLabel));
            Say($"All {Plural.Of(_updateQueueTotal, "update")} arrived · apply to put them in the game.", Tone.Ok);
            return;
        }
        var next = _updateQueue.Dequeue();
        _updateWaiting = next;
        OnPropertyChanged(nameof(CanUpdateAll));
        OnPropertyChanged(nameof(UpdateAllLabel));
        AppLinks.Open(next.Update.Url);
        var i = _updateQueueTotal - _updateQueue.Count;
        Say($"Update {i}/{_updateQueueTotal}: {next.Name} → {next.Update.Version ?? next.Update.Name}. Click Slow download on the page that just opened; the next page follows when the file has arrived. (UPDATES in the header: skip or stop.)", Tone.Info);
    }

    /// <summary>Called when a Nexus file arrived through nxm://: if it is the update being waited for, go on with the next page.</summary>
    private void UpdateQueueArrived(NxmLink link)
    {
        if (_updateQueue is null || _updateWaiting is not { } w) return;
        if (w.Update.ModId != link.ModId) return;
        OpenNextUpdatePage();
    }

    private async Task UpdateQueueMenuAsync()
    {
        if (_updateQueue is null) return;
        var left = _updateQueue.Count + (_updateWaiting is null ? 0 : 1);
        var skip = await AskAsync(new ConfirmVm("UPDATES THROUGH THE WEBSITE",
            $"Waiting for {_updateWaiting?.Name ?? "the current download"}; {Plural.Of(left, "update")} left. Skip it and open the next page, or stop here (what already arrived stays).",
            "SKIP · NEXT PAGE", false) { CancelLabel = "Stop" });
        if (skip) { OpenNextUpdatePage(); return; }
        _updateQueue = null;
        _updateWaiting = null;
        OnPropertyChanged(nameof(CanUpdateAll));
        OnPropertyChanged(nameof(UpdateAllLabel));
        Say("Updates through the website stopped. What already arrived is in the library.", Tone.Neutral);
    }

    /// <summary>
    /// The package of this Nexus mod in the library a file coming in is the next version of (another file than the
    /// one coming in): the one the selected profile uses before one it does not, then the newest.
    /// </summary>
    private PackageManifest? OlderVersionOf(string nexusModId, string? fileId)
    {
        if (_overview is not { } o) return null;
        var packages = PackagesOf(o);
        return o.Mods.Select(m => m.Package)
            .Where(p => p.LayerOfModId is null && NexusInfo.IdOf(p).Id == nexusModId && (fileId is null || p.NexusFileId != fileId))
            .OrderByDescending(p => ProfileUpdates.Uses(o.Status.Selected, p.PackageId, packages))
            .ThenByDescending(p => p.ImportedAt).FirstOrDefault();
    }

    /// <summary>
    /// An update replaces the old version: the new one takes its place in every profile (or only in the profiles
    /// chosen for it, <see cref="UpdateTargetsAsync"/>), collection and category, the game is updated at once (when the profile is
    /// the one in the game). The old version stays in the library; only versions further back are deleted (<see cref="SurplusVersionsAsync"/>).
    /// In a batch (<see cref="_updateBatch"/>) the apply and the clean-up run once at the end.
    /// </summary>
    private async Task ReplaceOlderAsync(PackageManifest older, PackageManifest newer, bool quiet)
    {
        if (_overview is null) return;
        var targets = await UpdateTargetsAsync(older, newer);
        if (_overview is not { } o) return;
        var where = UpdatedWhere(targets, older);
        var here = targets is null || targets.Contains(o.Status.Selected.Id);
        await _host.RunAsync(c =>
        {
            if (targets is null) c.ReplaceVersion(older.PackageId, newer.PackageId);
            else if (targets.Count > 0) c.ReplaceVersionIn(older.PackageId, newer.PackageId, targets);
            return KeepOrEndOffer(c, older, newer);
        });
        if (targets is { Count: 0 })
        {
            // the question was cancelled: the new version waits in the library, where every profile can choose it
            await RefreshAsync();
            if (!quiet) Say($"{newer.ModName} {newer.Version} is in the library, but no profile changed. To use it, click the VERSIONS mark in the row of the mod or the version in MOD DETAILS.", Tone.Info);
            return;
        }
        // the new version gets the category of the old one, or its place in NEW (a place it already has stays)
        var layout = _layout.IsNew(older.PackageId) ? _layout.AddNew([newer.PackageId]) : _layout;
        if (layout.CategoryIdOf(older.PackageId) is { } cat && layout.CategoryIdOf(newer.PackageId) is null) layout = layout.Assign([newer.PackageId], cat);
        if (!ReferenceEquals(layout, _layout)) await SaveLayoutAsync(layout);
        _replacedOld.Add((older.PackageId, $"{older.ModName} {older.Version} → {newer.Version}{where}", $"{older.ModName} {older.Version}", here));
        await RefreshAsync();
        if (_updateBatch) return;
        await FinishUpdatesAsync(quiet);
    }

    /// <summary>Old versions replaced since the last <see cref="FinishUpdatesAsync"/>; Here: the selected profile was one of those that changed.</summary>
    private readonly List<(string OldId, string Line, string OldLabel, bool Here)> _replacedOld = [];

    /// <summary>True while Update all / Replace all runs: apply and clean-up wait for the end.</summary>
    private bool _updateBatch;

    /// <summary>Puts the updates in the game (no extra question) and deletes the versions the library no longer keeps.</summary>
    private async Task FinishUpdatesAsync(bool quiet)
    {
        if (_replacedOld.Count == 0 || _overview is null) return;
        var replaced = _replacedOld.ToList();
        _replacedOld.Clear();
        var lines = new List<string>();
        var deployed = _overview.Profiles.FirstOrDefault(p => p.IsSelected) is { IsDeployed: true } && !IsModsOff;
        if (deployed && _overview.PendingChanges > 0)
        {
            await ApplyCoreAsync(PlanDecisions.None);
            await RefreshAsync();
        }
        var stillInGame = _overview?.Mods.Where(m => m.InGame).Select(m => m.Package.PackageId).ToHashSet() ?? [];
        // an old version another profile still uses is that profile's mod: it stays, in the library and in the game
        var oldIds = replaced.Select(r => r.OldId).Distinct().ToList();
        var holders = await _host.RunAsync(c => oldIds.ToDictionary(id => id, id => c.ProfilesUsing(id), StringComparer.Ordinal));
        // the old version stays as well, so a profile can go back to it; only versions further back leave the library
        var drop = await SurplusVersionsAsync(oldIds, stillInGame);
        if (drop.Count > 0)
        {
            var r = await _host.RunAsync(c => c.DeleteFromLibrary(drop));
            await RefreshAsync();
            if (r.Deleted.Count > 0)
                lines.Add($"  · {Plural.Of(r.Deleted.Count, "version")} more than {OldVersions.KeptBack} versions back deleted from the library");
            if (r.Kept.Count > 0) lines.AddRange(r.Kept.Select(k => $"  · {k.Name}: old version kept ({k.Reason})"));
        }
        var stays = replaced.Where(r => holders[r.OldId].Count > 0).DistinctBy(r => r.OldId).ToList();
        var waiting = replaced.Count(r => stillInGame.Contains(r.OldId) && holders[r.OldId].Count == 0);
        if (quiet) return;
        // a profile that went far back can update from a version that is itself past the ones the library keeps
        var left = oldIds.Count(id => !drop.Contains(id));
        var kept = left == 0 ? "" : $"; the old {Plural.Word(left, "version stays", "versions stay")} in the library";
        var head = !replaced.Any(r => r.Here) ? $"Updated in the other profiles{kept}; {SelectedProfileName} keeps its version:"
            : waiting == 0
            ? (deployed ? $"Updated and in the game{kept}:" : $"Updated in the profile{kept} (apply to put the profile in the game):")
            : "Updated in the profile, but the game could not be changed now (see above). Apply again:";
        lines.InsertRange(0, [head, .. replaced.Select(r => "  · " + r.Line)]);
        lines.AddRange(stays.Select(r => $"  · {r.OldLabel} stays in {ProfileNames(holders[r.OldId])}"));
        SayLines(lines, waiting == 0 ? Tone.Ok : Tone.Warn);
    }

    /// <summary>
    /// A dropped archive named like a Nexus download of a mod already in the library is an update of that mod
    /// (old "Name-4885-0-2-27-1761517000" and new "Name-4885-0.2.27-2026-10-26T22-14Z-xxxx" file names).
    /// </summary>
    private async Task<List<string>> ImportUpdatesFromFilesAsync(IReadOnlyList<string> files)
    {
        var plain = new List<string>();
        var updates = new List<(string File, PackageManifest Older, string NexusModId, string? Version)>();
        foreach (var file in files)
        {
            var guess = PackageLibrary.GuessFromFileName(file);
            var older = guess.NexusModId is null ? null : OlderVersionOf(guess.NexusModId, null);
            if (older is null) { plain.Add(file); continue; }
            updates.Add((file, older, guess.NexusModId!, guess.Version == "unknown" ? null : guess.Version));
        }
        if (updates.Count == 0) return plain;

        // the same Nexus page can also have optional files: ask, do not guess.
        // several files → one list, one answer (replace all, or add all as separate mods), not a question per file.
        bool replaceAll;
        if (updates.Count == 1)
        {
            var (file, older, nexusId, version) = updates[0];
            replaceAll = await AskAsync(new ConfirmVm("NEWER VERSION OF A MOD YOU HAVE?",
                $"{Path.GetFileName(file)} is a download of {older.ModName} (Nexus mod {nexusId}). Put it in place of {older.ModName} {older.Version}? The game is updated and the old version stays in the library, so you can go back to it.{UpdateScopeNote}",
                "REPLACE OLD VERSION", false, [$"{older.ModName} {older.Version}   → {version ?? "new file"}"]) { CancelLabel = "Add as a separate mod" });
        }
        else
        {
            replaceAll = await AskAsync(new ConfirmVm($"NEWER VERSIONS OF {updates.Count} MODS YOU HAVE?",
                $"{updates.Count} of the {files.Count} files are downloads of mods already in the library. Put each in place of the old version? The game is updated and the old versions stay in the library, so you can go back to them.{UpdateScopeNote} The other {Plural.Of(plain.Count, "file")} {Plural.Word(plain.Count, "is", "are")} imported as new {Plural.Word(plain.Count, "mod", "mods")} either way.",
                $"REPLACE ALL ({updates.Count})", false,
                updates.Select(u => $"{u.Older.ModName} {u.Older.Version}   → {u.Version ?? "new file"}   ({Path.GetFileName(u.File)})").ToList(),
                linesTitle: "Replaced") { CancelLabel = "Add all as separate mods" });
        }
        if (!replaceAll) { plain.AddRange(updates.Select(u => u.File)); return plain; }
        // cancelled: these files are not imported at all, the rest comes in as new mods
        if (!await AskRunProfilesAsync(updates.Select(u => u.Older.PackageId).Distinct().ToList()))
        {
            Say($"Cancelled: {Plural.Of(updates.Count, "newer version")} not imported.", Tone.Info);
            return plain;
        }

        // all replacements first, then one apply and one clean-up
        _updateBatch = true;
        try
        {
            foreach (var (file, older, nexusId, version) in updates)
            {
                var imported = await ImportFilesCoreAsync([file], new NexusSource(nexusId, null, older.ModName, version, older.ModId), older.FomodChoices,
                    enable: SwitchOnArrival(older, asked: false), quiet: updates.Count > 1);
                if (imported.Count == 1 && imported[0].PackageId != older.PackageId)
                    await ReplaceOlderAsync(older, imported[0], quiet: true);
            }
        }
        finally { _updateBatch = false; }
        await FinishUpdatesAsync(quiet: false);
        return plain;
    }
}
