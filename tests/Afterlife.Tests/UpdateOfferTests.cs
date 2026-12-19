using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>Which version of a mod an update is offered for, per profile, and the on/off state of a downloaded update.</summary>
public class UpdateOfferTests
{
    private const string Page = "4885";

    /// <summary>The next version of a mod, downloaded from its Nexus page; without <paramref name="fileId"/> it came from a file.</summary>
    private static PackageManifest Version(TestEnv t, string version, string? fileId, string? modId = null)
    {
        var r = t.C.Import(new ImportRequest(t.Zip("Mod-" + version, ("archive/pc/mod/mod.archive", version)), "Mod", version,
            ExistingModId: modId, NexusModId: Page, NexusFileId: fileId));
        Assert.True(r.Succeeded, string.Join("; ", r.Analysis.Problems));
        return r.Package!;
    }

    /// <summary>Street (selected) and Photo both have version 1.0 (Nexus file 10), off in Photo.</summary>
    private static (PackageManifest V1, string Street, string Photo) TwoProfiles(TestEnv t)
    {
        var v1 = Version(t, "1.0", "10");
        t.C.SetEnabled(v1.PackageId, true);
        var street = t.C.SelectedProfile.Id;
        var photo = t.C.CreateProfile("Photo", street).Id;
        t.C.SetEnabledMany(photo, [v1.PackageId], false);
        t.C.SelectProfile(street);
        return (v1, street, photo);
    }

    private static Dictionary<string, PackageManifest> Packages(TestEnv t) => t.C.Store.GetPackages().ToDictionary(p => p.PackageId);

    private static Dictionary<string, NexusUpdate?> Offers(TestEnv t, PackageManifest older, PackageManifest newer) =>
        ProfileUpdates.Offers(t.C.Profiles, older, newer, Packages(t), DateTimeOffset.UtcNow).ToDictionary(x => x.PackageId, x => x.Offer);

    /// <summary>What the window does with an update of one profile: replace, then store what the offers become.</summary>
    private static void Update(TestEnv t, PackageManifest older, PackageManifest newer, string profileId)
    {
        t.C.ReplaceVersion(older.PackageId, newer.PackageId, profileId);
        foreach (var (id, offer) in Offers(t, older, newer)) NexusUpdates.Save(t.C.Store, id, offer, DateTimeOffset.UtcNow);
    }

    private static NexusUpdate? Badge(TestEnv t, string profileId, PackageManifest p)
    {
        t.C.SelectProfile(profileId);
        return OverviewBuilder.Build(t.C).Mods.Single(m => m.Package.PackageId == p.PackageId).Update;
    }

