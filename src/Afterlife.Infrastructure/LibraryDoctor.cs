using Afterlife.Core;

namespace Afterlife.Infrastructure;

public sealed record DamagedPackage(PackageManifest Package, IReadOnlyList<string> Problems);

/// <summary>Check the immutable contents described by the library database, independently of the game.</summary>
public static class LibraryDoctor
{
    private static readonly PhysicalFileOps Fs = new();

    public static IReadOnlyList<string> Check(InstallCoordinator c, IReadOnlyCollection<string> packageIds)
    {
        var packages = c.Store.GetPackages().ToDictionary(p => p.PackageId);
        var problems = new List<string>();
        foreach (var id in packageIds.Distinct())
        {
            if (!packages.TryGetValue(id, out var p)) problems.Add(I18n.Format($"Package {id} is missing from the library."));
            else problems.AddRange(Inspect(c.Library, p, default).Select(reason => $"{Label(p)} · {reason}"));
        }
        return problems;
    }

    public static IReadOnlyList<DamagedPackage> Scan(InstallCoordinator c, CancellationToken token = default,
        IProgress<string>? progress = null)
    {
        var packages = c.Store.GetPackages();
        var damaged = new List<DamagedPackage>();
        var n = 0;
        foreach (var p in packages)
        {
            token.ThrowIfCancellationRequested();
            progress?.Report(I18n.Format($"Checking {++n} / {packages.Count} · {Label(p)}"));
            var problems = Inspect(c.Library, p, token);
            if (problems.Count != 0) damaged.Add(new DamagedPackage(p, problems));
        }
        token.ThrowIfCancellationRequested();
        c.ScanService.DamagedPackages.Clear();
        foreach (var result in damaged)
            c.ScanService.DamagedPackages[result.Package.PackageId] = I18n.Format($"{result.Problems[0]}. Run LIBRARY DOCTOR to repair.");
        c.ScanService.SeenSources.Clear();
        return damaged;
    }

    private static string Label(PackageManifest p) => $"{p.ModName} {p.Version}".TrimEnd();

    private static List<string> Inspect(LibraryPaths library, PackageManifest p, CancellationToken token)
    {
        var problems = new List<string>();
        foreach (var file in p.Files)
        {
            token.ThrowIfCancellationRequested();
            var reason = Problem(library, p.PackageId, file.StoredPath, file.Size, file.Hash, token);
            if (reason is not null) problems.Add($"{file.Target} · {reason}");
        }
        return problems;
    }

    // Only the payloads this plan actually reads can block it. Removing a broken mod must remain possible.
    internal static IReadOnlyList<Issue> CheckSources(LibraryPaths library, AfterlifeStore store, Plan plan,
        HashSet<(string PackageId, string StoredPath)>? seen)
    {
        var issues = new List<Issue>();
        Dictionary<string, PackageManifest>? packages = null;
        foreach (var step in plan.Steps)
        {
            if (step.SourceStoredPath is not { } stored || step.Owner is not { } owner) continue;
            if (seen?.Contains((owner, stored)) == true) continue;
            var problem = Problem(library, owner, stored, step.NewSize, seen is null ? step.NewHash : null, default);
            if (problem is null) { seen?.Add((owner, stored)); continue; }
            packages ??= store.GetPackages().ToDictionary(p => p.PackageId);
            var label = packages.TryGetValue(owner, out var p) ? Label(p) : owner;
            issues.Add(new Issue(IssueKind.MissingPackage, Severity.Blocking,
                I18n.Format($"{label} · {step.Path} is {problem} in the library. Run LIBRARY DOCTOR or import the same archive again."), owner, step.Path));
        }
        return issues;
    }

    private static string? Problem(LibraryPaths library, string packageId, string stored, long size, string? hash, CancellationToken token)
    {
        try
        {
            var path = library.PackageFile(packageId, stored);
            if (hash is not null) Fs.EnsureNoReparsePoints(library.Root, path);
            var meta = Fs.GetMeta(path);
            if (meta is null) return I18n.Text("missing");
            if (meta.Size != size) return I18n.Text("the wrong size");
            if (hash is null) return null;
            return FileHash(path, token) == hash ? null : I18n.Text("changed");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return I18n.Format($"unreadable ({ex.Message})"); }
    }

