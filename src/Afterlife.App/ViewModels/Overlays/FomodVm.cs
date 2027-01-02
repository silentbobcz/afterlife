using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afterlife.App.ViewModels;

/// <summary>Base for modal panels shown over the main window.</summary>

/// <summary>
/// The mod's own installer (FOMOD), step by step, in AFTERLIFE's look. Returns the choices or null.
/// Picks are kept by the position of the step and the group (<see cref="FomodPicks"/>); names are only shown.
/// </summary>
public sealed partial class FomodVm : OverlayVm
{
    private readonly TaskCompletionSource<IReadOnlyList<FomodChoice>?> _tcs = new();
    private readonly FomodConfig _config;
    private readonly Func<string, byte[]?> _image;
    private readonly FomodPicks _picks;

    public FomodVm(string fileName, FomodConfig config, Func<string, byte[]?> image, IReadOnlyList<FomodChoice>? initial = null)
    {
        FileName = fileName;
        _config = config;
        _image = image;
        _picks = new FomodPicks(config, initial);
        Build();
    }

    public override string Title => I18n.Text("INSTALL OPTIONS");
    public string FileName { get; }
    public string ModName => _config.Name;
    public Task<IReadOnlyList<FomodChoice>?> Result => _tcs.Task;

    [ObservableProperty] private int _index;
    [ObservableProperty] private string _stepName = "";
    [ObservableProperty] private string _stepCounter = "";
    [ObservableProperty] private IReadOnlyList<FomodGroupVm> _groups = [];
    [ObservableProperty] private string? _description;
    [ObservableProperty] private System.Windows.Media.ImageSource? _picture;
    [ObservableProperty] private string? _problem;
    public bool CanBack => Index > 0;
    public bool IsLast => Index >= Steps.Count - 1;
    public string NextLabel => IsLast ? I18n.Text("INSTALL") : I18n.Text("NEXT");

    /// <summary>Positions in the config of the steps shown for the current picks.</summary>
    private IReadOnlyList<int> Steps => _config.VisibleStepIndices(Choices());

    public IReadOnlyList<FomodChoice> Choices() => _picks.Choices();

    private void Build()
    {
        var steps = Steps;
        if (steps.Count == 0) { StepName = I18n.Text("No options"); Groups = []; return; }
        if (Index >= steps.Count) Index = steps.Count - 1;
        var si = steps[Index];
        var step = _config.Steps[si];
        StepName = step.Name;
        StepCounter = I18n.Format($"STEP {Index + 1} / {steps.Count}");
        Groups = step.Groups.Select((g, gi) => new FomodGroupVm(this, si, gi, g)).ToList();
        OnPropertyChanged(nameof(CanBack));
        OnPropertyChanged(nameof(IsLast));
        OnPropertyChanged(nameof(NextLabel));
        var first = step.Groups.SelectMany((g, gi) => g.Plugins.Where(p => _picks.IsPicked(si, gi, p.Name))).FirstOrDefault()
                    ?? step.Groups.SelectMany(g => g.Plugins).FirstOrDefault();
        Show(first);
        Problem = null;
    }

    internal bool IsPicked(int step, int group, string plugin) => _picks.IsPicked(step, group, plugin);

    internal int PickedCount(int step, int group) => _picks.Count(step, group);

    internal void Pick(int step, int group, FomodPlugin p, bool on)
    {
        _picks.Pick(step, group, p, on);
        Show(p);
        foreach (var gv in Groups) gv.Refresh();
    }

    internal void PickNone(int step, int group)
    {
        _picks.PickNone(step, group);
        Show(null);
        foreach (var gv in Groups) gv.Refresh();
    }

    internal void Show(FomodPlugin? p)
    {
        Description = p is null ? null : string.IsNullOrWhiteSpace(p.Description) ? p.Name : p.Description;
        Picture = null;
        var path = p?.Image ?? _config.Image;
        if (path is null) return;
        try
        {
            var bytes = _image(path);
            if (bytes is null) return;
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit();
            img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(bytes);
            img.DecodePixelWidth = 520;
            img.EndInit();
            img.Freeze();
            Picture = img;
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or ArgumentException or InvalidOperationException) { }
    }

