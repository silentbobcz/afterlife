using Afterlife.Core;

namespace Afterlife.Infrastructure;

public sealed record ProfileChange(string Key, string Label, IReadOnlyList<string> Lines);

/// <summary>Compare two profiles by logical mod. A version, its captured edits, removal and lock move together.</summary>
public sealed class ProfileComparison
{
    private const string Order = "order";
    private const string Winners = "winners";
    private const string Exceptions = "exceptions";
    private const string Mod = "mod:";
    private readonly ProfileState _current;
    private readonly ProfileState _other;
    private readonly Dictionary<string, PackageManifest> _packages;
    private readonly Dictionary<string, List<ProfileEntry>> _left;
    private readonly Dictionary<string, List<ProfileEntry>> _right;

    public ProfileComparison(ProfileState current, ProfileState other, IEnumerable<PackageManifest> packages)
    {
        _current = current;
        _other = other;
        _packages = packages.ToDictionary(p => p.PackageId);
        _left = Group(current);
        _right = Group(other);
        Changes = Compare().ToList();
    }

    public IReadOnlyList<ProfileChange> Changes { get; }

    private string GroupOf(string id) =>
        _packages.TryGetValue(id, out var p) ? p.LayerOfModId ?? p.ModId : id;

    private Dictionary<string, List<ProfileEntry>> Group(ProfileState profile) =>
        profile.Entries.GroupBy(e => GroupOf(e.PackageId)).ToDictionary(g => g.Key, g => g.ToList());

    private string NameOf(string? id) => id is null ? I18n.Text("no choice")
        : _packages.TryGetValue(id, out var p) ? $"{p.ModName} {p.Version}" : id;

    private string State(ProfileState profile, string mod, List<ProfileEntry> entries)
    {
        if (profile.IsRemoved(mod)) return I18n.Text("removed");
        var lines = entries.Select(e => $"{NameOf(e.PackageId)} ({(e.Enabled ? I18n.Text("on") : I18n.Text("off"))}{(e.PreferredVersion ? I18n.Text(", selected") : "")})");
        return (entries.Count == 0 ? I18n.Text("not listed") : string.Join(", ", lines)) + (profile.IsLocked(mod) ? I18n.Text(" · locked") : "");
    }

    private IEnumerable<ProfileChange> Compare()
    {
        var mods = _left.Keys.Concat(_right.Keys).Concat(_current.RemovedMods).Concat(_other.RemovedMods)
            .Concat(_current.LockedModIds).Concat(_other.LockedModIds).Distinct();
        var names = _packages.Values.Where(p => p.LayerOfModId is null).GroupBy(p => p.ModId)
            .ToDictionary(g => g.Key, g => g.First().ModName);
        foreach (var mod in mods)
        {
            var a = _left.GetValueOrDefault(mod) ?? [];
            var b = _right.GetValueOrDefault(mod) ?? [];
            if (_current.IsLocked(mod) == _other.IsLocked(mod) && _current.IsRemoved(mod) == _other.IsRemoved(mod)
                && a.ToHashSet().SetEquals(b)) continue;
            var left = State(_current, mod, a);
            var right = State(_other, mod, b);
            if (left == right)
            {
                left += " · " + string.Join(", ", a.Select(e => e.PackageId));
                right += " · " + string.Join(", ", b.Select(e => e.PackageId));
            }
            var name = names.GetValueOrDefault(mod) ?? mod;
            var details = new List<string> { $"{name} · {left}  →  {right}" };
            var oldNeeds = Needs(a);
            var newNeeds = Needs(b);
            details.AddRange(newNeeds.Except(oldNeeds).Select(n => I18n.Format($"{name} · now requires {n}")));
            details.AddRange(oldNeeds.Except(newNeeds).Select(n => I18n.Format($"{name} · no longer requires {n}")));
            yield return new ProfileChange(Mod + mod, name, details);
        }

        var order = OrderChanges();
        if (order.Count != 0) yield return new ProfileChange(Order, I18n.Text("Load order"), order);
        var wins = WinnerChanges();
        if (wins.Count != 0) yield return new ProfileChange(Winners, I18n.Text("Conflict winners"), wins);
        var overrides = _current.Overrides.Except(_other.Overrides).Select(o => I18n.Format($"Remove exception · {NameOf(o.PackageId)} · {o.Capability}"))
            .Concat(_other.Overrides.Except(_current.Overrides).Select(o => I18n.Format($"Allow missing · {NameOf(o.PackageId)} · {o.Capability}"))).ToList();
        if (overrides.Count != 0) yield return new ProfileChange(Exceptions, I18n.Text("Requirement exceptions"), overrides);
    }

    private HashSet<string> Needs(IEnumerable<ProfileEntry> entries) =>
        entries.Where(e => e.Enabled && _packages.ContainsKey(e.PackageId)).SelectMany(e => _packages[e.PackageId].Requirements)
            .Where(r => r.Mandatory).Select(r => r.Capability).ToHashSet(StringComparer.Ordinal);

    private List<string> WinnerChanges()
    {
        var changes = new List<string>();
        foreach (var path in _current.PathWinners.Keys.Union(_other.PathWinners.Keys))
        {
            var a = _current.PathWinners.GetValueOrDefault(path);
            var b = _other.PathWinners.GetValueOrDefault(path);
            if (a != b) changes.Add($"{path} · {NameOf(a)}  →  {NameOf(b)}");
        }
        return changes;
    }

