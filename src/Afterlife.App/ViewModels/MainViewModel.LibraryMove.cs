using System.IO;
using Afterlife.Infrastructure;

namespace Afterlife.App.ViewModels;

/// <summary>
/// MOVE LIBRARY in Settings and what a start does with a move that did not finish. The work itself is
/// <see cref="LibraryMover"/>; the game folder is never touched by it.
/// </summary>
public sealed partial class MainViewModel
{
    private static LibraryMover NewLibraryMover() => new(LibraryMover.DefaultStateFile, SaveLibraryRoot);

    private static void SaveLibraryRoot(string root) => AppSettings.SaveLibraryRoot(root);

    private static string? MoveBlockedByEnvironment() =>
        string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AFTERLIFE_LIBRARY")) ? null
            : I18n.Text("The library folder is set by the AFTERLIFE_LIBRARY environment variable. Remove the variable to move the library from here.");

    /// <summary>Settings → Game &amp; library → MOVE…: check, ask, move, and open the library at its new place.</summary>
    private async Task MoveLibraryAsync(SettingsVm vm, string folder)
    {
        void Tell(string text, Tone tone) { vm.Message = text; vm.MessageTone = tone; }

        if (MoveBlockedByEnvironment() is { } blocked) { Tell(blocked, Tone.Block); return; }
        if (IsBusy) { Tell(I18n.Text("AFTERLIFE is working on something else. Wait until it finishes, then move the library."), Tone.Warn); return; }

        // Nothing downloads now (a download keeps the window busy) and from here until the move ended no link starts:
        // a download would write into the folder being moved. The guard is set in the same UI turn as the check above,
        // so it also covers the plan and the question; the waiting links start after the move's own message.
        _links.BeginMove();
        string? moved;
        try { moved = await MoveLibraryGuardedAsync(vm, folder); }
        catch
        {
            // an unexpected failure must not lose the links the gate held: they start against the library open now
            _ = HandlePendingLinksAsync(_links.EndMove(_host.IsOpen));
            throw;
        }
        await LinksAfterMoveAsync(vm, moved, _links.EndMove(_host.IsOpen));
    }

    /// <summary>The move itself, behind the link guard. Returns its message when the library was moved, null when it was not (Settings says why).</summary>
    private async Task<string?> MoveLibraryGuardedAsync(SettingsVm vm, string folder)
    {
        void Tell(string text, Tone tone) { vm.Message = text; vm.MessageTone = tone; }

        var mover = NewLibraryMover();
        LibraryMovePlan plan;
        try
        {
            // a folder that already holds something (a drive, "Games") gets the library in a folder of its own
            if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                folder = Path.Combine(folder, AppSettings.PortableLibraryFolderName);
            plan = await _host.RunAsync(c =>
            {
                if (c.Store.GetUnfinishedOperation() is not null)
                    throw new InvalidOperationException(I18n.Text("A change to the game did not finish. Finish or undo it first, then move the library."));
                return mover.Check(c.Library.Root, folder, c.GameRoot);
            });
        }
        catch (Exception ex) when (IsExpected(ex)) { Tell(ex.Message, Tone.Block); return null; }

        var confirm = new ConfirmVm(I18n.Text("MOVE THE LIBRARY?"),
            I18n.Text("AFTERLIFE moves everything it keeps (imported mods, profiles, downloads, removed files) to the new folder and uses it from now on. ")
            + I18n.Text("The game folder is not touched: mods that are in the game stay there and keep working. Do not close AFTERLIFE while it moves."),
            I18n.Text("MOVE"),
            lines:
            [
                I18n.Format($"From: {plan.From}"),
                I18n.Format($"To: {plan.To}"),
                I18n.Format($"Size: {SettingsVm.Size(plan.Bytes)} in {plan.Files} files"),
                plan.SameVolume
                    ? I18n.Text("Same drive: the folder is renamed, which takes a moment")
                    : I18n.Text("Another drive: every file is copied and checked; the old folder is emptied only after that"),
            ],
            linesTitle: I18n.Text("WHAT HAPPENS"));
        if (!await AskAsync(confirm)) return null;

        string? failed = null;
        await RunUiAsync(async () =>
        {
            Tell(I18n.Text("Moving the library…"), Tone.Info);
            var last = -1;
            var progress = new Progress<LibraryMoveProgress>(p =>
            {
                if (p.Percent == last) return;
                last = p.Percent;
                Tell(I18n.Format($"Moving the library… {p.Percent} % ({SettingsVm.Size(p.DoneBytes)} of {SettingsVm.Size(p.TotalBytes)})"), Tone.Info);
            });
            try
            {
                await _host.MoveLibraryAsync(plan.To, c =>
                {
                    if (c.Store.GetUnfinishedOperation() is not null)
                        throw new InvalidOperationException(I18n.Text("A change to the game did not finish. Finish or undo it first, then move the library."));
                }, () => mover.Move(plan, progress));
            }
            catch (Exception ex) when (IsExpected(ex)) { failed = ex.Message; }
            LogPrivacy.LibraryRoot = AppSettings.ResolveLibrary(null);
            await RefreshAsync();
        });

        if (failed is not null) { Tell(failed, Tone.Block); return null; }
        // the Settings overlay shows the old folder; close it and say where the library is now
        Overlay = null;
        var rest = Directory.Exists(plan.From) ? I18n.Text(" The old folder still holds files AFTERLIFE did not put there or could not delete; nothing in it is needed any more.") : "";
        return I18n.Format($"Library moved to {plan.To}. Nothing changed in the game.") + rest;
    }

