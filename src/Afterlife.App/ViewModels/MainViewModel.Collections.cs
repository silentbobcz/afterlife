using System.IO;
using Afterlife.App.Services;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

// Nexus Mods collections (AFTERLIFE-souhrn-0.4.md, chapter 4).
public sealed partial class MainViewModel
{
    /// <summary>The collection whose missing mods are being downloaded through the website (free accounts).</summary>
    private string? _collectionDownloading;

    public const string CollectionChapterPrefix = "COLLECTION · ";

    [RelayCommand]
    private Task AddCollection() => RunUiAsync(async () =>
    {
        if (LockedOffline(I18n.Text("Collections"))) return;
        var text = await AskAsync(new TextPromptVm(I18n.Text("ADD COLLECTION"), I18n.Text("Link to a Cyberpunk 2077 collection on nexusmods.com"), ""));
        if (text is null) return;
        if (!CollectionLink.TryParse(text, out var link)) { Say(I18n.Text("This is not a link to a Nexus Mods collection."), Tone.Block); return; }
        await OpenCollectionAsync(link);
    });

    /// <summary>From the ADD COLLECTION button or an nxm://…/collections/… link.</summary>
    internal async Task OpenCollectionAsync(CollectionLink link)
    {
        if (LockedOffline(I18n.Text("Collections"))) return;
        if (!link.Game.Equals(NxmLink.Cyberpunk, StringComparison.OrdinalIgnoreCase)) { Say(I18n.Format($"This collection is for {link.Game}, not Cyberpunk 2077."), Tone.Block); return; }
        var key = NexusKeyStore.Load();
        if (key is null) { AskForNexusKey(I18n.Text("Collections come from Nexus Mods: add your personal API key in Settings first.")); return; }
        if (_overview is null) return;
        var existing = await _host.RunAsync(c => c.Collections().FirstOrDefault(r => r.Slug == link.Slug));
        if (existing is not null) { ManageCollection(CollectionChapterPrefix + existing.Name); return; }

        Say(I18n.Text("Reading the collection from Nexus Mods…"), Tone.Info);
        var rev = await FetchRevisionAsync(link, key);
        if (rev is null) return;
        var packages = _overview.Mods.Select(m => m.Package).ToList();
        var states = CollectionLogic.States(rev, packages);
        var preview = new CollectionPreviewVm(rev, states, GameVersion, _nexusAccount is { IsPremium: true });
        if (!await AskAsync(preview, v => ((CollectionPreviewVm)v).Result)) { Say(I18n.Text("Collection not added."), Tone.Neutral); return; }

        // target profile
        string profileId;
        if (preview.NewProfile)
        {
            // the core stays as it is: core mods switched on now are on in the new profile too
            var coreOn = _overview.Mods.Where(m => m.IsCore && !IsModsOff && _overview.Status.Selected.IsEnabled(m.Package.PackageId)).Select(m => m.Package.PackageId).ToList();
            var p = await _host.RunAsync(c => c.CreateProfile(rev.Name));
            profileId = p.Id;
            await _host.RunAsync(c =>
            {
                c.SelectProfile(p.Id);
                if (coreOn.Count > 0) c.SetEnabledMany(p.Id, coreOn, true);
            });
        }
        else profileId = _overview.Status.Selected.Id;

        var matched = states.Where(s => s.Status == ItemStatus.InLibrary && s.PackageId is not null)
            .Where(s => !s.Item.Optional || preview.ChosenOptional.Contains(s.Item.Key))
            .ToDictionary(s => s.Item.Key, s => s.PackageId!);
        var record = new CollectionRecord(rev, profileId, matched, preview.ChosenOptional, matched.Values.Distinct().ToList(), preview.NewProfile, DateTimeOffset.UtcNow);
        await _host.RunAsync(c =>
        {
            CollectionStore.Save(c.Store, record);
            CollectionSwitch.SwitchOn(c, profileId, matched.Values.ToList());
        });

        await RefreshAsync();
        await ContinueCollectionAsync(rev.Slug);
    }

    private string BundlePath(CollectionRevisionInfo rev) =>
        Path.Combine(AppSettings.ResolveLibrary(null), "downloads", "collections", $"{NexusClient.SafeFileName(rev.Slug)}-r{rev.Revision}.7z");

