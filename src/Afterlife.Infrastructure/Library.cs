using System.Security.Cryptography;
using Afterlife.Core;
using SharpCompress.Archives;
using SharpCompress.Common;

namespace Afterlife.Infrastructure;

public sealed class LibraryPaths(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    public string Database => Path.Combine(Root, "afterlife.db");
    public string Packages => Path.Combine(Root, "packages");
    public string Staging => Path.Combine(Root, "staging");
    public string Downloads => Path.Combine(Root, "downloads");
    /// <summary>Files taken out of the game, kept so the removal can be undone.</summary>
    public string Removed => Path.Combine(Root, "removed");
    public string Locks => Path.Combine(Root, "locks");
    public string Backups => Path.Combine(Root, "backups");
    /// <summary>Pictures of mods from their Nexus pages, one small file per mod.</summary>
    public string Images => Path.Combine(Root, "cache", "images");

    public string PackageRoot(string packageId) => Path.Combine(Packages, packageId);

    /// <summary>Starts the name a package folder carries while it is being deleted; no record ever uses such a name.</summary>
    public const string DeletingPrefix = ".deleting-";
    public string DeletingRoot(string packageId) => Path.Combine(Packages, DeletingPrefix + packageId);
    public string PackageFile(string packageId, string storedPath) =>
        Path.Combine(PackageRoot(packageId), "files", storedPath.Replace('/', Path.DirectorySeparatorChar));

    public void EnsureCreated()
    {
        foreach (var d in new[] { Root, Packages, Staging, Downloads, Locks, Backups }) Directory.CreateDirectory(d);
    }
}

public sealed record ImportRequest(
    string ArchivePath,
    string? ModName = null,
    string? Version = null,
    string? ExistingModId = null,
    string? Category = null,
    ImportOptions? Options = null,
    string? NexusModId = null,
    string? NexusFileId = null)
{
    /// <summary>Stored with the package.</summary>
    public IReadOnlyList<FomodChoice>? FomodChoices { get; init; }
    internal PackageManifest? RepairTarget { get; init; }
}

public sealed record ImportResult(ImportAnalysis Analysis, PackageManifest? Package)
{
    public bool Succeeded => Package is not null;
    /// <summary>The same content was already in the library; <see cref="Package"/> is that existing package.</summary>
    public bool AlreadyInLibrary { get; init; }
    public int RepairedFiles { get; init; }
}

public sealed class ImportException(string message) : Exception(message);

/// <summary>Imports archives into immutable library packages. Never writes into the game folder.</summary>
public sealed class PackageLibrary(LibraryPaths paths, AfterlifeStore store)
{
    private static readonly string[] ArchiveExtensions = { ".zip", ".7z", ".rar" };

    /// <summary>Deletes a folder with everything in it; replaceable in tests (a folder that refuses to go).</summary>
    public Action<string> DeleteTree { get; init; } = SafeTree.Delete;

    /// <summary>What a delete says when the package's folder refuses to be renamed.</summary>
    public static string FolderInUse => I18n.Text("the mod's folder in the library is in use by another program; close that program and delete the mod again");

    /// <summary>Renames a package folder (from, to); replaceable in tests (a folder another program holds).</summary>
    public Action<string, string> MoveFolder { get; set; } = Directory.Move;

