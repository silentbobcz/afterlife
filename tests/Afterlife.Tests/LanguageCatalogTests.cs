using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Afterlife.Core;

namespace Afterlife.Tests;

[Collection("Language selection")]
public sealed class LanguageCatalogTests : IDisposable
{
    private sealed record Entry(string Source, string Context);
    private static readonly JsonSerializerOptions Strict = new() { AllowDuplicateProperties = false };
    private static T Resource<T>(string name)
    {
        using var stream = typeof(Languages).Assembly.GetManifestResourceStream("Localization." + name)!;
        return JsonSerializer.Deserialize<T>(stream, Strict)!;
    }

    public void Dispose() => Languages.Select("en");

    [Fact]
    public void Translations_preserve_every_key_format_argument_and_line_break()
    {
        static string Tokens(string s) => string.Join("|", Regex.Matches(s, @"@(?:core|category|collection|mods|\{[^{}]*\})|\{[^{}]*\}|[{}]")
            .Select(m => m.Value).Order(StringComparer.Ordinal));
        static string Spacing(string s) => string.Join(";", Regex.Matches(s, @"^\s+|\s+$|[\r\n\t]").Select(m => m.Value));

        var catalog = Resource<Dictionary<string, Entry>>("catalog.json");
        var expected = catalog.Keys.Order().ToArray();
        Assert.Equal(catalog.Count, catalog.Values.Select(e => e.Source).Distinct(StringComparer.Ordinal).Count());
        foreach (var language in Languages.All.Where(l => l.Code != "en"))
        {
            var translated = Resource<Dictionary<string, string>>(language.Code + ".json");
            Assert.Equal(expected, translated.Keys.Order().ToArray());
            foreach (var (id, row) in catalog)
            {
                var value = translated[id];
                Assert.False(string.IsNullOrWhiteSpace(value), $"{language.Code}/{id} empty");
                Assert.True(Tokens(row.Source) == Tokens(value), $"{language.Code}/{id} format");
                Assert.True(Spacing(row.Source) == Spacing(value), $"{language.Code}/{id} whitespace");
                foreach (var literal in new[] { "AFTERLIFE", "Cyberpunk 2077", "Nexus Mods", "Mod Manager Download", "REDmod", ".archive" })
                    if (row.Source.Contains(literal, StringComparison.OrdinalIgnoreCase))
                        Assert.True(value.Contains(literal, StringComparison.OrdinalIgnoreCase), $"{language.Code}/{id} lost {literal}");
                if (value.Contains('{')) _ = CompositeFormat.Parse(value);
            }
        }
    }

    [Fact]
    public void Language_switch_preserves_data_and_file_dialog_patterns()
    {
        const string name = "PROFILE {8} · 日本語";
        const string filter = "Load list (*.txt)|*.txt|All files (*.*)|*.*";
        foreach (var language in Languages.All)
        {
            Languages.Select(language.Code);
            Assert.Contains(name, I18n.Format($"Restart AFTERLIFE to switch to {name}."));
            var parts = I18n.FileFilter(filter).Split('|');
            Assert.Equal(4, parts.Length);
            Assert.Equal("*.txt", parts[1]);
            Assert.Equal("*.*", parts[3]);
            Assert.Equal("MyMod", Languages.Text("MyMod"));
            Assert.Equal("Nexus Mods", Languages.Text("Nexus Mods"));
        }
        Languages.Select("not-a-supported-locale");
        Assert.Equal("en", Languages.Current.Code);
        Assert.Equal("SETTINGS", I18n.Text("SETTINGS"));
        Assert.Equal(filter, I18n.FileFilter(filter));
    }

    [Fact]
    public void Keeping_an_installed_package_reports_the_next_step_in_the_current_language()
    {
        using var t = new TestEnv();
        var mod = t.ImportZip("A", ("archive/pc/mod/a.archive", "a"));
        t.C.SetEnabled(mod.PackageId, true);
        t.ApplyOk();
        Languages.Select("de");
        var (deleted, kept) = t.C.DeleteFromLibrary([mod.PackageId]);
        Assert.Empty(deleted);
        Assert.Equal(I18n.Text("still in the game; apply first, then delete"), Assert.Single(kept).Reason);
        Assert.Equal("a", t.Read("archive/pc/mod/a.archive"));
    }

    [Fact]
    public void Every_window_uses_existing_keys_for_display_text()
    {
        var catalog = Resource<Dictionary<string, Entry>>("catalog.json");
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Afterlife.sln"))) root = root.Parent;
        Assert.NotNull(root);
        var app = Path.Combine(root.FullName, "src", "Afterlife.App");
        string[] labels = ["Text", "Content", "Header", "Title", "ToolTip", "AutomationProperties.Name", "AutomationProperties.HelpText"];
        string[] fixedLabels = ["AFTERLIFE", "FIXER", "Ctrl+O", "Ctrl+L", "AI TRANSLATE", "RESET TO ENGLISH", "Nexus Mods",
            "silentbob@silentbob.cz", "github.com/silentbobcz/afterlife ↗", "afterlife.silentbob.cz"];
        foreach (var file in Directory.EnumerateFiles(app, "*.xaml", SearchOption.AllDirectories))
        {
            if (Path.GetRelativePath(app, file).Split(Path.DirectorySeparatorChar).Any(d => d is "obj" or "bin")) continue;
            foreach (var attribute in XDocument.Load(file).Descendants().Attributes())
            {
                var text = attribute.Value;
                foreach (Match match in Regex.Matches(text, @"\{loc:Tr ([^}]+)\}"))
                    Assert.True(catalog.ContainsKey(match.Groups[1].Value), $"{file} {text}");
                var key = attribute.Name.LocalName == "Value" && attribute.Parent?.Name.LocalName == "Setter"
                    ? attribute.Parent.Attribute("Property")?.Value : attribute.Name.LocalName;
                if (!labels.Contains(key) || text.StartsWith('{') || fixedLabels.Contains(text)) continue;
                Assert.False(Regex.IsMatch(text, "[A-Za-z]{2}"), $"Missing catalog entry in {file}: {text}");
            }
        }
    }
}
