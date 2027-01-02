using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

/// <summary>
/// Updates that change only some profiles (<see cref="AppSettings.UpdateOnlyActiveProfile"/>; which ones is asked in
/// MainViewModel.UpdateProfiles.cs): the old version stays in the library, and a profile that uses it takes the new
/// version later with UPDATE, without a second download.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>The selected profile when the setting is on: an update changes it, and the others only when the user ticks them. Null = every profile changes (also while Mods off is selected).</summary>
    private ProfileState? UpdateProfile() =>
        AppSettings.Load().UpdateOnlyActiveProfile && _overview?.Status.Selected is { IsSystemModsOff: false } p ? p : null;

    /// <summary>A sentence for the questions before an update, so the answer is given knowing what changes.</summary>
    private string UpdateScopeNote => UpdateProfile() is { } p
        ? I18n.Format($" If another profile uses the old version too, you choose next which profiles get the new one; without that only {p.Name} changes.")
        : "";

    /// <summary>The package the update leads to, when the library already has it (another profile was updated first).</summary>
    private PackageManifest? InLibraryVersion(PackageManifest old, NexusUpdate u) =>
        _overview?.Mods.Select(m => m.Package).FirstOrDefault(p => p.PackageId != old.PackageId && p.LayerOfModId is null
            && p.NexusFileId == u.FileId && NexusInfo.IdOf(p).Id == u.ModId);

    private static Dictionary<string, PackageManifest> PackagesOf(InstallOverview o) =>
        o.Mods.ToDictionary(m => m.Package.PackageId, m => m.Package, StringComparer.Ordinal);

    /// <summary>Whether the file of an arriving mod is switched on in the selected profile (<see cref="ProfileUpdates.SwitchOnArrival"/>).</summary>
    private bool SwitchOnArrival(PackageManifest? older, bool asked) =>
        older is null || (_overview is { } o && ProfileUpdates.SwitchOnArrival(o.Status.Selected, older, asked, PackagesOf(o)));

    /// <summary>"profile CORE 2.50" or "profiles A, B".</summary>
    private static string ProfileNames(IReadOnlyList<string> names) =>
        names.Count == 0 ? I18n.Text("no profile") : $"{Plural.Word(names.Count, "profile")} {string.Join(", ", names)}";

    /// <summary>
    /// After a profile changed its version of a mod: every older version some profile still uses is offered the newest
    /// one in the library, the other offers are over (<see cref="ProfileUpdates.Offers"/>). The old version must still
    /// be in the library. Returns the profiles that still use it.
    /// </summary>
    private static IReadOnlyList<string> KeepOrEndOffer(InstallCoordinator c, PackageManifest older, PackageManifest newer)
    {
        var now = DateTimeOffset.UtcNow;
        var profiles = c.Profiles;
        var packages = c.Store.GetPackages().ToDictionary(p => p.PackageId, StringComparer.Ordinal);
        c.Store.InTransaction(() =>
        {
            foreach (var (id, offer) in ProfileUpdates.Offers(profiles, older, newer, packages, now))
                // nothing to end: the package must not count as checked just now
                if (offer is not null || NexusUpdates.Load(c.Store, id) is not null) NexusUpdates.Save(c.Store, id, offer, now);
        });
        return profiles.Where(p => !p.IsSystemModsOff && ProfileUpdates.Uses(p, older.PackageId, packages)).Select(p => p.Name).ToList();
    }
}
