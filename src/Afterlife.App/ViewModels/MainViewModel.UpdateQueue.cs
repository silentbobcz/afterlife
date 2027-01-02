using Afterlife.App.Services;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

public sealed partial class MainViewModel
{
    private UpdateWebQueue? _updateQueue;
    private readonly HashSet<(string Mod, string File)> _skippedUpdates = [];
    public bool CanUpdateAll => UpdateCount > 1 || _updateQueue is not null;
    public string UpdateAllLabel => _updateQueue is { } q ? I18n.Format($"UPDATES · {q.Left} LEFT") : I18n.Format($"UPDATE ALL ({UpdateCount})");

    public Task UpdateModAsync(string packageId) => RunUiAsync(async () =>
    {
        if (LockedOffline(I18n.Text("Updating from Nexus Mods"))) return;
        var m = _overview?.Mods.FirstOrDefault(x => x.Package.PackageId == packageId);
        if (m?.Update is not { } u) return;
        await StartUpdatesAsync([(m.Package.ModName, u, packageId)], false);
    });

    [RelayCommand]
    private Task UpdateAll() => RunUiAsync(async () =>
    {
        if (_overview is null || LockedOffline(I18n.Text("Updating from Nexus Mods"))) return;
        if (_updateQueue is not null) { await UpdateQueueMenuAsync(); return; }
        await StartUpdatesAsync(OfferedUpdates(), true);
    });

    private async Task StartUpdatesAsync(List<(string ModName, NexusUpdate Update, string PackageId)> list, bool bulk)
    {
        if (list.Count == 0) return;
        if (_updateQueue is not null) { Say(I18n.Text("Finish or stop the website update queue first."), Tone.Info); return; }
        if (_overview is not { } current) return;
        var byId = current.Mods.ToDictionary(m => m.Package.PackageId);
        var now = DateTimeOffset.UtcNow;
        var checkedFiles = list.Select(x => (Item: x, Check: x.Update.Check(byId[x.PackageId].Nexus, GameVersion, now)))
            .OrderBy(x => x.Check.Support).ToList();
        var unknown = checkedFiles.Count(x => x.Check.Support == GameSupport.Unverified);
        var supported = checkedFiles.Count(x => x.Check.Support == GameSupport.Supported);
        if (supported + unknown == 0)
        {
            SayLines(checkedFiles.Select(x => I18n.Format($"{x.Item.ModName} · #{x.Item.Update.FileId} · {x.Check} · skipped")).ToList(), Tone.Warn);
            return;
        }
        var review = new ConfirmVm(I18n.Text("CHECK UPDATE FILES"), GameDetails + I18n.Text(" Unsupported files stay out. Check dependencies before applying."),
            I18n.Text("CONTINUE"), lines: checkedFiles.Select(x => $"{x.Item.ModName} · {x.Item.Update.Describe(byId[x.Item.PackageId].Nexus, GameVersion, now)}").ToList(),
            optionLabel: unknown > 0 && supported > 0 ? I18n.Format($"Include {unknown} unverified") : null, optionChecked: false,
            linesTitle: I18n.Format($"{supported} SUPPORTED · {unknown} UNVERIFIED · {list.Count - unknown - supported} SKIPPED"))
            { NoteBelow = supported == 0 ? I18n.Text("Only unverified files will be requested if you continue.") : null };
        if (!await AskAsync(review)) return;
        list = checkedFiles.Where(x => x.Check.Support == GameSupport.Supported ||
                x.Check.Support == GameSupport.Unverified && (supported == 0 || review.OptionChecked))
            .Select(x => x.Item).ToList();
        var key = NexusKeyStore.Load();
        if (key is not null && _nexusAccount is null) await CheckNexusAsync(null);
        var web = key is null || _nexusAccount is not { IsPremium: true };
        var batch = await ChooseBatchAsync(list.Select(x => x.PackageId).ToList(), web,
            bulk ? list.ToDictionary(x => x.PackageId, x => x.Update.Version ?? x.Update.Name) : null);
        if (batch is null || _overview is not { } o) return;
        var packages = PackagesOf(o);
        var rest = new List<(string ModName, NexusUpdate Update, string PackageId)>();
        foreach (var item in list)
        {
            if (!packages.TryGetValue(item.PackageId, out var old)) continue;
            if (!o.ProfileStates.Any(p => batch.Targets.Contains(p.Id) && UpdateBatch.Eligible(p, old, packages)))
            {
                batch.Notes.Add(I18n.Format($"{item.ModName}: skipped · no unlocked target uses this version."));
                continue;
            }
            if (InLibraryVersion(old, item.Update) is { } have)
                await ReplaceOlderAsync(old, have, batch);
            else rest.Add(item);
        }
        if (rest.Count == 0) { await FinishUpdatesAsync(batch); return; }
        if (web)
        {
            if (!SafeNxmRegistered() || key is null)
            {
                if (!bulk) AppLinks.Open(rest[0].Update.FilesUrl);
                batch.Notes.Add(I18n.Text("For direct downloads, set the Nexus key and enable Mod Manager Download links. You can also drop downloaded files into AFTERLIFE."));
                await FinishUpdatesAsync(batch);
                return;
            }
            _updateQueue = new UpdateWebQueue(batch, rest);
            await NextPageAsync(_updateQueue);
            return;
        }
        var queue = new UpdateWebQueue(batch, rest);
        while (queue.Current is { } page)
        {
            var link = new NxmLink(NxmLink.Cyberpunk, page.Update.ModId, page.Update.FileId, null, null);
            queue.Begin(link);
            await ReceivePageAsync(queue, page, link, key!);
        }
        await ReportQueueAsync(queue);
    }

