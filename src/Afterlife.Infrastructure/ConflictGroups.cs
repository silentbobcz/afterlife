using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>Who wins the files of a group: another mod, nobody (its providers are held back), or the selected mod.</summary>
public enum ConflictGroupKind { OtherMod, HeldBack, ThisMod }

/// <summary>The conflicting files of the selected mod that one winner has now, sorted by path.</summary>
public sealed record ConflictGroup(ConflictGroupKind Kind, string? WinnerId, string? WinnerName, IReadOnlyList<ConflictInfo> Files)
{
    public int Count => Files.Count;

    /// <summary>Files the load order decides (an <c>.archive</c> directly in <c>archive/pc/mod</c>).</summary>
    public int ArchiveCount => Files.Count(f => LoadOrder.IsOrderedArchive(f.Path));

    public IReadOnlyList<string> Paths => Files.Select(f => f.Path).ToList();

    /// <summary>WIN ALL n AGAINST ‹MOD›: another mod wins more than one file.</summary>
    public bool OffersWinAll => Kind == ConflictGroupKind.OtherMod && Count > 1;

    /// <summary>USE THIS MOD FOR THESE n FILES: more than one file whose providers are all held back.</summary>
    public bool OffersUseForThese => Kind == ConflictGroupKind.HeldBack && Count > 1;

    /// <summary>One LOAD BEFORE for the whole group; a one-file group keeps it on its row instead.</summary>
    public bool OffersGroupLoadBefore => OffersWinAll && ArchiveCount > 0;

    /// <summary>LOAD BEFORE on the row: the only file of a group, an ordered archive another mod wins.</summary>
    public bool OffersRowLoadBefore => Kind == ConflictGroupKind.OtherMod && Count == 1 && ArchiveCount == 1;

    /// <summary>The files shown before "show all n"; the files this mod wins are folded as a whole instead.</summary>
    public IReadOnlyList<ConflictInfo> Shown => Kind == ConflictGroupKind.ThisMod ? Files : Files.Take(ConflictGrouping.FoldAfter).ToList();

    /// <summary>The files behind "show all n".</summary>
    public IReadOnlyList<ConflictInfo> Folded => Kind == ConflictGroupKind.ThisMod ? [] : Files.Skip(ConflictGrouping.FoldAfter).ToList();
}

/// <summary>
/// The Conflicts tab of MOD DETAILS groups the files of the selected mod by the mod that wins them now, so one click
/// can win against one mod. Grouping and every text of the tab live here; pure, so it is tested without the window.
/// </summary>
public static class ConflictGrouping
{
    /// <summary>A group shows this many files; more fold behind "show all n".</summary>
    public const int FoldAfter = 5;

    public const string HeldBackName = "Nobody (held back)";

    /// <summary>
    /// Groups by the winning package (by name when a caller gave no id). Groups another mod or nobody wins come
    /// first, the biggest first, then by name; the files this mod wins come last.
    /// </summary>
    public static IReadOnlyList<ConflictGroup> Group(IEnumerable<ConflictInfo> conflicts)
    {
        var list = conflicts.ToList();
        var losing = list.Where(c => !c.ThisModWins)
            .GroupBy(c => c.WinnerId is not null ? "id:" + c.WinnerId : c.WinnerName is not null ? "name:" + c.WinnerName : "", StringComparer.Ordinal)
            .Select(g =>
            {
                var first = g.First();
                var kind = g.Key.Length == 0 ? ConflictGroupKind.HeldBack : ConflictGroupKind.OtherMod;
                return new ConflictGroup(kind, first.WinnerId, kind == ConflictGroupKind.HeldBack ? null : first.WinnerName, ByPath(g));
            })
            .OrderByDescending(g => g.Count)
            .ThenBy(g => Who(g), StringComparer.OrdinalIgnoreCase)
            .ToList();
        var mine = list.Where(c => c.ThisModWins).ToList();
        if (mine.Count > 0) losing.Add(new ConflictGroup(ConflictGroupKind.ThisMod, mine[0].WinnerId, null, ByPath(mine)));
        return losing;
    }

    private static List<ConflictInfo> ByPath(IEnumerable<ConflictInfo> files) =>
        files.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>USE THIS MOD FOR ALL n FILES shows when there is more than one losing group or a losing group with more than one file.</summary>
    public static bool ShowUseForAll(IReadOnlyList<ConflictGroup> groups)
    {
        var losing = groups.Where(g => g.Kind != ConflictGroupKind.ThisMod).ToList();
        return losing.Count > 1 || losing.Any(g => g.Count > 1);
    }