    private static string FileHash(string path, CancellationToken token)
    {
        if (!token.CanBeCanceled) return Fs.Hash(path);
        using var stream = File.OpenRead(path);
        var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(1 << 20);
        try
        {
            var hash = new System.IO.Hashing.XxHash128();
            int read;
            while ((read = stream.Read(buffer)) != 0)
            {
                token.ThrowIfCancellationRequested();
                hash.Append(buffer.AsSpan(0, read));
            }
            return Convert.ToHexStringLower(hash.GetHashAndReset());
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
    }

    public static NxmLink? ExactDownload(PackageManifest p) =>
        p.Origin == PackageOrigin.Nexus && p.NexusModId is { Length: > 0 } mod && mod.All(char.IsAsciiDigit)
            && p.NexusFileId is { Length: > 0 } file && file.All(char.IsAsciiDigit)
            ? new NxmLink(NxmLink.Cyberpunk, mod, file, null, null) : null;

    /// <summary>Use the importer's path and size checks, without registering a new mod or changing a profile.</summary>
    public static ImportResult Repair(InstallCoordinator c, string packageId, string archive, string? variant = null)
    {
        using var installLock = InstallLock.Acquire(c.Library, c.GameRoot);
        var p = c.Store.GetPackage(packageId) ?? throw new ImportException(I18n.Format($"Unknown package {packageId}."));
        var request = new ImportRequest(archive, Options: new ImportOptions(variant)) { RepairTarget = p };
        var result = c.Packages.Import(request);
        if (result.Analysis.Status == ImportStatus.NeedsFomod && result.Analysis.FomodConfigPath is { } config)
        {
            var files = c.ReadFomod(archive, config).Resolve(p.FomodChoices ?? []);
            result = c.Packages.Import(request with { Options = new ImportOptions(variant) { FomodFiles = files } });
        }
        if (result.Succeeded) c.ScanService.DamagedPackages.Remove(packageId);
        return result;
    }

    // Each replacement is independently verified and atomic. A retry after interruption only fixes remaining files.
    internal static int RestoreFiles(LibraryPaths library, PackageManifest target, PackageManifest source, string sourceFiles)
    {
        if (target.ManifestDigest != source.ManifestDigest || ContentHash.ManifestDigest(target.Files) != source.ManifestDigest)
            throw new ImportException(I18n.Format($"The archive does not match {Label(target)}. Select the same version and variant."));
        var byTarget = source.Files.ToDictionary(f => f.Target, StringComparer.OrdinalIgnoreCase);
        var count = 0;
        foreach (var f in target.Files)
        {
            if (Problem(library, target.PackageId, f.StoredPath, f.Size, f.Hash, default) is null) continue;
            var from = GamePath.Parse(byTarget[f.Target].StoredPath).ToOsPath(sourceFiles);
            var dest = library.PackageFile(target.PackageId, GamePath.Parse(f.StoredPath).Value);
            Fs.EnsureNoReparsePoints(library.Root, from);
            Fs.EnsureNoReparsePoints(library.Root, dest);
            ReplaceVerified(from, dest, f);
            count++;
        }
        if (count > 0) ActivityLog.Write("repair", $"{Label(target)} [{target.PackageId}] · restored {Plural.Of(count, "file")}");
        return count;
    }

    private static void ReplaceVerified(string from, string dest, PackageFile f)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        var tmp = Path.Combine(Path.GetDirectoryName(dest)!, $".repair-{Guid.NewGuid():N}.tmp");
        try
        {
            Fs.CopyToTemp(from, tmp);
            if (Fs.GetMeta(tmp)?.Size != f.Size || Fs.Hash(tmp) != f.Hash)
                throw new ImportException(I18n.Format($"Could not verify the replacement for {f.Target}."));
            File.SetAttributes(tmp, FileAttributes.ReadOnly);
            var current = new FileInfo(dest);
            if (!current.Exists) Fs.MoveNoOverwrite(tmp, dest);
            else
            {
                var oldAttributes = current.Attributes;
                if (current.IsReadOnly) current.IsReadOnly = false;
                try { Fs.MoveReplace(tmp, dest); }
                catch
                {
                    if (File.Exists(dest)) File.SetAttributes(dest, oldAttributes);
                    throw;
                }
            }
        }
        finally { if (File.Exists(tmp)) Fs.Delete(tmp); }
    }
}