    private string? Validate()
    {
        var steps = Steps;
        if (steps.Count == 0) return null;
        var si = steps[Index];
        var groups = _config.Steps[si].Groups;
        for (var gi = 0; gi < groups.Count; gi++)
        {
            var g = groups[gi];
            var n = _picks.Count(si, gi);
            var where = string.IsNullOrWhiteSpace(g.Name) ? I18n.Format($"group {gi + 1}") : $"\"{g.Name.Trim()}\"";
            if (g.Type == FomodGroupType.SelectExactlyOne && n != 1) return I18n.Format($"Choose one option in {where}.");
            if (g.Type == FomodGroupType.SelectAtLeastOne && n < 1) return I18n.Format($"Choose at least one option in {where}.");
        }
        return null;
    }

    [RelayCommand]
    private void Next()
    {
        Problem = Validate();
        if (Problem is not null) return;
        if (IsLast) { _tcs.TrySetResult(Choices()); return; }
        Index++;
        Build();
    }

    [RelayCommand]
    private void Back()
    {
        if (Index == 0) return;
        Index--;
        Build();
    }

    [RelayCommand]
    private void Cancel() => _tcs.TrySetResult(null);
}

public sealed partial class FomodGroupVm : ObservableObject
{
    public FomodGroupVm(FomodVm owner, int step, int group, FomodGroup g)
    {
        Name = g.Name;
        Rule = g.Type switch
        {
            FomodGroupType.SelectExactlyOne => I18n.Text("choose one"),
            FomodGroupType.SelectAtMostOne => I18n.Text("choose one or none"),
            FomodGroupType.SelectAtLeastOne => I18n.Text("choose at least one"),
            FomodGroupType.SelectAll => I18n.Text("all included"),
            _ => I18n.Text("choose any"),
        };
        var radio = g.Type is FomodGroupType.SelectExactlyOne or FomodGroupType.SelectAtMostOne;
        var options = g.Plugins.Select(p => new FomodOptionVm(owner, step, group, g, p, radio)).ToList();
        // A radio button cannot be clicked off, so "choose one or none" gets its own None button.
        if (g.Type == FomodGroupType.SelectAtMostOne && !g.Plugins.Any(p => p.Type == FomodPluginType.Required))
            options.Add(new FomodOptionVm(owner, step, group, g, null, radio));
        Options = options;
    }

    public string Name { get; }
    public string Rule { get; }
    public IReadOnlyList<FomodOptionVm> Options { get; }
    public void Refresh() { foreach (var o in Options) o.Refresh(); }
}

/// <summary>One option of a group; a null plugin is the None button of a "choose one or none" group.</summary>
public sealed partial class FomodOptionVm(FomodVm owner, int step, int groupIndex, FomodGroup group, FomodPlugin? plugin, bool radio) : ObservableObject
{
    public string Name => plugin?.Name ?? I18n.Text("None");
    public bool IsRadio => radio;
    public bool IsCheck => !radio;
    /// <summary>Radio buttons of one group switch each other off; the key is the group's position, never its name.</summary>
    public string GroupKey => $"fomod|{step}|{groupIndex}";
    public bool IsEnabled => plugin is null || (plugin.Type is not (FomodPluginType.NotUsable or FomodPluginType.Required) && group.Type != FomodGroupType.SelectAll);
    public string? Badge => plugin?.Type switch
    {
        FomodPluginType.Recommended => I18n.Text("RECOMMENDED"),
        FomodPluginType.Required => I18n.Text("REQUIRED"),
        FomodPluginType.NotUsable => I18n.Text("NOT USABLE"),
        _ => null,
    };

    public bool IsChecked
    {
        get => plugin is null ? owner.PickedCount(step, groupIndex) == 0 : owner.IsPicked(step, groupIndex, plugin.Name);
        set
        {
            if (plugin is not null) owner.Pick(step, groupIndex, plugin, value);
            else if (value) owner.PickNone(step, groupIndex);
            OnPropertyChanged();
        }
    }

    public void Refresh() => OnPropertyChanged(nameof(IsChecked));

    [RelayCommand] private void Hover() => owner.Show(plugin);
}