    private async Task<CollectionRevisionInfo?> FetchRevisionAsync(CollectionLink link, string key)
    {
        using var client = new NexusClient(key, AppVersion);
        CollectionRevisionInfo rev;
        try { rev = await client.CollectionRevisionAsync(link); }
        catch (Exception ex) when (ex is NexusException or System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Say(I18n.Text("Nexus Mods: ") + ex.Message, Tone.Block);
            return null;
        }
        // the bundle (collection.json) has the installer choices and load rules; best effort
        if (rev.BundleLink is { } dl)
        {
            var file = BundlePath(rev);
            try
            {
                if (!File.Exists(file) && !await client.CollectionBundleAsync(dl, file)) return rev;
                return await _host.RunAsync(c => c.ReadCollectionBundle(rev, file));
            }
            catch (Exception ex) when (ex is NexusException or System.Net.Http.HttpRequestException or TaskCanceledException or IOException or ImportException) { }
        }
        return rev;
    }

    private CollectionProgressVm? _collectionProgress;

    private void ShowCollectionWindow(CollectionRecord r, IReadOnlyList<CollectionItemState> states)
    {
        var progress = _collectionProgress?.Slug == r.Slug ? _collectionProgress : null;
        if (progress is not null) progress.Hidden = false;
        Overlay = new ManageCollectionVm(r, states, this)
        {
            Progress = progress,
            CloseCommand = new RelayCommand(() => { if (progress is not null) progress.Hidden = true; Overlay = null; }),
        };
    }

    /// <summary>The collection window stays in front while its mods download (unless the user closed it).</summary>
    private void KeepCollectionWindow(string slug, CollectionRecord r)
    {
        if (_collectionProgress is not { Hidden: false } p || p.Slug != slug || _overview is null) return;
        if (Overlay is ManageCollectionVm m && m.Record.Slug == slug && m.Progress == p) return;
        if (Overlay is not null && Overlay is not ManageCollectionVm) return; // a question is open; it puts the window back
        ShowCollectionWindow(r, CollectionLogic.States(r.Revision, _overview.Mods.Select(x => x.Package).ToList()));
    }

    private CollectionProgressVm ProgressFor(CollectionRecord r)
    {
        if (_collectionProgress?.Slug != r.Slug)
            _collectionProgress = new CollectionProgressVm(r.Slug, r.Name)
            {
                PauseCommand = new RelayCommand(PauseCollection),
                ResumeCommand = new AsyncRelayCommand(() => ResumeCollectionAsync(r.Slug)),
            };
        var p = _collectionProgress;
        var wanted = r.Wanted.ToList();
        p.Total = wanted.Count;
        p.Done = wanted.Count(i => r.PackageOf.ContainsKey(i.Key));
        var known = p.Items.ToDictionary(i => i.Key);
        p.Items.Clear();
        foreach (var i in wanted)
        {
            var vm = known.TryGetValue(i.Key, out var old) ? old : new CollectionProgressItemVm(i.Key, i.Name);
            if (r.PackageOf.ContainsKey(i.Key)) { vm.Status = I18n.Text("in library"); vm.Tone = Tone.Ok; }
            else if (i.Source != CollectionSource.Nexus) { vm.Status = I18n.Text("add by hand"); vm.Tone = Tone.Warn; }
            else if (vm.Tone != Tone.Block) { vm.Status = I18n.Text("waiting"); vm.Tone = Tone.Neutral; }
            p.Items.Add(vm);
        }
        return p;
    }

    private void PauseCollection()
    {
        if (_collectionProgress is not { } p) return;
        p.PauseRequested = true;
        // free account: stop opening further pages; a page already open may still hand its file over
        if (_nexusAccount is not { IsPremium: true }) { p.IsPaused = true; p.IsRunning = false; p.StatusText = I18n.Text("Paused. Resume opens the next page."); }
        else p.StatusText = I18n.Text("Pausing after the file in progress…");
    }

    private Task ResumeCollectionAsync(string slug)
    {
        if (_collectionProgress is { } p)
        {
            p.PauseRequested = false;
            p.IsPaused = false;
            p.Failed = 0;
            foreach (var row in p.Items.Where(x => x.Tone == Tone.Block)) { row.Status = I18n.Text("waiting"); row.Tone = Tone.Neutral; }
        }
        return ContinueCollectionAsync(slug);
    }

