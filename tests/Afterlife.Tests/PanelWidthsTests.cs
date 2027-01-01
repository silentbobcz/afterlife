using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class PanelWidthsTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Fitting_a_small_screen_reserves_the_list_and_preserves_preferences(bool open, bool shown)
    {
        var saved = new PanelWidths(480, 360, 540);
        var min = PanelWidths.Minimum;
        var floor = min.RequiredWidth(open, shown);
        foreach (var width in new[] { 980, 1212, 1280, 1440, 1564, 1920, 2560 })
        {
            var actual = saved.Fit(width, open, shown);
            Assert.InRange(actual.Profiles, min.Profiles, saved.Profiles);
            Assert.InRange(actual.Filters, min.Filters, saved.Filters);
            Assert.InRange(actual.Details, min.Details, saved.Details);
            Assert.True(actual.RequiredWidth(open, shown) <= Math.Max(width, floor));
            if (!open) Assert.Equal(saved.Filters, actual.Filters);
        }
        Assert.Equal(new PanelWidths(480, 360, 540), saved.Fit(2560, true, true));
    }

    [Fact]
    public void Only_visible_panes_take_space()
    {
        var widths = new PanelWidths();
        Assert.Equal(292 + 14 + 560 + 14 + 340, widths.RequiredWidth(false, false));
        Assert.Equal(58 + 14, widths.RequiredWidth(false, true) - widths.RequiredWidth(false, false));
        Assert.Equal(240 + 14, widths.RequiredWidth(true, true) - widths.RequiredWidth(false, false));
    }

    [Fact]
    public void Save_reopen_and_reset_are_independent_of_other_settings()
    {
        using var env = new TestEnv();
        var file = Path.Combine(env.Root, "panel-widths.json");
        var settings = Path.Combine(env.Root, "settings.json");
        File.WriteAllText(settings, "unchanged");
        Assert.Equal(new PanelWidths(), PanelWidths.Load(file));
        var resized = new PanelWidths(300, 225, 412);
        resized.Save(file);
        Assert.Equal(resized, PanelWidths.Load(file));
        new PanelWidths().Save(file);
        Assert.Equal(new PanelWidths(), PanelWidths.Load(file));
        foreach (var invalid in new[] { "{", "null", "{\"Details\":-1}", "{\"Profiles\":1e999}" })
        {
            File.WriteAllText(file, invalid);
            Assert.Equal(new PanelWidths(), PanelWidths.Load(file));
        }
        Assert.Equal("unchanged", File.ReadAllText(settings));
    }
}
