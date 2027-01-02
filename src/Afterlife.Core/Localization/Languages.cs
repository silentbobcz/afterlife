using System.Text.Json;

namespace Afterlife.Core;

public sealed record UiLanguage(string Code, string Name, bool Reviewed, string[] Credits);

/// <summary>Embedded application text. User data and third-party descriptions are never part of a review.</summary>
public static class Languages
{
    private sealed record Entry(string Source, string Context);
    private sealed record Selection(UiLanguage Language, Dictionary<string, string> BySource, Dictionary<string, string> ById);

    public static IReadOnlyList<UiLanguage> All { get; } = Array.AsReadOnly(Read<UiLanguage[]>("languages.json"));
    private static readonly UiLanguage English = All.Single(x => x.Code == "en");
    private static readonly Lazy<Dictionary<string, Entry>> Catalog = new(() => Read<Dictionary<string, Entry>>("catalog.json"));
    private static volatile Selection _selection = new(English, [], []);
    public static UiLanguage Current => _selection.Language;

    private static UiLanguage? Find(string code) =>
        All.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));

    public static void Select(string code)
    {
        var language = Find(code) ?? English;
        if (Current == language) return;
        var bySource = new Dictionary<string, string>(StringComparer.Ordinal);
        var translations = language == English ? [] : Read<Dictionary<string, string>>(language.Code + ".json");
        if (language != English)
            foreach (var (id, entry) in Catalog.Value)
                if (translations.TryGetValue(id, out var value) && !string.IsNullOrEmpty(value))
                    bySource.TryAdd(entry.Source, value);
        _selection = new(language, bySource, translations);
    }

    public static string Text(string english) => _selection.BySource.GetValueOrDefault(english, english);

    public static string ById(string id) =>
        _selection.ById.TryGetValue(id, out var value) && !string.IsNullOrEmpty(value)
            ? value
            : Catalog.Value.GetValueOrDefault(id)?.Source ?? id;

    public static void Export(string code, string path)
    {
        var language = Find(code) ?? throw new ArgumentException("Unknown language.", nameof(code));
        var translations = language == English ? null : Read<Dictionary<string, string>>(language.Code + ".json");
        var entries = Catalog.Value.Select(pair => new
        {
            Id = pair.Key, pair.Value.Context, pair.Value.Source,
            Current = translations?[pair.Key] ?? pair.Value.Source
        });
        // The default JSON encoder escapes HTML delimiters even inside a closing script tag.
        var data = JsonSerializer.Serialize(new { Schema = 1, Language = language.Code, language.Name, Entries = entries });
        using var reader = new StreamReader(Open("review.html"));
        File.WriteAllText(path, reader.ReadToEnd().Replace("<!--review-data-->", data, StringComparison.Ordinal));
    }

    private static Stream Open(string name) =>
        typeof(Languages).Assembly.GetManifestResourceStream("Localization." + name)
        ?? throw new InvalidDataException($"Missing language resource {name}.");

    private static T Read<T>(string name)
    {
        using var stream = Open(name);
        return JsonSerializer.Deserialize<T>(stream) ?? throw new InvalidDataException($"Invalid language resource {name}.");
    }
}
