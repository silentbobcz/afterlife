using Afterlife.Core;
using System.Text.Json;

namespace Afterlife.Infrastructure;

public sealed partial record ModOverview
{
    public PatchCheck Patch { get; init; } = new(GameSupport.Unverified, I18n.Text("no file details"));
    public string FileLabel { get; init; } = "";
    public string RequirementsEvidence { get; init; } = "";
    public IReadOnlyList<string> FileChecks { get; init; } = [];
    public string? Removal { get; init; }
    public string? Sector { get; init; }
    public bool HasLooseSector { get; init; }
    public string FileSummary => $"{FileLabel}\n{Patch}\n{RequirementsEvidence}" +
        string.Concat(FileChecks.Select(s => "\n" + s)) + (Sector is null ? "" : "\n" + Sector);
}

public sealed partial record InstallOverview
{
    public string GameDetails { get; init; } = "";
    public IReadOnlyList<string> ReviewLines { get; init; } = [];
}

public sealed record FileRef(string ModId, string FileId)
{
    internal static FileRef? From(PackageManifest p) =>
        p is { Origin: PackageOrigin.Nexus, NexusModId: { } mod, NexusFileId: { } file } ? new(mod, file) : null;

    public override string ToString() => $"{ModId}/#{FileId}";
    internal bool Valid => !string.IsNullOrEmpty(ModId) && ModId.All(char.IsAsciiDigit)
        && !string.IsNullOrEmpty(FileId) && FileId.All(char.IsAsciiDigit);
}

/// <summary>Local evidence, keyed by both Nexus IDs. Each group needs any one of its listed files.</summary>
public sealed record FileRule(FileRef For, string Source, DateTimeOffset CheckedAt, FileRef[][]? Requires,
    string? BeforeRemoval = null)
{
    internal static Dictionary<FileRef, FileRule> Read(LibraryPaths library, out string? warning)
    {
        warning = null;
        var file = new FileInfo(Path.Combine(library.Root, "file-requirements.json"));
        if (!file.Exists) return [];
        try
        {
            if (file.Length > 1024 * 1024 || file.LinkTarget != null) throw new JsonException();
            var rules = Json.Deserialize<FileRule[]>(File.ReadAllText(file.FullName));
            if (rules is null || rules.Any(r => r?.For is not { Valid: true } || string.IsNullOrWhiteSpace(r.Source)
                || r.CheckedAt == default || r.Requires?.Any(g => g is not { Length: > 0 } || g.Any(i => i is not { Valid: true })) == true)
                || rules.DistinctBy(r => r.For).Count() != rules.Length) throw new JsonException();
            return rules.ToDictionary(r => r.For);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            warning = I18n.Text("Could not verify file-requirements.json. Check the file format and duplicate IDs.");
            return [];
        }
    }
}

