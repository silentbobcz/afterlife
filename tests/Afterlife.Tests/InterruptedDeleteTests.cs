using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>
/// A delete that stops half-way or is refused: the mod's record, its folder and its place in the profiles stay in step.
/// </summary>
public class InterruptedDeleteTests
{
    private const string FileA = "archive/pc/mod/a.archive";
    private const string FileB = "archive/pc/mod/b.archive";
    private const string FileC = "archive/pc/mod/c.archive";

    /// <summary>Every profile with its entries in order, on (+) or off (-): one text to compare before and after.</summary>
    private static string Entries(TestEnv t) =>
        string.Join(" | ", t.C.Store.GetProfiles().Select(p =>
            p.Id + ": " + string.Join(",", p.Entries.Select(e => e.PackageId + (e.Enabled ? "+" : "-")))));

    /// <summary>A, B and C in two profiles, with A in the middle of both; A is on only where <paramref name="aOn"/> says.</summary>
    private static (PackageManifest A, PackageManifest B, PackageManifest C) ThreeMods(TestEnv t, bool aOn)
    {
        var a = t.ImportZip("A", (FileA, "a"));
        var b = t.ImportZip("B", (FileB, "b"));
        var c = t.ImportZip("C", (FileC, "c"));
        t.C.UpdateSelected(p => p.WithEntry(b.PackageId, true).WithEntry(a.PackageId, aOn).WithEntry(c.PackageId, true));
        var photo = t.C.CreateProfile("Photo");
        t.C.Store.SaveProfile(t.C.Store.GetProfile(photo.Id)!.WithEntry(c.PackageId, false).WithEntry(a.PackageId, false).WithEntry(b.PackageId, true));
        return (a, b, c);
    }

    private static void Refuse(string from, string to) => throw new IOException("held by another program");

    // ---------- a delete cut short between the rename and the record ----------

    [Fact]
    public void A_library_with_a_record_and_only_the_deleting_folder_opens_with_the_mod_whole()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        var root = t.C.Library.PackageRoot(a.PackageId);
        var doomed = t.C.Library.DeletingRoot(a.PackageId);
        Directory.Move(root, doomed);

        t.Restart();