    public ImportResult Import(ImportRequest req, ImportLimits? limits = null)
    {
        limits ??= ImportLimits.Default;
        var file = Path.GetFullPath(req.ArchivePath);
        if (!File.Exists(file)) throw new ImportException(I18n.Format($"file not found: {file}"));
        if (IsInside(file, paths.Root)) { /* importing from downloads folder is fine */ }
        var ext = Path.GetExtension(file).ToLowerInvariant();

        if (ext is ".archive" or ".xl")
        {
            var analysis = ImportAnalyzer.Analyze([new ArchiveEntryInfo(Path.GetFileName(file), new FileInfo(file).Length)], req.Options, limits);
            if (analysis.Status != ImportStatus.Ok) return new ImportResult(analysis, null);
            return Store(req, file, analysis, staging =>
            {
                var m = analysis.Mapped.Single();
                using var src = File.OpenRead(file);
                return new[] { WriteEntry(staging, m, src, limits.MaxTotalBytes) };
            });
        }

        if (!ArchiveExtensions.Contains(ext)) throw new ImportException(I18n.Format($"unsupported file type '{ext}'; use .zip, .7z, .rar or .archive"));

        using var archive = OpenArchive(file);
        var entries = archive.Entries.Where(e => !e.IsDirectory).ToList();
        if (entries.Any(e => e.IsEncrypted)) throw new ImportException(I18n.Text("encrypted archives are not supported"));
        var infos = entries.Select(e => new ArchiveEntryInfo(e.Key ?? "", e.Size)).ToList();
        var result = ImportAnalyzer.Analyze(infos, req.Options, limits);
        if (result.Status != ImportStatus.Ok) return new ImportResult(result, null);

        // a FOMOD installer may copy one file of the archive to several places: one entry, several targets
        var wanted = result.Mapped.ToLookup(m => m.RawPath, StringComparer.Ordinal);
        return Store(req, file, result, staging =>
        {
            var written = new List<PackageFile>();
            long total = 0;
            void Take(string key, Func<Stream> open)
            {
                MappedEntry? first = null;
                PackageFile? stored = null;
                foreach (var m in wanted[key])
                {
                    if (stored is null)
                    {
                        using var es = open();
                        stored = WriteEntry(staging, m, es, limits.MaxTotalBytes - total);
                        first = m;
                        written.Add(stored);
                    }
                    else written.Add(CopyEntry(staging, first!, stored, m, limits.MaxTotalBytes - total));
                    total += stored.Size;
                }
            }
            if (archive.IsSolid || archive.Type == SharpCompress.Common.ArchiveType.SevenZip)
            {
                // Solid archives must be read sequentially.
                using var reader = archive.ExtractAllEntries();
                while (reader.MoveToNextEntry())
                {
                    if (reader.Entry.IsDirectory || reader.Entry.Key is null) continue;
                    Take(reader.Entry.Key, reader.OpenEntryStream);
                }
            }
            else
            {
                foreach (var e in entries)
                    if (e.Key is not null) Take(e.Key, e.OpenEntryStream);
            }
            if (written.Count != result.Mapped.Count) throw new ImportException(I18n.Text("archive could not be read completely"));
            return written;
        });
    }

    /// <summary>The same archive entry at a second target: a copy of the file that was just extracted.</summary>
    private static PackageFile CopyEntry(string stagingFiles, MappedEntry from, PackageFile stored, MappedEntry to, long budget)
    {
        if (stored.Size > budget) throw new ImportException(I18n.Text("archive expands beyond the size limit"));
        var source = Path.Combine(stagingFiles, from.Target.Value.Replace('/', Path.DirectorySeparatorChar));
        var dest = Path.Combine(stagingFiles, to.Target.Value.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        File.Copy(source, dest, overwrite: false);
        return new PackageFile(to.Target.Value, to.Target.Value, stored.Hash, stored.Size);
    }

    /// <summary>Paths of all files in an archive.</summary>
    public static IReadOnlyList<string> ListEntries(string archiveFile)
    {
        using var archive = OpenArchive(Path.GetFullPath(archiveFile));
        return archive.Entries.Where(e => !e.IsDirectory && e.Key is not null).Select(e => e.Key!.Replace('\\', '/')).ToList();
    }

    /// <summary>Copies the entries under a folder of an archive into a new zip (bundled mods of a collection).</summary>
    public static int RepackFolder(string archiveFile, string folder, string zipDestination)
    {
        var prefix = folder.TrimEnd('/') + "/";
        using var archive = OpenArchive(Path.GetFullPath(archiveFile));
        Directory.CreateDirectory(Path.GetDirectoryName(zipDestination)!);
        using var zip = System.IO.Compression.ZipFile.Open(zipDestination, System.IO.Compression.ZipArchiveMode.Create);
        var n = 0;
        using var reader = archive.ExtractAllEntries();
        while (reader.MoveToNextEntry())
        {
            var key = reader.Entry.Key?.Replace('\\', '/');
            if (reader.Entry.IsDirectory || key is null || !key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            var e = zip.CreateEntry(key[prefix.Length..]);
            using var dst = e.Open();
            using var src = reader.OpenEntryStream();
            src.CopyTo(dst);
            n++;
        }
        return n;
    }

    /// <summary>One file from an archive (FOMOD config and its pictures), at most 16 MB.</summary>
    public static byte[]? ReadEntry(string archiveFile, string rawPath)
    {
        using var archive = OpenArchive(Path.GetFullPath(archiveFile));
        var wanted = rawPath.Replace('\\', '/');
        bool Match(string? k) => k is not null && string.Equals(k.Replace('\\', '/'), wanted, StringComparison.OrdinalIgnoreCase);
        if (archive.IsSolid || archive.Type == SharpCompress.Common.ArchiveType.SevenZip)
        {
            using var reader = archive.ExtractAllEntries();
            while (reader.MoveToNextEntry())
                if (!reader.Entry.IsDirectory && Match(reader.Entry.Key)) return ReadLimited(reader.OpenEntryStream());
            return null;
        }
        var e = archive.Entries.FirstOrDefault(x => !x.IsDirectory && Match(x.Key));
        return e is null ? null : ReadLimited(e.OpenEntryStream());
    }

    private static byte[] ReadLimited(Stream s)
    {
        using (s)
        {
            using var ms = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = s.Read(buffer, 0, buffer.Length)) > 0)
            {
                ms.Write(buffer, 0, read);
                if (ms.Length > 16 * 1024 * 1024) throw new ImportException(I18n.Text("file in the archive is too large"));
            }
            return ms.ToArray();
        }
    }

