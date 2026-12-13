using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

/// <summary>
/// Updates that change only the selected profile (<see cref="AppSettings.UpdateOnlyActiveProfile"/>): the old
/// version stays in the library while another profile lists it, and that profile takes the new version later with
/// UPDATE, without a second download.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>The profile an update changes when the setting is on; null = every profile (also while Mods off is selected).</summary>
    private ProfileState? UpdateProfile() =>
        AppSettings.Load().UpdateOnlyActiveProfile && _overview?.Status.Selected is { IsSystemModsOff: false } p ? p : null;

    /// <summary>A sentence for the questions before an update, so the answer is given knowing what changes.</summary>
    private string UpdateScopeNote => UpdateProfile() is { } p
        ? $" Only the profile {p.Name} changes (Settings → UPDATES); an old version another profile still uses stays in the library."
        : "";

    /// <summary>The package the update leads to, when the library already has it (another profile was updated first).</summary>
    private PackageManifest? InLibraryVersion(PackageManifest old, NexusUpdate u) =>
        _overview?.Mods.Select(m => m.Package).FirstOrDefault(p => p.PackageId != old.PackageId && p.LayerOfModId is null
            && p.NexusFileId == u.FileId && NexusInfo.IdOf(p).Id == u.ModId);

    /// <summary>
    /// UPDATE of a mod whose new version is already in the library: it takes the place of the old one, nothing is
    /// downloaded. Null = the new version is not in the library; false = nothing to change in the selected profile.
    /// </summary>
    private async Task<bool?> UpdateFromLibraryAsync(string packageId, NexusUpdate u, bool quiet)
    {
        var old = _overview?.Mods.FirstOrDefault(m => m.Package.PackageId == packageId)?.Package;
        if (old is null || InLibraryVersion(old, u) is not { } have) return null;
        if (UpdateProfile() is { } only && !ProfileUpdates.Has(only, old.PackageId))
        {
            var holders = await _host.RunAsync(c => c.ProfilesUsing(old.PackageId));
            if (!quiet)
                Say($"{old.ModName} {old.Version} is not in the profile {only.Name}, which already has {have.Version}. It stays in {ProfileNames(holders)}: select that profile and press UPDATE there.", Tone.Info);
            return false;
        }
        await ReplaceOlderAsync(old, have, quiet);
        return true;
    }

    /// <summary>UPDATE ALL: the updates that need no download are done first; returns the ones that do.</summary>
    private async Task<List<(string ModName, NexusUpdate Update, string PackageId)>> UpdateFromLibraryFirstAsync(
        List<(string ModName, NexusUpdate Update, string PackageId)> list)
    {
        var rest = new List<(string ModName, NexusUpdate Update, string PackageId)>();
        _updateBatch = true;
        try
        {
            foreach (var x in list)
                if (await UpdateFromLibraryAsync(x.PackageId, x.Update, quiet: true) is null) rest.Add(x);
        }
        finally { _updateBatch = false; }
        await FinishUpdatesAsync(quiet: false);
        return rest;
    }

    /// <summary>"profile CORE 2.50" or "profiles A, B".</summary>
    private static string ProfileNames(IReadOnlyList<string> names) =>
        names.Count == 0 ? "no profile" : $"{Plural.Word(names.Count, "profile")} {string.Join(", ", names)}";

    /// <summary>
    /// After a replace: the update of an old version that other profiles still list stays on offer and points at the
    /// new version in the library; otherwise the offer is over. Returns the profiles that still list the old version.
    /// </summary>
    private static IReadOnlyList<string> KeepOrEndOffer(InstallCoordinator c, PackageManifest older, PackageManifest newer)
    {
        var now = DateTimeOffset.UtcNow;
        var holders = c.ProfilesUsing(older.PackageId);
        if (holders.Count == 0) NexusUpdates.Save(c.Store, older.PackageId, null, now);
        else if (newer.NexusFileId is { } fileId && NexusInfo.IdOf(newer).Id is { } modId)
            NexusUpdates.Save(c.Store, older.PackageId, new NexusUpdate(modId, fileId, newer.Version, newer.ModName, true, now), now);
        return holders;
    }
}