    /// <summary>Every file another mod or nobody wins now.</summary>
    public static IReadOnlyList<string> LosingPaths(IReadOnlyList<ConflictGroup> groups) =>
        groups.Where(g => g.Kind != ConflictGroupKind.ThisMod).SelectMany(g => g.Paths).ToList();

    public static string UseForAllLabel(int n) => $"USE THIS MOD FOR ALL {n} {Plural.Word(n, "FILE", "FILES")}";

    public static string UseForAllTip(string mod) => $"{mod} gets every file it shares with other mods. Apply to update the game.";

    /// <summary>The coloured part of the header: the winner's name, "Nobody (held back)" or "This mod".</summary>
    public static string Who(ConflictGroup g) => g.Kind switch
    {
        ConflictGroupKind.HeldBack => HeldBackName,
        ConflictGroupKind.ThisMod => "This mod",
        _ => g.WinnerName ?? g.WinnerId ?? "",
    };

    /// <summary>The rest of the header after <see cref="Who"/>: "wins 6 files".</summary>
    public static string Wins(ConflictGroup g) => "wins " + Plural.Of(g.Count, "file");

    public static string Header(ConflictGroup g) => Who(g) + " " + Wins(g);

    /// <summary>The line under the header; null for a one-file group of another mod or of nobody.</summary>
    public static string? Line(ConflictGroup g)
    {
        if (g.Kind == ConflictGroupKind.ThisMod) return "nothing to do · click to see them";
        if (g.Count < 2) return null;
        if (g.Kind == ConflictGroupKind.HeldBack) return "the mods that provide them are held back";
        var k = g.ArchiveCount;
        return k == g.Count ? "all .archive · load order decides"
            : k > 0 ? $"{k} of {g.Count} are .archive · load order decides only those"
            : "no .archive · only the winner choice decides";
    }

    /// <summary>The group button: WIN ALL n AGAINST ‹MOD›, or USE THIS MOD FOR THESE n FILES for the held-back group.</summary>
    public static string WinAllLabel(ConflictGroup g) => g.Kind == ConflictGroupKind.HeldBack
        ? $"USE THIS MOD FOR THESE {g.Count} {Plural.Word(g.Count, "FILE", "FILES")}"
        : $"WIN ALL {g.Count} AGAINST {Upper(Who(g))}";

    public static string WinAllTip(ConflictGroup g, string mod) => g.Kind == ConflictGroupKind.HeldBack
        ? $"The mods that provide these {Plural.Of(g.Count, "file")} are held back, so none of them is in the game now. {mod} gets them. Apply to update the game."
        : $"{mod} gets the {Plural.Of(g.Count, "file")} that {Who(g)} wins now. Other mods keep theirs. Apply to update the game.";

    /// <summary>The status line after the group button.</summary>
    public static string WinAllStatus(ConflictGroup g, string mod) => g.Kind == ConflictGroupKind.HeldBack
        ? $"{mod} now wins {g.Count} conflicting {Plural.Word(g.Count, "file")}. Apply to update the game."
        : $"{mod} now wins {Plural.Of(g.Count, "file")} against {Who(g)}. Apply to update the game.";

    public static string LoadBeforeLabel(string winnerName) => "LOAD BEFORE " + Upper(winnerName);

    public static string LoadBeforeTip(ConflictGroup g, string mod)
    {
        var k = g.ArchiveCount;
        var head = $"Moves {mod} just before {Who(g)} in the load order (into its category if it has another one).";
        return k == g.Count
            ? $"{head} Then it wins all {g.Count} .archive {Plural.Word(g.Count, "file")}."
            : $"{head} That decides the {k} .archive {Plural.Word(k, "file")} only; for the other {g.Count - k} use WIN ALL.";
    }

    public static string ShowAllLabel(ConflictGroup g) => $"show all {g.Count}";

    /// <summary>
    /// The text under a path: "this mod wins · also in A, B"; "now from Winner" with "· also in X" when a third mod
    /// has the file too; for the held-back group "now from nobody (held back) · provided by A, B".
    /// </summary>
    public static string RowDetail(ConflictInfo c, ConflictGroup g, string mod)
    {
        if (c.ThisModWins) return $"this mod wins · also in {string.Join(", ", c.Providers.Where(n => n != mod))}";
        if (g.Kind == ConflictGroupKind.HeldBack) return $"now from nobody (held back) · provided by {string.Join(", ", c.Providers)}";
        var winner = Who(g);
        var others = c.Providers.Where(n => n != mod && n != winner).ToList();
        return others.Count == 0 ? $"now from {winner}" : $"now from {winner} · also in {string.Join(", ", others)}";
    }

    /// <summary>Mod names are upper-cased inside buttons.</summary>
    private static string Upper(string name) => name.ToUpperInvariant();
}
