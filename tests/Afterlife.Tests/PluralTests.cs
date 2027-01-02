using Afterlife.Core;

namespace Afterlife.Tests;

[Collection("Language selection")]
public class PluralTests
{
    [Theory]
    [InlineData(0, "0 modů")]
    [InlineData(1, "1 mod")]
    [InlineData(2, "2 mody")]
    [InlineData(4, "4 mody")]
    [InlineData(5, "5 modů")]
    [InlineData(22, "22 modů")]
    public void Czech_has_a_form_for_2_to_4_and_another_from_5(int count, string expected)
    {
        try
        {
            Languages.Select("cs");
            Assert.Equal(expected, Plural.Of(count, "mod"));
            Assert.Equal(expected, Plural.Of((long)count, "mod"));
        }
        finally { Languages.Select("en"); }
    }

    [Fact]
    public void Counted_forms_belong_to_known_languages_and_catalog_words()
    {
        using var stream = typeof(Languages).Assembly.GetManifestResourceStream("Localization.counted.json")!;
        var counted = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string[]>>>(stream)!;
        using var source = typeof(Languages).Assembly.GetManifestResourceStream("Localization.catalog.json")!;
        var words = System.Text.Json.JsonDocument.Parse(source).RootElement.EnumerateObject()
            .Select(e => e.Value.GetProperty("Source").GetString()).Append("REDmods").ToHashSet(); // REDmods is a name, the same in every other language
        foreach (var (code, forms) in counted)
        {
            Assert.Contains(Languages.All, l => l.Code == code);
            Assert.All(forms, f => Assert.True(words.Contains(f.Key) && f.Value.Length == 2 && f.Value.All(v => v.Length > 0), f.Key));
        }
    }

    [Theory]
    [InlineData(0, "0 mods")]
    [InlineData(1, "1 mod")]
    [InlineData(2, "2 mods")]
    [InlineData(300, "300 mods")]
    public void Of_picks_the_form_by_count(int count, string expected) =>
        Assert.Equal(expected, Plural.Of(count, "mod"));

    [Fact]
    public void Of_uses_the_given_plural()
    {
        Assert.Equal("1 copy", Plural.Of(1, "copy", "copies"));
        Assert.Equal("3 copies", Plural.Of(3, "copy", "copies"));
    }

    [Fact]
    public void Word_has_no_number()
    {
        Assert.Equal("file", Plural.Word(1, "file"));
        Assert.Equal("files", Plural.Word(0, "file"));
    }

    [Fact]
    public void Long_counts_work()
    {
        Assert.Equal("1 file", Plural.Of(1L, "file"));
        Assert.Equal("5000000000 files", Plural.Of(5_000_000_000L, "file"));
    }
}
