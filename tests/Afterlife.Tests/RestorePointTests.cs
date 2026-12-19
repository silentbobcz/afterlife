using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class RestorePointTests
{
    private const string PathA = "archive/pc/mod/a.archive";
    private const string PathB = "archive/pc/mod/b.archive";

    private static (PackageManifest A, PackageManifest B) Applied(TestEnv t)
    {
        var a = t.ImportZip("A", (PathA, "first"));
        var b = t.ImportZip("B", (PathB, "second"));
        t.C.UpdateSelected(p => p.WithEntry(a.PackageId, true).WithEntry(b.PackageId, false)
            .WithWinner(PathA.ToUpperInvariant(), a.PackageId).WithOverride(a.PackageId, "optional")
            .WithRemoval("removed") with { LockedModIds = [a.ModId] });
        t.C.Reorder(t.C.SelectedProfile.Id, [b.PackageId, a.PackageId]);
        t.ApplyOk();
        return (a, b);
    }

    [Fact]
    public void Restart_and_replacement_leave_an_exact_copy_available_without_changing_the_game()
    {
        using var t = new TestEnv();
        var (a, b) = Applied(t);
        var original = t.C.SelectedProfile;
        var point = RestorePoints.Save(t.C, "Played");
        var newer = t.C.Import(new ImportRequest(t.Zip("newer", (PathA, "third")), "A", "2", ExistingModId: a.ModId)).Package!;
        t.C.UpdateSelected(p => p with { LockedModIds = [], Revision = p.Revision + 1 });
        t.C.ReplaceVersion(a.PackageId, newer.PackageId);
        Assert.True(t.C.SelectedProfile.IsEnabled(newer.PackageId));
        t.C.SetEnabled(b.PackageId, true);
        t.ApplyOk();
        t.Restart();
        var game = t.Tree();
        var before = t.C.SelectedProfile;
        var saved = Assert.Single(RestorePoints.List(t.C.Store));
        Assert.Equal(point.Id, saved.Id);
        Assert.Equal("3.0.88.46235", saved.Build?.FileVersion);
        Assert.Equal("1.0", saved.Packages.Single(p => p.PackageId == a.PackageId).Version);
        var review = RestorePoints.Review(t.C, saved.Profile, saved);
        Assert.Empty(review.Problems);
        Assert.True(review.FileChanges > 0);
        var copy = RestorePoints.CreateCopy(t.C, review, "Recovered");
        Assert.Equal(Json.Serialize(original with { Id = copy.Id, Name = copy.Name, Revision = 1 }), Json.Serialize(t.C.SelectedProfile));
        Assert.Equal(Json.Serialize(before), Json.Serialize(t.C.Store.GetProfile(before.Id)));
        Assert.True(RestorePoints.KeepsOrder(t.C.Store, copy));
        Assert.False(RestorePoints.KeepsOrder(t.C.Store, copy.WithoutEntry(a.PackageId)));
        Assert.Equal(game, t.Tree());
        t.ApplyOk();
        Assert.Equal("first", t.Read(PathA));
        Assert.Null(t.Read(PathB));
    }

    [Fact]
    public void Removing_the_original_profile_does_not_remove_its_restore_point()
    {
        using var t = new TestEnv();
        var (a, b) = Applied(t);
        var point = RestorePoints.Save(t.C, "Before");
        t.C.SelectProfile(ProfileState.ModsOffId);
        t.ApplyOk();
        t.C.DeleteProfile(point.Profile.Id);
        t.Restart();
        Assert.True(RestorePoints.Protects(t.C.Store, b.PackageId));
        var restored = RestorePoints.CreateCopy(t.C, RestorePoints.Review(t.C, point.Profile, point), "New");
        Assert.True(restored.IsEnabled(a.PackageId));
        Assert.False(restored.IsEnabled(b.PackageId));
        Assert.Null(t.Read(PathA));
    }

    [Fact]
    public void Protection_survives_every_delete_route_and_counts_shared_bytes_once()
    {
        using var t = new TestEnv();
        var (a, b) = Applied(t);
        var one = RestorePoints.Save(t.C, "one");
        var two = RestorePoints.Save(t.C, "two");
        var ids = new[] { a.PackageId, b.PackageId };
        Assert.Equal(a.Files.Concat(b.Files).Sum(f => f.Size), RestorePoints.RetainedBytes(RestorePoints.List(t.C.Store)));
        var before = Json.Serialize(t.C.SelectedProfile);
        var tree = t.Tree();
        Assert.Equal(2, t.C.DeleteEverywhere(ids).Kept.Count);
        Assert.Equal(2, t.C.DeleteFromLibrary(ids).Kept.Count);
        Assert.Throws<InvalidOperationException>(() => t.C.RemoveFromLibrary(b.PackageId));
        Assert.Equal(tree, t.Tree());
        Assert.Equal(before, Json.Serialize(t.C.SelectedProfile));
        t.C.RemoveFromProfile(t.C.SelectedProfile.Id, [b.PackageId]);
        Assert.Throws<InvalidOperationException>(() => t.C.Packages.Delete(b.PackageId));
        RestorePoints.Forget(t.C.Store, one.Id);
        Assert.True(RestorePoints.Protects(t.C.Store, b.PackageId));
        RestorePoints.Forget(t.C.Store, two.Id);
        Assert.False(RestorePoints.Protects(t.C.Store, b.PackageId));
        t.C.RemoveFromLibrary(b.PackageId);
        Assert.Null(t.C.Store.GetPackage(b.PackageId));
    }

    [Fact]
    public void Crash_hunter_protection_does_not_prevent_deleting_an_unrelated_package()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (PathA, "first"));
        var b = t.ImportZip("B", (PathB, "second"));
        t.C.Store.SetMeta("hunter.protected", Json.Serialize(new[] { a.PackageId }));
        var result = t.C.DeleteEverywhere([a.PackageId, b.PackageId]);
        Assert.Single(result.Kept);
        Assert.Single(result.Deleted);
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));
        Assert.Null(t.C.Store.GetPackage(b.PackageId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Missing_or_same_size_damaged_disabled_version_stops_restore(bool missing)
    {
        using var t = new TestEnv();
        var (_, b) = Applied(t);
        var saved = RestorePoints.Save(t.C, "Good");
        var file = t.C.Library.PackageFile(b.PackageId, b.Files[0].StoredPath);
        File.SetAttributes(file, FileAttributes.Normal);
        if (missing) File.Delete(file);
        else File.WriteAllText(file, "broken");
        var profiles = t.C.Profiles.Count;
        var review = RestorePoints.Review(t.C, saved.Profile, saved);
        Assert.Contains(review.Problems, p => p.Contains(PathB));
        Assert.Throws<InvalidOperationException>(() => RestorePoints.CreateCopy(t.C, review, "Bad"));
        Assert.Equal(profiles, t.C.Profiles.Count);
        Assert.Throws<InvalidOperationException>(() => RestorePoints.Save(t.C, "Bad"));
    }

    [Fact]
    public void Pending_changes_cannot_be_marked_as_played_and_a_game_update_warns_before_restore()
    {
        using var t = new TestEnv();
        var (_, b) = Applied(t);
        var saved = RestorePoints.Save(t.C, "Played");
        t.C.SetEnabled(b.PackageId, true);
        Assert.Throws<InvalidOperationException>(() => RestorePoints.Save(t.C, "Pending"));
        t.Write("bin/x64/Cyberpunk2077.exe", "changed game build");
        var review = RestorePoints.Review(t.C, saved.Profile, saved);
        Assert.Contains(review.Warnings, w => w.Contains("compatibility"));
        Assert.Single(RestorePoints.List(t.C.Store));
    }

    [Fact]
    public void Selecting_one_mod_keeps_other_choices_and_never_touches_either_original()
    {
        using var t = new TestEnv();
        var (a, b) = Applied(t);
        var current = t.C.SelectedProfile;
        var source = t.C.CreateProfile("Other", current.Id);
        source = source.WithEntry(a.PackageId, false).WithEntry(b.PackageId, true)
            .WithArchiveOrder(ArchiveOrderSettings.Default) with { PathWinners = new Dictionary<string, string>(), Overrides = [], LockedModIds = [] };
        t.C.Store.SaveProfile(source);
        var compare = new ProfileComparison(current, source, t.C.Store.GetPackages());
        var mod = compare.Changes.Single(g => g.Label == "B");
        var target = compare.Transfer(new HashSet<string> { mod.Key });
        Assert.True(target.IsEnabled(a.PackageId));
        Assert.True(target.IsEnabled(b.PackageId));
        Assert.True(target.IsLocked(a.ModId));
        Assert.True(target.ArchiveOrder.Custom);
        Assert.Single(target.Overrides);
        Assert.Single(target.PathWinners);
        var copy = RestorePoints.CreateCopy(t.C, RestorePoints.Review(t.C, target), "Copy");
        Assert.NotEqual(current.Id, copy.Id);
        Assert.Equal(Json.Serialize(current), Json.Serialize(t.C.Store.GetProfile(current.Id)));
        Assert.Equal(Json.Serialize(source), Json.Serialize(t.C.Store.GetProfile(source.Id)));
        Assert.Null(t.Read(PathB));
        var everything = compare.Transfer(compare.Changes.Select(x => x.Key).ToHashSet());
        Assert.Empty(new ProfileComparison(source, everything, t.C.Store.GetPackages()).Changes);
    }

    [Fact]
    public void Transfer_shows_new_requirements_and_keeps_source_order_when_every_version_changes()
    {
        using var t = new TestEnv();
        var (a, b) = Applied(t);
        var a2 = a with { PackageId = "a2", Version = "2", Requirements = [new RequirementSpec("needed", true, "source", "test")] };
        var b2 = b with { PackageId = "b2", Version = "2" };
        var current = ProfileState.Create("one", "One").WithEntry(a.PackageId, true).WithEntry(b.PackageId, true);
        var source = ProfileState.Create("two", "Two").WithEntry(b2.PackageId, true).WithEntry(a2.PackageId, true);
        var comparison = new ProfileComparison(current, source, [a, b, a2, b2]);
        Assert.Contains(comparison.Changes.SelectMany(g => g.Lines), line => line.Contains("now requires needed"));
        var result = comparison.Transfer(comparison.Changes.Select(g => g.Key).ToHashSet());
        Assert.Equal(source.Entries, result.Entries);
    }

    [Fact]
    public void A_version_switch_carries_order_and_refuses_winners_for_an_omitted_version()
    {
        using var t = new TestEnv();
        var (a, b) = Applied(t);
        var current = t.C.SelectedProfile;
        var next = t.C.Import(new ImportRequest(t.Zip("new", ("archive/pc/mod/new.archive", "new")), "A", "2", ExistingModId: a.ModId)).Package!;
        var source = t.C.CreateProfile("New", current.Id);
        t.C.ReplaceVersion(a.PackageId, next.PackageId, source.Id);
        Assert.True(t.C.Store.GetProfile(source.Id)!.IsEnabled(a.PackageId));
        t.C.Store.SaveProfile(source with { LockedModIds = [], Revision = source.Revision + 1 });
        t.C.ReplaceVersion(a.PackageId, next.PackageId, source.Id);
        Assert.True(t.C.Store.GetProfile(source.Id)!.IsEnabled(next.PackageId));
        Assert.True(t.C.SelectedProfile.IsLocked(a.ModId));
        source = t.C.Reorder(source.Id, [next.PackageId, b.PackageId]);
        var comparison = new ProfileComparison(current, source, t.C.Store.GetPackages());
        var winners = comparison.Changes.Single(g => g.Label == "Conflict winners");
        Assert.Throws<InvalidOperationException>(() => comparison.Transfer(new HashSet<string> { winners.Key }));
        var copy = comparison.Transfer(comparison.Changes.Select(g => g.Key).ToHashSet());
        Assert.Equal("new.archive", copy.ArchiveOrder.Order[0]);
        Assert.Equal(next.PackageId, Assert.Single(copy.PathWinners).Value);
        Assert.Equal(next.PackageId, Assert.Single(copy.Overrides).PackageId);
        Assert.Empty(new ProfileComparison(copy, source, t.C.Store.GetPackages()).Changes);
    }
}