    /// <summary>Downloads what is still missing: Premium directly, otherwise page by page through Mod Manager Download.</summary>
    public Task ContinueCollectionAsync(string slug) => RunUiAsync(async () =>
    {
        var r = await _host.RunAsync(c => CollectionRevision.Download(c.Store, slug));
        if (r is null) return;
        var progress = ProgressFor(r);
        progress.Failed = 0;
        if (r.Missing.Any(i => i.Source == CollectionSource.Bundle))
        {
            var bundle = BundlePath(r.Revision);
            foreach (var item in r.Missing.Where(i => i.Source == CollectionSource.Bundle))
            {
                var file = File.Exists(bundle) ? await _host.RunAsync(c => c.ExtractBundled(bundle, item)) : null;
                if (file is null || !await ImportCollectionItemAsync(slug, item, file))
                {
                    StopFailedImport(progress, item);
                    return;
                }
            }
            r = await _host.RunAsync(c => CollectionRevision.Download(c.Store, slug));
            if (r is null) return;
            ProgressFor(r);
        }
        KeepCollectionWindow(slug, r);
        var missing = r.Missing.Where(i => i.Source == CollectionSource.Nexus && i.ModId is not null && i.FileId is not null).ToList();
        if (missing.Count == 0)
        {
            progress.IsRunning = false;
            if (!await _host.RunAsync(c => CollectionRevision.Complete(c, slug)))
            {
                progress.StatusText = I18n.Text("Unresolved files. The previous revision is still active. Add missing files and check for the revision again.");
                Say(progress.StatusText, Tone.Warn);
                return;
            }
            await ApplyCollectionOrderAsync(slug, false);
            var outside = r.Missing.Count;
            progress.IsRunning = false;
            progress.IsPaused = false;
            progress.Current = null;
            progress.CurrentPercent = 0;
            progress.StatusText = outside == 0 ? I18n.Text("Complete. Apply to put the collection in the game.")
                : I18n.Format($"All items from Nexus have been added. Add the remaining items manually: {Plural.Of(outside, "item")}.");
            Say(outside == 0 ? I18n.Format($"Collection {r.Name} is complete in the library. Apply to put it in the game.")
                : I18n.Format($"Collection {r.Name}: all items from Nexus have been added. Add the remaining items manually: {Plural.Of(outside, "item")}. See the collection for details."), outside == 0 ? Tone.Ok : Tone.Warn);
            _collectionDownloading = null;
            _collectionWaiting = null;
            return;
        }
        if (LockedOffline(I18n.Text("Downloading a collection"))) return;
        var key = NexusKeyStore.Load();
        if (key is null) { OpenSettings(); return; }
        progress.PauseRequested = false;
        progress.IsPaused = false;
        progress.IsRunning = true;
        if (_nexusAccount is { IsPremium: true })
        {
            var n = 0;
            foreach (var item in missing)
            {
                if (progress.PauseRequested) break;
                n++;
                PhaseTitle = I18n.Format($"COLLECTION · {n}/{missing.Count}");
                var row = progress.Item(item.Key);
                if (row is not null) { row.Status = I18n.Text("downloading"); row.Tone = Tone.Info; }
                progress.Current = item.Name;
                progress.CurrentPercent = 0;
                progress.StatusText = I18n.Format($"Downloading {item.Name}…");
                var link = new NxmLink(NxmLink.Cyberpunk, item.ModId!, item.FileId!, null, null);
                var file = RetryFile(slug, item);
                if (file is null)
                {
                    var got = await DownloadNexusFileAsync(link, key, pct => progress.CurrentPercent = pct);
                    if (got is null)
                    {
                        if (row is not null) { row.Status = I18n.Text("failed"); row.Tone = Tone.Block; }
                        progress.Failed++;
                        continue;
                    }
                    file = got.Value.Dest;
                }
                if (row is not null) { row.Status = I18n.Text("installing"); row.Tone = Tone.Info; }
                progress.CurrentPercent = 100;
                if (!await ImportCollectionItemAsync(slug, item, file))
                {
                    PhaseIdle();
                    StopFailedImport(progress, item);
                    return;
                }
                var now = await _host.RunAsync(c => CollectionRevision.Download(c.Store, slug));
                if (now is not null) { ProgressFor(now); KeepCollectionWindow(slug, now); }
            }
            PhaseIdle();
            if (progress.PauseRequested)
            {
                progress.IsRunning = false;
                progress.IsPaused = true;
                progress.Current = null;
                progress.StatusText = I18n.Text("Paused. Resume goes on with the next mod; the ones already downloaded stay.");
                Say(I18n.Format($"Collection {r.Name}: download paused ({progress.Done}/{progress.Total})."), Tone.Warn);
                return;
            }
            if (progress.Failed > 0)
            {
                // no endless retry: stop, Resume tries the failed ones again
                progress.IsRunning = false;
                progress.Current = null;
                progress.StatusText = I18n.Format($"{Plural.Of(progress.Failed, "mod")} could not be downloaded. Resume tries them again.");
                Say(I18n.Format($"Collection {r.Name}: {Plural.Of(progress.Failed, "mod")} could not be downloaded. Open the collection and press Resume to try again."), Tone.Warn);
                return;
            }
            await ContinueCollectionAsync(slug);
            return;
        }
        // free account: the website hands each file over with a key
        _collectionDownloading = slug;
        var waitingFor = missing.Take(1).ToList();
        _collectionWaiting = (link, dest, info) =>
        {
            var item = waitingFor.FirstOrDefault(i => i.FileId == link.FileId && i.ModId == link.ModId);
            if (item is null) return false;
            waitingFor.Remove(item);
            if (progress.Item(item.Key) is { } row) { row.Status = I18n.Text("installing"); row.Tone = Tone.Info; }
            _ = RunUiAsync(() => TakeCollectionDownloadAsync(slug, item, dest));
            return true;
        };
        var first = missing[0];
        if (RetryFile(slug, first) is { } retry)
        {
            await TakeCollectionDownloadAsync(slug, first, retry);
            return;
        }
        OpenFilePage(progress, first.Key, first.Name, first.PageUrl!);
        Say(I18n.Format($"Collection {r.Name}: click Mod Manager Download on the page ({r.Wanted.Count() - missing.Count + 1}/{r.Wanted.Count()}: {first.Name}). AFTERLIFE opens the next one by itself."), Tone.Info);
    });