    /// <summary>
    /// At start, before the library opens: a move that only missed its last step is finished; for a copy that
    /// stopped half-way the user chooses between continuing and keeping the library where it is.
    /// </summary>
    private async Task RecoverLibraryMoveAsync()
    {
        if (MoveBlockedByEnvironment() is not null) return;
        var mover = NewLibraryMover();
        try
        {
            switch (await Task.Run(() => mover.Inspect()))
            {
                case LibraryMovePending.Finish:
                    string to;
                    using (BusyScope()) to = await Task.Run(() => mover.FinishPending());
                    Say(I18n.Format($"The library move was finished: the library is in {to}."), Tone.Ok);
                    break;
                case LibraryMovePending.Interrupted when mover.Pending() is { } state:
                    var ask = new ConfirmVm(I18n.Text("THE LIBRARY MOVE DID NOT FINISH"),
                        I18n.Text("AFTERLIFE was closed while it was copying the library to a new folder. The library in the old folder is complete, nothing is lost. ")
                        + I18n.Text("Continue the move, or keep the library where it is? Only verified copies will be cleaned up. Other files stay in the new folder."),
                        I18n.Text("CONTINUE THE MOVE"), lines: [I18n.Format($"Old folder: {state.From}"), I18n.Format($"New folder: {state.To}")])
                    { CancelLabel = I18n.Text("Keep it where it is") };
                    if (await AskAsync(ask))
                    {
                        var last = -1;
                        var progress = new Progress<LibraryMoveProgress>(p =>
                        {
                            if (p.Percent / 5 == last) return;
                            last = p.Percent / 5;
                            Say(I18n.Format($"Moving the library… {p.Percent} %"), Tone.Info);
                        });
                        using (BusyScope()) await Task.Run(() => mover.Continue(progress)); // a restart must not stop the copy
                        Say(I18n.Format($"Library moved to {state.To}. Nothing changed in the game."), Tone.Ok);
                    }
                    else
                    {
                        using (BusyScope()) await Task.Run(() => mover.Undo());
                        Say(I18n.Text("The library stays where it was. Check the destination for any files kept there."), Tone.Info);
                    }
                    break;
            }
        }
        catch (Exception ex) when (IsExpected(ex)) { Say(I18n.Text("The library move could not be finished: ") + ex.Message, Tone.Block); }
    }
}
