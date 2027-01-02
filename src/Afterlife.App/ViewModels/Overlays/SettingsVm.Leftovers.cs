using System.Globalization;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>Game &amp; library tab: folders in packages of the library that no mod record points to.</summary>
public sealed partial class SettingsVm
{
    /// <summary>What the last look found; empty hides the line.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLeftovers), nameof(LeftoversSummary))]
    private IReadOnlyList<LeftoverFolder> _leftovers = [];

    public bool HasLeftovers => Leftovers.Count > 0;
    public string LeftoversSummary => $"{Plural.Of(Leftovers.Count, "folder")} · {Size(Leftovers.Sum(l => l.Bytes))}";
    public string LeftoversHint => I18n.Text("Folders in the library that belong to no mod, for example left over when an import was interrupted or another program blocked a delete; nothing uses them, they only take space.");

    /// <summary>One row of the confirm dialog: folder, the name its files give, when it last changed, size.</summary>
    public static string LeftoverRow(LeftoverFolder f)
    {
        var changed = f.LastChanged.ToLocalTime();
        var date = changed.ToString(changed.Year == DateTime.Now.Year ? "MMM d" : "MMM d, yyyy", CultureInfo.InvariantCulture);
        return I18n.Format($"{f.Id} · {f.Name ?? LibraryLeftovers.NoName} · last changed {date} · {Size(f.Bytes)}");
    }

    public void LoadLeftoversLater() => _ = _a.LoadLeftovers(this);

    [RelayCommand] private void ShowLeftovers() => ShowFolder(Paths.Packages);

    [RelayCommand]
    private async Task DeleteLeftovers()
    {
        Busy = true;
        try { await _a.DeleteLeftovers(this); }
        finally { Busy = false; }
    }
}