public static class FileReview
{
    public static List<string> RemovalAdvice(IEnumerable<ModOverview> rows) =>
        rows.Where(m => m.InGame && (m.Removal != null || m.HasLooseSector))
            .Select(m => I18n.Format($"Before removing {m.Package.ModName} · {m.Removal ?? I18n.Text("Check the author's instructions and save outside the location.")} Player position unknown."))
            .ToList();

    private static bool HasExpansionFiles(string root)
    {
        try { return Directory.EnumerateFiles(Path.Combine(root, "archive", "pc", "ep1"), "*.archive").Any(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    public static InstallOverview Enrich(InstallOverview o, LibraryPaths library, DateTimeOffset now)
    {
        var game = o.Status.Fingerprint?.GameVersion;
        var rules = FileRule.Read(library, out var warning);
        var linked = o.Mods.Where(m => FileRef.From(m.Package) != null).ToLookup(m => m.Package.NexusModId!);
        var pages = o.Mods.Where(m => m.NexusConfirmed && m.NexusId != null).ToLookup(m => m.NexusId!);
        var mods = o.Mods.Select(m =>
        {
            var id = FileRef.From(m.Package);
            var file = id != null && id.ModId == m.Nexus?.ModId ? m.Nexus.Files.GetValueOrDefault(id.FileId) : null;
            var rule = id != null ? rules.GetValueOrDefault(id) : null;
            var fallback = m.Package.SourceArchiveName ?? m.Package.ModName;
            var label = id is null ? I18n.Format($"Library · {fallback}") : I18n.Format($"Nexus {id} · {file?.Label ?? fallback}");
            var sector = m.Package.Files.FirstOrDefault(f => f.Target.EndsWith(".streamingsector", StringComparison.OrdinalIgnoreCase));
            return m with
            {
                Patch = FileEvidence.Check(file, fallback, game, now),
                FileLabel = label,
                RequirementsEvidence = PageStatus(m, now),
                FileChecks = [.. CheckGroups(rule, linked, now), .. GeneralRequirements(m, pages, o.Preview.Scan.ExternalCapabilities)],
                Removal = rule?.BeforeRemoval is { Length: > 0 } note
                    ? I18n.Format($"Local note · {rule.Source} · {rule.CheckedAt:yyyy-MM-dd} · {note}") : null,
                HasLooseSector = sector != null,
                Sector = SectorReason(m.Package, sector)
            };
        }).ToList();
        var expansion = HasExpansionFiles(o.Status.GameRoot) ? I18n.Text("archive files detected") : I18n.Text("unverified");
        var details = I18n.Format($"Game {game ?? I18n.Text("unknown")} · Phantom Liberty {expansion} · Profiles do not change the game version.");
        var lines = new List<string> { details };
        if (warning != null) lines.Add(warning);
        lines.AddRange(RemovalAdvice(mods.Where(m => !m.Included)));
        var byMod = mods.ToLookup(m => m.Package.ModId);
        foreach (var m in mods.Where(m => m.Wanted || m.InGame).OrderByDescending(m => m.Patch.Support))
        {
            if (!m.Wanted || m.Package.LayerOfModId != null) continue;
            var alternative = byMod[m.Package.ModId].Where(x => !x.Wanted && x.Patch.Support == GameSupport.Supported).ToList();
            var hint = m.Patch.Support != GameSupport.Supported && alternative.Count > 0
                ? I18n.Format($"\nSupported in library · {string.Join(", ", alternative.Select(x => x.FileLabel))} · Choose in Mod Details.") : "";
            lines.Add(I18n.Format($"{m.Package.ModName} · now {(m.InGame ? I18n.Text("in game") : I18n.Text("out"))} · after APPLY {(m.Included ? I18n.Text("in") : I18n.Text("held back"))}\n{m.FileSummary}{hint}"));
        }
        return o with { Mods = mods, GameDetails = details, ReviewLines = lines };
    }

    private static string PageStatus(ModOverview m, DateTimeOffset now)
    {
        var page = m.NexusConfirmed ? m.Nexus : null;
        var general = page == null ? I18n.Text("unknown") : !FileEvidence.Fresh(page.FetchedAt, now) ? I18n.Format($"stale · {page.FetchedAt:yyyy-MM-dd}")
            : page.LegacyDisabled ? I18n.Text("page list disabled") : page.RequirementsKnown != true ? I18n.Text("unverified · incomplete or old response")
            : page.Requirements.Count == 0 ? I18n.Text("none listed") : I18n.Format($"{page.Requirements.Count} listed");
        return I18n.Format($"Nexus page requirements · {general} · exact files unknown on Nexus");
    }

    private static IReadOnlyList<string> CheckGroups(FileRule? rule, ILookup<string, ModOverview> linked, DateTimeOffset now)
    {
        if (rule?.Requires == null) return [];
        var source = I18n.Format($"Local file requirements · {rule.Source} · {rule.CheckedAt:yyyy-MM-dd}");
        if (!FileEvidence.Fresh(rule.CheckedAt, now)) return [I18n.Format($"{source} · stale, unverified")];
        if (rule.Requires.Length == 0) return [I18n.Format($"{source} · none listed")];
        var checks = new List<string> { source };
        foreach (var group in rule.Requires)
        {
            var alternatives = group.ToHashSet();
            var versions = group.Select(i => i.ModId).Distinct().SelectMany(id => linked[id]).ToList();
            string Status(IEnumerable<ModOverview> candidates)
            {
                var files = candidates.Select(m => FileRef.From(m.Package)!).Distinct().ToList();
                var result = files.Any(alternatives.Contains) ? I18n.Text("match") : I18n.Text("no match");
                return files.Count == 0 ? I18n.Text("none") : $"{result} ({string.Join(", ", files)})";
            }
            checks.Add(I18n.Format($"Needs {string.Join(I18n.Text(" or "), group.Select(i => i.ToString()))} · library {Status(versions)}") +
                I18n.Format($" · selected {Status(versions.Where(m => m.Wanted))} · in game {Status(versions.Where(m => m.InGame))}") +
                I18n.Format($" · after APPLY {Status(versions.Where(m => m.Included))}"));
        }
        return checks;
    }

    private static IEnumerable<string> GeneralRequirements(ModOverview m, ILookup<string, ModOverview> pages, IReadOnlySet<string> external)
    {
        if (!m.NexusConfirmed || m.Nexus == null) yield break;
        foreach (var r in m.Nexus.Requirements.Where(r => !r.External && !NexusInfo.IsOptionalNote(r.Notes)))
        {
            var versions = pages[r.ModId];
            var manual = FrameworkCatalog.CapabilityOfNexusId(r.ModId) is { } cap && external.Contains(cap);
            string State(IEnumerable<ModOverview> providers)
            {
                var ids = providers.Select(x => x.Package.NexusFileId is { } id ? "#" + id : I18n.Text("file unknown")).Distinct().ToList();
                if (manual) ids.Add(I18n.Text("manual"));
                return ids.Count > 0 ? string.Join(", ", ids) : I18n.Text("none detected");
            }
            yield return I18n.Format($"Page · {r.Name} · now {State(versions.Where(x => x.InGame))} · after APPLY {State(versions.Where(x => x.Included))}");
        }
    }

    private static string? SectorReason(PackageManifest p, PackageFile? sector)
    {
        if (sector != null) return I18n.Format($"Loose sector · {sector.Target} · review changes against this game build.");
        if (p.Files.Any(f => f.Target.EndsWith(".archive", StringComparison.OrdinalIgnoreCase)))
            return I18n.Text("Packed sectors not checked.");
        return p.Files.Any(f => f.Target.EndsWith(".reds", StringComparison.OrdinalIgnoreCase) || f.Target.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
            ? I18n.Text("Sector check does not assess scripts.") : null;
    }
}
