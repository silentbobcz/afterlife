using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

/// <summary>
/// Settings → Game &amp; library: leftover folders of the library. Finding and deleting is
/// <see cref="LibraryLeftovers"/>; here is only the question and the report.
/// </summary>
public sealed partial class MainViewModel
{
    private async Task LoadLeftoversAsync(SettingsVm vm)
    {
        if (!_host.IsOpen) { vm.Leftovers = []; return; }
        try { vm.Leftovers = await _host.RunAsync(c => c.LeftoverFolders()); }
        catch (Exception ex) when (IsExpected(ex)) { vm.Leftovers = []; }
    }

    private async Task DeleteLeftoversAsync(SettingsVm vm)
    {
        // look again first: the question lists what is there now, not what was there when Settings opened
        await LoadLeftoversAsync(vm);
        var found = vm.Leftovers;
        if (found.Count == 0) return;
        var one = found.Count == 1;
        var lines = found.Select(SettingsVm.LeftoverRow).Append(I18n.Format($"Together {SettingsVm.Size(found.Sum(f => f.Bytes))}")).ToList();
        var ok = await AskAsync(new ConfirmVm(I18n.Text("DELETE LEFTOVER FOLDERS?"),
            (one ? I18n.Text("This folder in the library belongs to no mod. No profile, no mod and no undo copy uses it. It is")
                 : I18n.Format($"These {found.Count} folders in the library belong to no mod. No profile, no mod and no undo copy uses them. They are"))
            + I18n.Text(" deleted for good, not moved to the Recycle Bin. Your mods, profiles and the game stay as they are."),
            I18n.Format($"DELETE {Plural.Of(found.Count, "FOLDER", "FOLDERS")}"), danger: true, lines));
        if (!ok) return;
        try
        {
            var ids = found.Select(f => f.Id).ToList();
            var result = await _host.RunAsync(c => c.DeleteLeftovers(ids));
            var (text, tone) = LeftoverReport(result);
            vm.Message = text;
            vm.MessageTone = tone;
            Say(text, tone);
        }
        catch (Exception ex) when (IsExpected(ex)) { vm.Message = ex.Message; vm.MessageTone = Tone.Block; }
        await LoadLeftoversAsync(vm);
    }

    /// <summary>The status line after a deletion: how many went, how much space, and why the rest stayed.</summary>
    private static (string Text, Tone Tone) LeftoverReport(LeftoverDeletion r)
    {
        var freed = I18n.Format($"{SettingsVm.Size(r.Freed)} freed");
        if (r.Kept.Count == 0)
            return r.Deleted.Count == 0
                ? (I18n.Text("The leftover folders were gone already; nothing was deleted."), Tone.Info)
                : (I18n.Format($"Deleted {Plural.Of(r.Deleted.Count, "leftover folder")} · {freed}."), Tone.Ok);
        var text = I18n.Format($"Deleted {r.Deleted.Count} of {Plural.Of(r.Deleted.Count + r.Kept.Count, "leftover folder")} · {freed}.");
        var inUse = r.Kept.Count(k => k.InUse);
        if (inUse > 0) text += I18n.Format($" {inUse} {(inUse == 1 ? I18n.Text("is") : I18n.Text("are"))} in use by another program; close it and try again.");
        var other = r.Kept.Where(k => !k.InUse).ToList();
        if (other.Count > 0) text += I18n.Format($" {other.Count} left alone: {other[0].Reason}.");
        return (text, Tone.Warn);
    }
}
