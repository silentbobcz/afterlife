using System.Text.Json;
using System.Text.Json.Nodes;
using Afterlife.Core;
using Afterlife.Review;

namespace Afterlife.Tests;

[CollectionDefinition("Language selection", DisableParallelization = true)]
public class LanguageCollection;

[Collection("Language selection")]
public class LanguageReviewTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("afterlife-review-");
    private string PathFor(string file) => Path.Combine(_temp.FullName, file);
    public void Dispose()
    {
        Languages.Select("en");
        _temp.Delete(recursive: true);
    }

    [Fact]
    public void Every_language_exports_the_same_complete_catalog_without_switching_the_app()
    {
        var path = PathFor("review.html");
        Languages.Select("invalid");
        Assert.Equal("en", Languages.Current.Code);
        Assert.True(Languages.Current.Reviewed);
        Assert.Throws<ArgumentException>(() => Languages.Export("../invalid", path));
        Assert.False(File.Exists(path));
        Assert.Equal(Languages.All.Count, Languages.All.Select(x => x.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var english = new Dictionary<string, string>();
        foreach (var language in Languages.All.OrderByDescending(x => x.Code == "en"))
        {
            var selected = Languages.Current;
            Languages.Export(language.Code, path);
            Assert.Equal(selected, Languages.Current);
            var html = File.ReadAllText(path);
            const string tag = """<script id="data" type="application/json">""";
            var start = html.IndexOf(tag, StringComparison.Ordinal) + tag.Length;
            var payload = html[start..html.IndexOf("</script>", start, StringComparison.Ordinal)];
            Assert.DoesNotContain("<", payload);
            using var json = JsonDocument.Parse(payload);
            Assert.Equal(language.Code, json.RootElement.GetProperty("Language").GetString());
            var entries = json.RootElement.GetProperty("Entries");
            Assert.True(entries.GetArrayLength() > 0);
            Languages.Select(language.Code);
            Assert.Equal(language, Languages.Current);
            var first = new HashSet<string>();
            foreach (var row in entries.EnumerateArray())
            {
                var id = row.GetProperty("Id").GetString()!;
                var source = row.GetProperty("Source").GetString()!;
                var current = row.GetProperty("Current").GetString()!;
                Assert.False(string.IsNullOrEmpty(row.GetProperty("Context").GetString()));
                Assert.False(string.IsNullOrEmpty(current));
                if (language.Code == "en") english.Add(id, source);
                Assert.Equal(english[id], source);
                Assert.Equal(current, Languages.ById(id));
                if (first.Add(source)) Assert.Equal(current, Languages.Text(source));
            }
            Assert.Equal(english.Count, entries.GetArrayLength());
            Assert.Equal("Unknown key", Languages.ById("Unknown key"));
            Assert.Equal("Uncatalogued {0}", Languages.Text("Uncatalogued {0}"));
        }
    }

    private JsonObject Fixture()
    {
        File.WriteAllText(PathFor("languages.json"), """
            [{"Code":"fr","Name":"Français","Reviewed":false,"Credits":[]}]
            """);
        File.WriteAllText(PathFor("catalog.json"), """
            {"a":{"Source":"Load","Context":"Button"},"b":{"Source":" {0} ({1:N0})\n{0}","Context":"List"}}
            """);
        File.WriteAllText(PathFor("fr.json"), """
            {"a":"Charger","b":" {0} ({1:N0})\n{0}"}
            """);
        return JsonNode.Parse("""
            {"Schema":1,"Language":"fr","Name":"Français","Entries":[
              {"Id":"a","Context":"Button","Source":"Load","Current":"Charger","Proposed":"Ouvrir","Checked":true},
              {"Id":"b","Context":"List","Source":" {0} ({1:N0})\n{0}","Current":" {0} ({1:N0})\n{0}","Proposed":" {1:N0} pour {0}\n{0}","Checked":false}
            ]}
            """)!.AsObject();
    }

    private ReviewImport.Summary Run(string json, bool apply)
    {
        File.WriteAllText(PathFor("return.json"), json);
        return ReviewImport.Run(_temp.FullName, "fr", PathFor("return.json"), apply);
    }

    [Fact]
    public void Only_explicit_apply_writes_valid_reordered_slots_and_never_approves_the_language()
    {
        var json = Fixture().ToJsonString();
        var original = File.ReadAllText(PathFor("fr.json"));
        var metadata = File.ReadAllText(PathFor("languages.json"));
        Assert.Equal(new ReviewImport.Summary(2, 1, 2), Run(json, false));
        Assert.Equal(original, File.ReadAllText(PathFor("fr.json")));
        Run(json, true);
        var saved = JsonNode.Parse(File.ReadAllText(PathFor("fr.json")))!;
        Assert.Equal("Ouvrir", saved["a"]!.GetValue<string>());
        Assert.Equal(" {1:N0} pour {0}\n{0}", saved["b"]!.GetValue<string>());
        Assert.Equal(metadata, File.ReadAllText(PathFor("languages.json")));
        Assert.Throws<InvalidDataException>(() => Run(json, true));
    }

    [Theory]
    [InlineData("Id", "a")]
    [InlineData("Id", "../xx")]
    [InlineData("Source", "New title")]
    [InlineData("Current", "Stale")]
    [InlineData("Context", "Moved")]
    [InlineData("Proposed", "")]
    [InlineData("Proposed", " {1} {0}\n{0}")]
    [InlineData("Proposed", " {1:N0} {0}\n")]
    [InlineData("Proposed", " {1:N0} {0}{0}")]
    [InlineData("Proposed", "{1:N0} {0}\n{0}")]
    [InlineData("Proposed", " {1:N0} {0}\n{0}\0")]
    [InlineData("Proposed", " {1:N0} {0}\n{0} {")]
    public void Rejects_bad_edits_without_writing_even_the_first_valid_row(string key, string bad)
    {
        var review = Fixture();
        var original = File.ReadAllText(PathFor("fr.json"));
        review["Entries"]![1]![key] = bad;
        Assert.Throws<InvalidDataException>(() => Run(review.ToJsonString(), true));
        Assert.Equal(original, File.ReadAllText(PathFor("fr.json")));
    }

    [Fact]
    public void English_edits_require_source_changes_and_unregistered_codes_cannot_choose_paths()
    {
        var review = Fixture();
        File.WriteAllText(PathFor("languages.json"), """
            [{"Code":"en","Name":"English","Reviewed":true,"Credits":[]}]
            """);
        review["Language"] = "en";
        review["Name"] = "English";
        review["Entries"]![0]!["Current"] = "Load";
        File.WriteAllText(PathFor("english.json"), review.ToJsonString());
        var path = PathFor("english.json");
        Assert.Equal(2, ReviewImport.Run(_temp.FullName, "en", path, false).Changes);
        Assert.Throws<InvalidDataException>(() => ReviewImport.Run(_temp.FullName, "en", path, true));
        Assert.Throws<InvalidDataException>(() => ReviewImport.Run(_temp.FullName, "../en", path, true));
        Assert.False(File.Exists(PathFor("en.json")));
    }

    [Fact]
    public void Rejects_incomplete_wrong_language_duplicate_fields_and_self_approval()
    {
        var review = Fixture();
        var json = review.ToJsonString();
        Assert.Throws<JsonException>(() => Run(json.Insert(1, "\"Schema\":1,"), true));
        Assert.Throws<JsonException>(() => Run(json.Insert(1, "\"Reviewed\":true,"), true));
        Assert.Throws<InvalidDataException>(() => Run(json.Replace("\"fr\"", "\"pl\""), true));
        review["Entries"]!.AsArray().RemoveAt(1);
        Assert.Throws<InvalidDataException>(() => Run(review.ToJsonString(), true));
    }
}
