using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public sealed class LanguagePreferenceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("afterlife-language-").FullName;
    private string Settings => Path.Combine(_folder, "settings.json");

    [Theory]
    [InlineData("en")]
    [InlineData("es-419")]
    [InlineData("zh-Hant")]
    public void Ask_once_before_library_setup_and_preserve_the_choice(string code)
    {
        Assert.Null(AppSettings.StartupLanguage(Settings, _folder));
        AppSettings.SaveLanguage(code, Settings);
        Assert.Null(AppSettings.Load(Settings).LibraryRoot);
        Assert.Equal(code, AppSettings.StartupLanguage(Settings, _folder));
        AppSettings.SaveLibraryRoot(_folder, Settings);
        Assert.Equal(code, AppSettings.StartupLanguage(Settings, _folder));
    }

    [Fact]
    public void Existing_settings_default_to_English_without_a_prompt_or_rewrite()
    {
        const string original = """{"libraryRoot":"saved","activityLog":true,"checkAppVersion":false}""";
        File.WriteAllText(Settings, original);
        Assert.Equal("en", AppSettings.StartupLanguage(Settings, _folder));
        Assert.Equal(original, File.ReadAllText(Settings));
        AppSettings.SaveLanguage("ar", Settings);
        var saved = AppSettings.Load(Settings);
        Assert.Equal("saved", saved.LibraryRoot);
        Assert.True(saved.ActivityLog);
        Assert.False(saved.CheckAppVersion);
        Assert.Equal("ar", AppSettings.StartupLanguage(Settings, _folder));
    }

    [Fact]
    public void Portable_library_without_settings_is_not_a_new_install()
    {
        File.WriteAllText(new LibraryPaths(_folder).Database, "");
        Assert.Equal("en", AppSettings.StartupLanguage(Settings, _folder));
        Assert.False(File.Exists(Settings));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
