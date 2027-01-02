using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>
/// A folder in <c>packages</c> of the library that nothing in the store points to. <see cref="Name"/> is what its own
/// files say (null when nothing could be read), <see cref="LastChanged"/> the newest time found anywhere inside.
/// </summary>
public sealed record LeftoverFolder(string Id, string? Name, long Bytes, DateTimeOffset LastChanged);

/// <summary>A folder that was asked to go and stayed, with the reason. <see cref="InUse"/>: another program holds it.</summary>
public sealed record KeptLeftover(string Id, string Reason, bool InUse);

public sealed record LeftoverDeletion(IReadOnlyList<LeftoverFolder> Deleted, IReadOnlyList<KeptLeftover> Kept)
{
    public long Freed => Deleted.Sum(d => d.Bytes);
}

/// <summary>
/// Finds and deletes package folders without a record. Everything here errs on the side of keeping a folder: no
/// store, an unreadable store, a store that describes none of the folders, an interrupted change, a busy install,
/// a link inside the folder or anything written in the last ten minutes all mean "not a leftover".
/// It only reports what it sees; why a folder was left behind is not known and never claimed.
/// </summary>
public sealed class LibraryLeftovers(LibraryPaths paths, AfterlifeStore? store, string gameRoot)
{
    /// <summary>A folder with anything newer than this may belong to an import that is still being recorded.</summary>
    public static readonly TimeSpan MinAge = TimeSpan.FromMinutes(10);

    /// <summary>Shown where a folder holds nothing a name can be read from.</summary>
    public static string NoName => I18n.Text("no name found");

