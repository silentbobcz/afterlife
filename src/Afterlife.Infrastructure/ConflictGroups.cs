using Afterlife.Core;

namespace Afterlife.Infrastructure;

/// <summary>Who wins the files of a group: another mod, nobody (its providers are held back), or the selected mod.</summary>
public enum ConflictGroupKind { OtherMod, HeldBack, ThisMod }

/// <summary>The conflicting files of the selected mod that one winner has now, sorted by path.</summary>
public sealed record ConflictGroup(ConflictGroupKind Kind, string? WinnerId, string? WinnerName, IReadOnlyList<ConflictInfo> Files)
{
    public int Count => Files.Count;

    public IReadOnlyList<string> Paths => Files.Select(f => f.Path).ToList();

    /// <summary>WIN ALL n AGAINST ‹MOD›: another mod wins more than one file.</summary>
    public bool OffersWinAll => Kind == ConflictGroupKind.OtherMod && Count > 1;

    /// <summary>USE THIS MOD FOR THESE n FILES: more than one file whose providers are all held back.</summary>
    public bool OffersUseForThese => Kind == ConflictGroupKind.HeldBack && Count > 1;

    /// <summary>The files shown before "show all n"; the files this mod wins are folded as a whole instead.</summary>
    public IReadOnlyList<ConflictInfo> Shown => Kind == ConflictGroupKind.ThisMod ? Files : Files.Take(ConflictGrouping.FoldAfter).ToList();

    /// <summary>The files behind "show all n".</summary>
    public IReadOnlyList<ConflictInfo> Folded => Kind == ConflictGroupKind.ThisMod ? [] : Files.Skip(ConflictGrouping.FoldAfter).ToList();
}

/// <summary>
/// The Conflicts tab of MOD DETAILS groups the files of the selected mod by the mod that wins them now, so one click
/// can win against one mod. Grouping and every text of the tab live here; pure, so it is tested without the window.
/// A file with the same path is decided only by the winner choice, for an <c>.archive</c> too: the game folder holds
/// one file per path, so the load order has nothing to choose between. The tab therefore offers no reordering.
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

    /// <summary>Under a group another mod wins: where the decision is made.</summary>
    public const string WinnerChoiceDecides = "only the winner choice decides · the load order does not";

    /// <summary>The line under the header; null for a one-file group of another mod or of nobody.</summary>
    public static string? Line(ConflictGroup g)
    {
        if (g.Kind == ConflictGroupKind.ThisMod) return "nothing to do · click to see them";
        if (g.Count < 2) return null;
        return g.Kind == ConflictGroupKind.HeldBack ? "the mods that provide them are held back" : WinnerChoiceDecides;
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

    public const string WinnerChosen = "Winner chosen. Apply to update the game.";

    /// <summary>
    /// What is left for a mod that is still in conflict after a winner choice: how many of its files have no winner
    /// yet and which button takes them. <paramref name="conflicts"/> are the conflicts of the mod after the choice.
    /// </summary>
    public static string StillUndecided(string mod, IReadOnlyList<ConflictInfo> conflicts)
    {
        var left = conflicts.Count(c => c.Undecided);
        if (left == 0) return $"{mod} is still held back by a conflict; see its Conflicts tab.";
        var groups = Group(conflicts);
        var all = ShowUseForAll(groups) ? $", or {UseForAllLabel(LosingPaths(groups).Count)} at the top of the tab" : "";
        return $"{mod} is still held back: {Plural.Of(left, "more file")} {Plural.Word(left, "has", "have")} no winner yet. "
            + $"Press USE THIS MOD on {(left == 1 ? "that file" : "each of them")}{all}.";
    }

    /// <summary>The status line after USE THIS MOD on one row.</summary>
    public static string WinnerChosenStatus(string mod, IReadOnlyList<ConflictInfo> conflicts, bool stillInConflict) =>
        stillInConflict ? "Winner chosen. " + StillUndecided(mod, conflicts) : WinnerChosen;

    public static string ShowAllLabel(ConflictGroup g) => $"show all {g.Count}";

    /// <summary>
    /// The text under a path: "this mod wins · also in A, B"; "now from Winner" with "· also in X" when a third mod
    /// has the file too; for the held-back group "now from nobody (held back) · provided by A, B". A chosen winner
    /// that another conflict still holds back is "chosen", not "now from": its file is not in the game yet.
    /// </summary>
    public static string RowDetail(ConflictInfo c, ConflictGroup g, string mod)
    {
        const string waits = "in the game once its other conflicts are decided";
        if (c.ThisModWins)
        {
            var mine = c.WinnerHeldBack ? "this mod is chosen · " + waits : "this mod wins";
            return $"{mine} · also in {string.Join(", ", c.Providers.Where(n => n != mod))}";
        }
        if (g.Kind == ConflictGroupKind.HeldBack) return $"now from nobody (held back) · provided by {string.Join(", ", c.Providers)}";
        var winner = Who(g);
        var others = c.Providers.Where(n => n != mod && n != winner).ToList();
        var now = c.WinnerHeldBack ? $"{winner} is chosen · {waits}" : $"now from {winner}";
        return others.Count == 0 ? now : $"{now} · also in {string.Join(", ", others)}";
    }

    /// <summary>Mod names are upper-cased inside buttons.</summary>
    private static string Upper(string name) => name.ToUpperInvariant();
}
