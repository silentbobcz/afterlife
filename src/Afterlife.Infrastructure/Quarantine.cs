using Afterlife.Core;

namespace Afterlife.Infrastructure;

public sealed record RemovedFile(string Path, string Hash, long Size, bool Restored = false);

public sealed record RemovedBatch(string Id, string Label, DateTimeOffset RemovedAt, IReadOnlyList<RemovedFile> Files)
{
    public int Pending => Files.Count(f => !f.Restored);
}

/// <summary>Why a file of a removed batch did not go back into the game.</summary>
public enum RestoreSkip
{
    /// <summary>Another file with the same name is in the game now.</summary>
    PlaceTaken,
    /// <summary>The copy kept in the library is missing or no longer matches what was removed.</summary>
    StoredCopyBad,
}

public sealed record SkippedRestore(string Path, RestoreSkip Reason);

public sealed record RemovalResult(string? BatchId, int Moved, IReadOnlyList<string> Skipped)
{
    /// <summary>After a restore: every path of <see cref="Skipped"/> with its reason, in the same order. Empty after a removal.</summary>
    public IReadOnlyList<SkippedRestore> SkippedWhy { get; init; } = [];

    /// <summary>What the window says after a restore: how many files went back and, per reason, which stayed.</summary>
    public string RestoreMessage(string label)
    {
        if (Skipped.Count == 0) return I18n.Format($"{label} is back in the game.");
        var text = new List<string> { I18n.Format($"Restored {Plural.Of(Moved, "file")}.") };
        void Add(RestoreSkip reason, string one, string many)
        {
            var paths = SkippedWhy.Where(s => s.Reason == reason).Select(s => s.Path).ToList();
            if (paths.Count == 0) return;
            var more = paths.Count > 3 ? I18n.Format($" and {paths.Count - 3} more") : "";
            text.Add(I18n.Format($"Skipped {paths.Count} because {(paths.Count == 1 ? one : many)}: {string.Join(", ", paths.Take(3))}{more}."));
        }
        Add(RestoreSkip.PlaceTaken, I18n.Text("a file with the same name is in the game now"), I18n.Text("files with the same names are in the game now"));
        Add(RestoreSkip.StoredCopyBad, I18n.Text("its stored copy is missing or damaged"), I18n.Text("their stored copies are missing or damaged"));
        return string.Join(" ", text);
    }
}

/// <summary>
/// Moves files that AFTERLIFE does not manage out of the game into <c>library/removed/&lt;batch&gt;</c>,
/// So that "remove" is always reversible. Copy → verify hash → delete original; the manifest is written first,
/// So after a crash every file is still in the game, in the quarantine, or in both. A file that really leaves the
/// game goes by one rename instead when the library is on the same volume (<see cref="SameVolumeMove"/>), and comes
/// back the same way.
/// </summary>
/// <param name="rename">Replaces the rename step of both directions; a test passes one that returns false to force the copy path.</param>
public sealed class Quarantine(LibraryPaths lib, IFileOps fs, Func<string, string, FileMeta, bool>? rename = null)
{
    private readonly Func<string, string, FileMeta, bool> _rename = rename ?? SameVolumeMove.TryRename;

    public string Root => lib.Removed;

    private string BatchDir(string id) => Path.Combine(Root, id);
    private string Manifest(string id) => Path.Combine(BatchDir(id), "manifest.json");
    private string Stored(string id, string path) => Path.Combine(BatchDir(id), "files", path.Replace('/', Path.DirectorySeparatorChar));

