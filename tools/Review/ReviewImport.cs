using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Afterlife.Review;

/// <summary>Validates an untrusted worksheet against the current checkout before changing a single translation file.</summary>
internal static class ReviewImport
{
    private sealed record Language(string Code, string Name, bool Reviewed, string[] Credits);
    private sealed record Entry(string Source, string Context);
    private sealed record Row(string Id, string Source, string Context, string Current, string Proposed, bool Checked);
    private sealed record Worksheet(int Schema, string Language, string Name, Row[] Entries);
    internal sealed record Summary(int Total, int Checked, int Changes);

    private static readonly JsonSerializerOptions Strict = new()
    {
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        MaxDepth = 8
    };

    private static T Read<T>(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 32 * 1024 * 1024) throw new InvalidDataException("Review data exceeds 32 MiB.");
        return JsonSerializer.Deserialize<T>(file, Strict) ?? throw new InvalidDataException("Empty review data.");
    }

    public static Summary Run(string directory, string code, string path, bool apply)
    {
        // Only a known code supplied by the maintainer may select a destination.
        var languages = Read<Language[]>(Path.Combine(directory, "languages.json"));
        var language = languages.FirstOrDefault(x => x.Code == code);
        if (language is null || !Regex.IsMatch(code, @"\A[a-z]{2,3}(-[A-Za-z0-9]{2,8})*\z"))
            throw new InvalidDataException("Unknown language code.");
        if (apply && code == "en")
            throw new InvalidDataException("English edits must be made in the UI sources. Use check for suggestions.");

        var review = Read<Worksheet>(path);
        if (review.Schema != 1 || review.Language != code || review.Name != language.Name)
            throw new InvalidDataException("Wrong language or worksheet version.");
        var catalog = Read<Dictionary<string, Entry>>(Path.Combine(directory, "catalog.json"));
        var target = Path.Combine(directory, code + ".json");
        var translations = code == "en"
            ? catalog.ToDictionary(p => p.Key, p => p.Value.Source)
            : Read<Dictionary<string, string>>(target);
        if (catalog.Count == 0 || catalog.Count != review.Entries.Length || catalog.Count != translations.Count)
            throw new InvalidDataException("Incomplete or outdated worksheet or translation.");

        var changes = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in review.Entries)
        {
            if (row is null || !catalog.TryGetValue(row.Id, out var entry) || !seen.Add(row.Id))
                throw new InvalidDataException("Missing, unknown or duplicate entry ID.");
            if (entry.Source != row.Source || entry.Context != row.Context ||
                !translations.TryGetValue(row.Id, out var current) || current != row.Current)
                throw new InvalidDataException($"Stale or modified original at {row.Id}. Export a fresh copy.");
            if (row.Proposed == current) continue;
            ValidateEdit(row);
            translations[row.Id] = row.Proposed;
            changes++;
        }
        if (apply && changes > 0) Write(target, translations);
        return new(catalog.Count, review.Entries.Count(row => row.Checked), changes);
    }

    // Reordering placeholders is essential in some languages. Keep repetitions, format specifiers and literal braces.
    private static IEnumerable<string> Tokens(string text) =>
        Regex.Matches(text, @"\{\{|\}\}|@(?:core|category|collection|mods|\{[^{}]*\})|\{[^{}]*\}|[{}]", RegexOptions.NonBacktracking)
            .Select(m => m.Value).Order(StringComparer.Ordinal);

    private static IEnumerable<string> Breaks(string text) =>
        Regex.Matches(text, @"\r\n|[\n\r\t]").Select(m => m.Value);

    private static (string Start, string End) Padding(string text) =>
        (text[..(text.Length - text.TrimStart().Length)], text[text.TrimEnd().Length..]);

    private static void ValidateEdit(Row row)
    {
        var proposal = row.Proposed;
        if (string.IsNullOrWhiteSpace(proposal) || proposal.Length > 32768 ||
            proposal.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new InvalidDataException($"Empty, oversized or invalid proposal at {row.Id}.");
        if (!Tokens(proposal).SequenceEqual(Tokens(row.Source)))
            throw new InvalidDataException($"Changed placeholders, braces or @ commands at {row.Id}.");
        if (Regex.IsMatch(row.Source, @"\{[0-9]"))
        {
            try { CompositeFormat.Parse(proposal); }
            catch (FormatException) { throw new InvalidDataException($"Invalid composite format at {row.Id}."); }
        }
        if (!Breaks(proposal).SequenceEqual(Breaks(row.Current)) || Padding(proposal) != Padding(row.Current))
            throw new InvalidDataException($"Changed line breaks, tabs or surrounding spaces at {row.Id}.");
    }

    private static void Write(string target, Dictionary<string, string> translations)
    {
        // Keep Unicode legible for code review. This JSON is never embedded verbatim in HTML.
        var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(translations, options) + Environment.NewLine);
            File.Move(temp, target, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