    private async Task TakeCollectionDownloadAsync(string slug, CollectionItem item, string dest)
    {
        if (!await ImportCollectionItemAsync(slug, item, dest))
        {
            if (_collectionProgress is { } progress && progress.Slug == slug) StopFailedImport(progress, item);
            return;
        }
        if (_collectionProgress is { Slug: var s, PauseRequested: true } p && s == slug)
        {
            if (await _host.RunAsync(c => CollectionRevision.Download(c.Store, slug)) is { } now) ProgressFor(now);
            p.IsPaused = true;
            p.IsRunning = false;
            return;
        }
        await ContinueCollectionAsync(slug);
    }

    private async Task AttachAsync(string slug, CollectionItem item, PackageManifest p, string file)
    {
        var order = InstallCoordinator.ModlistInArchive(file);
        var warn = item.Md5 is not null && p.SourceMd5 is not null && !string.Equals(item.Md5, p.SourceMd5, StringComparison.OrdinalIgnoreCase);
        await _host.RunAsync(c =>
        {
            var staged = CollectionRevision.Pending(c.Store, slug);
            var r = staged ?? CollectionStore.Load(c.Store, slug);
            if (r is null || !r.Wanted.Any(i => i.Key == item.Key))
                throw new InvalidOperationException(I18n.Text("The collection changed during the download."));
            if (warn && staged is not null)
                throw new InvalidOperationException(I18n.Text("The new archive differs from the curator's copy. The previous revision remains active."));
            var map = new Dictionary<string, string>(r.PackageOf) { [item.Key] = p.PackageId };
            var rev = order.Count > 0 ? r.Revision with { ArchiveOrder = order } : r.Revision;
            var next = r with { PackageOf = map, Revision = rev };
            if (staged is not null) CollectionRevision.Save(c.Store, next);
            else
            {
                CollectionStore.Save(c.Store, next);
                if (r.ProfileId is { } pid) CollectionSwitch.SwitchOn(c, pid, [p.PackageId]);
            }
        });
        if (warn) Say(I18n.Format($"{item.Name}: the downloaded file differs from the one the curator used (checksum). It was added anyway."), Tone.Warn);
        await RefreshAsync();
    }