    [Fact]
    public void A_lock_hides_the_offer_only_for_its_profile_and_unlocking_restores_it()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        NexusUpdates.Save(t.C.Store, v1.PackageId, new NexusUpdate(Page, "20", "2.0", "Mod", true, DateTimeOffset.UtcNow), DateTimeOffset.UtcNow);
        var before = t.C.Store.GetProfile(street)!;
        t.C.Store.SaveProfile(before with { LockedModIds = [v1.ModId] });
        Assert.Null(Badge(t, street, v1));
        Assert.Equal("20", Badge(t, photo, v1)?.FileId);
        t.C.Store.SaveProfile(before);
        Assert.Equal("20", Badge(t, street, v1)?.FileId);
    }

    [Fact]
    public void After_an_update_in_one_profile_only_the_other_profile_shows_the_update()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        NexusUpdates.Save(t.C.Store, v1.PackageId, new NexusUpdate(Page, "20", "2.0", "Mod", true, DateTimeOffset.UtcNow), DateTimeOffset.UtcNow);
        Assert.Equal("20", Badge(t, street, v1)?.FileId);
        Assert.Equal("20", Badge(t, photo, v1)?.FileId);

        var v2 = Version(t, "2.0", "20", v1.ModId);
        Update(t, v1, v2, street);

        Assert.Null(Badge(t, street, v1));
        Assert.Null(Badge(t, street, v2));
        Assert.Equal("20", Badge(t, photo, v1)?.FileId); // off in Photo, and still its version
        Assert.Equal("20", Badge(t, ProfileState.ModsOffId, v1)?.FileId);

        Update(t, v1, v2, photo);
        Assert.Null(Badge(t, photo, v1));
        Assert.Null(NexusUpdates.Load(t.C.Store, v1.PackageId));
    }

    [Fact]
    public void A_newer_update_of_the_version_in_use_is_shown_and_not_the_one_of_the_version_left_aside()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        var v2 = Version(t, "2.0", "20", v1.ModId);
        Update(t, v1, v2, street);
        NexusUpdates.Save(t.C.Store, v2.PackageId, new NexusUpdate(Page, "30", "3.0", "Mod", true, DateTimeOffset.UtcNow), DateTimeOffset.UtcNow);

        Assert.Equal("30", Badge(t, street, v2)?.FileId);
        Assert.Null(Badge(t, street, v1));
        Assert.Null(Badge(t, photo, v2));
        Assert.Equal("20", Badge(t, photo, v1)?.FileId);

        // two versions on in one profile: both are its versions, each keeps its own offer
        t.C.SetEnabledMany(street, [v1.PackageId], true);
        Assert.Equal("30", Badge(t, street, v2)?.FileId);
        Assert.Equal("20", Badge(t, street, v1)?.FileId);

        // removed from the profile: it uses neither, nothing is hidden because of another version
        t.C.RemoveFromProfile(street, [v1.PackageId]);
        Assert.Empty(ProfileUpdates.OtherVersions(t.C.Store.GetProfile(street)!, Packages(t)));
        Assert.Equal(new[] { v2.PackageId }, ProfileUpdates.OtherVersions(t.C.Store.GetProfile(photo)!, Packages(t)).ToArray());
    }

    [Fact]
    public void Two_updates_in_one_profile_point_the_version_of_the_other_profile_at_the_last_one()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        var v2 = Version(t, "2.0", "20", v1.ModId);
        Update(t, v1, v2, street);
        Assert.Equal("20", NexusUpdates.Load(t.C.Store, v1.PackageId)?.FileId);

        var v3 = Version(t, "3.0", "30", v1.ModId);
        Update(t, v2, v3, street); // version 2.0 is still in the library here, it is deleted after the apply
        t.ApplyOk();
        var (deleted, _) = t.C.DeleteFromLibrary([v2.PackageId]);

        Assert.Single(deleted);
        Assert.Equal("30", NexusUpdates.Load(t.C.Store, v1.PackageId)?.FileId);
        Assert.Equal("3.0", Badge(t, photo, v1)?.Version);
        Assert.Null(Badge(t, street, v1));
    }

    [Fact]
    public void A_new_version_without_a_nexus_file_ends_the_offers_of_the_older_ones()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        var v2 = Version(t, "2.0", "20", v1.ModId);
        Update(t, v1, v2, street);
        var v3 = Version(t, "3.0", null, v1.ModId);

        t.C.ReplaceVersion(v2.PackageId, v3.PackageId, street);
        var offers = Offers(t, v2, v3);

        Assert.Null(offers[v1.PackageId]);
        Assert.Null(offers[v2.PackageId]);
        Assert.False(offers.ContainsKey(v3.PackageId));
        Update(t, v2, v3, street);
        Assert.Null(Badge(t, photo, v1));
    }

    [Fact]
    public void The_newest_version_is_told_by_the_nexus_file_before_the_time_of_the_import()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        var v3 = Version(t, "3.0", "30", v1.ModId);
        var v2 = Version(t, "2.0", "9999999", v1.ModId) with { NexusFileId = "20" }; // an older file, downloaded last
        Assert.Equal(v3.PackageId, ProfileUpdates.Newest([v1, v3, v2])!.PackageId);
        Assert.Equal(v3.PackageId, ProfileUpdates.Newest([v2, v1, v3])!.PackageId);
        var day = DateTimeOffset.UtcNow.AddDays(1);
        Assert.Equal(v2.PackageId, ProfileUpdates.Newest([v1, v3, v2 with { NexusFileId = null, ImportedAt = day }])!.PackageId);
        Assert.Equal(v3.PackageId, ProfileUpdates.Newest([v1, v3, v2 with { NexusFileId = null, ImportedAt = day.AddDays(-9) }])!.PackageId);
        Assert.Null(ProfileUpdates.Newest([]));

        // Photo goes on with 1.0, Street takes 2.0 although 3.0 is in the library: both are offered 3.0
        t.C.ReplaceVersion(v1.PackageId, v2.PackageId, street);
        var packages = Packages(t);
        packages[v2.PackageId] = v2;
        var offers = ProfileUpdates.Offers(t.C.Profiles, v1, v2, packages, day).ToDictionary(x => x.PackageId, x => x.Offer);
        Assert.Equal("30", offers[v1.PackageId]?.FileId);
        Assert.Equal("30", offers[v2.PackageId]?.FileId);
        Assert.False(offers.ContainsKey(v3.PackageId));
    }

    [Fact]
    public void A_profile_that_goes_back_to_an_older_version_is_offered_the_newest_one_in_the_library()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        var v2 = Version(t, "2.0", "20", v1.ModId);
        Update(t, v1, v2, street);
        Update(t, v1, v2, photo);
        Assert.Null(NexusUpdates.Load(t.C.Store, v1.PackageId));

        t.C.UseVersion(street, v1.PackageId);
        Assert.Equal("20", Offers(t, v1, v2)[v1.PackageId]?.FileId);
        // the same when the older version came from a file again, later than the newer one
        var packages = Packages(t);
        var again = v1 with { NexusFileId = null, ImportedAt = DateTimeOffset.UtcNow.AddDays(1) };
        packages[v1.PackageId] = again;
        var offers = ProfileUpdates.Offers(t.C.Profiles, again, v2, packages, DateTimeOffset.UtcNow);
        Assert.Equal("20", Assert.Single(offers).Offer?.FileId);

        // an older file put in place of a newer one that another profile still uses: that profile is not offered the older one
        offers = ProfileUpdates.Offers(t.C.Profiles, v2, v1, Packages(t), DateTimeOffset.UtcNow);
        var only = Assert.Single(offers);
        Assert.Equal(v1.PackageId, only.PackageId);
        Assert.Equal("20", only.Offer?.FileId);
    }

    [Fact]
    public void Versions_used_side_by_side_keep_their_own_offers()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        t.C.RemoveFromProfile(photo, [v1.PackageId]);
        var v2 = Version(t, "2.0", "20", v1.ModId);
        t.C.SetEnabledMany(street, [v2.PackageId], true);
        var v3 = Version(t, "3.0", "30", v1.ModId);

        t.C.ReplaceVersion(v2.PackageId, v3.PackageId, street);
        var offers = Offers(t, v2, v3);

        Assert.Equal(new[] { v2.PackageId }, offers.Keys.ToArray());
        Assert.Null(offers[v2.PackageId]);
        Assert.Contains(v1.ModId, t.C.Store.GetProfile(photo)!.RemovedMods); // an update does not bring a removed mod back
    }

    [Fact]
    public void Choosing_a_version_offers_the_update_by_age_in_both_directions()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        var v2 = Version(t, "2.0", "20", v1.ModId);
        Update(t, v1, v2, street);
        Update(t, v1, v2, photo);
        Assert.Null(Badge(t, street, v1));

        // back to the older version: the newer one is on offer again, without a download
        var back = Choose(t, street, v1)!;
        Assert.Equal((v2.PackageId, v1.PackageId, v2.PackageId), (back.Previous.PackageId, back.Older.PackageId, back.Newer.PackageId));
        Assert.Equal("20", Badge(t, street, v1)?.FileId);
        Assert.Null(Badge(t, photo, v2)); // the newest version has nothing on offer

        // and forward: nobody uses the older version, its offer is over
        var forward = Choose(t, street, v2)!;
        Assert.Equal((v1.PackageId, v1.PackageId, v2.PackageId), (forward.Previous.PackageId, forward.Older.PackageId, forward.Newer.PackageId));
        Assert.Null(Badge(t, street, v1));
        Assert.Null(Badge(t, street, v2));
    }

    [Fact]
    public void Choosing_a_version_in_a_profile_without_the_mod_changes_no_offer()
    {
        using var t = new TestEnv();
        var (v1, street, _) = TwoProfiles(t);
        var v2 = Version(t, "2.0", "20", v1.ModId);
        Update(t, v1, v2, street);
        var empty = t.C.CreateProfile("Empty").Id;

        Assert.Null(Choose(t, empty, v2));
        Assert.Contains(t.C.Store.GetProfile(empty)!.Entries, e => e.PackageId == v2.PackageId && !e.Enabled);
        Assert.Equal("20", NexusUpdates.Load(t.C.Store, v1.PackageId)?.FileId); // Photo still uses 1.0
        // a version that is on already is no choice either
        Assert.Null(VersionChoice.Of(t.C.Store.GetProfile(street)!, v2, Packages(t)));
    }

    /// <summary>What the window does when a version is chosen in MOD DETAILS.</summary>
    private static VersionChoice? Choose(TestEnv t, string profileId, PackageManifest chosen)
    {
        var choice = VersionChoice.Of(t.C.Store.GetProfile(profileId)!, chosen, Packages(t));
        t.C.UseVersion(profileId, chosen.PackageId);
        if (choice is not null)
            foreach (var (id, offer) in Offers(t, choice.Older, choice.Newer)) NexusUpdates.Save(t.C.Store, id, offer, DateTimeOffset.UtcNow);
        return choice;
    }

    [Fact]
    public void A_downloaded_update_takes_the_state_of_the_old_version_and_a_new_mod_is_switched_on()
    {
        using var t = new TestEnv();
        var (v1, street, photo) = TwoProfiles(t);
        var v2 = Version(t, "2.0", "20", v1.ModId);
        var s = t.C.Store.GetProfile(street)!;
        var ph = t.C.Store.GetProfile(photo)!;
        var empty = t.C.CreateProfile("Empty");
        var packages = Packages(t);

        // on or off, the profile has the old version: the new one is not switched on by its import
        foreach (var asked in new[] { true, false })
        {
            Assert.False(ProfileUpdates.SwitchOnArrival(s, v1, asked, packages));
            Assert.False(ProfileUpdates.SwitchOnArrival(ph, v1, asked, packages));
            Assert.True(ProfileUpdates.SwitchOnArrival(ph, null, asked, packages));
        }
        // a profile without any version of the mod: UPDATE does not add it, a file the user brings does
        Assert.False(ProfileUpdates.SwitchOnArrival(empty, v1, asked: true, packages));
        Assert.True(ProfileUpdates.SwitchOnArrival(empty, v1, asked: false, packages));

        // and the replace that follows gives it the state of the old version in each profile
        t.C.ReplaceVersion(v1.PackageId, v2.PackageId);
        Assert.True(t.C.Store.GetProfile(street)!.IsEnabled(v2.PackageId));
        ph = t.C.Store.GetProfile(photo)!;
        Assert.Contains(ph.Entries, e => e.PackageId == v2.PackageId);
        Assert.False(ph.IsEnabled(v2.PackageId));
        Assert.DoesNotContain(t.C.Store.GetProfile(empty.Id)!.Entries, e => e.PackageId == v2.PackageId);
    }
}
