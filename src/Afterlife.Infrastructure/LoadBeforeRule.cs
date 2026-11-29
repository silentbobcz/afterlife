namespace Afterlife.Infrastructure;

/// <summary>
/// What LOAD BEFORE needs to know about one row of the mod list: its package, whether it can be changed, whether it
/// is a core mod or a layer, and the block it sits in (MODS or one of its categories, NEW, or anything else).
/// </summary>
public sealed record LoadBeforeSlot(string PackageId, bool CanToggle, bool IsCore, bool IsLayer, bool InModsBlock, bool InNewBlock)
{
    public bool InFreeBlock => InModsBlock || InNewBlock;
}

/// <summary>
/// LOAD BEFORE in the Conflicts tab moves a mod just before the mod that wins its file. The winner is found by its
/// package id, so two mods with the same name are never mixed up. Pure, so it is tested without the window.
/// </summary>
public static class LoadBeforeRule
{
    /// <summary>
    /// The row of the mod <paramref name="winnerId"/> when <paramref name="modId"/> can be moved before it: both mods
    /// in MODS or its categories (not layers), or the mod in NEW and the winner in NEW, MODS or a category (a mod never
    /// moves into NEW). Null otherwise, and for a null id (a held-back winner has none).
    /// </summary>
    public static T? Target<T>(IEnumerable<T> rows, Func<T, LoadBeforeSlot> slot, string modId, string? winnerId) where T : class
    {
        if (winnerId is null || winnerId == modId) return null;
        T? self = null, winner = null;
        LoadBeforeSlot? s = null, w = null;
        foreach (var row in rows)
        {
            var x = slot(row);
            if (s is null && x.PackageId == modId) { self = row; s = x; }
            else if (w is null && x.PackageId == winnerId) { winner = row; w = x; }
        }
        if (self is null || s is null || winner is null || w is null) return null;
        if (!s.CanToggle || s.IsCore || !s.InFreeBlock || s.IsLayer) return null;
        if (w.IsCore || w.IsLayer || !(w.InModsBlock || (w.InNewBlock && s.InNewBlock))) return null;
        return winner;
    }
}
