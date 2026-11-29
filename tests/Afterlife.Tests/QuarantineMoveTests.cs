using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

/// <summary>Counts the full reads and copies a removal costs.</summary>
public sealed class CountingFileOps(IFileOps inner) : IFileOps
{
    public int Hashes { get; private set; }
    public int Copies { get; private set; }
    public int Deletes { get; private set; }

    public bool FileExists(string path) => inner.FileExists(path);
    public FileMeta? GetMeta(string path) => inner.GetMeta(path);
    public string Hash(string path) { Hashes++; return inner.Hash(path); }
    public byte[] ReadAllBytes(string path) => inner.ReadAllBytes(path);
    public bool DirectoryExists(string path) => inner.DirectoryExists(path);
    public void CreateDirectory(string path) => inner.CreateDirectory(path);
    public bool IsDirectoryEmpty(string path) => inner.IsDirectoryEmpty(path);
    public void DeleteDirectory(string path) => inner.DeleteDirectory(path);
    public IEnumerable<string> EnumerateFiles(string directory) => inner.EnumerateFiles(directory);
    public void CopyToTemp(string source, string temp) { Copies++; inner.CopyToTemp(source, temp); }
    public void WriteToTemp(string temp, byte[] content) => inner.WriteToTemp(temp, content);
    public void MoveNoOverwrite(string temp, string target) => inner.MoveNoOverwrite(temp, target);
    public void MoveReplace(string temp, string target) => inner.MoveReplace(temp, target);
    public void Delete(string path) { Deletes++; inner.Delete(path); }
    public void EnsureNoReparsePoints(string root, string fullPath) => inner.EnsureNoReparsePoints(root, fullPath);
}

public class QuarantineMoveTests
{
    private const string Big = "archive/pc/mod/Big.archive";
    private const string Deep = "r6/scripts/Old/deep/a.reds";

    private static GamePath[] Paths(params string[] paths) => paths.Select(p => GamePath.Parse(p)).ToArray();

    private static string StoredFile(Quarantine q, string batchId, string path) =>
        Path.Combine(q.Root, batchId, "files", path.Replace('/', Path.DirectorySeparatorChar));

    private static bool HasBatchFolders(Quarantine q) => Directory.Exists(q.Root) && Directory.EnumerateDirectories(q.Root).Any();