    // Exactly what PackageLibrary creates, also under the name a folder carries while its mod is being deleted
    // (a delete that could not finish leaves it so); a folder somebody copied or renamed by hand is never ours to judge.
    private static readonly Regex IdPattern = new("^(" + Regex.Escape(LibraryPaths.DeletingPrefix) + ")?pkg-[0-9a-f]{12}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>The package a folder name stands for: the name itself, or what follows the deleting prefix.</summary>
    private static string PackageOf(string folder) =>
        folder.StartsWith(LibraryPaths.DeletingPrefix, StringComparison.OrdinalIgnoreCase) ? folder[LibraryPaths.DeletingPrefix.Length..] : folder;

    /// <summary>
    /// Whether a folder belongs to something the store knows. A folder under the deleting name does not when the
    /// package's own folder is there too: the record points to that one (a delete cut short leaves only one of them).
    /// </summary>
    private bool IsUsed(HashSet<string> used, string folder)
    {
        var package = PackageOf(folder);
        if (!used.Contains(package)) return false;
        return package.Length == folder.Length || !Directory.Exists(paths.PackageRoot(package));
    }

    private static string Busy => I18n.Text("AFTERLIFE is working with the library, or its records could not be read");

    /// <summary>The clock, replaceable in tests.</summary>
    public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.UtcNow;

    /// <summary>Folders in <c>packages</c> that are safe to offer for deletion; empty whenever anything is in doubt.</summary>
    public IReadOnlyList<LeftoverFolder> Find()
    {
        if (store is null || !Directory.Exists(paths.Packages)) return [];
        InstallLock gate;
        try { gate = InstallLock.Acquire(paths, gameRoot); }
        catch (InstallBusyException) { return []; }
        using (gate)
        {
            var used = UsedIds();
            if (used is null) return [];
            var found = new List<LeftoverFolder>();
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(paths.Packages))
                {
                    var id = Path.GetFileName(dir);
                    if (!IdPattern.IsMatch(id) || IsUsed(used, id)) continue;
                    if (Inspect(paths.PackageRoot(id)) is { HasLink: false } tree && !IsYoung(tree))
                        found.Add(new LeftoverFolder(id, ReadName(paths.PackageRoot(id)), tree.Bytes, tree.Newest));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
            if (found.Count > 0)
                ActivityLog.Write("cleanup", $"library check: {Plural.Of(found.Count, "leftover folder")} in packages (no record)");
            return found.OrderBy(f => f.LastChanged).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
        }
    }

    /// <summary>
    /// Deletes the named folders one by one. Each is checked again right before it goes: still no record, nothing
    /// refers to it, nothing new inside, no link, no file held by another program. A folder that fails stays and is
    /// reported; the others still go. Deleted for good (not the Recycle Bin).
    /// </summary>
    public LeftoverDeletion Delete(IReadOnlyCollection<string> ids)
    {
        var wanted = ids.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        LeftoverDeletion KeepAll(string reason) => new([], wanted.Select(id => new KeptLeftover(id, reason, false)).ToList());

        if (store is null) return KeepAll(I18n.Text("the library is not open"));
        InstallLock gate;
        try { gate = InstallLock.Acquire(paths, gameRoot); }
        catch (InstallBusyException) { return KeepAll(Busy); }
        using (gate)
        {
            var deleted = new List<LeftoverFolder>();
            var kept = new List<KeptLeftover>();
            foreach (var id in wanted)
            {
                var (folder, why) = DeleteOne(id);
                if (folder is not null)
                {
                    deleted.Add(folder);
                    ActivityLog.Write("cleanup", $"deleted leftover folder {folder.Id} ({Mb(folder.Bytes)}, name in its files: {folder.Name ?? NoName})");
                }
                else if (why is not null)
                {
                    kept.Add(why);
                    ActivityLog.Write("cleanup", $"kept leftover folder {why.Id} ({why.Reason})");
                }
            }
            return new LeftoverDeletion(deleted, kept);
        }
    }

    /// <summary>One folder: the deleted folder, or why it stays. Both null when it is not there any more.</summary>
    private (LeftoverFolder? Deleted, KeptLeftover? Kept) DeleteOne(string id)
    {
        KeptLeftover Keep(string reason, bool inUse = false) => new(id, reason, inUse);

        if (!IdPattern.IsMatch(id)) return (null, Keep(I18n.Text("not a package folder of the library")));
        var root = paths.PackageRoot(id);
        if (!Directory.Exists(root)) return (null, null);
        // the records are read again for every folder: a mod recorded since the list was shown keeps its files
        var used = UsedIds();
        if (used is null) return (null, Keep(Busy));
        if (IsUsed(used, id)) return (null, Keep(I18n.Text("it belongs to a mod now")));
        var tree = Inspect(root);
        if (tree is null) return (null, Keep(I18n.Text("it could not be read")));
        if (tree.HasLink) return (null, Keep(I18n.Text("it holds a link to another place")));
        if (IsYoung(tree)) return (null, Keep(I18n.Text("something in it changed in the last 10 minutes")));
        var folder = new LeftoverFolder(id, ReadName(root), tree.Bytes, tree.Newest);
        // all or nothing: a folder with one held file is not started at all
        try
        {
            foreach (var file in tree.Files)
                using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None)) { }
        }
        catch (FileNotFoundException) { return (null, Keep(I18n.Text("it changed while it was checked"))); }
        catch (DirectoryNotFoundException) { return (null, Keep(I18n.Text("it changed while it was checked"))); }
        catch (IOException) { return (null, Keep(I18n.Text("in use by another program"), inUse: true)); }
        catch (UnauthorizedAccessException) { return (null, Keep(I18n.Text("access to it was refused"))); }
        try
        {
            foreach (var file in tree.Files)
            {
                File.SetAttributes(file, FileAttributes.Normal); // imported files are read-only
                File.Delete(file);
            }
            // never recursive: only what was seen goes, deepest first; anything that appeared meanwhile stops it
            foreach (var dir in tree.Dirs.OrderByDescending(d => d.Length)) Directory.Delete(dir, recursive: false);
            Directory.Delete(root, recursive: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, Keep(I18n.Text("it could not be deleted completely: ") + ex.Message, inUse: IsSharingViolation(ex)));
        }
        return (folder, null);
    }

    /// <summary>
    /// Every package id the store knows or refers to, compared without case (Windows folder names). Null when the
    /// store cannot vouch for the folders: it is missing, unreadable, waits for recovery, or none of its records has
    /// a folder here (an empty or foreign database next to somebody's mods).
    /// </summary>
    private HashSet<string>? UsedIds()
    {
        if (store is null) return null;
        try
        {
            if (store.GetUnfinishedOperation() is not null) return null;
            var records = store.GetPackages();
            if (!records.Any(p => Directory.Exists(paths.PackageRoot(p.PackageId)))) return null;
            var used = new HashSet<string>(records.Select(p => p.PackageId), StringComparer.OrdinalIgnoreCase);
            // a reference without a record should not exist; if one does, the folder is not ours to call unused
            foreach (var profile in store.GetProfiles())
            {
                used.UnionWith(profile.Entries.Select(e => e.PackageId));
                used.UnionWith(profile.PathWinners.Values);
                used.UnionWith(profile.Overrides.Select(o => o.PackageId));
            }
            used.UnionWith(store.GetLedger().Values.Select(l => l.Owner));
            used.UnionWith(store.GetPackagesInRecentGenerations());
            foreach (var collection in CollectionStore.List(store)) used.UnionWith(collection.PackageOf.Values);
            return used;
        }
        catch (Exception)
        {
            // whatever went wrong while reading the records: without them nothing is a leftover
            return null;
        }
    }

    private bool IsYoung(Tree tree) => tree.Newest > Now() - MinAge;

    private sealed record Tree(long Bytes, DateTimeOffset Newest, bool HasLink, List<string> Files, List<string> Dirs);

    /// <summary>
    /// Walks a folder without ever entering a link or junction (finding one ends the walk with HasLink).
    /// Null when the folder cannot be read.
    /// </summary>
    private static Tree? Inspect(string root)
    {
        var files = new List<string>();
        var dirs = new List<string>();
        try
        {
            var top = new DirectoryInfo(root);
            if (!top.Exists) return null;
            long bytes = 0;
            var newest = Stamp(top);
            if (IsLink(top)) return new Tree(0, newest, true, files, dirs);
            var pending = new Stack<DirectoryInfo>();
            pending.Push(top);
            while (pending.Count > 0)
            {
                foreach (var entry in pending.Pop().EnumerateFileSystemInfos())
                {
                    if (IsLink(entry)) return new Tree(bytes, newest, true, files, dirs);
                    var stamp = Stamp(entry);
                    if (stamp > newest) newest = stamp;
                    if (entry is DirectoryInfo dir)
                    {
                        dirs.Add(dir.FullName);
                        pending.Push(dir);
                    }
                    else if (entry is FileInfo file)
                    {
                        bytes += file.Length;
                        files.Add(file.FullName);
                    }
                }
            }
            return new Tree(bytes, newest, false, files, dirs);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static bool IsLink(FileSystemInfo entry) =>
        (entry.Attributes & FileAttributes.ReparsePoint) != 0 || entry.LinkTarget is not null;

    private static DateTimeOffset Stamp(FileSystemInfo entry)
    {
        var created = entry.CreationTimeUtc;
        var written = entry.LastWriteTimeUtc;
        return new DateTimeOffset(created > written ? created : written, TimeSpan.Zero);
    }

    private static bool IsSharingViolation(Exception ex) =>
        ex is IOException && (ex.HResult & 0xFFFF) is 32 or 33; // ERROR_SHARING_VIOLATION, ERROR_LOCK_VIOLATION

    private static string Mb(long bytes) => ByteSize.Format(bytes);

    // ---------- a name from the files ----------

    // folders whose children are named after the mod, in the order they are tried
    private static readonly string[][] NamedFolders =
    [
        ["files", "mods"],
        ["files", "bin", "x64", "plugins", "cyber_engine_tweaks", "mods"],
        ["files", "r6", "scripts"],
        ["files", "r6", "tweaks"],
    ];

    /// <summary>
    /// The package folder holds only the mod's files (the manifest lives in the store), so the name is read from
    /// them: a REDmod's info.json, else the mod's own folder, else its first .archive. Null when none of that is there.
    /// </summary>
    private static string? ReadName(string root)
    {
        try
        {
            if (Sub(root, "files", "mods") is { } redmods)
                foreach (var mod in Children(redmods))
                    if (RedmodName(mod) is { } fromInfo) return fromInfo;
            foreach (var parts in NamedFolders)
                if (Sub(root, parts) is { } parent && Children(parent).FirstOrDefault() is { } first) return Clean(first.Name);
            if (Sub(root, "files", "archive", "pc", "mod") is { } archives)
            {
                var archive = archives.EnumerateFiles()
                    .Where(f => !IsLink(f) && f.Extension.Equals(".archive", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                if (archive is not null) return Clean(Path.GetFileNameWithoutExtension(archive.Name));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return null;
    }

    /// <summary>"name version" from the info.json of a REDmod folder; null when it has none or it says nothing.</summary>
    private static string? RedmodName(DirectoryInfo mod)
    {
        var info = mod.EnumerateFiles().FirstOrDefault(f => !IsLink(f) && f.Name.Equals("info.json", StringComparison.OrdinalIgnoreCase));
        if (info is null || info.Length > 64 * 1024) return null;
        using var doc = JsonDocument.Parse(File.ReadAllText(info.FullName), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
        string? Text(string key) =>
            doc.RootElement.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        return Clean($"{Text("name")} {Text("version")}");
    }

    /// <summary>The sub-folder at the given steps (names compared without case), or null; never through a link.</summary>
    private static DirectoryInfo? Sub(string root, params string[] parts)
    {
        var current = new DirectoryInfo(root);
        foreach (var part in parts)
        {
            if (!current.Exists || IsLink(current)) return null;
            var next = current.EnumerateDirectories().FirstOrDefault(d => d.Name.Equals(part, StringComparison.OrdinalIgnoreCase));
            if (next is null) return null;
            current = next;
        }
        return current.Exists && !IsLink(current) ? current : null;
    }

    private static IEnumerable<DirectoryInfo> Children(DirectoryInfo dir) =>
        dir.EnumerateDirectories().Where(d => !IsLink(d)).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>One short line, or null when nothing is left.</summary>
    private static string? Clean(string? text)
    {
        if (text is null) return null;
        var line = new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        if (line.Length > 80) line = line[..80].TrimEnd() + "…";
        return line.Length == 0 ? null : line;
    }
}
