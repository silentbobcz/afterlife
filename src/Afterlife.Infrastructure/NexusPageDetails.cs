using System.Text.Json;
using System.Text.RegularExpressions;

namespace Afterlife.Infrastructure;

public sealed partial record NexusModInfo
{
    // Null on legacy entries, false on an incomplete or failed response.
    public bool? RequirementsKnown { get; init; }
    public bool LegacyDisabled { get; init; }
    public IReadOnlyDictionary<string, FileEvidence> Files { get; init; } = new Dictionary<string, FileEvidence>();
    internal NexusModInfo WithFallback(AfterlifeStore store) =>
        !LegacyDisabled && RequirementsKnown == false && Requirements.Count == 0 && NexusInfo.Load(store, ModId) is { } old
            ? this with { Requirements = old.Requirements } : this;
}

public sealed partial record NexusFile
{
    public string? Description { get; init; }
}

public sealed partial record NexusUpdate
{
    public FileEvidence? Evidence { get; init; }
    public FileEvidence? Details(NexusModInfo? page)
    {
        var cached = page?.ModId == ModId ? page.Files.GetValueOrDefault(FileId) : null;
        return Evidence == null || cached?.ReadAt > Evidence.ReadAt ? cached : Evidence;
    }

    public PatchCheck Check(NexusModInfo? page, string? game, DateTimeOffset now) =>
        FileEvidence.Check(Details(page), Name, game, now);

    public string Describe(NexusModInfo? page, string? game, DateTimeOffset now) =>
        $"#{FileId} · {Details(page)?.Label ?? Name} · {Check(page, game, now)}";

    internal static NexusUpdate From(NexusFiles page, NexusFile file, bool exact, DateTimeOffset now) =>
        new(page.ModId, file.FileId, file.Version, file.Name, exact, now)
            { Evidence = FileEvidence.Of(file, page.Files, now) };
}

public sealed record NexusPageDetails(IReadOnlyList<NexusRequirement> Requirements, bool Known,
    IReadOnlyDictionary<string, FileEvidence> Files)
{
    public bool LegacyDisabled { get; init; }
    internal const string Query = """
        query($modId: ID!, $gameId: ID!) {
          mod(modId: $modId, gameId: $gameId) {
            legacyModRequirementsEnabled
            modRequirements { nexusRequirements { nodes { modId modName url externalRequirement notes } } }
          }
          modFiles(modId: $modId, gameId: $gameId) { modId fileId name version description date }
        }
        """;

    public static NexusPageDetails Parse(JsonElement root, string modId)
    {
        static JsonElement Get(JsonElement p, string key) =>
            p.ValueKind == JsonValueKind.Object && p.TryGetProperty(key, out var v) ? v : default;
        var data = Get(root, "data");
        var mod = Get(data, "mod");
        var nodes = Get(Get(Get(mod, "modRequirements"), "nexusRequirements"), "nodes");
        var ok = Get(root, "errors").ValueKind == JsonValueKind.Undefined;
        var superseded = Get(mod, "legacyModRequirementsEnabled").ValueKind == JsonValueKind.False;
        var known = ok && Get(mod, "legacyModRequirementsEnabled").ValueKind == JsonValueKind.True
            && nodes.ValueKind == JsonValueKind.Array && nodes.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Object);
        var files = new List<NexusFile>();
        if (ok && Get(data, "modFiles") is { ValueKind: JsonValueKind.Array } array)
            foreach (var f in array.EnumerateArray())
            {
                var id = Get(f, "fileId").ToString();
                if (Get(f, "modId").ToString() != modId || id.Length == 0 || !id.All(char.IsAsciiDigit)) continue;
                long.TryParse(Get(f, "date").ToString(), out var date);
                files.Add(new NexusFile(id, Get(f, "name").ToString(), Get(f, "version").ToString(), "", date, null)
                    { Description = Get(f, "description").ToString() });
            }
        var now = DateTimeOffset.UtcNow;
        return new(superseded ? [] : NexusClient.ParseRequirements(root), known, files.GroupBy(f => f.FileId).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => FileEvidence.Of(g.First(), files, now))) { LegacyDisabled = superseded };
    }
}

public enum GameSupport { Supported, Unverified, Unsupported }

public sealed record PatchCheck(GameSupport Support, string Reason)
{
    public override string ToString() => $"{Label} · {Reason}";

    private string Label => Support switch
    {
        GameSupport.Supported => I18n.Text("Supported"),
        GameSupport.Unsupported => I18n.Text("Unsupported"),
        _ => I18n.Text("Unverified")
    };
}

