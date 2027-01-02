using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

public sealed partial class MainViewModel
{
    private async Task ReplaceOlderAsync(PackageManifest older, PackageManifest newer, UpdateBatch batch)
    {
        var changed = await _host.RunAsync(c =>
        {
            var packages = c.Store.GetPackages().ToDictionary(p => p.PackageId);
            if (!packages.ContainsKey(older.PackageId) || !packages.ContainsKey(newer.PackageId)) return new List<ProfileState>();
            var targets = c.Profiles.Where(p => batch.Targets.Contains(p.Id) && UpdateBatch.Eligible(p, older, packages)).ToList();
            var before = c.SelectedProfile;
            if (targets.Count > 0)
            {
                c.ReplaceVersionIn(older.PackageId, newer.PackageId, targets.Select(p => p.Id).ToList());
                KeepOrEndOffer(c, older, newer);
            }
            batch.Observe(before, c.SelectedProfile);
            return targets;
        });
        if (changed.Count == 0)
        {
            batch.Notes.Add(I18n.Format($"{newer.ModName} {newer.Version} in the library. No profile changed."));
            return;
        }
        var layout = _layout.IsNew(older.PackageId) ? _layout.AddNew([newer.PackageId]) : _layout;
        if (layout.CategoryIdOf(older.PackageId) is { } cat && layout.CategoryIdOf(newer.PackageId) is null)
            layout = layout.Assign([newer.PackageId], cat);
        if (!ReferenceEquals(layout, _layout)) await SaveLayoutAsync(layout);
        var label = $"{older.ModName} {older.Version}";
        batch.Changes.Add((older.PackageId, I18n.Format($"{label} → {newer.Version} in {string.Join(", ", changed.Select(p => p.Name))}"),
            label, changed.Select(p => p.Id).ToList()));
        await RefreshAsync();
    }

    private async Task FinishUpdatesAsync(UpdateBatch batch, bool warning = false)
    {
        if (_overview is not { } o) return;
        var lines = batch.Changes.Select(r => r.Line).ToList();
        if (lines.Count > 0)
        {
            var deployed = o.Profiles.Any(p => p.IsSelected && p.IsDeployed);
            var apply = batch.ApplyFor(o.Status.Selected, deployed, o.PendingChanges + (o.MembershipChanged ? 1 : 0));
            if (apply != UpdateApply.None) await ApplyChanges();
            if (apply != UpdateApply.None) await RefreshAsync();
            if (_overview is not { } current) return;
            if (apply != UpdateApply.None && (current.PendingChanges > 0 || current.MembershipChanged))
            {
                warning = true;
                lines.AddRange(NoticeLines);
            }
            lines.Insert(0, !batch.Changes.Any(r => r.Changed.Contains(current.Status.Selected.Id))
                ? I18n.Text("Other profiles updated. The selected profile was left alone.")
                : current.PendingChanges > 0 || current.MembershipChanged || !deployed ? I18n.Text("Profile updated. Apply when ready.") : I18n.Text("Profile updated."));
            var inGame = current.Mods.Where(m => m.InGame).Select(m => m.Package.PackageId).ToHashSet();
            var oldIds = batch.Changes.Select(r => r.OldId).Distinct().ToList();
            var drop = await SurplusVersionsAsync(oldIds, inGame);
            if (drop.Count > 0)
            {
                var r = await _host.RunAsync(c => c.DeleteFromLibrary(drop));
                await RefreshAsync();
                if (r.Deleted.Count > 0) lines.Add(I18n.Format($"{r.Deleted.Count} unused versions beyond the last {OldVersions.KeptBack} removed."));
                lines.AddRange(r.Kept.Select(k => I18n.Format($"{k.Name}: old version kept ({k.Reason})")));
            }
        }
        lines.InsertRange(Math.Min(lines.Count, 1), batch.Notes);
        if (lines.Count > 12) lines.Insert(0, I18n.Text("Full report in the activity log."));
        if (lines.Count > 0) SayLines(lines, warning ? Tone.Warn : batch.Changes.Count == 0 ? Tone.Info : Tone.Ok);
    }
}
