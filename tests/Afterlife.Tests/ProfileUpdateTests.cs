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