    public IReadOnlyList<RemovedBatch> List()
    {
        if (!Directory.Exists(Root)) return [];
        var list = new List<RemovedBatch>();
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            var m = Path.Combine(dir, "manifest.json");
            if (!File.Exists(m)) continue;
            try
            {
                var b = Json.Deserialize<RemovedBatch>(File.ReadAllText(m));
                if (b.Pending > 0) list.Add(b);
            }
            catch (System.Text.Json.JsonException) { /* unreadable manifest: leave the folder for manual inspection */ }
        }
        return list.OrderByDescending(b => b.RemovedAt).ToList();
    }

    /// <summary>Deletes every removed batch for good (they can no longer be restored). Returns bytes freed.</summary>
    public long PurgeAll()
    {
        if (!Directory.Exists(Root)) return 0;
        long freed = 0;
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            var size = Storage.SizeOf(dir);
            try { SafeTree.Delete(dir); freed += size; }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return freed;
    }

    /// <param name="keepInGame">true: copy only; the file stays in the game (the deployment removes or replaces it afterwards).</param>
    public RemovalResult Remove(string gameRoot, IReadOnlyCollection<GamePath> paths, string label, bool keepInGame = false)
    {
        var id = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
        var files = new List<RemovedFile>();
        var skipped = new List<string>();
        var hashedAt = new Dictionary<string, FileMeta>(StringComparer.Ordinal); // size and write time read before the hash
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var foreign = false; // something that is not ours stands in the batch folder
        foreach (var p in paths)
        {
            if (!seen.Add(p.Key)) continue; // the same file twice would be stored once and then dropped from the manifest
            var os = p.ToOsPath(gameRoot);
            fs.EnsureNoReparsePoints(gameRoot, os);
            var meta = fs.GetMeta(os);
            if (meta is null) { skipped.Add(p.Value); continue; }
            hashedAt[p.Value] = meta;
            files.Add(new RemovedFile(p.Value, fs.Hash(os), meta.Size));
        }
        if (files.Count == 0) return new RemovalResult(null, 0, skipped);

        Directory.CreateDirectory(BatchDir(id));
        WriteManifest(new RemovedBatch(id, label, DateTimeOffset.Now, files));

        int moved = 0;
        foreach (var f in files)
        {
            var gp = GamePath.Parse(f.Path);
            var src = gp.ToOsPath(gameRoot);
            var dst = Stored(id, f.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            // Leaving the game for good: one rename when nothing stands in the way. Otherwise (another volume,
            // a locked file, a file touched since it was hashed) it is still untouched and takes the copy path.
            if (!keepInGame && _rename(src, dst, hashedAt[f.Path]))
            {
                moved++;
                PruneEmptyDirectories(gameRoot, gp);
                continue;
            }
            // An occupied place in the batch is never replaced: the file stays in the game and the removal goes on.
            if (File.Exists(dst) || Directory.Exists(dst)) { foreign = true; skipped.Add(f.Path); continue; }
            var tmp = dst + ".tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
            fs.CopyToTemp(src, tmp);
            if (fs.Hash(tmp) != f.Hash || fs.Hash(src) != f.Hash)
            {
                File.Delete(tmp);
                skipped.Add(f.Path); // changed while copying: leave it in the game
                continue;
            }
            try { File.Move(tmp, dst); }
            catch (IOException) when (File.Exists(dst) || Directory.Exists(dst))
            {
                File.Delete(tmp); // the place was taken while the copy ran
                foreign = true;
                skipped.Add(f.Path);
                continue;
            }
            moved++;
            if (keepInGame) continue;
            fs.Delete(src);
            PruneEmptyDirectories(gameRoot, gp);
        }

        var kept = files.Where(f => !skipped.Contains(f.Path)).ToList();
        if (kept.Count == 0 && !foreign) { TryDeleteTree(BatchDir(id)); return new RemovalResult(null, 0, skipped); }
        // With somebody else's file inside, an empty batch is not deleted; its empty manifest keeps it out of the list.
        WriteManifest(new RemovedBatch(id, label, DateTimeOffset.Now, kept));
        return new RemovalResult(kept.Count == 0 ? null : id, moved, skipped);
    }

    /// <summary>
    /// Puts files back where they were. Never overwrites: an occupied target is skipped and reported, unless it
    /// already holds the very content that was removed (a restore cut short after the file went back).
    /// </summary>
    public RemovalResult Restore(string gameRoot, string batchId)
    {
        var m = Manifest(batchId);
        if (!File.Exists(m)) throw new InvalidOperationException(I18n.Format($"no removed batch {batchId}"));
        var batch = Json.Deserialize<RemovedBatch>(File.ReadAllText(m));
        var skipped = new List<SkippedRestore>();
        var updated = new List<RemovedFile>();
        int restored = 0, tried = 0;
        var unsaved = false; // a file went back since the manifest was last written
        // files not reached yet keep their state
        RemovedBatch SoFar() => batch with { Files = updated.Concat(batch.Files.Skip(updated.Count)).ToList() };
        try
        {
            foreach (var f in batch.Files)
            {
                if (f.Restored) { updated.Add(f); continue; }
                var outcome = RestoreOne(gameRoot, batchId, f);
                if (outcome is Back.PlaceTaken or Back.StoredCopyBad)
                {
                    skipped.Add(new SkippedRestore(f.Path, outcome == Back.PlaceTaken ? RestoreSkip.PlaceTaken : RestoreSkip.StoredCopyBad));
                    updated.Add(f);
                }
                else
                {
                    // the file is back in the game from here on, whatever happens to the stored copy
                    updated.Add(f with { Restored = true });
                    unsaved = true;
                    if (outcome == Back.Moved) restored++;
                }
                // a large batch is written down along the way: a crash loses the state of the last stretch only
                if (++tried % ManifestEvery == 0 && unsaved)
                {
                    WriteManifest(SoFar());
                    unsaved = false;
                }
            }
        }
        finally
        {
            // a failure in the middle must not forget what already went back
            var after = SoFar();
            if (after.Pending > 0) WriteManifest(after);
            else
            {
                TryDeleteTree(BatchDir(batchId));
                // a folder that would not go must not offer files that are back already
                try { if (Directory.Exists(BatchDir(batchId))) WriteManifest(after); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        return new RemovalResult(batchId, restored, skipped.Select(s => s.Path).ToList()) { SkippedWhy = skipped };
    }

    /// <summary>During a restore the manifest is written again after every this many files.</summary>
    public const int ManifestEvery = 200;

    private enum Back { Moved, AlreadyThere, PlaceTaken, StoredCopyBad }

    private Back RestoreOne(string gameRoot, string batchId, RemovedFile f)
    {
        var target = GamePath.Parse(f.Path).ToOsPath(gameRoot);
        var stored = Stored(batchId, f.Path);
        var dir = Path.GetDirectoryName(target)!;
        // Before anything is read or deleted: a target reached through a junction must not settle the entry.
        fs.EnsureNoReparsePoints(gameRoot, dir);
        if (fs.FileExists(target) || fs.DirectoryExists(target))
        {
            // Occupied. A restore that died before it wrote the manifest leaves the file in the game and the entry
            // pending; one read of the game file tells that apart from a new file of the same name.
            if (!HoldsContentOf(target, f)) return Back.PlaceTaken;
            try { File.Delete(stored); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return Back.AlreadyThere;
        }
        var meta = fs.GetMeta(stored);
        if (meta is null) return Back.StoredCopyBad;
        if (!fs.DirectoryExists(dir)) fs.CreateDirectory(dir);
        // One rename when the library is on the game's volume: the stored file is in exactly one place at any moment
        // and is not read. The library is ours alone, so the size the manifest recorded is the check; any refusal
        // (another volume, a lock, a target that appeared) leaves it untouched for the verified copy below.
        if (meta.Size == f.Size && _rename(stored, target, meta)) return Back.Moved;
        var tmp = target + ".afl-restore.tmp";
        if (fs.FileExists(tmp)) fs.Delete(tmp);
        fs.CopyToTemp(stored, tmp);
        if (fs.Hash(tmp) != f.Hash) { fs.Delete(tmp); return Back.StoredCopyBad; }
        try { fs.MoveNoOverwrite(tmp, target); }
        catch (IOException) when (fs.FileExists(target) || fs.DirectoryExists(target))
        {
            fs.Delete(tmp); // the place was taken while the copy ran: the newcomer stays, ours stays stored
            return Back.PlaceTaken;
        }
        try { File.Delete(stored); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return Back.Moved;
    }

    private bool HoldsContentOf(string gameFile, RemovedFile f)
    {
        try { return fs.GetMeta(gameFile) is { } meta && meta.Size == f.Size && fs.Hash(gameFile) == f.Hash; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>Flushed to disk before the rename: after a power loss the manifest is the old one or the new one, whole.</summary>
    private void WriteManifest(RemovedBatch b)
    {
        var m = Manifest(b.Id);
        var tmp = m + ".tmp";
        using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            s.Write(System.Text.Encoding.UTF8.GetBytes(Json.Serialize(b)));
            s.Flush(flushToDisk: true);
        }
        File.Move(tmp, m, overwrite: true);
    }

    /// <summary>Removes folders emptied by the move, but never the scanned roots such as archive/pc/mod.</summary>
    private void PruneEmptyDirectories(string gameRoot, GamePath removed)
    {
        var roots = InstallCoordinator.ScannedFolders.Select(r => GamePath.Parse(r).Key).ToHashSet(StringComparer.Ordinal);
        var dir = removed.ParentValue;
        while (!string.IsNullOrEmpty(dir))
        {
            var gp = GamePath.Parse(dir);
            if (roots.Contains(gp.Key) || roots.Any(r => r.StartsWith(gp.Key + "/", StringComparison.Ordinal))) break;
            var os = gp.ToOsPath(gameRoot);
            if (!fs.DirectoryExists(os) || !fs.IsDirectoryEmpty(os)) break;
            fs.DeleteDirectory(os);
            dir = gp.ParentValue;
        }
    }

    private static void TryDeleteTree(string dir)
    {
        try { SafeTree.Delete(dir); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}


/// <summary>What AFTERLIFE keeps besides the mods themselves, and cleaning it.</summary>
public sealed record StorageInfo(int RemovedBatches, long RemovedBytes, int Downloads, long DownloadBytes, long TempBytes);

public static class Storage
{
    /// <summary>Bytes under a folder; a junction or link inside is not entered (<see cref="SafeTree"/>).</summary>
    public static long SizeOf(string dir) => SafeTree.Size(dir);

    public static (int Count, long Bytes) FilesIn(string dir)
    {
        if (!Directory.Exists(dir)) return (0, 0);
        var files = Directory.EnumerateFiles(dir).ToList();
        return (files.Count, files.Sum(f => { try { return new FileInfo(f).Length; } catch (IOException) { return 0L; } }));
    }

    /// <summary>Deletes the contents of a folder, keeping the folder. Returns bytes freed.</summary>
    public static long Empty(string dir)
    {
        if (!Directory.Exists(dir)) return 0;
        long freed = 0;
        foreach (var f in Directory.EnumerateFiles(dir))
            try { var n = new FileInfo(f).Length; File.Delete(f); freed += n; } catch (IOException) { } catch (UnauthorizedAccessException) { }
        foreach (var d in Directory.EnumerateDirectories(dir))
            try { var n = SizeOf(d); SafeTree.Delete(d); freed += n; } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return freed;
    }
}
