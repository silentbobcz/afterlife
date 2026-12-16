using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>The version of a mod a profile uses, choosing another one, and taking a mod out of one profile only.</summary>
public class ProfileVersionTests
{
    private const string Winner = "ARCHIVE/PC/MOD/X.ARCHIVE";

    /// <summary>
    /// Street (selected, in the game) and Photo both have the mod at the second place (off in Photo), a collection
    /// holds it, and its next version is in the library.
    /// </summary>
    private static (PackageManifest Old, PackageManifest New, string Street, string Photo) TwoProfiles(TestEnv t)
    {
        var other = t.ImportZip("Other", ("archive/pc/mod/other.archive", "o"));
        var last = t.ImportZip("Last", ("archive/pc/mod/last.archive", "l"));
        var old = t.ImportZip("Mod", ("archive/pc/mod/mod.archive", "v1"));
        t.C.UpdateSelected(p => p.WithEntry(other.PackageId, true).WithEntry(old.PackageId, true).WithEntry(last.PackageId, true)
            .WithWinner(Winner, old.PackageId));
        t.ApplyOk();
        var street = t.C.SelectedProfile.Id;
        var photo = t.C.CreateProfile("Photo", street).Id;
        t.C.SelectProfile(photo);
        t.C.UpdateSelected(p => p.WithEntry(old.PackageId, false));
        t.C.SelectProfile(street);
        CollectionStore.Save(t.C.Store, new CollectionRecord(CollectionTests.Api(), null, new Dictionary<string, string> { ["file:11"] = old.PackageId }, [], [], true, DateTimeOffset.UtcNow));
        var neu = t.C.Import(new ImportRequest(t.Zip("Mod2", ("archive/pc/mod/mod.archive", "v2")), "Mod", "2.0", ExistingModId: old.ModId)).Package!;
        return (old, neu, street, photo);
    }

    private static Dictionary<string, PackageManifest> Packages(TestEnv t) => t.C.Store.GetPackages().ToDictionary(p => p.PackageId);

    private static int IndexOf(ProfileState p, string packageId) => p.Entries.ToList().FindIndex(e => e.PackageId == packageId);

