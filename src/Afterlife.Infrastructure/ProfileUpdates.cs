using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>
/// Updates that change one profile at a time (<see cref="AppSettings.UpdateOnlyActiveProfile"/>): the library then
/// holds two versions of a mod, each used by other profiles. Pure rules, no store.
/// </summary>
public static class ProfileUpdates
{
    /// <summary>The profile lists the package, on or off.</summary>
    public static bool Has(ProfileState profile, string packageId) => profile.Entries.Any(e => e.PackageId == packageId);

    /// <summary>
    /// Some profile still has the old version of a mod and not the newer one that is already in the library: the
    /// update stays on offer for the old version and is done without a download. Two files of one Nexus page that
    /// the user keeps side by side are different mods here and never wait for each other.
    /// </summary>
    public static bool Waits(IEnumerable<ProfileState> profiles, PackageManifest old, PackageManifest newer) =>
        old.PackageId != newer.PackageId && old.ModId == newer.ModId
        && profiles.Any(p => !p.IsSystemModsOff && Has(p, old.PackageId) && !Has(p, newer.PackageId));
}
