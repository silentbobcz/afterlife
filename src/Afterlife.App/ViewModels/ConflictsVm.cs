using System.Windows.Input;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>One conflicting file: USE THIS MOD on every file another mod or nobody wins; LOAD BEFORE only in a one-file group.</summary>
public sealed record ConflictVm(string Path, string Detail, bool ThisModWins, ICommand? UseThis, ICommand? LoadBefore = null, string? LoadBeforeLabel = null);

/// <summary>
/// The Conflicts tab of MOD DETAILS: the files of the selected mod grouped by the mod that wins them now
/// (<see cref="ConflictGrouping"/>), USE THIS MOD FOR ALL n FILES on top. Template in <c>Views/Conflicts.xaml</c>.
/// </summary>
public sealed class ConflictsVm
{
    public ConflictsVm(ModOverview o, MainViewModel main)
    {
        var p = o.Package;
        var groups = ConflictGrouping.Group(o.Conflicts);
        Groups = groups.Select(g => new ConflictGroupVm(g, p.PackageId, p.ModName, main)).ToList();
        Count = o.Conflicts.Count;

        var losing = ConflictGrouping.LosingPaths(groups);
        UseThisForAllCommand = ConflictGrouping.ShowUseForAll(groups) ? new AsyncRelayCommand(() => main.SetWinnersAsync(losing, p.PackageId, p.ModName)) : null;
        UseThisForAllLabel = ConflictGrouping.UseForAllLabel(losing.Count);
        UseThisForAllTip = ConflictGrouping.UseForAllTip(p.ModName);
    }

    public int Count { get; }
    public bool HasConflicts => Count > 0;
    public IReadOnlyList<ConflictGroupVm> Groups { get; }
    public ICommand? UseThisForAllCommand { get; }
    public string UseThisForAllLabel { get; }
    public string UseThisForAllTip { get; }

    public string Header => Count == 0
        ? "No direct file conflicts. Archive contents are not analyzed."
        : "Same file path in more than one mod. Archive contents are not analyzed.";
}

/// <summary>The files one winner has: header, the line under it, WIN ALL and LOAD BEFORE for the group, the rows with "show all n".</summary>
public sealed partial class ConflictGroupVm : ObservableObject
{
    public ConflictGroupVm(ConflictGroup g, string modId, string modName, MainViewModel main)
    {
        Who = ConflictGrouping.Who(g);
        Wins = ConflictGrouping.Wins(g);
        Line = ConflictGrouping.Line(g);
        Tone = g.Kind switch { ConflictGroupKind.ThisMod => Tone.Ok, ConflictGroupKind.HeldBack => Tone.Warn, _ => Tone.Block };
        IsFoldable = g.Kind == ConflictGroupKind.ThisMod;

        if (g.OffersWinAll || g.OffersUseForThese)
        {
            var paths = g.Paths;
            var status = ConflictGrouping.WinAllStatus(g, modName);
            WinAllCommand = new AsyncRelayCommand(() => main.SetWinnersAsync(paths, modId, modName, status));
            WinAllLabel = ConflictGrouping.WinAllLabel(g);
            WinAllTip = ConflictGrouping.WinAllTip(g, modName);
        }
        // the winner must be a mod this one can sit next to (LoadBeforeTarget); otherwise no button
        var target = g.OffersGroupLoadBefore || g.OffersRowLoadBefore ? main.LoadBeforeTarget(modId, g.WinnerName) : null;
        ICommand? loadBefore = target is null ? null : new AsyncRelayCommand(() => main.LoadBeforeAsync(modId, target.PackageId));
        string? loadBeforeLabel = target is null ? null : ConflictGrouping.LoadBeforeLabel(ConflictGrouping.Who(g));
        if (g.OffersGroupLoadBefore && loadBefore is not null)
        {
            LoadBeforeCommand = loadBefore;
            LoadBeforeLabel = loadBeforeLabel;
            LoadBeforeTip = ConflictGrouping.LoadBeforeTip(g, modName);
        }
        var rowLoadBefore = g.OffersRowLoadBefore ? loadBefore : null;

        ConflictVm Row(ConflictInfo c) => new(
            c.Path,
            ConflictGrouping.RowDetail(c, g, modName),
            c.ThisModWins,
            c.ThisModWins ? null : new AsyncRelayCommand(() => main.SetWinnerAsync(c.Path, modId)),
            rowLoadBefore,
            rowLoadBefore is null ? null : loadBeforeLabel);
        Shown = g.Shown.Select(Row).ToList();
        Folded = g.Folded.Select(Row).ToList();
        ShowAllLabel = ConflictGrouping.ShowAllLabel(g);
        ShowAllCommand = new RelayCommand(() => ShowAll = true);
    }

    /// <summary>The coloured part of the header (the winner's name).</summary>
    public string Who { get; }
    /// <summary>"wins 6 files".</summary>
    public string Wins { get; }
    public string? Line { get; }
    public Tone Tone { get; }

    public ICommand? WinAllCommand { get; }
    public string? WinAllLabel { get; }
    public string? WinAllTip { get; }
    public ICommand? LoadBeforeCommand { get; }
    public string? LoadBeforeLabel { get; }
    public string? LoadBeforeTip { get; }

    public IReadOnlyList<ConflictVm> Shown { get; }
    public IReadOnlyList<ConflictVm> Folded { get; }
    public string ShowAllLabel { get; }
    public ICommand ShowAllCommand { get; }

    /// <summary>The rows behind "show all n" are open.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanShowAll))]
    private bool _showAll;

    public bool CanShowAll => Folded.Count > 0 && !ShowAll;

    /// <summary>"This mod wins n files" is folded as a whole: a click on the header opens it.</summary>
    public bool IsFoldable { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBodyShown))]
    private bool _isOpen;

    public bool IsBodyShown => !IsFoldable || IsOpen;
}