    /// <summary>The collection's order: its mods first, in the curator's order; with reset also after the user dragged them.</summary>
    public Task ApplyCollectionOrderAsync(string slug, bool reset) => RunUiAsync(async () =>
    {
        await _host.RunAsync(c =>
        {
            var r = CollectionStore.Load(c.Store, slug);
            if (r?.ProfileId is not { } pid || c.Store.GetProfile(pid) is not { } prof) return;
            if (!r.OrderLocked && !reset) return;
            var packages = c.Store.GetPackages();
            var order = CollectionLogic.Order(r, packages);
            var rest = prof.Entries.Select(e => e.PackageId).Where(id => !order.Contains(id)).ToList();
            c.Reorder(pid, order.Concat(rest).ToList());
            if (reset && !r.OrderLocked) CollectionStore.Save(c.Store, r with { OrderLocked = true });
        });
        if (Overlay is ManageCollectionVm) Overlay = null;
        await RefreshAsync();
        if (reset) Say(I18n.Text("Load order set back to the collection's."), Tone.Ok);
    });

    public Task SetCollectionLockAsync(string slug, bool locked) => RunUiAsync(async () =>
    {
        if (!locked && !await AskAsync(new ConfirmVm(I18n.Text("UNLOCK LOAD ORDER?"),
                I18n.Text("The curator tested this order. If you drag its mods, crashes or missing items can be your change, not the collection's. You can go back with Reset to collection order."),
                I18n.Text("UNLOCK")))) return;
        await _host.RunAsync(c =>
        {
            if (CollectionStore.Load(c.Store, slug) is { } r) CollectionStore.Save(c.Store, r with { OrderLocked = locked });
        });
        Overlay = null;
        if (locked) await ApplyCollectionOrderAsync(slug, false);
        await RefreshAsync();
    });

    [RelayCommand]
    private void ManageCollection(string? chapter)
    {
        if (chapter is null || !chapter.StartsWith(CollectionChapterPrefix, StringComparison.Ordinal) || _overview is null) return;
        var name = chapter[CollectionChapterPrefix.Length..];
        _ = RunUiAsync(async () =>
        {
            var r = await _host.RunAsync(c => c.Collections().FirstOrDefault(x => x.Name == name) is { } live
                ? CollectionRevision.Download(c.Store, live.Slug) : null);
            if (r is null) return;
            var states = CollectionLogic.States(r.Revision, _overview.Mods.Select(m => m.Package).ToList());
            ShowCollectionWindow(r, states);
        });
    }