    [Fact]
    public void Choosing_the_older_version_and_the_newer_one_again_keeps_place_and_state_and_deletes_nothing()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo) = TwoProfiles(t);
        t.C.ReplaceVersion(old.PackageId, neu.PackageId, street);
        var photoBefore = t.C.Store.GetProfile(photo)!;

        var s = t.C.UseVersion(street, old.PackageId);
        Assert.Equal(1, IndexOf(s, old.PackageId));
        Assert.True(s.IsEnabled(old.PackageId));
        Assert.DoesNotContain(s.Entries, e => e.PackageId == neu.PackageId);
        Assert.Equal(old.PackageId, s.PathWinners[Winner]);
        // the newer version stays in the library although no profile uses it, and the update is on offer again
        Assert.NotNull(t.C.Store.GetPackage(neu.PackageId));
        Assert.Empty(t.C.ProfilesUsing(neu.PackageId));
        Assert.True(ProfileUpdates.Waits(t.C.Profiles, old, neu, Packages(t)));

        s = t.C.UseVersion(street, neu.PackageId);
        Assert.Equal(1, IndexOf(s, neu.PackageId));
        Assert.True(s.IsEnabled(neu.PackageId));
        Assert.DoesNotContain(s.Entries, e => e.PackageId == old.PackageId);
        Assert.Equal(neu.PackageId, s.PathWinners[Winner]);
        Assert.Equal(3, s.Entries.Count);

        // the other profile and the collection never changed, and both versions are still there
        var ph = t.C.Store.GetProfile(photo)!;
        Assert.Equal(photoBefore.Entries, ph.Entries);
        Assert.Equal(photoBefore.Revision, ph.Revision);
        Assert.Equal(old.PackageId, t.C.Collections().Single().PackageOf["file:11"]);
        Assert.NotNull(t.C.Store.GetPackage(old.PackageId));
        Assert.NotNull(t.C.Store.GetPackage(neu.PackageId));

        // a version that is already the profile's changes nothing
        Assert.Equal(s.Revision, t.C.UseVersion(street, neu.PackageId).Revision);
    }

    [Fact]
    public void Choosing_a_version_of_a_mod_that_is_off_leaves_it_off()
    {
        using var t = new TestEnv();
        var (old, neu, _, photo) = TwoProfiles(t);

        var ph = t.C.UseVersion(photo, neu.PackageId);

        Assert.Equal(1, IndexOf(ph, neu.PackageId));
        Assert.False(ph.IsEnabled(neu.PackageId));
        Assert.DoesNotContain(ph.Entries, e => e.PackageId == old.PackageId);
        Assert.Equal(neu.PackageId, ph.PathWinners[Winner]);
        Assert.NotNull(t.C.Store.GetPackage(old.PackageId));
        Assert.Throws<InvalidOperationException>(() => t.C.UseVersion(ProfileState.ModsOffId, neu.PackageId));
        Assert.Throws<InvalidOperationException>(() => t.C.UseVersion(photo, "pkg-missing"));
    }

    [Fact]
    public void Removing_a_mod_from_one_profile_leaves_the_other_profile_the_library_and_the_game_alone()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo) = TwoProfiles(t);
        var streetBefore = t.C.Store.GetProfile(street)!;

        var ph = t.C.RemoveFromProfile(photo, [old.PackageId]);

        Assert.DoesNotContain(ph.Entries, e => e.PackageId == old.PackageId);
        Assert.False(ph.PathWinners.ContainsKey(Winner));
        Assert.Contains(old.ModId, ph.RemovedMods);
        Assert.Equal(2, ph.Entries.Count);
        // the other profile keeps the mod where it was, the library and the collection keep it too
        var s = t.C.Store.GetProfile(street)!;
        Assert.Equal(streetBefore.Entries, s.Entries);
        Assert.Equal(streetBefore.Revision, s.Revision);
        Assert.Equal(old.PackageId, s.PathWinners[Winner]);
        Assert.Empty(s.RemovedMods);
        Assert.NotNull(t.C.Store.GetPackage(old.PackageId));
        Assert.Equal(old.PackageId, t.C.Collections().Single().PackageOf["file:11"]);
        // Photo is not the profile in the game: applying the one that is changes nothing there
        t.ApplyOk();
        Assert.Equal("v1", t.Read("archive/pc/mod/mod.archive"));

        // the list passes every row on a reorder: neither version comes back
        var rows = t.C.Store.GetPackages().Select(p => p.PackageId).ToList();
        ph = t.C.Reorder(photo, rows);
        Assert.DoesNotContain(ph.Entries, e => e.PackageId == old.PackageId || e.PackageId == neu.PackageId);
        Assert.Contains(old.ModId, ph.RemovedMods);
        // switching it off is not a way back either
        ph = t.C.SetEnabledMany(photo, [old.PackageId], false);
        Assert.DoesNotContain(ph.Entries, e => e.PackageId == old.PackageId);
        Assert.Contains(old.ModId, ph.RemovedMods);
        // a copy of the profile keeps the removal
        Assert.Contains(old.ModId, t.C.CreateProfile("Copy", photo).RemovedMods);

        // the overview tells "removed from this profile" from "off"
        t.C.SelectProfile(photo);
        Assert.True(OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == old.PackageId).RemovedFromProfile);
        t.C.SelectProfile(street);
        Assert.False(OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == old.PackageId).RemovedFromProfile);

        // the way back: listed again, switched off
        ph = t.C.AddToProfile(photo, [old.PackageId]);
        Assert.Contains(ph.Entries, e => e.PackageId == old.PackageId);
        Assert.False(ph.IsEnabled(old.PackageId));
        Assert.Empty(ph.RemovedMods);

        Assert.Throws<InvalidOperationException>(() => t.C.RemoveFromProfile(ProfileState.ModsOffId, [old.PackageId]));
        Assert.Throws<InvalidOperationException>(() => t.C.AddToProfile(ProfileState.ModsOffId, [old.PackageId]));
    }

    [Fact]
    public void Removing_a_mod_from_the_profile_in_the_game_takes_it_out_with_the_next_apply_and_switching_on_brings_it_back()
    {
        using var t = new TestEnv();
        var (old, _, street, photo) = TwoProfiles(t);
        var photoBefore = t.C.Store.GetProfile(photo)!;

        t.C.RemoveFromProfile(street, [old.PackageId]);
        t.ApplyOk();

        Assert.Null(t.Read("archive/pc/mod/mod.archive"));
        Assert.Equal("o", t.Read("archive/pc/mod/other.archive"));
        Assert.Equal("l", t.Read("archive/pc/mod/last.archive"));
        Assert.Equal(photoBefore.Entries, t.C.Store.GetProfile(photo)!.Entries);
        Assert.Equal(new[] { "Photo" }, t.C.ProfilesUsing(old.PackageId));
        Assert.NotNull(t.C.Store.GetPackage(old.PackageId));

        // switching the mod on ends the removal
        var s = t.C.SetEnabled(old.PackageId, true);
        Assert.True(s.IsEnabled(old.PackageId));
        Assert.Empty(s.RemovedMods);
        t.ApplyOk();
        Assert.Equal("v1", t.Read("archive/pc/mod/mod.archive"));
    }

    [Fact]
    public void A_profile_stored_before_removals_existed_loads_with_none()
    {
        const string stored = """{"id":"p-old","name":"Old","isSystemModsOff":false,"revision":3,"entries":[{"packageId":"pkg-a","enabled":true}],"pathWinners":{"ARCHIVE/PC/MOD/X.ARCHIVE":"pkg-a"},"overrides":[],"archiveOrder":{"custom":false,"order":[],"includeUnmanagedArchives":false,"allowModlistTakeover":false}}""";

        var p = Json.Deserialize<ProfileState>(stored);

        Assert.Empty(p.RemovedMods);
        Assert.True(p.IsEnabled("pkg-a"));
        Assert.Equal(3, p.Revision);
        Assert.Empty(Json.Deserialize<ProfileState>(stored.Replace("\"overrides\":[]", "\"overrides\":[],\"removedMods\":null")).RemovedMods);

        // and the property survives the store
        using var t = new TestEnv();
        t.C.Store.SaveProfile(p.WithRemoval("mod-x"));
        var back = t.C.Store.GetProfile("p-old")!;
        Assert.Equal(new[] { "mod-x" }, back.RemovedMods);
        Assert.True(back.IsRemoved("mod-x"));
        Assert.True(back.IsEnabled("pkg-a"));
    }
}
