using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>An update that changes only one profile: the other profiles keep the old version, which stays in the library.</summary>
public class ProfileUpdateTests
{
    private const string Winner = "ARCHIVE/PC/MOD/X.ARCHIVE";

    /// <summary>Two profiles with the mod (second place in both; off in Photo), a collection with it, and its next version in the library.</summary>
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

    [Fact]
    public void Without_a_profile_every_profile_changes_and_the_old_version_can_go()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo) = TwoProfiles(t);

        t.C.ReplaceVersion(old.PackageId, neu.PackageId);

        foreach (var id in new[] { street, photo })
        {
            var p = t.C.Store.GetProfile(id)!;
            Assert.DoesNotContain(p.Entries, e => e.PackageId == old.PackageId);
            Assert.Equal(1, p.Entries.ToList().FindIndex(e => e.PackageId == neu.PackageId));
            Assert.Equal(neu.PackageId, p.PathWinners[Winner]);
        }
        Assert.True(t.C.Store.GetProfile(street)!.IsEnabled(neu.PackageId));
        Assert.False(t.C.Store.GetProfile(photo)!.IsEnabled(neu.PackageId));
        Assert.Empty(t.C.ProfilesUsing(old.PackageId));
        Assert.Equal(neu.PackageId, t.C.Collections().Single().PackageOf["file:11"]);

        t.ApplyOk();
        var (deleted, kept) = t.C.DeleteFromLibrary([old.PackageId]);
        Assert.Single(deleted);
        Assert.Empty(kept);
        Assert.Null(t.C.Store.GetPackage(old.PackageId));
    }

    [Fact]
    public void With_a_profile_only_that_profile_changes_and_the_other_keeps_the_old_version()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo) = TwoProfiles(t);
        var photoBefore = t.C.Store.GetProfile(photo)!;

        t.C.ReplaceVersion(old.PackageId, neu.PackageId, street);

        var s = t.C.Store.GetProfile(street)!;
        Assert.DoesNotContain(s.Entries, e => e.PackageId == old.PackageId);
        Assert.Equal(1, s.Entries.ToList().FindIndex(e => e.PackageId == neu.PackageId));
        Assert.True(s.IsEnabled(neu.PackageId));
        Assert.Equal(neu.PackageId, s.PathWinners[Winner]);

        // the other profile is untouched: same entries in the same order, same on/off, same winner
        var ph = t.C.Store.GetProfile(photo)!;
        Assert.Equal(photoBefore.Entries, ph.Entries);
        Assert.Equal(photoBefore.Revision, ph.Revision);
        Assert.Equal(old.PackageId, ph.PathWinners[Winner]);
        Assert.DoesNotContain(ph.Entries, e => e.PackageId == neu.PackageId);

        // the old version is still somebody's: it stays in the library, and the collection waits for the last profile
        Assert.Equal(new[] { "Photo" }, t.C.ProfilesUsing(old.PackageId));
        Assert.Equal(old.PackageId, t.C.Collections().Single().PackageOf["file:11"]);
        Assert.True(ProfileUpdates.Waits(t.C.Profiles, old, neu));

        t.ApplyOk();
        Assert.Equal("v2", t.Read("archive/pc/mod/mod.archive"));
        Assert.NotNull(t.C.Store.GetPackage(old.PackageId));
    }

    [Fact]
    public void Updating_the_last_profile_frees_the_old_version_and_moves_the_collection()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo) = TwoProfiles(t);
        t.C.ReplaceVersion(old.PackageId, neu.PackageId, street);
        t.ApplyOk();

        t.C.ReplaceVersion(old.PackageId, neu.PackageId, photo);

        var ph = t.C.Store.GetProfile(photo)!;
        Assert.DoesNotContain(ph.Entries, e => e.PackageId == old.PackageId);
        Assert.Equal(1, ph.Entries.ToList().FindIndex(e => e.PackageId == neu.PackageId));
        Assert.False(ph.IsEnabled(neu.PackageId)); // it was off in this profile
        Assert.Equal(neu.PackageId, ph.PathWinners[Winner]);
        Assert.Empty(t.C.ProfilesUsing(old.PackageId));
        Assert.False(ProfileUpdates.Waits(t.C.Profiles, old, neu));
        Assert.Equal(neu.PackageId, t.C.Collections().Single().PackageOf["file:11"]);

        var (deleted, kept) = t.C.DeleteFromLibrary([old.PackageId]);
        Assert.Single(deleted);
        Assert.Empty(kept);
        Assert.Null(t.C.Store.GetPackage(old.PackageId));
        Assert.Equal("v2", t.Read("archive/pc/mod/mod.archive"));
    }

    [Fact]
    public void An_unknown_profile_is_refused_and_nothing_changes()
    {
        using var t = new TestEnv();
        var (old, neu, street, _) = TwoProfiles(t);
        Assert.Throws<InvalidOperationException>(() => t.C.ReplaceVersion(old.PackageId, neu.PackageId, "p-missing"));
        Assert.True(t.C.Store.GetProfile(street)!.IsEnabled(old.PackageId));
    }

    [Fact]
    public void Only_a_version_of_the_same_mod_that_a_profile_lacks_keeps_an_update_waiting()
    {
        using var t = new TestEnv();
        var (old, neu, street, _) = TwoProfiles(t);
        // nobody has the new version yet, both profiles list the old one
        Assert.True(ProfileUpdates.Waits(t.C.Profiles, old, neu));
        // another file kept side by side is a mod of its own, however the profiles list it
        var beside = t.ImportZip("Beside", ("archive/pc/mod/beside.archive", "b"));
        Assert.False(ProfileUpdates.Waits(t.C.Profiles, old, beside));
        Assert.False(ProfileUpdates.Waits(t.C.Profiles, old, old));
        // Mods off lists nothing and never waits
        Assert.False(ProfileUpdates.Waits(t.C.Profiles.Where(p => p.IsSystemModsOff), old, neu));
        Assert.True(ProfileUpdates.Has(t.C.Store.GetProfile(street)!, old.PackageId));
    }

    private static Dictionary<string, PackageManifest> Packages(TestEnv t) => t.C.Store.GetPackages().ToDictionary(p => p.PackageId);

    [Fact]
    public void A_reorder_after_an_update_of_one_profile_does_not_list_the_other_version_and_the_old_one_can_go()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo) = TwoProfiles(t);
        t.C.ReplaceVersion(old.PackageId, neu.PackageId, street);
        // the window passes every row of its list to a reorder, both versions included
        var rows = t.C.Store.GetPackages().Select(p => p.PackageId).ToList();

        var s = t.C.Reorder(street, rows);
        Assert.DoesNotContain(s.Entries, e => e.PackageId == old.PackageId);
        Assert.True(s.IsEnabled(neu.PackageId));
        Assert.Equal(3, s.Entries.Count);
        var ph = t.C.Reorder(photo, rows);
        Assert.DoesNotContain(ph.Entries, e => e.PackageId == neu.PackageId);
        Assert.Equal(3, ph.Entries.Count);
        Assert.Equal(new[] { "Photo" }, t.C.ProfilesUsing(old.PackageId));
        Assert.True(ProfileUpdates.Waits(t.C.Profiles, old, neu, Packages(t)));

        t.C.ReplaceVersion(old.PackageId, neu.PackageId, photo);
        Assert.Empty(t.C.ProfilesUsing(old.PackageId));
        Assert.False(ProfileUpdates.Waits(t.C.Profiles, old, neu, Packages(t)));
        Assert.Equal(neu.PackageId, t.C.Collections().Single().PackageOf["file:11"]);
        t.ApplyOk();
        var (deleted, kept) = t.C.DeleteFromLibrary([old.PackageId]);
        Assert.Single(deleted);
        Assert.Empty(kept);
        Assert.Null(t.C.Store.GetPackage(old.PackageId));
    }

    [Fact]
    public void A_mod_the_profile_does_not_have_yet_still_gets_an_entry_on_a_reorder_but_only_one_version_of_it()
    {
        using var t = new TestEnv();
        var (old, neu, street, _) = TwoProfiles(t);
        var fresh = t.ImportZip("Fresh", ("archive/pc/mod/fresh.archive", "f"));
        var empty = t.C.CreateProfile("Empty").Id;

        var s = t.C.Reorder(street, [fresh.PackageId, .. t.C.Store.GetProfile(street)!.Entries.Select(e => e.PackageId)]);
        Assert.Equal(fresh.PackageId, s.Entries[0].PackageId);
        Assert.False(s.IsEnabled(fresh.PackageId));
        Assert.Equal(4, s.Entries.Count);

        var e2 = t.C.Reorder(empty, [neu.PackageId, old.PackageId, fresh.PackageId]);
        Assert.Equal(new[] { neu.PackageId, fresh.PackageId }, e2.Entries.Select(e => e.PackageId).ToArray());
        Assert.DoesNotContain(e2.Entries, e => e.Enabled);
    }

    [Fact]
    public void Switching_off_every_row_does_not_list_the_version_of_another_profile()
    {
        using var t = new TestEnv();
        var (old, neu, street, _) = TwoProfiles(t);
        t.C.ReplaceVersion(old.PackageId, neu.PackageId, street);
        // a bulk switch-off passes every row of the list, the version only the other profile uses included
        var rows = t.C.Store.GetPackages().Select(p => p.PackageId).ToList();

        var s = t.C.SetEnabledMany(street, rows, false);

        Assert.DoesNotContain(s.Entries, e => e.PackageId == old.PackageId);
        Assert.DoesNotContain(s.Entries, e => e.Enabled);
        Assert.Equal(3, s.Entries.Count);
        Assert.Equal(new[] { neu.PackageId }, ProfileUpdates.UsedVersions(s, old.ModId, Packages(t)));
        Assert.Equal(new[] { "Photo" }, t.C.ProfilesUsing(old.PackageId));
        // a mod the profile has no version of still gets its entry, off
        var fresh = t.ImportZip("Fresh", ("archive/pc/mod/fresh.archive", "f"));
        Assert.Contains(t.C.SetEnabled(fresh.PackageId, false).Entries, e => e.PackageId == fresh.PackageId && !e.Enabled);
    }

    [Fact]
    public void An_extra_entry_left_by_a_reorder_of_an_older_release_does_not_keep_the_old_version()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo) = TwoProfiles(t);
        t.C.ReplaceVersion(old.PackageId, neu.PackageId, street);
        // what the older release stored after one drag in the updated profile: the old version again, off
        var s = t.C.Store.GetProfile(street)!;
        t.C.Store.SaveProfile(s with { Entries = s.Entries.Append(new ProfileEntry(old.PackageId, false)).ToList() });
        var packages = Packages(t);

        s = t.C.Store.GetProfile(street)!;
        Assert.True(ProfileUpdates.Has(s, old.PackageId));
        Assert.False(ProfileUpdates.Uses(s, old.PackageId, packages));
        Assert.True(ProfileUpdates.Uses(s, neu.PackageId, packages));
        Assert.Equal(new[] { neu.PackageId }, ProfileUpdates.UsedVersions(s, old.ModId, packages));
        Assert.Equal(new[] { "Photo" }, t.C.ProfilesUsing(old.PackageId));
        Assert.True(ProfileUpdates.Waits(t.C.Profiles, old, neu, packages));

        // the same drag in the profile that was not updated: the new version, off, next to the old one that is off too.
        // Nothing is on, so both count and neither may be deleted behind the profile's back
        var ph = t.C.Store.GetProfile(photo)!;
        t.C.Store.SaveProfile(ph with { Entries = ph.Entries.Append(new ProfileEntry(neu.PackageId, false)).ToList() });
        ph = t.C.Store.GetProfile(photo)!;
        Assert.True(ProfileUpdates.Uses(ph, old.PackageId, packages));
        Assert.True(ProfileUpdates.Uses(ph, neu.PackageId, packages));
        Assert.Equal(new[] { "Photo" }, t.C.ProfilesUsing(old.PackageId));
        Assert.False(ProfileUpdates.Waits(t.C.Profiles, old, neu, packages));
        // once the old one is on there, it is the profile's version and the new one next to it is not
        ph = t.C.SetEnabledMany(photo, [old.PackageId], true);
        Assert.True(ProfileUpdates.Uses(ph, old.PackageId, packages));
        Assert.False(ProfileUpdates.Uses(ph, neu.PackageId, packages));
        Assert.True(ProfileUpdates.Waits(t.C.Profiles, old, neu, packages));

        // the update of the second profile lets the old version go: the collection follows and it can be deleted
        t.C.ReplaceVersion(old.PackageId, neu.PackageId, photo);
        ph = t.C.Store.GetProfile(photo)!;
        Assert.Equal(1, ph.Entries.ToList().FindIndex(e => e.PackageId == neu.PackageId));
        Assert.True(ph.IsEnabled(neu.PackageId));
        Assert.Equal(3, ph.Entries.Count);
        Assert.Empty(t.C.ProfilesUsing(old.PackageId));
        Assert.Equal(neu.PackageId, t.C.Collections().Single().PackageOf["file:11"]);
        t.ApplyOk();
        var (deleted, kept) = t.C.DeleteFromLibrary([old.PackageId]);
        Assert.Single(deleted);
        Assert.Empty(kept);
        Assert.DoesNotContain(t.C.Store.GetProfile(street)!.Entries, e => e.PackageId == old.PackageId);
    }

    [Fact]
    public void The_setting_is_off_by_default_and_survives_a_save()
    {
        var dir = Path.Combine(Path.GetTempPath(), "afterlife-tests", "settings-" + Guid.NewGuid().ToString("N")[..8]);
        var file = Path.Combine(dir, "settings.json");
        try
        {
            Assert.False(AppSettings.Load(file).UpdateOnlyActiveProfile);
            (AppSettings.Load(file) with { UpdateOnlyActiveProfile = true }).Save(file);
            AppSettings.SaveLibraryRoot(Path.Combine(dir, "Library"), file);
            Assert.True(AppSettings.Load(file).UpdateOnlyActiveProfile);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
