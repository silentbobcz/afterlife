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
            if (asked) Say(I18n.Format($"Nexus Mods reached its request limit for your key. Checks rest until {rest.LocalDateTime:t} and then go on by themselves."), Tone.Warn);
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
            if (asked) Say(I18n.Text("All mods from Nexus are up to date."), Tone.Ok);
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
            if (asked && groups.Count > 20) { PhaseTitle = I18n.Format($"CHECKING UPDATES · {g + 1} / {groups.Count}"); PhaseTone = Tone.Info; }
            NexusFiles files;
            // stop a little before the limit, so downloads and other actions still get through this hour
            var reserve = NexusLimits.Observed is { } q && now - q.At < TimeSpan.FromHours(1) && DateTimeOffset.UtcNow - q.At < TimeSpan.FromMinutes(5) && NexusLimits.ReserveReached(q);
            try
            {
                if (reserve) throw new NexusException(I18n.Text("the request reserve of Nexus Mods is reached")) { RateLimited = true };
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
                if (u is not null && _overview.Mods.Where(m => m.Package.NexusFileId == u.FileId && m.Package.NexusModId == u.ModId).Select(m => m.Package).ToList() is { Count: > 0 } have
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
            Say(I18n.Format($"Nexus Mods reached its request limit for your key ({NexusLimits.PerHour} an hour, {NexusLimits.PerDay:N0} a day, for every program together). ")
                + I18n.Format($"{Plural.Of(unread, "mod")} {Plural.Word(unread, "waits", "wait")}; checks rest until {resume.LocalDateTime:t} and then go on by themselves.")
                + (tooOften ? I18n.Format($" The full read of every mod is set to every {Plural.Of(settings.FullCheckDays, "day")}, which is too often for {items.Count:N0} mods: raise it in Settings → UPDATES.") : ""),
                Tone.Warn);
            return;
        }
        if (foundFor.Count > 0 || asked)
        {
            await RefreshAsync();
            if (!asked) return;
            // as many as the list shows: an update of a version only another profile uses is offered there
            var found = Mods.Count(m => m.HasUpdate && foundFor.Contains(m.PackageId));
            var newer = found == 0 ? null : I18n.Format($"{Plural.Of(found, "mod")} {Plural.Word(found, "has", "have")} a newer version on Nexus");
            if (unread > 0)
                Say(I18n.Format($"{newer ?? I18n.Text("No newer versions found so far")}, but {Plural.Of(unread, "mod")} could not be checked (")
                    + (limited ? I18n.Text("the request limit of Nexus Mods was reached; they come with the next check") : I18n.Text("Nexus Mods did not answer")) + ").", Tone.Warn);
            else
                Say(newer is null ? I18n.Text("All mods from Nexus are up to date.") : newer + ".", newer is null ? Tone.Ok : Tone.Info);
        }
    }

    [RelayCommand]
    private Task CheckUpdates() => LockedOffline(I18n.Text("Checking for updates")) ? Task.CompletedTask : RunUiAsync(() => CheckUpdatesAsync(UpdateRun.Manual));

    /// <summary>Reads the files of every linked mod, whatever the feed of changed mods says. One request per mod.</summary>
    [RelayCommand]
    private Task CheckUpdatesFull() => LockedOffline(I18n.Text("Checking for updates")) ? Task.CompletedTask : RunUiAsync(() => CheckUpdatesAsync(UpdateRun.Full));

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
            replaceAll = await AskAsync(new ConfirmVm(I18n.Text("NEWER VERSION OF A MOD YOU HAVE?"),
                I18n.Format($"{Path.GetFileName(file)} is a download of {older.ModName} (Nexus mod {nexusId}). Put it in place of {older.ModName} {older.Version}? The old version stays in the library, so you can go back to it.{UpdateScopeNote}"),
                I18n.Text("REPLACE OLD VERSION"), false, [$"{older.ModName} {older.Version}   → {version ?? I18n.Text("new file")}"]) { CancelLabel = I18n.Text("Add as a separate mod") });
        }
        else
        {
            replaceAll = await AskAsync(new ConfirmVm(I18n.Format($"NEWER VERSIONS OF {updates.Count} MODS YOU HAVE?"),
                I18n.Format($"{updates.Count} of the {files.Count} files are downloads of mods already in the library. Put each in place of the old version? The old versions stay in the library, so you can go back to them.{UpdateScopeNote} The other {Plural.Of(plain.Count, "file")} {Plural.Word(plain.Count, "is", "are")} imported as new {Plural.Word(plain.Count, "mod", "mods")} either way."),
                I18n.Format($"REPLACE ALL ({updates.Count})"), false,
                updates.Select(u => $"{u.Older.ModName} {u.Older.Version}   → {u.Version ?? I18n.Text("new file")}   ({Path.GetFileName(u.File)})").ToList(),
                linesTitle: I18n.Text("Replaced")) { CancelLabel = I18n.Text("Add all as separate mods") });
        }
        if (!replaceAll) { plain.AddRange(updates.Select(u => u.File)); return plain; }
        // cancelled: these files are not imported at all, the rest comes in as new mods
        var batch = await ChooseBatchAsync(updates.Select(u => u.Older.PackageId).Distinct().ToList());
        if (batch is null) { Say(I18n.Text("Update cancelled. No newer versions imported."), Tone.Info); return plain; }
        foreach (var (file, older, nexusId, version) in updates)
        {
            var imported = await ImportFilesCoreAsync([file], new NexusSource(nexusId, null, older.ModName, version, older.ModId),
                older.FomodChoices, enable: false, quiet: true);
            if (imported.Count == 1 && imported[0].PackageId != older.PackageId)
                await ReplaceOlderAsync(older, imported[0], batch);
            else batch.Notes.Add(I18n.Format($"{Path.GetFileName(file)}: no replacement imported."));
        }
        await FinishUpdatesAsync(batch);
        return plain;
    }
}
