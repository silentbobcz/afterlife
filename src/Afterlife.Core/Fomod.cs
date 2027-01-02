using System.Xml.Linq;

namespace Afterlife.Core;

/// <summary>One file or folder a FOMOD installer copies. Paths are relative to the folder that contains "fomod/".</summary>
public sealed record FomodFile(string Source, string Destination, bool IsFolder, int Priority);

public sealed record FomodFlag(string Name, string Value);

/// <summary>Flag condition (And/Or); file and game version conditions are treated as met.</summary>
public sealed record FomodCondition(bool Or, IReadOnlyList<FomodFlag> Flags)
{
    public bool IsMet(IReadOnlyDictionary<string, string> flags) =>
        Flags.Count == 0 || (Or
            ? Flags.Any(f => flags.TryGetValue(f.Name, out var v) && string.Equals(v, f.Value, StringComparison.OrdinalIgnoreCase))
            : Flags.All(f => flags.TryGetValue(f.Name, out var v) && string.Equals(v, f.Value, StringComparison.OrdinalIgnoreCase)));
}

public enum FomodPluginType { Required, Recommended, Optional, CouldBeUsable, NotUsable }

public enum FomodGroupType { SelectExactlyOne, SelectAtMostOne, SelectAtLeastOne, SelectAll, SelectAny }

public sealed record FomodPlugin(string Name, string Description, string? Image, IReadOnlyList<FomodFile> Files, IReadOnlyList<FomodFlag> SetsFlags, FomodPluginType Type);

public sealed record FomodGroup(string Name, FomodGroupType Type, IReadOnlyList<FomodPlugin> Plugins);

public sealed record FomodStep(string Name, FomodCondition? Visible, IReadOnlyList<FomodGroup> Groups);

public sealed record FomodPattern(FomodCondition Condition, IReadOnlyList<FomodFile> Files);

/// <summary>Chosen options, by name: step → group → plugins. Same shape Vortex collections store ("choices").</summary>
public sealed record FomodChoice(string Step, string Group, IReadOnlyList<string> Plugins);

public sealed record FomodConfig(string Name, string? Image, IReadOnlyList<FomodFile> Required, IReadOnlyList<FomodStep> Steps, IReadOnlyList<FomodPattern> Conditional)
{
    /// <summary>The steps shown for the given choices (visibility depends on flags set by earlier steps).</summary>
    public IReadOnlyList<FomodStep> VisibleSteps(IReadOnlyList<FomodChoice> choices) =>
        VisibleStepIndices(choices).Select(i => Steps[i]).ToList();

