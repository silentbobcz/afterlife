using Afterlife.App.Services;
using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

/// <summary>A Nexus download from a page the library already has a file of: a new version, or a file beside it.</summary>
public sealed partial class MainViewModel
{
    /// <param name="Replaces">The package the arriving file is the next version of; null when it comes in as a mod of its own.</param>
    /// <param name="Name">The file's own name on the page, for a file that stays beside the others.</param>
    private sealed record Arrival(PackageManifest? Replaces, string? Name, bool LibraryOnly = false);

    private async Task<Arrival> ArrivalOfAsync(NxmLink link, NexusFileInfo info, bool quiet)
    {
        if (_overview is not { } o) return new Arrival(null, null);
        var packages = PackagesOf(o);
        // the version the selected profile uses first: that is the one the user expects the file to replace
        var same = o.Mods.Select(m => m.Package)
            .Where(p => p.LayerOfModId is null && NexusInfo.IdOf(p).Id == link.ModId && p.NexusFileId != link.FileId)
            .OrderByDescending(p => ProfileUpdates.Uses(o.Status.Selected, p.PackageId, packages)).ThenByDescending(p => p.ImportedAt).ToList();
        if (same.Count == 0) return new Arrival(null, null);

        NexusFiles? files = null;
        if (NexusKeyStore.Load() is { } key)
        {
            try
            {
                using var client = new NexusClient(key, AppVersion);
                files = await client.FilesAsync(link.ModId);
            }
            catch (Exception ex) when (ex is NexusException or System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { }
        }
        var (verdict, packageId) = files is null
            ? (SamePageVerdict.Unknown, same[0].PackageId)
            : NexusSamePage.Decide(files, link.FileId, same.Select(p => (p.PackageId, p.NexusFileId)).ToList());
        var name = files?.Files.FirstOrDefault(f => f.FileId == link.FileId)?.Name is { } n && n.Trim().Length > 0 ? n.Trim() : null;
        var older = packageId is null ? null : same.FirstOrDefault(p => p.PackageId == packageId);
        if (older is null || verdict == SamePageVerdict.Separate) return new Arrival(null, name);
        if (verdict == SamePageVerdict.Replace && !quiet)
        {
            var file = files?.Files.FirstOrDefault(f => f.FileId == link.FileId);
            var now = DateTimeOffset.UtcNow;
            var check = FileEvidence.Check(file == null ? null : FileEvidence.Of(file, files!.Files, now), name, GameVersion, now);
            if (check.Support == GameSupport.Unsupported)
            {
                Say(I18n.Format($"{name} · {check}. Keeping the current version."), Tone.Warn);
                return new Arrival(older, null, true);
            }
            var accept = await AskAsync(new ConfirmVm(I18n.Text("REPLACE THIS VERSION?"), GameDetails +
                I18n.Format($" Replace {older.ModName} {older.Version} in unlocked target profiles?{UpdateScopeNote}"), I18n.Text("REPLACE"),
                lines: [$"#{link.FileId} · {name ?? info.FileName} · {check}"]) { CancelLabel = I18n.Text("Library only") });
            return accept ? new Arrival(older, null) : new Arrival(older, null, true);
        }

        // nothing is deleted without an answer: a queue that must not stop adds the file beside the old one
        if (quiet) return new Arrival(null, name);
        var replace = await AskAsync(new ConfirmVm(I18n.Text("NEWER VERSION, OR A FILE OF ITS OWN?"),
            I18n.Format($"{name ?? info.FileName} comes from the same Nexus page as {older.ModName} {older.Version}, and Nexus does not say whether it replaces it. Pages often carry files that belong side by side (a core file and its data, optional add-ons, variants). Put it in place of {older.ModName} {older.Version}? The old version stays in the library, so you can go back to it."),
            I18n.Text("REPLACE OLD VERSION"), false, [$"{older.ModName} {older.Version}   → {info.Version ?? name ?? I18n.Text("new file")}"]) { CancelLabel = I18n.Text("Add as a separate mod") });
        return replace ? new Arrival(older, null) : new Arrival(null, name);
    }
}
