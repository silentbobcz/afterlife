using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>An update for the profiles the user ticked: which profiles the question lists, and that only the ticked ones change.</summary>
public class UpdateProfilesTests
{
    /// <summary>
    /// Street (selected, mod on), Photo (mod off) and Night (mod on) use the old version; Empty has nothing of the mod.
    /// A collection holds the old version, and the next version is in the library.
    /// </summary>
    private static (PackageManifest Old, PackageManifest New, string Street, string Photo, string Night, string Empty) Profiles(TestEnv t)
    {
        var other = t.ImportZip("Other", ("archive/pc/mod/other.archive", "o"));
        var old = t.ImportZip("Mod", ("archive/pc/mod/mod.archive", "v1"));
        t.C.UpdateSelected(p => p.WithEntry(other.PackageId, true));
        var street = t.C.SelectedProfile.Id;
        var empty = t.C.CreateProfile("Empty", street).Id;
        t.C.UpdateSelected(p => p.WithEntry(old.PackageId, true));
        var photo = t.C.CreateProfile("Photo", street).Id;
        var night = t.C.CreateProfile("Night", street).Id;
        t.C.SelectProfile(photo);
        t.C.UpdateSelected(p => p.WithEntry(old.PackageId, false));
        t.C.SelectProfile(street);
        CollectionStore.Save(t.C.Store, new CollectionRecord(CollectionTests.Api(), null, new Dictionary<string, string> { ["file:11"] = old.PackageId }, [], [], true, DateTimeOffset.UtcNow));
        var neu = t.C.Import(new ImportRequest(t.Zip("Mod2", ("archive/pc/mod/mod.archive", "v2")), "Mod", "2.0", ExistingModId: old.ModId)).Package!;
        return (old, neu, street, photo, night, empty);
    }

    private static Dictionary<string, PackageManifest> Packages(TestEnv t) => t.C.Store.GetPackages().ToDictionary(p => p.PackageId, StringComparer.Ordinal);

    [Fact]
    public void The_question_lists_the_profiles_on_the_old_version_with_the_selected_one_first()
    {
        using var t = new TestEnv();
        var (old, _, street, _, _, _) = Profiles(t);

        var choices = ProfileUpdates.UpdateChoices(t.C.Profiles, street, [old.PackageId], Packages(t));

        // Empty has nothing of the mod and Mods off is no profile to update; a mod that is off still counts
        Assert.Equal(new[] { t.C.Store.GetProfile(street)!.Name, "Night", "Photo" }, choices.Select(p => p.Name));
    }

    [Fact]
    public void There_is_nothing_to_ask_when_only_the_selected_profile_uses_the_old_version()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo, night, _) = Profiles(t);
        t.C.ReplaceVersionIn(old.PackageId, neu.PackageId, [photo, night]);

        Assert.Empty(ProfileUpdates.UpdateChoices(t.C.Profiles, street, [old.PackageId], Packages(t)));
    }

    [Fact]
    public void There_is_nothing_to_ask_in_a_profile_that_does_not_use_the_old_version()
    {
        using var t = new TestEnv();
        var (old, _, _, _, _, empty) = Profiles(t);

        Assert.Empty(ProfileUpdates.UpdateChoices(t.C.Profiles, empty, [old.PackageId], Packages(t)));
    }

    [Fact]
    public void A_run_of_updates_lists_a_profile_that_uses_any_of_the_old_versions()
    {
        using var t = new TestEnv();
        var (old, _, street, _, night, _) = Profiles(t);
        var second = t.ImportZip("Second", ("archive/pc/mod/second.archive", "s"));
        t.C.UpdateSelected(p => p.WithEntry(second.PackageId, true));

        var choices = ProfileUpdates.UpdateChoices(t.C.Profiles, street, [second.PackageId, old.PackageId], Packages(t));

        Assert.Equal(3, choices.Count);
        Assert.Equal(street, choices[0].Id);
        Assert.Contains(choices, p => p.Id == night);
    }

    [Fact]
    public void Only_the_ticked_profiles_change_and_the_others_keep_the_old_version()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo, night, empty) = Profiles(t);
        var photoBefore = t.C.Store.GetProfile(photo)!;
        var emptyBefore = t.C.Store.GetProfile(empty)!;

        t.C.ReplaceVersionIn(old.PackageId, neu.PackageId, [street, night]);

        foreach (var id in new[] { street, night })
        {
            var p = t.C.Store.GetProfile(id)!;
            Assert.DoesNotContain(p.Entries, e => e.PackageId == old.PackageId);
            Assert.True(p.IsEnabled(neu.PackageId));
        }
        Assert.Equal(photoBefore.Entries, t.C.Store.GetProfile(photo)!.Entries);
        Assert.Equal(emptyBefore.Entries, t.C.Store.GetProfile(empty)!.Entries);
        // the old version is still Photo's, so it stays and the collection waits for the last profile
        Assert.Equal(new[] { "Photo" }, t.C.ProfilesUsing(old.PackageId));
        Assert.Equal(old.PackageId, t.C.Collections().Single().PackageOf["file:11"]);
    }

    [Fact]
    public void Ticking_every_profile_frees_the_old_version_and_moves_the_collection()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo, night, _) = Profiles(t);

        t.C.ReplaceVersionIn(old.PackageId, neu.PackageId, [street, photo, night]);

        Assert.Empty(t.C.ProfilesUsing(old.PackageId));
        Assert.False(t.C.Store.GetProfile(photo)!.IsEnabled(neu.PackageId)); // it was off there
        Assert.Contains(t.C.Store.GetProfile(photo)!.Entries, e => e.PackageId == neu.PackageId);
        Assert.Equal(neu.PackageId, t.C.Collections().Single().PackageOf["file:11"]);
    }

    [Fact]
    public void The_selected_profile_can_stay_on_the_old_version_while_another_is_updated()
    {
        using var t = new TestEnv();
        var (old, neu, street, photo, night, _) = Profiles(t);

        t.C.ReplaceVersionIn(old.PackageId, neu.PackageId, [night]);

        Assert.True(t.C.Store.GetProfile(street)!.IsEnabled(old.PackageId));
        Assert.DoesNotContain(t.C.Store.GetProfile(street)!.Entries, e => e.PackageId == neu.PackageId);
        Assert.True(t.C.Store.GetProfile(night)!.IsEnabled(neu.PackageId));
        Assert.Equal(2, t.C.ProfilesUsing(old.PackageId).Count);
        Assert.Contains("Photo", t.C.ProfilesUsing(old.PackageId));
        Assert.Contains(t.C.Store.GetProfile(photo)!.Entries, e => e.PackageId == old.PackageId);
    }

    [Fact]
    public void An_unknown_profile_among_the_ticked_ones_is_refused_and_nothing_changes()
    {
        using var t = new TestEnv();
        var (old, neu, street, _, night, _) = Profiles(t);

        Assert.Throws<InvalidOperationException>(() => t.C.ReplaceVersionIn(old.PackageId, neu.PackageId, [night, "p-missing"]));

        Assert.True(t.C.Store.GetProfile(street)!.IsEnabled(old.PackageId));
        Assert.True(t.C.Store.GetProfile(night)!.IsEnabled(old.PackageId));
    }
}
