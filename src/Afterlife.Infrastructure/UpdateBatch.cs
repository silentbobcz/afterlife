using Afterlife.Core;

namespace Afterlife.Infrastructure;

public enum UpdateApply { None, Confirm, Automatic }

/// <summary>One user's choice of profiles and the changes made by just this run.</summary>
public sealed class UpdateBatch(ProfileState selected, int pending, IEnumerable<string> targetIds, bool website = false)
{
    public IReadOnlyList<string> Targets { get; } = targetIds.Distinct().ToArray();
    public List<(string OldId, string Line, string OldLabel, IReadOnlyList<string> Changed)> Changes { get; } = [];
    public List<string> Notes { get; } = [];
    private long _revision = selected.Revision;
    private bool _confirm = pending > 0;

    public void Observe(ProfileState before, ProfileState after)
    {
        if (before.Id != selected.Id || before.Revision != _revision || after.Id != selected.Id) _confirm = true;
        _revision = after.Revision;
    }

    public UpdateApply ApplyFor(ProfileState current, bool deployed, int pendingChanges)
    {
        if (!deployed || current.IsSystemModsOff || pendingChanges == 0 || current.Id != selected.Id ||
            !Changes.Any(c => c.Changed.Contains(current.Id))) return UpdateApply.None;
        if (website) return UpdateApply.None;
        return _confirm || current.Revision != _revision ? UpdateApply.Confirm : UpdateApply.Automatic;
    }

    public static bool Eligible(ProfileState profile, PackageManifest old,
        IReadOnlyDictionary<string, PackageManifest> packages) =>
        !profile.IsSystemModsOff && !profile.IsLocked(old.ModId) && ProfileUpdates.Uses(profile, old.PackageId, packages);
}

public enum UpdateFileResult { Arrived, Skipped, Failed }

public sealed record UpdatePage(string Name, NexusUpdate Update, IReadOnlyList<string> PackageIds)
{
    public bool Matches(NxmLink link) => link.IsCyberpunk && link.ModId == Update.ModId && link.FileId == Update.FileId;
}

/// <summary>One page per file. A late reply cannot consume the next file or a different queue.</summary>
public sealed class UpdateWebQueue(UpdateBatch batch, IEnumerable<(string ModName, NexusUpdate Update, string PackageId)> items)
{
    public UpdateBatch Batch { get; } = batch;
    private readonly Queue<UpdatePage> _pages = new(items.GroupBy(i => (i.Update.ModId, i.Update.FileId))
        .Select(g => new UpdatePage(g.First().ModName, g.First().Update, g.Select(i => i.PackageId).Distinct().ToList())));
    public List<(UpdatePage Page, UpdateFileResult Result)> Results { get; } = [];
    public UpdatePage? Current => _pages.TryPeek(out var page) ? page : null;
    public int Left => _pages.Count;
    public bool Receiving { get; private set; }

    public bool Begin(NxmLink link)
    {
        if (Receiving || Current?.Matches(link) != true) return false;
        return Receiving = true;
    }

    public bool Finish(UpdatePage page, UpdateFileResult result)
    {
        if (!ReferenceEquals(page, Current) || Receiving == (result == UpdateFileResult.Skipped)) return false;
        Results.Add((_pages.Dequeue(), result));
        Receiving = false;
        return true;
    }
}
