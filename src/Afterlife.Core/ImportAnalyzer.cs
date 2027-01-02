namespace Afterlife.Core;

public sealed record ArchiveEntryInfo(string RawPath, long Size);

public enum ImportStatus { Ok, NeedsChoice, Rejected, NeedsFomod }

public sealed record MappedEntry(string RawPath, GamePath Target, long Size);

public sealed record ImportAnalysis(
    ImportStatus Status,
    IReadOnlyList<MappedEntry> Mapped,
    IReadOnlyList<string> Ignored,
    IReadOnlyList<string> RootCandidates,
    IReadOnlyList<string> Problems,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Provides,
    IReadOnlyList<RequirementSpec> Requirements)
{
    /// <summary>Rejected only because a framework contract is unverified; an explicit test import is possible.</summary>
    public bool UnverifiedFrameworkOnly { get; init; }
    /// <summary>Archive path of fomod/ModuleConfig.xml when the mod has an installer with options.</summary>
    public string? FomodConfigPath { get; init; }
}

public sealed record ImportLimits(int MaxFiles = 20_000, long MaxTotalBytes = 8L * 1024 * 1024 * 1024)
{
    public static ImportLimits Default { get; } = new();
}

public sealed record ImportOptions(string? ForcedRoot = null, bool AllowUnverifiedFrameworks = false)
{
    /// <summary>Files chosen in the FOMOD installer (relative to the folder that contains fomod/).</summary>
    public IReadOnlyList<FomodFile>? FomodFiles { get; init; }
}

/// <summary>
/// Decides where files from an archive go in the game folder. Pure logic, no IO.
/// Normative rules: AFTERLIFE-architektura-v2.1.md, "Import a bezpečnost" and "Podporované typy modů v MVP".
/// </summary>
public static class ImportAnalyzer
{
    private static readonly string[] KnownTopDirs = { "ARCHIVE", "R6", "BIN", "RED4EXT", "ENGINE" };
    private static readonly string[] DocExtensions = { ".txt", ".md", ".pdf", ".png", ".jpg", ".jpeg", ".webp", ".gif", ".url", ".html", ".htm", ".rtf" };
    private static readonly string[] ScriptExtensions = { ".bat", ".cmd", ".ps1", ".vbs", ".msi" };

    public static ImportAnalysis Analyze(IReadOnlyList<ArchiveEntryInfo> entries, ImportOptions? options = null, ImportLimits? limits = null)
    {
        options ??= new ImportOptions();
        limits ??= ImportLimits.Default;
        var problems = new List<string>();
        var warnings = new List<string>();

        var overLimit = CheckLimits(entries, limits);
        if (overLimit is not null) return overLimit;

        // 1. Every entry path must be safe, and must stay unique after Windows normalization.
        var parsed = ParseEntries(entries, problems);
        if (problems.Count > 0) return new ImportAnalysis(ImportStatus.Rejected, [], [], [], problems, warnings, [], []);

        if (parsed.Any(x => ScriptExtensions.Contains(x.Path.Extension)))
            warnings.Add(I18n.Text("archive contains scripts or installers; AFTERLIFE never runs them"));

        // 2. Installers with options (FOMOD): the chosen files become a plain folder.
        bool hasFomod = parsed.Any(x => x.Path.Key.EndsWith("FOMOD/MODULECONFIG.XML", StringComparison.Ordinal));
        if (hasFomod && options.ForcedRoot is null)
        {
            var fomodAnswer = MapFomodChoice(parsed, options, warnings, out var remapped);
            if (fomodAnswer is not null) return fomodAnswer;
            parsed = remapped;
            options = options with { ForcedRoot = "" };
        }
        parsed = PutBareRedmodUnderMods(parsed);
        bool hasRedmod = parsed.Any(x => IsRedmodInfo(x.Path));

        // 3. Root detection.
        IReadOnlyList<(ArchiveEntryInfo Entry, GamePath Path)> scope = parsed;
        string root;
        if (options.ForcedRoot is not null)
        {
            root = NormalizeRoot(options.ForcedRoot);
            scope = parsed.Where(x => root.Length == 0 || x.Path.Key.StartsWith(root.ToUpperInvariant() + "/", StringComparison.Ordinal)).ToList();
            if (scope.Count == 0) return Reject(I18n.Format($"no files under chosen folder '{options.ForcedRoot}'"));
        }
        else
        {
            var undecided = DetectRoot(parsed, hasRedmod, warnings, options, out root);
            if (undecided is not null) return undecided;
        }

        // 4. Map entries under the root; only known top-level game folders are deployed.
        return MapUnderRoot(scope, root, warnings, options);
    }