    [Fact]
    public void On_the_same_volume_a_file_leaves_by_rename_with_one_read()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        t.Write(Deep, "script");
        var before = t.Tree();
        var fs = new CountingFileOps(t.Fs);
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), fs);

        var r = q.Remove(t.Game, Paths(Big, Deep), "Old");

        Assert.Equal(2, r.Moved);
        Assert.Empty(r.Skipped);
        Assert.Equal(2, fs.Hashes); // one read per file, for the manifest
        Assert.Equal(0, fs.Copies);
        Assert.Equal(0, fs.Deletes);
        Assert.Null(t.Read(Big));
        Assert.False(Directory.Exists(t.GameFile("r6/scripts/Old")));
        Assert.True(Directory.Exists(t.GameFile("r6/scripts")));
        Assert.True(Directory.Exists(t.GameFile("archive/pc/mod")));
        var batch = Assert.Single(q.List());
        foreach (var f in batch.Files)
            Assert.Equal(f.Hash, t.Fs.Hash(StoredFile(q, batch.Id, f.Path)));
        Assert.Equal("big mod", File.ReadAllText(StoredFile(q, batch.Id, Big)));

        var back = q.Restore(t.Game, batch.Id);
        Assert.Equal(2, back.Moved);
        Assert.Equal(before, t.Tree());
        Assert.Empty(q.List());
    }

    [Fact]
    public void When_the_rename_is_refused_the_copy_path_moves_the_file()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        var before = t.Tree();
        var fs = new CountingFileOps(t.Fs);
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), fs, (_, _, _) => false);

        var r = q.Remove(t.Game, Paths(Big), "Old");

        Assert.Equal(1, r.Moved);
        Assert.Equal(3, fs.Hashes); // source, copy, source again
        Assert.Equal(1, fs.Copies);
        Assert.Equal(1, fs.Deletes);
        Assert.Null(t.Read(Big));
        Assert.Equal("big mod", File.ReadAllText(StoredFile(q, r.BatchId!, Big)));

        Assert.Equal(1, q.Restore(t.Game, r.BatchId!).Moved);
        Assert.Equal(before, t.Tree());
    }

    [Fact]
    public void A_file_copied_for_the_deployment_is_never_renamed()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        var fs = new CountingFileOps(t.Fs);
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), fs, (_, _, _) => throw new InvalidOperationException("the rename must not be tried"));

        var r = q.Remove(t.Game, Paths(Big), "Changed files of Old", keepInGame: true);

        Assert.Equal(1, r.Moved);
        Assert.Equal(1, fs.Copies);
        Assert.Equal(0, fs.Deletes);
        Assert.Equal("big mod", t.Read(Big));
        Assert.Equal("big mod", File.ReadAllText(StoredFile(q, r.BatchId!, Big)));
    }

    [Fact]
    public void A_file_changed_after_it_was_hashed_stays_in_the_game()
    {
        using var t = new TestEnv();
        t.Write(Big, "aaaa");
        t.Write(Deep, "script");
        // same size, new content, a different write time: what an editor saving the file would leave behind
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs, (source, target, hashedAt) =>
        {
            if (source == t.GameFile(Big))
            {
                File.WriteAllText(source, "bbbb");
                File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(5));
            }
            return SameVolumeMove.TryRename(source, target, hashedAt);
        });

        var r = q.Remove(t.Game, Paths(Big, Deep), "Old");

        Assert.Equal(1, r.Moved);
        Assert.Equal(new[] { Big }, r.Skipped);
        Assert.Equal("bbbb", t.Read(Big));
        Assert.Null(t.Read(Deep));
        var batch = Assert.Single(q.List());
        var listed = Assert.Single(batch.Files); // the manifest lists only what is stored, with the hash it has
        Assert.Equal(Deep, listed.Path);
        Assert.Equal(listed.Hash, t.Fs.Hash(StoredFile(q, batch.Id, Deep)));
        Assert.False(File.Exists(StoredFile(q, batch.Id, Big)));
    }

    [Fact]
    public void The_rename_itself_refuses_a_file_whose_size_or_write_time_differs()
    {
        using var t = new TestEnv();
        t.Write(Big, "aaaa");
        var source = t.GameFile(Big);
        var target = Path.Combine(t.Root, "aside", "Big.archive");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var meta = t.Fs.GetMeta(source)!;

        Assert.False(SameVolumeMove.TryRename(source, target, meta with { Size = meta.Size + 1 }));
        Assert.False(SameVolumeMove.TryRename(source, target, meta with { MTimeTicks = meta.MTimeTicks + 1 }));
        Assert.False(SameVolumeMove.TryRename(Path.Combine(t.Game, "missing.archive"), target, meta));
        Assert.Equal("aaaa", t.Read(Big));
        Assert.False(File.Exists(target));

        Assert.True(SameVolumeMove.TryRename(source, target, meta));
        Assert.Null(t.Read(Big));
        Assert.Equal("aaaa", File.ReadAllText(target));
    }

    [Fact]
    public void An_occupied_target_is_never_overwritten()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        var source = t.GameFile(Big);
        var occupied = Path.Combine(t.Root, "aside", "Big.archive");
        Directory.CreateDirectory(Path.GetDirectoryName(occupied)!);
        File.WriteAllText(occupied, "somebody else");

        Assert.False(SameVolumeMove.TryRename(source, occupied, t.Fs.GetMeta(source)!));
        Assert.Equal("big mod", t.Read(Big));
        Assert.Equal("somebody else", File.ReadAllText(occupied));

        // the same inside a removal: the copy path refuses as well, the file stays in the game and is reported
        string? stored = null;
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs, (s, target, hashedAt) =>
        {
            stored = target;
            File.WriteAllText(target, "somebody else");
            return SameVolumeMove.TryRename(s, target, hashedAt);
        });
        var r = q.Remove(t.Game, Paths(Big), "Old");
        Assert.Null(r.BatchId);
        Assert.Equal(0, r.Moved);
        Assert.Equal(new[] { Big }, r.Skipped);
        Assert.Equal("big mod", t.Read(Big));
        Assert.Equal("somebody else", File.ReadAllText(stored!));
        Assert.False(File.Exists(stored + ".tmp"));
        Assert.Empty(q.List());
    }

    [Fact]
    public void A_place_taken_while_the_copy_runs_skips_that_file_and_the_removal_goes_on()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        t.Write(Deep, "script");
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs, (_, _, _) => false);
        string? taken = null;
        t.Fs.BeforeMutation = (op, path) =>
        {
            if (op != "copy" || !path.EndsWith("Big.archive.tmp", StringComparison.Ordinal)) return;
            taken = path[..^4];
            File.WriteAllText(taken, "somebody else");
        };

        var r = q.Remove(t.Game, Paths(Big, Deep), "Old");
        t.Fs.BeforeMutation = null;

        Assert.Equal(1, r.Moved);
        Assert.Equal(new[] { Big }, r.Skipped);
        Assert.Equal("big mod", t.Read(Big));
        Assert.Null(t.Read(Deep));
        Assert.Equal("somebody else", File.ReadAllText(taken!));
        Assert.False(File.Exists(taken + ".tmp"));
        var batch = Assert.Single(q.List());
        var listed = Assert.Single(batch.Files);
        Assert.Equal(Deep, listed.Path);
        Assert.Equal(listed.Hash, t.Fs.Hash(StoredFile(q, batch.Id, Deep)));
    }

    [Fact]
    public void A_path_given_twice_is_stored_and_listed_once()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        var before = t.Tree();
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), t.Fs);

        var r = q.Remove(t.Game, Paths(Big, Big), "Old");

        Assert.Equal(1, r.Moved);
        Assert.Empty(r.Skipped);
        var batch = Assert.Single(q.List());
        Assert.Single(batch.Files);
        Assert.Equal(1, q.Restore(t.Game, batch.Id).Moved);
        Assert.Equal(before, t.Tree());
    }

    [Fact]
    public void Restore_after_a_removal_cut_short_puts_back_what_had_left_and_leaves_the_rest()
    {
        using var t = new TestEnv();
        t.Write("archive/pc/mod/one.archive", "1");
        t.Write("archive/pc/mod/two.archive", "2");
        t.Write("archive/pc/mod/three.archive", "3");
        var before = t.Tree();
        var lib = new LibraryPaths(t.LibraryRoot);
        var calls = 0;
        var crashing = new Quarantine(lib, t.Fs, (s, target, hashedAt) =>
            ++calls == 2 ? throw new SimulatedCrashException("rename") : SameVolumeMove.TryRename(s, target, hashedAt));

        Assert.Throws<SimulatedCrashException>(() =>
            crashing.Remove(t.Game, Paths("archive/pc/mod/one.archive", "archive/pc/mod/two.archive", "archive/pc/mod/three.archive"), "Manual"));

        // the manifest was written first and lists all three; every file is in exactly one place
        var q = new Quarantine(lib, t.Fs);
        var batch = Assert.Single(q.List());
        Assert.Equal(3, batch.Files.Count);
        Assert.Null(t.Read("archive/pc/mod/one.archive"));
        Assert.True(File.Exists(StoredFile(q, batch.Id, "archive/pc/mod/one.archive")));
        Assert.Equal("2", t.Read("archive/pc/mod/two.archive"));
        Assert.False(File.Exists(StoredFile(q, batch.Id, "archive/pc/mod/two.archive")));
        Assert.Equal("3", t.Read("archive/pc/mod/three.archive"));
        Assert.False(File.Exists(StoredFile(q, batch.Id, "archive/pc/mod/three.archive")));

        // the two that never left are found in the game with the content the manifest lists: nothing to do for them
        var back = q.Restore(t.Game, batch.Id);
        Assert.Equal(1, back.Moved);
        Assert.Empty(back.Skipped);
        Assert.Equal(before, t.Tree());
        Assert.Empty(q.List());
        Assert.False(HasBatchFolders(q));
    }

    [Fact]
    public void A_read_only_file_is_renamed_and_can_still_be_purged()
    {
        using var t = new TestEnv();
        t.Write(Big, "big mod");
        File.SetAttributes(t.GameFile(Big), File.GetAttributes(t.GameFile(Big)) | FileAttributes.ReadOnly);
        var fs = new CountingFileOps(t.Fs);
        var q = new Quarantine(new LibraryPaths(t.LibraryRoot), fs);

        var r = q.Remove(t.Game, Paths(Big), "Old");

        Assert.Equal(1, r.Moved);
        Assert.Equal(0, fs.Copies);
        Assert.False(File.GetAttributes(StoredFile(q, r.BatchId!, Big)).HasFlag(FileAttributes.ReadOnly));
        q.PurgeAll();
        Assert.False(HasBatchFolders(q));
    }
}
