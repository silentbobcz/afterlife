using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

public sealed partial class MainViewModel
{
    internal bool VersionLocked(string id) => _overview?.Status.Selected.IsLocked(id) == true;

    internal Task SetVersionLockAsync(PackageManifest mod, bool locked) => RunUiAsync(async () =>
    {
        if (!CanEditProfile || IsOperating || _overview is not { } o) return;
        var profile = o.Status.Selected;
        await _host.RunAsync(c => ProfileLocks.Set(c, profile, mod.ModId, locked, mod.PackageId));
        await RefreshAsync();
        Say(I18n.Format($"{mod.ModName} {mod.Version} {(locked ? I18n.Text("locked") : I18n.Text("unlocked"))} in {profile.Name}."), Tone.Ok);
    });

    private Task VersionLocksAsync() => RunUiAsync(async () =>
    {
        if (!CanEditProfile || IsOperating || _overview is not { } o)
        {
            Say(I18n.Text("Select a mod profile and finish any pending recovery first."), Tone.Info);
            return;
        }
        var expected = o.Status.Selected;
        var rows = ProfileLocks.List(expected, o.Mods.Select(m => m.Package));
        var dialog = new VersionLocksVm(expected.Name, rows, async (row, locked) =>
        {
            try
            {
                var next = await _host.RunAsync(c =>
                {
                    ProfileLocks.Set(c, expected, row.ModId, locked);
                    return c.SelectedProfile;
                });
                expected = next;
                return ProfileLocks.List(next, o.Mods.Select(m => m.Package));
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                throw new InvalidOperationException(ex.Message, ex);
            }
        });
        await AskAsync(dialog, _ => dialog.Result);
        await RefreshAsync();
    });
}
