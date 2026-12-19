using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>Switching on the mods of a collection in its profile without undoing what the user decided there.</summary>
public static class CollectionSwitch
{
    /// <summary>
    /// A mod the user removed from the profile stays out. A package the collection brings takes the place of another
    /// version the profile uses, so two versions are never on together; one the collection already had
    /// (<paramref name="held"/>) does not, because the user chose the other version since.
    /// </summary>
    public static void SwitchOn(InstallCoordinator c, string profileId, IReadOnlyCollection<string> packageIds, IReadOnlySet<string>? held = null)
    {
        var packages = c.Store.GetPackages().ToDictionary(p => p.PackageId, StringComparer.Ordinal);
        var on = new List<string>();
        foreach (var id in packageIds.Distinct(StringComparer.Ordinal))
        {
            if (c.Store.GetProfile(profileId) is not { } profile || !packages.TryGetValue(id, out var p)) continue;
            if (p.LayerOfModId is null)
            {
                if (ProfileUpdates.IsRemoved(profile, p) || profile.IsLocked(p.ModId)) continue;
                var others = ProfileUpdates.UsedVersions(profile, p.ModId, packages).Where(x => x != id && !packageIds.Contains(x)).ToList();
                if (others.Count > 0 && !profile.IsEnabled(id))
                {
                    if (held?.Contains(id) == true) continue;
                    c.UseVersion(profileId, id);
                }
            }
            on.Add(id);
        }
        if (on.Count > 0) c.SetEnabledMany(profileId, on, true);
    }
}