    /// <summary>Positions in <see cref="Steps"/> of the steps shown for the given choices.</summary>
    public IReadOnlyList<int> VisibleStepIndices(IReadOnlyList<FomodChoice> choices)
    {
        var result = new List<int>();
        var flags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < Steps.Count; i++)
        {
            if (Steps[i].Visible is { } v && !v.IsMet(flags)) continue;
            result.Add(i);
            foreach (var p in Selected(i, choices)) foreach (var f in p.SetsFlags) flags[f.Name] = f.Value;
        }
        return result;
    }

    /// <summary>Plugins chosen in the step at this position; groups without a stored choice use the default.</summary>
    public IEnumerable<FomodPlugin> Selected(int step, IReadOnlyList<FomodChoice> choices)
    {
        var groups = Steps[step].Groups;
        for (var gi = 0; gi < groups.Count; gi++)
        {
            var g = groups[gi];
            var c = ChoiceFor(step, gi, choices);
            var picked = c is null ? Defaults(g) : g.Plugins.Where(p => c.Plugins.Any(n => Eq(n, p.Name))).ToList();
            foreach (var p in picked.Concat(g.Plugins.Where(p => p.Type == FomodPluginType.Required)).Distinct()) yield return p;
        }
    }

    /// <summary>
    /// The stored choice of the group at this position. Choices carry only names, and names may repeat or be empty,
    /// so the n-th group with the same step and group names takes the n-th choice with those names.
    /// </summary>
    public FomodChoice? ChoiceFor(int step, int group, IReadOnlyList<FomodChoice> choices)
    {
        var s = Steps[step];
        var g = s.Groups[group];
        var nth = 0;
        for (var i = 0; i <= step; i++)
            for (var j = 0; j < Steps[i].Groups.Count && (i < step || j < group); j++)
                if (Eq(Steps[i].Name, s.Name) && Eq(Steps[i].Groups[j].Name, g.Name)) nth++;
        // A list from elsewhere holds only the steps that were shown, and steps shown in turn often share their
        // names: a group past the end of the list takes the last choice with its names.
        var same = choices.Where(x => Eq(x.Step, s.Name) && Eq(x.Group, g.Name)).ToList();
        return same.Count > nth ? same[nth] : same.LastOrDefault();
    }

    public static IReadOnlyList<FomodPlugin> Defaults(FomodGroup g)
    {
        var usable = g.Plugins.Where(p => p.Type != FomodPluginType.NotUsable).ToList();
        var preferred = usable.Where(p => p.Type is FomodPluginType.Required or FomodPluginType.Recommended).ToList();
        return g.Type switch
        {
            FomodGroupType.SelectAll => g.Plugins.ToList(),
            FomodGroupType.SelectExactlyOne => (preferred.Count > 0 ? preferred : usable).Take(1).ToList(),
            FomodGroupType.SelectAtLeastOne => preferred.Count > 0 ? preferred : usable.Take(1).ToList(),
            _ => preferred,
        };
    }

    /// <summary>All files to install for the choices, in install order (later ones win on the same destination).</summary>
    public IReadOnlyList<FomodFile> Resolve(IReadOnlyList<FomodChoice> choices)
    {
        var files = new List<FomodFile>(Required);
        var flags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var step in VisibleStepIndices(choices))
            foreach (var p in Selected(step, choices))
            {
                files.AddRange(p.Files);
                foreach (var f in p.SetsFlags) flags[f.Name] = f.Value;
            }
        foreach (var pattern in Conditional)
            if (pattern.Condition.IsMet(flags)) files.AddRange(pattern.Files);
        return files.Select((f, i) => (f, i)).OrderBy(x => x.f.Priority).ThenBy(x => x.i).Select(x => x.f).ToList();
    }

    private static bool Eq(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// The picks of one run of an installer, kept by the position of the step and the group: two groups with the same
/// (or an empty) name keep their own picks. Names are used only to read and write <see cref="FomodChoice"/>.
/// </summary>
public sealed class FomodPicks
{
    private readonly FomodConfig _config;
    private readonly HashSet<string>[][] _sets;

    public FomodPicks(FomodConfig config, IReadOnlyList<FomodChoice>? initial = null)
    {
        _config = config;
        _sets = config.Steps.Select((s, si) => s.Groups.Select((g, gi) =>
        {
            var c = initial is null ? null : config.ChoiceFor(si, gi, initial);
            var names = c is null ? FomodConfig.Defaults(g).Select(p => p.Name) : c.Plugins;
            var required = g.Plugins.Where(p => p.Type == FomodPluginType.Required).Select(p => p.Name);
            return new HashSet<string>(names.Concat(required), StringComparer.OrdinalIgnoreCase);
        }).ToArray()).ToArray();
    }

    public bool IsPicked(int step, int group, string plugin) => _sets[step][group].Contains(plugin);

    /// <summary>How many of the group's own options are picked.</summary>
    public int Count(int step, int group) =>
        _config.Steps[step].Groups[group].Plugins.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count(_sets[step][group].Contains);

    /// <summary>Turns an option on or off by the rules of its group; a required option stays on.</summary>
    public void Pick(int step, int group, FomodPlugin p, bool on)
    {
        var g = _config.Steps[step].Groups[group];
        var set = _sets[step][group];
        if (p.Type == FomodPluginType.Required && !on) return;
        if (g.Type is FomodGroupType.SelectExactlyOne or FomodGroupType.SelectAtMostOne)
        {
            if (on) { set.Clear(); set.Add(p.Name); }
            else if (g.Type == FomodGroupType.SelectAtMostOne) set.Remove(p.Name);
        }
        else if (on) set.Add(p.Name);
        else set.Remove(p.Name);
    }

    /// <summary>The None option of a "choose one or none" group: clears it.</summary>
    public void PickNone(int step, int group)
    {
        if (_config.Steps[step].Groups[group].Type == FomodGroupType.SelectAtMostOne) _sets[step][group].Clear();
    }

    /// <summary>One choice per group in config order, so <see cref="FomodConfig.ChoiceFor"/> finds each again.</summary>
    public IReadOnlyList<FomodChoice> Choices() =>
        _config.Steps.SelectMany((s, si) => s.Groups.Select((g, gi) => new FomodChoice(s.Name, g.Name,
            g.Plugins.Where(p => _sets[si][gi].Contains(p.Name)).Select(p => p.Name).ToList()))).ToList();
}

public static class Fomod
{
    public const string ConfigFile = "fomod/ModuleConfig.xml";

    /// <summary>Folder (prefix) that contains fomod/ModuleConfig.xml, "" at the archive root.</summary>
    public static string RootOf(string configPath)
    {
        var p = configPath.Replace('\\', '/');
        var i = p.LastIndexOf("fomod/", StringComparison.OrdinalIgnoreCase);
        return i <= 0 ? "" : p[..(i - 1)];
    }

    public static FomodConfig Parse(string xml)
    {
        var doc = XDocument.Parse(xml, LoadOptions.None);
        var root = doc.Root ?? throw new FormatException(I18n.Text("empty ModuleConfig.xml"));
        var name = Child(root, "moduleName")?.Value.Trim() ?? I18n.Text("Installer");
        var image = Attr(Child(root, "moduleImage"), "path");
        var required = Files(Child(root, "requiredInstallFiles"));
        var steps = new List<FomodStep>();
        foreach (var s in Children(Child(root, "installSteps"), "installStep"))
        {
            var groups = new List<FomodGroup>();
            foreach (var g in Children(Child(s, "optionalFileGroups"), "group"))
            {
                var plugins = new List<FomodPlugin>();
                foreach (var p in Children(Child(g, "plugins"), "plugin"))
                {
                    var flags = Children(Child(p, "conditionFlags"), "flag").Select(f => new FomodFlag(Attr(f, "name") ?? "", f.Value.Trim())).ToList();
                    plugins.Add(new FomodPlugin(Attr(p, "name") ?? "", Child(p, "description")?.Value.Trim() ?? "", Attr(Child(p, "image"), "path"),
                        Files(Child(p, "files")), flags, PluginType(p)));
                }
                groups.Add(new FomodGroup(Attr(g, "name") ?? "", GroupType(Attr(g, "type")), plugins));
            }
            steps.Add(new FomodStep(Attr(s, "name") ?? I18n.Text("Options"), Condition(Child(s, "visible")), groups));
        }
        var patterns = Children(Child(Child(root, "conditionalFileInstalls"), "patterns"), "pattern")
            .Select(p => new FomodPattern(Condition(Child(p, "dependencies")) ?? new FomodCondition(false, []), Files(Child(p, "files")))).ToList();
        return new FomodConfig(name, image, required, steps, patterns);
    }

    /// <summary>
    /// Maps archive entries through the chosen FOMOD files: returns (raw entry path, game-relative destination).
    /// Destination "" for a folder means the game root; for a file it means "same path as the source".
    /// </summary>
    public static IReadOnlyList<(string RawPath, string Target)> Map(IEnumerable<string> rawPaths, string fomodRoot, IReadOnlyList<FomodFile> files)
    {
        var prefix = fomodRoot.Length == 0 ? "" : fomodRoot.TrimEnd('/') + "/";
        var entries = rawPaths.Select(r => (Raw: r, Rel: r.Replace('\\', '/')))
            .Where(e => prefix.Length == 0 || e.Rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(e => (e.Raw, Rel: e.Rel[prefix.Length..])).ToList();
        var result = new Dictionary<string, (string Raw, string Target)>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in files)
        {
            var src = Norm(f.Source);
            var dst = Norm(f.Destination);
            if (f.IsFolder)
            {
                foreach (var e in entries.Where(e => src.Length == 0 || e.Rel.StartsWith(src + "/", StringComparison.OrdinalIgnoreCase)))
                {
                    if (e.Rel.StartsWith("fomod/", StringComparison.OrdinalIgnoreCase)) continue;
                    var rest = src.Length == 0 ? e.Rel : e.Rel[(src.Length + 1)..];
                    var target = dst.Length == 0 ? rest : dst + "/" + rest;
                    result[target] = (e.Raw, target);
                }
            }
            else
            {
                var e = entries.FirstOrDefault(x => string.Equals(x.Rel, src, StringComparison.OrdinalIgnoreCase));
                if (e.Raw is null) continue;
                var toFolder = f.Destination.EndsWith('/') || f.Destination.EndsWith('\\');
                var fileName = src.Contains('/') ? src[(src.LastIndexOf('/') + 1)..] : src;
                var target = dst.Length == 0 ? src : toFolder ? dst + "/" + fileName : dst;
                result[target] = (e.Raw, target);
            }
        }
        return result.Values.ToList();
    }

    private static string Norm(string p) => p.Replace('\\', '/').Trim().Trim('/');

    private static FomodCondition? Condition(XElement? e)
    {
        if (e is null) return null;
        var deps = Child(e, "dependencies") ?? e;
        var or = string.Equals(Attr(deps, "operator"), "Or", StringComparison.OrdinalIgnoreCase);
        var flags = deps.Descendants().Where(d => d.Name.LocalName == "flagDependency")
            .Select(d => new FomodFlag(Attr(d, "flag") ?? "", Attr(d, "value") ?? "")).ToList();
        return new FomodCondition(or, flags);
    }

    private static FomodPluginType PluginType(XElement plugin)
    {
        var td = Child(plugin, "typeDescriptor");
        var name = Attr(Child(td, "type"), "name") ?? Attr(Child(Child(td, "dependencyType"), "defaultType"), "name") ?? "Optional";
        return Enum.TryParse<FomodPluginType>(name, true, out var t) ? t : FomodPluginType.Optional;
    }

    /// <summary>The group type by name (any case, spaces around ignored); unknown or missing is SelectAny, as the schema says.</summary>
    private static FomodGroupType GroupType(string? t)
    {
        var name = t?.Trim();
        return Enum.GetValues<FomodGroupType>().FirstOrDefault(g => string.Equals(g.ToString(), name, StringComparison.OrdinalIgnoreCase), FomodGroupType.SelectAny);
    }

    private static List<FomodFile> Files(XElement? e)
    {
        if (e is null) return [];
        return e.Elements().Where(x => x.Name.LocalName is "file" or "folder")
            .Select(x => new FomodFile(Attr(x, "source") ?? "", Attr(x, "destination") ?? "", x.Name.LocalName == "folder",
                int.TryParse(Attr(x, "priority"), out var pr) ? pr : 0)).ToList();
    }

    private static XElement? Child(XElement? e, string name) => e?.Elements().FirstOrDefault(x => string.Equals(x.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
    private static IEnumerable<XElement> Children(XElement? e, string name) => e?.Elements().Where(x => string.Equals(x.Name.LocalName, name, StringComparison.OrdinalIgnoreCase)) ?? [];
    private static string? Attr(XElement? e, string name) => e?.Attributes().FirstOrDefault(a => string.Equals(a.Name.LocalName, name, StringComparison.OrdinalIgnoreCase))?.Value;
}