        Assert.True(Directory.Exists(root));
        Assert.False(Directory.Exists(doomed));
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));
        Assert.Equal("a", File.ReadAllText(t.C.Library.PackageFile(a.PackageId, a.Files[0].StoredPath)));
        // whole: it can go into the game like any other mod
        t.C.SetEnabled(a.PackageId, true);
        t.ApplyOk();
        Assert.Equal("a", t.Read(FileA));
    }

    [Fact]
    public void With_both_folders_the_package_folder_is_kept_and_the_deleting_one_is_a_leftover()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        var doomed = t.C.Library.DeletingRoot(a.PackageId);
        var stale = Path.Combine(doomed, "files", "archive", "pc", "mod", "a.archive");
        Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
        File.WriteAllText(stale, "stale copy");

        t.Restart();

        Assert.Equal("a", File.ReadAllText(t.C.Library.PackageFile(a.PackageId, a.Files[0].StoredPath)));
        Assert.Equal("stale copy", File.ReadAllText(stale));
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));

        // the library check offers the deleting folder, and only that one
        var left = LibraryPaths.DeletingPrefix + a.PackageId;
        Assert.Equal(left, Assert.Single(LibraryLeftoversTests.Later(t).Find()).Id);
        Assert.Equal(left, Assert.Single(LibraryLeftoversTests.Later(t).Delete(new[] { left }).Deleted).Id);
        Assert.False(Directory.Exists(doomed));
        Assert.True(File.Exists(t.C.Library.PackageFile(a.PackageId, a.Files[0].StoredPath)));
    }

    [Fact]
    public void A_deleting_folder_without_a_record_is_not_brought_back()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        t.ImportZip("B", (FileB, "b"));
        var stubborn = new PackageLibrary(t.C.Library, t.C.Store) { DeleteTree = _ => throw new IOException("held by another program") };
        stubborn.Delete(a.PackageId);
        Assert.True(Directory.Exists(t.C.Library.DeletingRoot(a.PackageId)));

        t.Restart();

        Assert.Null(t.C.Store.GetPackage(a.PackageId));
        Assert.False(Directory.Exists(t.C.Library.PackageRoot(a.PackageId)));
        Assert.True(Directory.Exists(t.C.Library.DeletingRoot(a.PackageId)));
    }

    // ---------- a delete refused after the profiles were changed ----------

    [Fact]
    public void Remove_from_library_with_a_folder_that_refuses_the_rename_keeps_every_entry_and_the_record()
    {
        using var t = new TestEnv();
        var (a, _, _) = ThreeMods(t, aOn: false);
        var before = Entries(t);
        t.C.Packages.MoveFolder = Refuse;

        var refused = Assert.Throws<IOException>(() => t.C.RemoveFromLibrary(a.PackageId));

        Assert.Equal(PackageLibrary.FolderInUse, refused.Message);
        Assert.Equal(before, Entries(t));
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));
        Assert.True(File.Exists(t.C.Library.PackageFile(a.PackageId, a.Files[0].StoredPath)));
        Assert.False(Directory.Exists(t.C.Library.DeletingRoot(a.PackageId)));

        // once the folder is free the same delete goes through
        t.C.Packages.MoveFolder = Directory.Move;
        t.C.RemoveFromLibrary(a.PackageId);
        Assert.Null(t.C.Store.GetPackage(a.PackageId));
        Assert.DoesNotContain(a.PackageId, Entries(t));
    }

    [Fact]
    public void Remove_from_library_with_a_file_held_open_keeps_every_entry_when_the_folder_refuses()
    {
        // a real handle: on Windows it refuses the rename, elsewhere the rename goes through and the mod is deleted
        using var t = new TestEnv();
        var (a, _, _) = ThreeMods(t, aOn: false);
        var before = Entries(t);

        using (new FileStream(t.C.Library.PackageFile(a.PackageId, a.Files[0].StoredPath), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { t.C.RemoveFromLibrary(a.PackageId); }
            catch (IOException) { }
        }

        if (t.C.Store.GetPackage(a.PackageId) is not null) Assert.Equal(before, Entries(t));
        else Assert.DoesNotContain(a.PackageId, Entries(t));
    }

    [Fact]
    public void Remove_from_library_of_a_mod_still_in_the_game_keeps_every_entry()
    {
        using var t = new TestEnv();
        var (a, _, _) = ThreeMods(t, aOn: true);
        t.ApplyOk();
        t.C.SetEnabled(a.PackageId, false); // off everywhere, but its files are in the game until the next apply
        var before = Entries(t);

        Assert.Throws<InvalidOperationException>(() => t.C.RemoveFromLibrary(a.PackageId));

        Assert.Equal(before, Entries(t));
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));
    }

    [Fact]
    public void Delete_from_library_with_a_folder_in_use_keeps_the_mod_in_its_place()
    {
        using var t = new TestEnv();
        var (a, b, _) = ThreeMods(t, aOn: true);
        var before = Entries(t);
        t.C.Packages.MoveFolder = (from, to) =>
        {
            if (from.Contains(a.PackageId)) Refuse(from, to);
            Directory.Move(from, to);
        };

        var (deleted, kept) = t.C.DeleteFromLibrary([a.PackageId, b.PackageId]);

        Assert.Equal("B", Assert.Single(deleted));
        Assert.Equal("A", Assert.Single(kept).Name);
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));
        Assert.Null(t.C.Store.GetPackage(b.PackageId));
        // A is where it was, on where it was on; B is gone from every profile
        Assert.Equal(before.Replace(b.PackageId + "+,", "").Replace("," + b.PackageId + "+", ""), Entries(t));
    }

    [Fact]
    public void Delete_everywhere_with_a_folder_in_use_changes_nothing_for_that_mod()
    {
        using var t = new TestEnv();
        var (a, b, c) = ThreeMods(t, aOn: true);
        t.ApplyOk();
        t.C.Packages.MoveFolder = (from, to) =>
        {
            if (from.Contains(a.PackageId)) Refuse(from, to);
            Directory.Move(from, to);
        };

        var r = t.C.DeleteEverywhere([a.PackageId, b.PackageId]);

        Assert.Equal("B", Assert.Single(r.Deleted));
        var stays = Assert.Single(r.Kept);
        Assert.Equal("A", stays.Name);
        Assert.Equal(PackageLibrary.FolderInUse, stays.Reason);
        // A: still in the library, in the game and on in its profile; B went everywhere
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));
        Assert.True(t.C.SelectedProfile.IsEnabled(a.PackageId));
        Assert.Equal("a", t.Read(FileA));
        Assert.Null(t.C.Store.GetPackage(b.PackageId));
        Assert.Null(t.Read(FileB));
        Assert.Equal("c", t.Read(FileC));
        Assert.DoesNotContain(b.PackageId, Entries(t));
        Assert.True(t.C.SelectedProfile.IsEnabled(c.PackageId));
    }

    [Fact]
    public void Delete_everywhere_with_only_a_folder_in_use_leaves_the_game_and_the_profiles_alone()
    {
        using var t = new TestEnv();
        var (a, _, _) = ThreeMods(t, aOn: true);
        t.ApplyOk();
        var before = Entries(t);
        t.C.Packages.MoveFolder = Refuse;

        var r = t.C.DeleteEverywhere([a.PackageId]);

        Assert.Empty(r.Deleted);
        Assert.Single(r.Kept);
        Assert.Null(r.Execution);
        Assert.Equal(before, Entries(t));
        Assert.Equal("a", t.Read(FileA));
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));
    }

    [Fact]
    public void Delete_everywhere_puts_the_entries_back_when_the_folder_is_taken_after_the_check()
    {
        using var t = new TestEnv();
        var (a, _, _) = ThreeMods(t, aOn: true);
        t.ApplyOk();
        var before = Entries(t);
        // the check renames there and back; the third rename is the delete itself
        var renames = 0;
        t.C.Packages.MoveFolder = (from, to) =>
        {
            if (++renames > 2) Refuse(from, to);
            Directory.Move(from, to);
        };

        var r = t.C.DeleteEverywhere([a.PackageId]);

        Assert.Empty(r.Deleted);
        Assert.Equal(PackageLibrary.FolderInUse, Assert.Single(r.Kept).Reason);
        Assert.Equal(3, renames);
        Assert.NotNull(t.C.Store.GetPackage(a.PackageId));
        Assert.True(File.Exists(t.C.Library.PackageFile(a.PackageId, a.Files[0].StoredPath)));
        Assert.Equal(before, Entries(t));   // its place and on/off in every profile
        Assert.Null(t.Read(FileA));         // the game had already let it go; the next apply brings it back
    }

    [Fact]
    public void An_import_of_the_same_files_whose_fresh_copy_cannot_be_deleted_stays_as_a_second_mod()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        t.C.Packages.MoveFolder = Refuse;

        var r = t.C.Import(new ImportRequest(t.Zip("A again", (FileA, "a")), "A again", "1.0"));

        Assert.True(r.Succeeded);
        Assert.False(r.AlreadyInLibrary);
        Assert.NotEqual(a.PackageId, r.Package!.PackageId);
        Assert.Equal(2, t.C.Store.GetPackages().Count);
        Assert.True(File.Exists(t.C.Library.PackageFile(r.Package.PackageId, r.Package.Files[0].StoredPath)));
    }
}