    private async Task<bool> ReceiveUpdateAsync(NxmLink link, string key)
    {
        if (_updateQueue is not { Current: { } page } queue || !page.Matches(link))
        {
            if (!_skippedUpdates.Contains((link.ModId, link.FileId))) return false;
            // A delayed browser reply is not a new update with a different set of target profiles.
            if (await AskAsync(new ConfirmVm(I18n.Text("SKIPPED UPDATE"),
                I18n.Format($"You skipped Nexus file #{link.FileId}. Download the archive only? No profiles or game files will change."),
                I18n.Text("DOWNLOAD ONLY"))) && await DownloadNexusFileAsync(link, key) is not null)
                Say(I18n.Text("Saved to download history. No profiles changed."), Tone.Info);
            return true;
        }
        if (!queue.Begin(link)) return true;
        await ReceivePageAsync(queue, page, link, key);
        await NextPageAsync(queue);
        return true;
    }

    private async Task ReceivePageAsync(UpdateWebQueue queue, UpdatePage page, NxmLink link, string key)
    {
        var result = UpdateFileResult.Failed;
        try
        {
            if (_overview is not { } o) return;
            var packages = PackagesOf(o);
            var olds = page.PackageIds.Where(packages.ContainsKey).Select(id => packages[id]).ToList();
            if (olds.Count == 0) return;
            var old = olds[0];
            var got = await DownloadNexusFileAsync(link, key);
            if (got is null) return;
            var info = got.Value.Info;
            var imported = await ImportFilesCoreAsync([got.Value.Dest],
                new NexusSource(link.ModId, link.FileId, old.ModName, info.Version ?? info.ModVersion, old.ModId),
                old.FomodChoices, enable: false, quiet: true);
            if (imported.Count != 1) return;
            foreach (var previous in olds.Where(x => x.PackageId != imported[0].PackageId))
                await ReplaceOlderAsync(previous, imported[0], queue.Batch);
            result = UpdateFileResult.Arrived;
        }
        catch (Exception ex) when (IsExpected(ex)) { queue.Batch.Notes.Add($"{page.Name}: {ex.Message}"); }
        finally { queue.Finish(page, result); }
    }

    private async Task NextPageAsync(UpdateWebQueue queue)
    {
        if (_updateQueue != queue) return;
        if (queue.Current is null) _updateQueue = null;
        OnPropertyChanged(nameof(CanUpdateAll));
        OnPropertyChanged(nameof(UpdateAllLabel));
        if (queue.Current is not { } next) { await ReportQueueAsync(queue); return; }
        _skippedUpdates.Remove((next.Update.ModId, next.Update.FileId));
        AppLinks.Open(next.Update.Url);
        Say(I18n.Format($"Update {queue.Results.Count + 1}/{queue.Results.Count + queue.Left}: {next.Name} → {next.Update.Version ?? next.Update.Name}. Click Slow download on the page. UPDATES in the header skips or stops."), Tone.Info);
    }

    private async Task UpdateQueueMenuAsync()
    {
        if (_updateQueue is not { Current: { } page } queue) return;
        if (queue.Receiving) { Say(I18n.Text("Wait for this file to finish first."), Tone.Info); return; }
        var skip = await AskAsync(new ConfirmVm(I18n.Text("UPDATES THROUGH THE WEBSITE"),
            I18n.Format($"Waiting for {page.Name}. Skip it or stop here? Files already received stay in the library."),
            I18n.Text("SKIP · NEXT PAGE")) { CancelLabel = I18n.Text("Stop") });
        if (queue != _updateQueue || !queue.Finish(page, UpdateFileResult.Skipped)) return;
        _skippedUpdates.Add((page.Update.ModId, page.Update.FileId));
        if (!skip) while (queue.Current is { } next) queue.Finish(next, UpdateFileResult.Skipped);
        await NextPageAsync(queue);
    }

    private async Task ReportQueueAsync(UpdateWebQueue queue)
    {
        var outcomes = queue.Results;
        queue.Batch.Notes.Insert(0, string.Join(" · ", Enum.GetValues<UpdateFileResult>()
            .Select(state => $"{state}: {outcomes.Count(o => o.Result == state)}")));
        foreach (var (page, state) in outcomes.OrderByDescending(x => x.Result))
            queue.Batch.Notes.Add(I18n.Format($"{page.Name} · Nexus {page.Update.ModId}/{page.Update.FileId} · {state}"));
        await FinishUpdatesAsync(queue.Batch, outcomes.Any(x => x.Result != UpdateFileResult.Arrived));
    }
}
