using System.Diagnostics;
using Afterlife.Core;
using Afterlife.Infrastructure;
using Microsoft.Data.Sqlite;

namespace Afterlife.Tests;

/// <summary>Makes a link to a folder the way a user would: a junction on Windows, a symbolic link elsewhere.</summary>
internal static class FolderLink
{
    /// <summary>False when this machine does not allow it; the test then has nothing to check.</summary>
    public static bool TryMake(string link, string target)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // a junction needs no privilege, unlike a symbolic link
                var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true };
                foreach (var arg in new[] { "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(arg);
                using var cmd = Process.Start(start);
                if (cmd is null || !cmd.WaitForExit(15000) || cmd.ExitCode != 0) return false;
            }
            else Directory.CreateSymbolicLink(link, target);
            return (new DirectoryInfo(link).Attributes & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>A folder outside the library with one read-only file nobody may touch.</summary>
    public static string Precious(TestEnv t)
    {
        var outside = Path.Combine(t.Root, "outside");
        Directory.CreateDirectory(outside);
        var precious = Path.Combine(outside, "precious.txt");
        File.WriteAllText(precious, "keep me");
        File.SetAttributes(precious, FileAttributes.ReadOnly);
        return precious;
    }

    public static void AssertUntouched(string precious)
    {
        Assert.True(File.Exists(precious));
        Assert.Equal("keep me", File.ReadAllText(precious));
        Assert.True((File.GetAttributes(precious) & FileAttributes.ReadOnly) != 0);
    }
}

public class PackageFolderTests
{
    private const string FileA = "archive/pc/mod/a.archive";

    /// <summary>From now on the store refuses every new package record, as a full disk or a locked database would.</summary>
    private static void RefuseNewRecords(TestEnv t)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = t.C.Library.Database, Pooling = false }.ToString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TRIGGER refuse_new_packages BEFORE INSERT ON packages BEGIN SELECT RAISE(ABORT, 'record refused'); END;";
        cmd.ExecuteNonQuery();
    }

    private static List<string> Folders(string dir) =>
        Directory.Exists(dir) ? Directory.EnumerateDirectories(dir).Select(d => Path.GetFileName(d)!).ToList() : [];

    /// <summary>What RemoveFromLibrary does before it deletes: no profile lists the package any more.</summary>
    private static void DropEntries(TestEnv t, string packageId)
    {
        foreach (var p in t.C.Store.GetProfiles().Where(p => !p.IsSystemModsOff && p.Entries.Any(e => e.PackageId == packageId)))
            t.C.Store.SaveProfile(p.WithoutEntry(packageId));
    }

    [Fact]
    public void An_import_whose_record_cannot_be_written_leaves_no_folder_in_packages()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        RefuseNewRecords(t);

        Assert.ThrowsAny<Exception>(() => t.C.Import(new ImportRequest(t.Zip("B", ("archive/pc/mod/b.archive", "b")), "B", "1.0")));

        Assert.Equal(new[] { a.PackageId }, Folders(t.C.Library.Packages));
        Assert.Empty(Folders(t.C.Library.Staging));
        Assert.Equal(a.PackageId, Assert.Single(t.C.Store.GetPackages()).PackageId);
    }

    [Fact]
    public void A_layer_of_changes_whose_record_cannot_be_written_leaves_no_folder_in_packages()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        t.Write(FileA, "changed by hand");
        RefuseNewRecords(t);

        Assert.ThrowsAny<Exception>(() => t.C.Packages.CaptureLayer(t.Game, a.PackageId, new[] { FileA }, t.Fs));

        Assert.Equal(new[] { a.PackageId }, Folders(t.C.Library.Packages));
        Assert.Empty(Folders(t.C.Library.Staging));
        Assert.Single(t.C.Store.GetPackages());
    }

    [Fact]
    public void A_folder_that_cannot_be_deleted_stays_under_the_deleting_name_without_a_record()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        var b = t.ImportZip("B", ("archive/pc/mod/b.archive", "b"));
        DropEntries(t, a.PackageId);
        var stubborn = new PackageLibrary(t.C.Library, t.C.Store) { DeleteTree = _ => throw new IOException("held by another program") };

        stubborn.Delete(a.PackageId);

        Assert.Null(t.C.Store.GetPackage(a.PackageId));
        var left = LibraryPaths.DeletingPrefix + a.PackageId;
        Assert.Equal(new[] { left, b.PackageId }.OrderBy(n => n, StringComparer.Ordinal), Folders(t.C.Library.Packages).OrderBy(n => n, StringComparer.Ordinal));
        Assert.True(File.Exists(Path.Combine(t.C.Library.DeletingRoot(a.PackageId), "files", "archive", "pc", "mod", "a.archive")));

        // the library check offers it as a leftover and can delete it
        var found = Assert.Single(LibraryLeftoversTests.Later(t).Find());
        Assert.Equal(left, found.Id);
        Assert.Equal(1, found.Bytes);
        Assert.Equal(left, Assert.Single(LibraryLeftoversTests.Later(t).Delete(new[] { left }).Deleted).Id);
        Assert.Equal(new[] { b.PackageId }, Folders(t.C.Library.Packages));
    }

    [Fact]
    public void A_folder_renamed_for_deleting_is_no_leftover_while_its_record_exists()
    {
        // a delete cut short between the rename and the record: the record still vouches for the files
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        t.ImportZip("B", ("archive/pc/mod/b.archive", "b"));
        Directory.Move(t.C.Library.PackageRoot(a.PackageId), t.C.Library.DeletingRoot(a.PackageId));

        Assert.Empty(LibraryLeftoversTests.Later(t).Find());
        var result = LibraryLeftoversTests.Later(t).Delete(new[] { LibraryPaths.DeletingPrefix + a.PackageId });
        Assert.Empty(result.Deleted);
        Assert.True(Directory.Exists(t.C.Library.DeletingRoot(a.PackageId)));

        // deleting the mod again finishes the job
        t.C.RemoveFromLibrary(a.PackageId);
        Assert.Null(t.C.Store.GetPackage(a.PackageId));
        Assert.False(Directory.Exists(t.C.Library.DeletingRoot(a.PackageId)));
    }

    [Fact]
    public void A_file_held_by_another_program_never_leaves_a_record_without_its_folder()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        var root = t.C.Library.PackageRoot(a.PackageId);
        var doomed = t.C.Library.DeletingRoot(a.PackageId);
        var file = t.C.Library.PackageFile(a.PackageId, a.Files[0].StoredPath);
        IOException? refused = null;

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { t.C.RemoveFromLibrary(a.PackageId); }
            catch (IOException ex) { refused = ex; }
        }

        if (t.C.Store.GetPackage(a.PackageId) is not null)
        {
            // the folder refused the rename: nothing changed, and the delete works once the file is free
            Assert.NotNull(refused);
            Assert.True(File.Exists(file));
            Assert.False(Directory.Exists(doomed));
            t.C.RemoveFromLibrary(a.PackageId);
            Assert.Null(t.C.Store.GetPackage(a.PackageId));
            Assert.Empty(Folders(t.C.Library.Packages));
        }
        else
        {
            // the record is gone: whatever could not be deleted carries the deleting name, never the package's own
            Assert.False(Directory.Exists(root));
            Assert.All(Folders(t.C.Library.Packages), name => Assert.Equal(LibraryPaths.DeletingPrefix + a.PackageId, name));
        }
    }

    [Fact]
    public void A_junction_inside_a_package_is_not_counted_and_not_followed_by_delete()
    {
        using var t = new TestEnv();
        var a = t.ImportZip("A", (FileA, "a"));
        var root = t.C.Library.PackageRoot(a.PackageId);
        var precious = FolderLink.Precious(t);
        if (!FolderLink.TryMake(Path.Combine(root, "files", "link"), Path.GetDirectoryName(precious)!)) { Assert.False(OperatingSystem.IsWindows(), "mklink /J could not make the junction"); return; }

        Assert.Equal(1, Storage.SizeOf(root));

        t.C.RemoveFromLibrary(a.PackageId);

        Assert.Null(t.C.Store.GetPackage(a.PackageId));
        Assert.Empty(Folders(t.C.Library.Packages));
        FolderLink.AssertUntouched(precious);
    }

    [Fact]
    public void A_junction_inside_a_removed_batch_is_not_counted_and_not_followed_by_purge_or_restore()
    {
        using var t = new TestEnv();
        t.Write(FileA, "manual");
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs);
        var precious = FolderLink.Precious(t);

        // purge: the batch goes, the link's target stays
        var first = q.Remove(t.Game, new[] { GamePath.Parse(FileA) }, "Old");
        var batchDir = Path.Combine(q.Root, first.BatchId!);
        var size = Storage.SizeOf(batchDir);
        Assert.True(size > 0);
        if (!FolderLink.TryMake(Path.Combine(batchDir, "files", "link"), Path.GetDirectoryName(precious)!)) { Assert.False(OperatingSystem.IsWindows(), "mklink /J could not make the junction"); return; }
        Assert.Equal(size, Storage.SizeOf(batchDir));
        Assert.Equal(size, q.PurgeAll());
        Assert.False(Directory.Exists(batchDir));
        FolderLink.AssertUntouched(precious);

        // restore: the emptied batch folder is deleted the same way
        t.Write(FileA, "manual");
        var second = q.Remove(t.Game, new[] { GamePath.Parse(FileA) }, "Old");
        batchDir = Path.Combine(q.Root, second.BatchId!);
        Assert.True(FolderLink.TryMake(Path.Combine(batchDir, "files", "link"), Path.GetDirectoryName(precious)!));
        Assert.Equal(1, q.Restore(t.Game, second.BatchId!).Moved);
        Assert.Equal("manual", t.Read(FileA));
        Assert.False(Directory.Exists(batchDir));
        FolderLink.AssertUntouched(precious);
    }

    [Fact]
    public void Emptying_a_folder_removes_a_link_and_keeps_what_it_points_to()
    {
        using var t = new TestEnv();
        var temp = Path.Combine(t.Root, "temp");
        Directory.CreateDirectory(Path.Combine(temp, "job"));
        File.WriteAllText(Path.Combine(temp, "job", "part.bin"), "12345");
        var precious = FolderLink.Precious(t);
        if (!FolderLink.TryMake(Path.Combine(temp, "job", "link"), Path.GetDirectoryName(precious)!)) { Assert.False(OperatingSystem.IsWindows(), "mklink /J could not make the junction"); return; }

        Assert.Equal(5, Storage.SizeOf(temp));
        Assert.Equal(5, Storage.Empty(temp));

        Assert.True(Directory.Exists(temp));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temp));
        FolderLink.AssertUntouched(precious);
    }
}