/// <summary>Only the author's explicit file statement can confirm a patch. Names are clues.</summary>
public sealed record FileEvidence(string Name, string? Version, long UploadedAt, DateTimeOffset ReadAt,
    string? Patch, bool Exclusive, string? Conflict, bool Required = false, bool ConflictingClaim = false)
{
    private static readonly Regex Claim = new(
        @"^(?:v?\d+(?:\.\d+){1,3}\s*[-:]?\s*)?(?:(?<required>requires)\s+|for\s+|works on\s+)?(?:cyberpunk 2077|cp2077|game version|game patch)\s+(?<patch>\d\.\d{1,2})(?<only>\s+only)?(?:[.!]?(?:\s*$|\s+\(|\s+For \d\.))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex Hint = new(@"(?:\bfor|\bpatch|\bgame|\bcp2077|\bcyberpunk 2077)[ _-]+(\d\.\d{1,2})(?![\d.])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private const RegexOptions Plain = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;
    private static readonly Regex Break = new(@"<br\s*/?>", Plain);
    private static readonly Regex Tag = new(@"<[^>]*>", Plain);
    private static readonly Regex Negative = new(
        @"\b(?:unsupported|incompatible|untested|unconfirmed|unverified|broken|pending|coming soon|no support|no longer (?:works|supports|compatible)|not\b|cannot|[a-z]+n['’]t)\b", Plain);
    private static readonly Regex RestrictedPatch = new(
        @"(?:\b(?<version>\d\.\d{1,2})[ \t]+only\b|\b(?:only(?: compatible with| works on| for| supports)?|requires)\s+(?:(?:cyberpunk 2077|cp2077|game version|game patch)\s+)?(?<version>\d\.\d{1,2})\b)", Plain);

    // A heading can be followed by a correction anywhere in the file description.
    private static bool Contradicts(string description, string patch) =>
        Negative.IsMatch(description) || RestrictedPatch.Matches(description).Any(m =>
            VersionText.GamePatch(m.Groups["version"].Value) != VersionText.GamePatch(patch));

    public static FileEvidence Of(NexusFile f, IReadOnlyList<NexusFile> files, DateTimeOffset now)
    {
        var description = Tag.Replace(Break.Replace(System.Net.WebUtility.HtmlDecode(f.Description ?? ""), "\n"), " ");
        var first = description.TrimStart(' ', '\r', '\n', '*').Split('\n', 2)[0].Trim();
        var claim = Claim.Match(first);
        var patch = claim.Success ? claim.Groups["patch"].Value : null;
        var exclusive = claim.Groups["only"].Success;
        string? conflict = null;
        if (int.TryParse(f.Version, out var tag) && ValidDate(f.UploadedAt))
        {
            var other = files.Where(x => x.FileId != f.FileId && ValidDate(x.UploadedAt) &&
                int.TryParse(x.Version, out var v) && (x.UploadedAt > f.UploadedAt && v < tag || x.UploadedAt < f.UploadedAt && v > tag))
                .MaxBy(x => x.UploadedAt);
            if (other is not null)
                conflict = I18n.Format($"Version tags disagree with upload order · {other.Name} #{other.FileId} · tag {other.Version} · {Date(other.UploadedAt)}");
        }
        return new(f.Name, f.Version, f.UploadedAt, now, patch, exclusive, conflict, claim.Groups["required"].Success,
            patch != null && Contradicts(description, patch));
    }

    private static bool ValidDate(long unix) => unix is > 0 and <= 253402300799;
    private static string Date(long unix) => ValidDate(unix) ? $"{DateTimeOffset.FromUnixTimeSeconds(unix):yyyy-MM-dd} UTC" : I18n.Text("date unknown");
    public string Label => I18n.Format($"{Name} · tag {Version ?? "?"} · {Date(UploadedAt)}") + (Conflict is null ? "" : $" · {Conflict}");
    public static bool Fresh(DateTimeOffset read, DateTimeOffset now) => read <= now && now - read <= TimeSpan.FromDays(7);

    public static PatchCheck Check(FileEvidence? evidence, string? name, string? game, DateTimeOffset now)
    {
        var target = VersionText.GamePatch(game);
        if (evidence != null && !Fresh(evidence.ReadAt, now))
            return new(GameSupport.Unverified, I18n.Format($"stale Nexus file details from {evidence.ReadAt:yyyy-MM-dd}"));
        if (evidence?.ConflictingClaim == true)
            return new(GameSupport.Unverified, I18n.Text("conflicting or qualified Nexus file description"));
        var hint = Hint.Match(evidence?.Name ?? name ?? "");
        if (evidence?.Patch is not { } patch)
            return new(GameSupport.Unverified, hint.Success ? I18n.Format($"name suggests {hint.Groups[1].Value}") : I18n.Text("no explicit game version"));
        var claimed = VersionText.GamePatch(patch);
        var reason = I18n.Format($"Nexus file description · {(evidence.Exclusive ? I18n.Text("only") : evidence.Required ? I18n.Text("requires") : I18n.Text("for"))} {patch}");
        if (target is null || claimed is null || hint.Success && VersionText.GamePatch(hint.Groups[1].Value) != claimed)
            return new(GameSupport.Unverified, reason + (target is null ? I18n.Text(" · game unknown") : I18n.Text(" · conflicting name")));
        // A minimum stated by the author excludes earlier patches. Later releases still need confirmation.
        var excluded = evidence.Exclusive || evidence.Required && string.CompareOrdinal(target.PadRight(4, '0'), claimed.PadRight(4, '0')) < 0;
        return new(target == claimed ? GameSupport.Supported : excluded ? GameSupport.Unsupported : GameSupport.Unverified, reason);
    }
}