    private static ImportAnalysis? CheckLimits(IReadOnlyList<ArchiveEntryInfo> entries, ImportLimits limits)
    {
        if (entries.Count == 0) return Reject(I18n.Text("archive contains no files"));
        if (entries.Count > limits.MaxFiles) return Reject(I18n.Format($"archive has {entries.Count} files (limit {limits.MaxFiles})"));
        var declared = entries.Sum(e => Math.Max(0, e.Size));
        if (declared > limits.MaxTotalBytes) return Reject(I18n.Format($"archive declares {declared} bytes (limit {limits.MaxTotalBytes})"));
        return null;
    }

    /// <summary>Parses every entry path; unsafe paths and paths that collide on Windows go to <paramref name="problems"/>.</summary>
    private static List<(ArchiveEntryInfo Entry, GamePath Path)> ParseEntries(IReadOnlyList<ArchiveEntryInfo> entries, List<string> problems)
    {
        var parsed = new List<(ArchiveEntryInfo Entry, GamePath Path)>();
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in entries)
        {
            if (!GamePath.TryCreate(e.RawPath, out var p, out var err))
            {
                problems.Add(I18n.Format($"unsafe path '{e.RawPath}': {err}"));
                continue;
            }
            if (seen.TryGetValue(p.Key, out var other))
            {
                problems.Add(I18n.Format($"paths collide on Windows: '{other}' and '{e.RawPath}'"));
                continue;
            }
            seen[p.Key] = e.RawPath;
            parsed.Add((e, p));
        }
        return parsed;
    }

    /// <summary>
    /// FOMOD installer: without a choice asks for one; with a choice returns null and the chosen files
    /// in <paramref name="remapped"/>, at their game paths. Any other result is the final answer.
    /// </summary>
    private static ImportAnalysis? MapFomodChoice(List<(ArchiveEntryInfo Entry, GamePath Path)> parsed, ImportOptions options, List<string> warnings,
        out List<(ArchiveEntryInfo Entry, GamePath Path)> remapped)
    {
        remapped = new List<(ArchiveEntryInfo Entry, GamePath Path)>();
        var config = parsed.Where(x => x.Path.Key.EndsWith("FOMOD/MODULECONFIG.XML", StringComparison.Ordinal)).OrderBy(x => x.Path.Value.Length).First();
        if (options.FomodFiles is null)
            return new ImportAnalysis(ImportStatus.NeedsFomod, [], [], [], [I18n.Text("the mod has an installer with options")], warnings, [], []) { FomodConfigPath = config.Entry.RawPath };
        // the chosen files become the archive content, at their game paths
        var mappedFomod = Fomod.Map(parsed.Select(x => x.Entry.RawPath), Fomod.RootOf(config.Path.Value), options.FomodFiles);
        if (mappedFomod.Count == 0) return Reject(I18n.Text("the chosen installer options contain no files"));
        var byRaw = parsed.ToDictionary(x => x.Entry.RawPath, x => x.Entry, StringComparer.Ordinal);
        foreach (var (raw, target) in mappedFomod)
        {
            if (!GamePath.TryCreate(target, out var gp, out var why)) return Reject(I18n.Format($"installer writes to an invalid path '{target}': {why}"));
            remapped.Add((byRaw[raw] with { RawPath = raw }, gp));
        }
        return null;
    }

    /// <summary>REDmod without the mods/ folder ("Name/info.json" next to archives/, scripts/, tweaks/ or customSounds/): put it under mods/.</summary>
    private static List<(ArchiveEntryInfo Entry, GamePath Path)> PutBareRedmodUnderMods(List<(ArchiveEntryInfo Entry, GamePath Path)> parsed)
    {
        if (parsed.Any(x => IsRedmodInfo(x.Path))) return parsed;
        var bare = BareRedmodRoots(parsed.Select(x => x.Path));
        if (bare.Count != 1 || RootCandidates(parsed.Select(x => x.Path)).Count != 0) return parsed;
        var (prefix, name) = bare[0];
        var start = prefix.Length == 0 ? "" : prefix + "/";
        return parsed.Where(x => x.Path.Value.StartsWith(start + name + "/", StringComparison.OrdinalIgnoreCase))
            .Select(x => (x.Entry, GamePath.Parse(start + "mods/" + x.Path.Value[start.Length..]))).ToList();
    }

    /// <summary>
    /// Finds the install root when no folder was chosen. Returns null with the root, or the final answer
    /// (a choice between variants, loose archives, a reject).
    /// </summary>
    private static ImportAnalysis? DetectRoot(List<(ArchiveEntryInfo Entry, GamePath Path)> parsed, bool hasRedmod, List<string> warnings, ImportOptions options,
        out string root)
    {
        root = "";
        var candidates = RootCandidates(parsed.Where(x => !IsRedmodPath(x.Path)).Select(x => x.Path));
        if (hasRedmod)
        {
            // REDmods are supported: mods/<Name>/… goes to the game as is; legacy folders next to it too
            var redRoots = parsed.Where(x => IsRedmodInfo(x.Path)).Select(x => RedmodPrefix(x.Path)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (redRoots.Count > 1)
                return new ImportAnalysis(ImportStatus.NeedsChoice, [], [], redRoots.Order(StringComparer.Ordinal).ToList(),
                    [I18n.Text("archive contains several install variants; choose one")], warnings, [], []);
            if (candidates.Count == 0 || (candidates.Count == 1 && string.Equals(candidates[0], redRoots[0], StringComparison.OrdinalIgnoreCase)))
                candidates = [redRoots[0]];
            else
                return new ImportAnalysis(ImportStatus.NeedsChoice, [], [], candidates.Append(redRoots[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    [I18n.Text("archive contains several install variants; choose one")], warnings, [], []);
        }
        if (candidates.Count > 1)
            return new ImportAnalysis(ImportStatus.NeedsChoice, [], [], candidates,
                [I18n.Text("archive contains several install variants; choose one")], warnings, [], []);
        if (candidates.Count == 1)
        {
            root = candidates[0];
            return null;
        }
        return MapLooseArchives(parsed, warnings, options);
    }

    /// <summary>Loose .archive / .xl files without game folder structure: all from one folder go to archive/pc/mod.</summary>
    private static ImportAnalysis MapLooseArchives(List<(ArchiveEntryInfo Entry, GamePath Path)> parsed, List<string> warnings, ImportOptions options)
    {
        var content = parsed.Where(x => !DocExtensions.Contains(x.Path.Extension)).ToList();
        if (content.Count > 0 && content.All(x => x.Path.Extension is ".archive" or ".xl"))
        {
            var dirs = content.Select(x => x.Path.ParentValue ?? "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (dirs.Count > 1)
                return new ImportAnalysis(ImportStatus.NeedsChoice, [], [], dirs.Order(StringComparer.Ordinal).ToList(),
                    [I18n.Text("archive contains several folders with .archive files; choose one")], warnings, [], []);
            return Finish(content.Select(x => new MappedEntry(x.Entry.RawPath, GamePath.Parse("archive/pc/mod/" + x.Path.FileName), x.Entry.Size)).ToList(),
                parsed.Except(content).Select(x => x.Entry.RawPath).ToList(), warnings, options);
        }
        return Reject(I18n.Text("unknown folder layout; choose the folder that corresponds to the game root"));
    }

    /// <summary>Maps entries under the root; only known top-level game folders are deployed.</summary>
    private static ImportAnalysis MapUnderRoot(IReadOnlyList<(ArchiveEntryInfo Entry, GamePath Path)> scope, string root, List<string> warnings, ImportOptions options)
    {
        var mapped = new List<MappedEntry>();
        var ignored = new List<string>();
        var rootPrefix = root.Length == 0 ? "" : root + "/";
        var looseArchives = new List<(ArchiveEntryInfo, GamePath)>();
        foreach (var (entry, path) in scope)
        {
            var rel = path.Value[rootPrefix.Length..];
            var target = GamePath.Parse(rel);
            if (IsRedmodPath(target))
            {
                // only real REDmod folders (mods/<Name>/…), never loose files in mods/
                if (target.Value.Count(ch => ch == '/') >= 2 && !DocExtensions.Contains(target.Extension) || target.FileName.Equals("info.json", StringComparison.OrdinalIgnoreCase))
                    mapped.Add(new MappedEntry(entry.RawPath, target, entry.Size));
                else ignored.Add(entry.RawPath);
                continue;
            }
            if (target.Key == ModlistFormat.RelativePath.ToUpperInvariant())
            {
                ignored.Add(entry.RawPath);
                warnings.Add(I18n.Text("modlist.txt inside the archive was ignored; archive order is managed per profile"));
                continue;
            }
            if (KnownTopDirs.Contains(target.FirstSegmentKey))
            {
                if (target.FirstSegmentKey == "BIN" && !target.IsUnder("bin/x64"))
                {
                    ignored.Add(entry.RawPath);
                    continue;
                }
                mapped.Add(new MappedEntry(entry.RawPath, target, entry.Size));
            }
            else if (options.ForcedRoot is not null && target.Extension is ".archive" or ".xl" && !target.Value.Contains('/'))
                looseArchives.Add((entry, target));
            else ignored.Add(entry.RawPath);
        }
        foreach (var (entry, target) in looseArchives)
            mapped.Add(new MappedEntry(entry.RawPath, GamePath.Parse("archive/pc/mod/" + target.FileName), entry.Size));

        if (mapped.Count == 0) return Reject(I18n.Text("nothing to install under the chosen folder"));
        return Finish(mapped, ignored, warnings, options);
    }

    private static ImportAnalysis Finish(List<MappedEntry> mapped, List<string> ignored, List<string> warnings, ImportOptions options)
    {
        var dup = mapped.GroupBy(m => m.Target.Key).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null) return Reject(I18n.Format($"two files map to the same target '{dup.First().Target}'"));

        var targets = mapped.Select(m => m.Target).ToList();
        var provides = FrameworkCatalog.DetectProvided(targets);
        foreach (var cap in provides)
        {
            var contract = FrameworkCatalog.Find(cap)!;
            if (!contract.ManagedInMvp)
                return Reject(I18n.Format($"AFTERLIFE cannot install {Capabilities.DisplayName(cap)} yet; install it by hand"));
            // frameworks install like any other mod; their own runtime files are tidied up when switched off
        }
        var reqs = FrameworkCatalog.InferRequirements(targets, provides);
        if (targets.Any(t => t.Extension == ".archive"))
            warnings.Add(I18n.Text("files inside .archive packs are not compared with other mods"));
        return new ImportAnalysis(ImportStatus.Ok, mapped.OrderBy(m => m.Target).ToList(), ignored, [], [], warnings, provides, reqs);
    }

    private static ImportAnalysis Reject(string reason) =>
        new(ImportStatus.Rejected, [], [], [], [reason], [], [], []);

    private static string NormalizeRoot(string root)
    {
        var r = root.Replace('\\', '/').Trim('/');
        if (r.Length == 0) return "";
        return GamePath.Parse(r).Value;
    }

    private static bool IsRedmodInfo(GamePath p)
    {
        var segs = p.Key.Split('/');
        for (int i = 0; i + 2 < segs.Length; i++)
            if (segs[i] == "MODS" && segs[i + 2] == "INFO.JSON" && i + 3 == segs.Length) return true;
        return false;
    }

    private static bool IsRedmodPath(GamePath p) => p.FirstSegmentKey == "MODS";

    /// <summary>Prefix before "mods/" of a mods/&lt;Name&gt;/info.json path ("" at the archive root).</summary>
    private static string RedmodPrefix(GamePath p)
    {
        var segs = p.Value.Split('/');
        for (int i = 0; i + 2 < segs.Length; i++)
            if (segs[i].Equals("mods", StringComparison.OrdinalIgnoreCase) && segs[i + 2].Equals("info.json", StringComparison.OrdinalIgnoreCase) && i + 3 == segs.Length)
                return string.Join('/', segs[..i]);
        return "";
    }

    private static readonly string[] RedmodContentDirs = { "ARCHIVES", "SCRIPTS", "TWEAKS", "CUSTOMSOUNDS" };

    /// <summary>"Name/info.json" with REDmod content folders next to it: (prefix, Name).</summary>
    private static List<(string Prefix, string Name)> BareRedmodRoots(IEnumerable<GamePath> paths)
    {
        var list = paths.ToList();
        var result = new List<(string, string)>();
        foreach (var info in list.Where(p => p.FileName.Equals("info.json", StringComparison.OrdinalIgnoreCase)))
        {
            var segs = info.Value.Split('/');
            if (segs.Length < 2) continue;
            var dir = string.Join('/', segs[..^1]);
            var hasContent = list.Any(p => p.Value.StartsWith(dir + "/", StringComparison.OrdinalIgnoreCase)
                && RedmodContentDirs.Contains(p.Value[(dir.Length + 1)..].Split('/')[0].ToUpperInvariant()));
            if (hasContent) result.Add((string.Join('/', segs[..^2]), segs[^2]));
        }
        return result;
    }

    /// <summary>Directory prefixes (possibly empty) that directly contain a known game top-level folder.</summary>
    private static List<string> RootCandidates(IEnumerable<GamePath> paths)
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in paths)
        {
            var segs = p.Value.Split('/');
            for (int i = 0; i < segs.Length - 1; i++)
            {
                if (KnownTopDirs.Contains(segs[i].ToUpperInvariant()))
                {
                    roots.Add(string.Join('/', segs.Take(i)));
                    break;
                }
            }
        }
        // A candidate nested inside another candidate is the same install (e.g. "x" and "x/archive/..."): keep shallowest.
        var list = roots.OrderBy(r => r.Length).ToList();
        var result = new List<string>();
        foreach (var r in list)
            if (!result.Any(k => k.Length == 0 ? false : r.StartsWith(k + "/", StringComparison.OrdinalIgnoreCase)))
                result.Add(r);
        return result.Order(StringComparer.Ordinal).ToList();
    }
}