    private List<string> OrderChanges()
    {
        var changes = new List<string>();
        var a = _current.ArchiveOrder;
        var b = _other.ArchiveOrder;
        if (a.Custom != b.Custom) changes.Add(b.Custom ? I18n.Text("Load order · default → custom") : I18n.Text("Load order · custom → default"));
        if (a.IncludeUnmanagedArchives != b.IncludeUnmanagedArchives)
            changes.Add(I18n.Format($"Include manual archives · {a.IncludeUnmanagedArchives} → {b.IncludeUnmanagedArchives}"));
        if (a.AllowModlistTakeover != b.AllowModlistTakeover)
            changes.Add(I18n.Format($"Take over modlist.txt · {a.AllowModlistTakeover} → {b.AllowModlistTakeover}"));
        if (!a.Order.SequenceEqual(b.Order, StringComparer.OrdinalIgnoreCase))
        {
            var positions = a.Order.Index().ToLookup(x => x.Item, x => x.Index + 1, StringComparer.OrdinalIgnoreCase);
            foreach (var (index, file) in b.Order.Index())
            {
                var old = positions[file].FirstOrDefault();
                if (old != index + 1) changes.Add($"{file} · {(old == 0 ? "new" : $"#{old}")} → #{index + 1}");
            }
            foreach (var file in a.Order.Except(b.Order, StringComparer.OrdinalIgnoreCase)) changes.Add(I18n.Format($"{file} · out of the list"));
        }
        else if (!_current.Entries.Select(e => e.PackageId).SequenceEqual(_other.Entries.Select(e => e.PackageId)))
        {
            var before = _current.Entries.Index().ToDictionary(x => x.Item.PackageId, x => x.Index + 1);
            var byMod = _current.Entries.Index().ToLookup(x => GroupOf(x.Item.PackageId), x => x.Index + 1);
            foreach (var (index, entry) in _other.Entries.Index())
            {
                var old = before.GetValueOrDefault(entry.PackageId, byMod[GroupOf(entry.PackageId)].FirstOrDefault());
                if (old > 0 && old != index + 1)
                    changes.Add(I18n.Format($"{NameOf(entry.PackageId)} · profile position #{old} → #{index + 1}"));
            }
        }
        return changes;
    }

    public ProfileState Transfer(IReadOnlySet<string> selected)
    {
        bool Takes(string mod) => selected.Contains(Mod + mod);
        var entries = MergeEntries(Takes, selected.Contains(Order));
        var ids = entries.Select(e => e.PackageId).ToHashSet(StringComparer.Ordinal);
        var wins = selected.Contains(Winners) ? _other.PathWinners : _current.PathWinners;
        var overrides = selected.Contains(Exceptions) ? _other.Overrides : _current.Overrides;
        // Never import a choice for a version the copy does not have. An omitted old choice whose version
        // is being replaced is removed and appears as such in the final preview.
        if (selected.Contains(Winners) && wins.Values.Any(id => !ids.Contains(id) && _other.Entries.Any(e => e.PackageId == id))
            || selected.Contains(Exceptions) && overrides.Any(o => !ids.Contains(o.PackageId) && _other.Entries.Any(e => e.PackageId == o.PackageId)))
            throw new InvalidOperationException(I18n.Text("Also select the mods and versions used by the chosen winners or exceptions."));
        List<string> Merge(IEnumerable<string> a, IEnumerable<string> b) =>
            a.Where(m => !Takes(m)).Concat(b.Where(Takes)).Distinct().ToList();
        return _current with
        {
            Entries = entries,
            RemovedMods = Merge(_current.RemovedMods, _other.RemovedMods),
            LockedModIds = Merge(_current.LockedModIds, _other.LockedModIds),
            PathWinners = wins.Where(x => ids.Contains(x.Value)).ToDictionary(),
            Overrides = overrides.Where(x => ids.Contains(x.PackageId)).ToList(),
            ArchiveOrder = TransferredOrder(entries, selected.Contains(Order) ? _other : _current),
        };
    }

    private List<ProfileEntry> MergeEntries(Func<string, bool> takes, bool takeOrder)
    {
        var result = new List<ProfileEntry>();
        var first = takeOrder ? _other : _current;
        var second = takeOrder ? _current : _other;
        var replacements = takeOrder ? _left : _right;
        var firstIds = first.Entries.Select(e => e.PackageId).ToHashSet(StringComparer.Ordinal);
        var swapped = new HashSet<string>();
        foreach (var e in first.Entries)
        {
            var mod = GroupOf(e.PackageId);
            if (takes(mod) == takeOrder) { result.Add(e); continue; }
            if (!replacements.TryGetValue(mod, out var chosen)) continue;
            if (chosen.FirstOrDefault(x => x.PackageId == e.PackageId) is { } same) result.Add(same);
            else if (swapped.Add(mod)) result.AddRange(chosen.Where(x => !firstIds.Contains(x.PackageId)));
        }
        var placed = result.Select(e => e.PackageId).ToHashSet(StringComparer.Ordinal);
        result.AddRange(second.Entries.Where(e => takes(GroupOf(e.PackageId)) != takeOrder && !placed.Contains(e.PackageId)));
        return result;
    }

    private ArchiveOrderSettings TransferredOrder(List<ProfileEntry> entries, ProfileState basis)
    {
        if (!basis.ArchiveOrder.Custom || entries.Select(e => e.PackageId).SequenceEqual(basis.Entries.Select(e => e.PackageId)))
            return basis.ArchiveOrder;
        var rows = new ModRows(basis with { Entries = entries }, _packages.Values, new HashSet<string>(), true);
        var ordered = rows.Ordered(entries.Select(e => e.PackageId));
        return basis.ArchiveOrder with { Order = ProfileService.ArchiveOrderOf(ordered, _packages) };
    }
}