    /// <summary>Remove a collection without losing mods that other mods or collections still need (4.6).</summary>
    public Task RemoveCollectionAsync(string slug) => RunUiAsync(async () =>
    {
        if (_overview is null) return;
        var all = await _host.RunAsync(c => c.Collections());
        var r = all.FirstOrDefault(x => x.Slug == slug);
        if (r is null) return;
        var (remove, keep) = CollectionLogic.RemovalPlan(r, all, _overview);
        var lines = remove.Select(x => $"− {x.Name}").Concat(keep.Select(x => I18n.Format($"= {x.Name}   · stays: {x.KeptBecause}"))).ToList();
        var leaving = remove.Select(x => x.PackageId).ToHashSet();
        lines.InsertRange(0, FileReview.RemovalAdvice(_overview.Mods.Where(m => leaving.Contains(m.Package.PackageId))));
        var vm = new ConfirmVm(I18n.Format($"REMOVE COLLECTION {r.Name.ToUpperInvariant()}?"),
            I18n.Format($"{Plural.Of(remove.Count, "mod")} only this collection uses {Plural.Word(remove.Count, "leaves", "leave")} the game and the library (their downloaded archives stay, so Import again works). ")
            + I18n.Format($"{Plural.Of(keep.Count, "mod")} {Plural.Word(keep.Count, "stays", "stay")} because something else needs them.")
            + (r.ProfileId is null ? "" : I18n.Text(" The profile of the collection stays; you can switch away from it.")),
            I18n.Text("REMOVE"), danger: true, lines, I18n.Text("Keep all mods, remove only the collection (its chapter and labels)"), false, I18n.Text("WHAT HAPPENS"));
        if (!await AskAsync(vm)) return;
        Overlay = null;
        var report = new List<string>();
        if (!vm.OptionChecked && remove.Count > 0)
        {
            var outcome = await _host.RunAsync(c =>
            {
                var latest = c.Collections();
                var current = latest.SingleOrDefault(x => x.Slug == slug);
                string changed = I18n.Text("Collection or profile usage changed. Open Remove again to review the new list.");
                if (current is null || current.Revision.Revision != r.Revision.Revision)
                    throw new InvalidOperationException(changed);
                var confirmed = remove.Select(x => x.PackageId).ToHashSet();
                var refreshed = CollectionLogic.RemovalPlan(current, latest, OverviewBuilder.Build(c));
                if (!confirmed.SetEquals(refreshed.Remove.Select(x => x.PackageId)))
                    throw new InvalidOperationException(changed);
                return c.DeleteEverywhere(confirmed);
            });
            report.AddRange(outcome.Deleted.Select(d => I18n.Text("  · removed ") + d));
            report.AddRange(outcome.Kept.Select(k => I18n.Format($"  · kept {k.Name}: {k.Reason}")));
        }
        await _host.RunAsync(c => CollectionStore.Delete(c.Store, slug));
        if (_collectionDownloading == slug) { _collectionDownloading = null; _collectionWaiting = null; }
        if (_collectionProgress?.Slug == slug) _collectionProgress = null;
        foreach (var key in _retryFiles.Keys.Where(k => k.Slug == slug).ToList()) _retryFiles.Remove(key);
        await RefreshAsync();
        SayLines([I18n.Format($"Collection {r.Name} removed.")], Tone.Ok);
        if (report.Count > 0) SayLines([I18n.Format($"Collection {r.Name} removed:"), .. report], Tone.Ok);
    });

    /// <summary>New revision: added / updated / removed, then the same download and removal rules (4.7).</summary>
    public Task UpdateCollectionAsync(string slug) => RunUiAsync(async () =>
    {
        if (LockedOffline(I18n.Text("Updating a collection"))) return;
        var key = NexusKeyStore.Load();
        if (key is null || _overview is null) { OpenSettings(); return; }
        var all = await _host.RunAsync(c => c.Collections());
        var r = all.FirstOrDefault(x => x.Slug == slug);
        if (r is null) return;
        var rev = await FetchRevisionAsync(new CollectionLink(NxmLink.Cyberpunk, slug, null), key);
        if (rev is null) return;
        if (rev.Revision <= r.Revision.Revision) { Say(I18n.Format($"Collection {r.Name} is on the newest revision ({r.Revision.Revision})."), Tone.Ok); return; }
        var diff = CollectionLogic.Diff(r.Revision, rev);
        var lines = diff.Added.Select(i => $"+ {i.Name} {i.Version}")
            .Concat(diff.Updated.Select(u => $"~ {u.New.Name} {u.Old.Version} → {u.New.Version}"))
            .Concat(diff.Removed.Select(i => $"− {i.Name}")).ToList();
        if (!await AskAsync(new ConfirmVm(I18n.Format($"UPDATE TO REVISION {rev.Revision}?"),
                I18n.Format($"{diff.Added.Count} added · {diff.Updated.Count} updated · {diff.Removed.Count} removed · {diff.Unchanged} unchanged. Old files stay in the library. Your profile changes only after the new revision is complete."),
                I18n.Text("UPDATE"), lines: lines, linesTitle: I18n.Text("CHANGES")))) return;
        Overlay = null;
        await _host.RunAsync(c =>
        {
            var latest = CollectionStore.Load(c.Store, slug);
            if (latest is null || latest.Revision.Revision != r.Revision.Revision)
                throw new InvalidOperationException(I18n.Text("The collection changed. Check for the revision again."));
            CollectionRevision.Stage(c, latest, rev);
        });
        _collectionProgress = null;
        await ContinueCollectionAsync(slug);
    });
}