    private static IArchive OpenArchive(string file)
    {
        try
        {
            var a = ArchiveFactory.OpenArchive(file);
            if (!a.IsComplete) { a.Dispose(); throw new ImportException(I18n.Text("multi-part archives are not supported")); }
            return a;
        }
        catch (ImportException) { throw; }
        catch (Exception ex) { throw new ImportException(I18n.Format($"cannot read archive: {ex.Message}")); }
    }

    private static PackageFile WriteEntry(string stagingFiles, MappedEntry m, Stream source, long budget)
    {
        var dest = Path.Combine(stagingFiles, m.Target.Value.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        var hasher = new System.IO.Hashing.XxHash128();
        long size = 0;
        var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(1 << 20);
        try
        {
            using var dst = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            int read;
            while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                size += read;
                if (size > budget) throw new ImportException(I18n.Text("archive expands beyond the size limit"));
                hasher.Append(buffer.AsSpan(0, read));
                dst.Write(buffer, 0, read);
            }
            dst.Flush(flushToDisk: true);
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
        File.SetAttributes(dest, File.GetAttributes(dest) | FileAttributes.ReadOnly);
        return new PackageFile(m.Target.Value, m.Target.Value, Convert.ToHexStringLower(hasher.GetHashAndReset()), size);
    }

    private ImportResult Store(ImportRequest req, string sourceFile, ImportAnalysis analysis, Func<string, IReadOnlyList<PackageFile>> extract)
    {
        paths.EnsureCreated();
        var packageId = "pkg-" + Guid.NewGuid().ToString("N")[..12];
        var staging = Path.Combine(paths.Staging, packageId);
        var stagingFiles = Path.Combine(staging, "files");
        Directory.CreateDirectory(stagingFiles);
        try
        {
            var files = extract(stagingFiles).OrderBy(f => f.Target.ToUpperInvariant(), StringComparer.Ordinal).ToList();
            string md5;
            using (var s = File.OpenRead(sourceFile)) md5 = Convert.ToHexStringLower(MD5.HashData(s));
            var guess = GuessFromFileName(sourceFile);
            var name = req.ModName ?? guess.Name;
            var modId = req.ExistingModId ?? "mod-" + Slug(name) + "-" + packageId[4..10];
            var manifest = new PackageManifest(
                packageId, modId, name, req.Version ?? guess.Version, req.NexusModId is null ? PackageOrigin.Manual : PackageOrigin.Nexus,
                null, ContentHash.ManifestDigest(files), files, analysis.Provides, analysis.Requirements, req.Category,
                req.NexusModId ?? guess.NexusModId, req.NexusFileId, Path.GetFileName(sourceFile), md5, DateTimeOffset.UtcNow)
            { FomodChoices = req.FomodChoices };
            if (req.RepairTarget is { } original)
            {
                var repaired = LibraryDoctor.RestoreFiles(paths, original, manifest, stagingFiles);
                Discard(staging);
                return new ImportResult(analysis, original) { AlreadyInLibrary = true, RepairedFiles = repaired };
            }
            Record(staging, manifest);
            return new ImportResult(analysis, manifest);
        }
        catch
        {
            Discard(staging);
            throw;
        }
    }

    /// <summary>Stores the current content of changed managed files as a local "user changes" layer of a mod.</summary>
    public PackageManifest CaptureLayer(string gameRoot, string basePackageId, IEnumerable<string> gamePaths, IFileOps fs)
    {
        var basePkg = store.GetPackage(basePackageId) ?? throw new ImportException(I18n.Format($"unknown package {basePackageId}"));
        paths.EnsureCreated();
        var packageId = "pkg-" + Guid.NewGuid().ToString("N")[..12];
        var staging = Path.Combine(paths.Staging, packageId);
        var stagingFiles = Path.Combine(staging, "files");
        Directory.CreateDirectory(stagingFiles);
        try
        {
            var files = new List<PackageFile>();
            foreach (var raw in gamePaths)
            {
                var gp = GamePath.Parse(raw);
                var src = gp.ToOsPath(gameRoot);
                fs.EnsureNoReparsePoints(gameRoot, src);
                using var s = File.OpenRead(src);
                files.Add(WriteEntry(stagingFiles, new MappedEntry(gp.Value, gp, s.Length), s, long.MaxValue));
            }
            var manifest = new PackageManifest(packageId, basePkg.ModId, basePkg.ModName + " (my changes)", DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm"),
                PackageOrigin.Captured, basePkg.ModId, ContentHash.ManifestDigest(files), files, [], [], basePkg.Category, ImportedAt: DateTimeOffset.UtcNow);
            Record(staging, manifest);
            return manifest;
        }
        catch
        {
            Discard(staging);
            throw;
        }
    }

    /// <summary>
    /// The last step of an import: the staged folder goes to <c>packages</c> and gets its record. When the record
    /// cannot be written the folder goes back to staging, so <c>packages</c> never keeps a folder without a record.
    /// </summary>
    private void Record(string staging, PackageManifest manifest)
    {
        var root = paths.PackageRoot(manifest.PackageId);
        Directory.Move(staging, root);
        try { store.AddPackage(manifest); }
        catch
        {
            // if even the way back is closed the folder stays where the library check finds it
            try { Directory.Move(root, staging); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>Clears what a failed import staged; a failure here must not hide the error that caused it.</summary>
    private void Discard(string staging)
    {
        try { DeleteTree(staging); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>
    /// Deletes a package unless a profile, the deployed generation or an unfinished operation needs it.
    /// Older generations do not protect it any more: recovery only ever returns to the last generation.
    /// The folder first takes a name no record uses, then the record goes, then the folder: no record ever points
    /// to a half-deleted folder. A folder held by another program refuses the rename and nothing changes; one that
    /// cannot be deleted afterwards stays under the <see cref="LibraryPaths.DeletingPrefix"/> name, where the library
    /// check lists it as a leftover.
    /// </summary>
    public void Delete(string packageId)
    {
        if (RestorePoints.Protects(store, packageId)) throw new InvalidOperationException(RestorePoints.KeptReason);
        var referencedBy = store.GetProfiles().Where(p => p.Entries.Any(e => e.PackageId == packageId)).Select(p => p.Name).ToList();
        if (referencedBy.Count > 0) throw new InvalidOperationException(I18n.Format($"package is used by {Plural.Word(referencedBy.Count, "profile")}: {string.Join(", ", referencedBy)}"));
        if (store.GetPackagesInRecentGenerations(1).Contains(packageId)) throw new InvalidOperationException(I18n.Text("still in the game; apply first, then delete"));
        var unfinished = store.GetUnfinishedOperation();
        if (unfinished is not null && Json.Deserialize<DeploymentSnapshot>(unfinished.TargetSnapshotJson).IncludedPackages.Contains(packageId))
            throw new InvalidOperationException(I18n.Text("package is needed by an unfinished operation"));
        if (store.GetLedger().Values.Any(l => l.Owner == packageId)) throw new InvalidOperationException(I18n.Text("still in the game; apply first, then delete"));

        var root = paths.PackageRoot(packageId);
        var doomed = paths.DeletingRoot(packageId);
        // no folder under the old name: an earlier delete was cut short after the rename and is finished here
        var renamed = Directory.Exists(root);
        if (renamed)
        {
            try
            {
                if (Directory.Exists(doomed)) DeleteTree(doomed); // what an earlier try left under the same name
                MoveFolder(root, doomed);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new IOException(FolderInUse, ex);
            }
        }
        try { store.DeletePackageRecord(packageId); }
        catch
        {
            if (renamed)
            {
                try { MoveFolder(doomed, root); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            throw;
        }
        try { DeleteTree(doomed); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ActivityLog.Write("cleanup", $"package {packageId} deleted, but its folder could not be removed completely ({ex.GetType().Name}); it stays in packages as {LibraryPaths.DeletingPrefix}{packageId}");
        }
    }

    /// <summary>
    /// Whether <see cref="Delete"/> could take the package's folder right now: the folder is renamed to its deleting
    /// name and straight back. False only when the rename is refused (another program holds something inside);
    /// nothing has changed then. Callers ask before they change anything a refused delete could not undo.
    /// </summary>
    public bool FolderIsFree(string packageId)
    {
        var root = paths.PackageRoot(packageId);
        var doomed = paths.DeletingRoot(packageId);
        // nothing to rename, or an earlier try left the deleting name behind: Delete finds out for itself
        if (!Directory.Exists(root) || Directory.Exists(doomed)) return true;
        try { MoveFolder(root, doomed); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        try { MoveFolder(doomed, root); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // it went and does not come back: Delete goes on from the deleting name, and so does the next open
            ActivityLog.Write("cleanup", $"package {packageId}: its folder could not be renamed back from {LibraryPaths.DeletingPrefix}{packageId} ({ex.GetType().Name})");
        }
        return true;
    }

    /// <summary>
    /// Repairs deletes that were cut short between the rename and the record: a folder under the deleting name whose
    /// record still exists goes back to its own name, so the mod is whole again. When the package's own folder is
    /// there too, that one is kept and the deleting one is left alone (the library check lists it as a leftover).
    /// A folder without a record is a finished delete and is not touched. Returns how many folders went back.
    /// </summary>
    public int RestoreInterruptedDeletes()
    {
        if (!Directory.Exists(paths.Packages)) return 0;
        var restored = 0;
        foreach (var dir in Directory.EnumerateDirectories(paths.Packages, LibraryPaths.DeletingPrefix + "pkg-*").ToList())
        {
            var packageId = Path.GetFileName(dir)[LibraryPaths.DeletingPrefix.Length..];
            if (store.GetPackage(packageId) is null) continue;
            var root = paths.PackageRoot(packageId);
            if (Directory.Exists(root))
            {
                ActivityLog.Write("cleanup", $"package {packageId}: its folder is in place; {LibraryPaths.DeletingPrefix}{packageId} next to it stays as a leftover");
                continue;
            }
            try
            {
                MoveFolder(paths.DeletingRoot(packageId), root);
                restored++;
                ActivityLog.Write("cleanup", $"package {packageId}: a delete was cut short before its record went; its folder was moved back from {LibraryPaths.DeletingPrefix}{packageId}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ActivityLog.Write("cleanup", $"package {packageId}: its folder could not be moved back from {LibraryPaths.DeletingPrefix}{packageId} ({ex.GetType().Name}); delete the mod again or restart AFTERLIFE");
            }
        }
        return restored;
    }

    private static bool IsInside(string file, string dir) =>
        Path.GetFullPath(file).StartsWith(Path.GetFullPath(dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static string Slug(string s)
    {
        var chars = s.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        var slug = new string(chars).Trim('-');
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Length > 24 ? slug[..24].Trim('-') : (slug.Length == 0 ? "mod" : slug);
    }

    /// <summary>
    /// Best-effort name/version from the archive file name. Nexus downloads look like
    /// "Mod Name-1234-1-2-3-1700000000.zip" (name, mod id, version, upload time).
    /// </summary>
    public static (string Name, string Version, string? NexusModId) GuessFromFileName(string file)
    {
        var stem = Path.GetFileNameWithoutExtension(file);
        var nexus = System.Text.RegularExpressions.Regex.Match(stem, @"^(?<name>.+?)-(?<id>\d{1,7})-(?<ver>\d+(?:-\d+){0,4}[a-z]?)-(?<ts>\d{9,11})$");
        if (nexus.Success)
            return (nexus.Groups["name"].Value.Trim(), nexus.Groups["ver"].Value.Replace('-', '.'), nexus.Groups["id"].Value);
        // newer Nexus names "Name-4885-0.2.27-2026-10-26T22-14Z-cB3xB00IB" (separators may also be spaces)
        var dated = System.Text.RegularExpressions.Regex.Match(stem,
            @"^(?<name>.+?)[-\s]+(?<id>\d{1,7})[-\s]+v?(?<ver>\d+(?:[.\-]\d+){0,4}[a-z]?)[-\s]+(?<ts>\d{4}-\d{2}-\d{2}T\d{2}[-:]?\d{2}(?:[-:]?\d{2})?Z?)(?:[-\s]+[A-Za-z0-9]{1,16})?$");
        if (dated.Success)
            return (dated.Groups["name"].Value.Trim(), dated.Groups["ver"].Value.Replace('-', '.'), dated.Groups["id"].Value);
        var plain = System.Text.RegularExpressions.Regex.Match(stem, @"^(?<name>.*?)[\s_\-]*v?(?<ver>\d+(?:[.\-_]\d+){1,3}[a-z]?)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (plain.Success && plain.Groups["name"].Value.Trim().Length > 0)
            return (plain.Groups["name"].Value.Trim(), plain.Groups["ver"].Value.Replace('-', '.').Replace('_', '.'), null);
        return (stem, "unknown", null);
    }
}
