using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

public sealed partial class VersionLocksVm : OverlayVm
{
    private readonly TaskCompletionSource<bool> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Func<LockedVersion, bool, Task<List<LockedVersion>>> _change;

    public VersionLocksVm(string profile, List<LockedVersion> rows, Func<LockedVersion, bool, Task<List<LockedVersion>>> change)
    {
        Profile = profile;
        _rows = rows;
        _change = change;
        CloseCommand = new RelayCommand(() => { if (!Saving) _done.TrySetResult(true); });
    }

    public override string Title => I18n.Text("VERSION LOCKS");
    public string Profile { get; }
    public Task<bool> Result => _done.Task;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Empty)), NotifyPropertyChangedFor(nameof(CountLabel))]
    private List<LockedVersion> _rows;
    public bool Empty => Rows.Count == 0;
    public string CountLabel => Rows.Count == 1 ? I18n.Text("1 LOCKED MOD") : I18n.Format($"{Rows.Count} LOCKED MODS");
    [ObservableProperty] private bool _saving;
    [ObservableProperty] private LockedVersion? _last;
    [ObservableProperty] private string _message = I18n.Text("To lock a mod, open MOD DETAILS → LOCK VERSION.");

    [RelayCommand]
    private Task Unlock(LockedVersion row) => Change(row, false);

    [RelayCommand]
    private Task Undo() => Last is { } last ? Change(last, true) : Task.CompletedTask;

    private async Task Change(LockedVersion row, bool locked)
    {
        if (Saving) return;
        Saving = true;
        try
        {
            Rows = await _change(row, locked);
            Last = locked ? null : row;
            Message = $"{row.Name} {(locked ? I18n.Text("locked again") : I18n.Text("unlocked"))}.";
        }
        catch (InvalidOperationException ex) { Message = ex.Message; }
        finally { Saving = false; }
    }
}
