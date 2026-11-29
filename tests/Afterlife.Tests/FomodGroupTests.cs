using Afterlife.Core;

namespace Afterlife.Tests;

/// <summary>Installer groups are told apart by their position, not by their names.</summary>
public class FomodGroupTests
{
    private static string Config(string firstGroup, string secondGroup) => $"""
        <?xml version="1.0" encoding="utf-8"?>
        <config>
          <moduleName>Body</moduleName>
          <installSteps order="Explicit">
            <installStep name="Options">
              <optionalFileGroups order="Explicit">
                <group {firstGroup} type="SelectExactlyOne">
                  <plugins order="Explicit">
                    <plugin name="Vanilla"><description>v</description>
                      <files><file source="a\vanilla.archive" destination="archive\pc\mod\a.archive" /></files>
                      <typeDescriptor><type name="Optional" /></typeDescriptor></plugin>
                    <plugin name="Shared"><description>s</description>
                      <files><file source="a\shared.archive" destination="archive\pc\mod\a.archive" /></files>
                      <typeDescriptor><type name="Optional" /></typeDescriptor></plugin>
                  </plugins>
                </group>
                <group {secondGroup} type="SelectExactlyOne">
                  <plugins order="Explicit">
                    <plugin name="Shared"><description>s</description>
                      <files><file source="b\shared.archive" destination="archive\pc\mod\b.archive" /></files>
                      <typeDescriptor><type name="Optional" /></typeDescriptor></plugin>
                    <plugin name="Big"><description>b</description>
                      <files><file source="b\big.archive" destination="archive\pc\mod\b.archive" /></files>
                      <typeDescriptor><type name="Optional" /></typeDescriptor></plugin>
                  </plugins>
                </group>
              </optionalFileGroups>
            </installStep>
          </installSteps>
        </config>
        """;

    public static TheoryData<string, string> SameNames => new()
    {
        { "name=\"Body\"", "name=\"Body\"" },
        { "", "" },
        { "name=\"\"", "name=\" \"" },
    };

    [Theory]
    [MemberData(nameof(SameNames))]
    public void Groups_with_the_same_name_keep_their_own_pick_and_both_install(string first, string second)
    {
        var cfg = Fomod.Parse(Config(first, second));
        var groups = cfg.Steps[0].Groups;
        Assert.All(groups, g => Assert.Equal(FomodGroupType.SelectExactlyOne, g.Type));
        var picks = new FomodPicks(cfg);
        Assert.True(picks.IsPicked(0, 0, "Vanilla"));
        Assert.True(picks.IsPicked(0, 1, "Shared"));

        picks.Pick(0, 1, groups[1].Plugins[1], true); // Big in the second group
        picks.Pick(0, 0, groups[0].Plugins[1], true); // Shared in the first group

        Assert.True(picks.IsPicked(0, 0, "Shared"));
        Assert.False(picks.IsPicked(0, 0, "Vanilla"));
        Assert.True(picks.IsPicked(0, 1, "Big"));
        Assert.False(picks.IsPicked(0, 1, "Shared"));
        Assert.Equal(1, picks.Count(0, 0));
        Assert.Equal(1, picks.Count(0, 1));

        var choices = picks.Choices();
        var sources = cfg.Resolve(choices).Select(f => f.Source).Order().ToArray();
        Assert.Equal(["a\\shared.archive", "b\\big.archive"], sources);

        var again = new FomodPicks(cfg, choices); // the stored choices bring both picks back
        Assert.True(again.IsPicked(0, 0, "Shared"));
        Assert.True(again.IsPicked(0, 1, "Big"));
        Assert.False(again.IsPicked(0, 1, "Shared"));
    }

    [Fact]
    public void A_plugin_name_used_in_two_groups_installs_from_the_group_where_it_was_picked()
    {
        var cfg = Fomod.Parse(Config("name=\"First\"", "name=\"Second\""));
        var groups = cfg.Steps[0].Groups;
        var picks = new FomodPicks(cfg);
        picks.Pick(0, 1, groups[1].Plugins[1], true); // Big, so "Shared" is picked nowhere

        var none = cfg.Resolve(picks.Choices()).Select(f => f.Source).Order().ToArray();
        Assert.Equal(["a\\vanilla.archive", "b\\big.archive"], none);

        picks.Pick(0, 0, groups[0].Plugins[1], true); // Shared in the first group only
        var files = cfg.Resolve(picks.Choices()).Select(f => f.Source).Order().ToArray();
        Assert.Equal(["a\\shared.archive", "b\\big.archive"], files);
    }

    [Fact]
    public void Choose_one_or_none_can_be_cleared()
    {
        var cfg = Fomod.Parse(Config("name=\"Body\"", "name=\"Body\"").Replace("SelectExactlyOne", "SelectAtMostOne"));
        var picks = new FomodPicks(cfg);
        picks.Pick(0, 0, cfg.Steps[0].Groups[0].Plugins[0], true);
        picks.PickNone(0, 0);
        Assert.Equal(0, picks.Count(0, 0));
        Assert.Empty(picks.Choices()[0].Plugins);
    }

    [Theory]
    [InlineData("type=\"SelectExactlyOne\"", FomodGroupType.SelectExactlyOne)]
    [InlineData("type=\" selectatmostone \"", FomodGroupType.SelectAtMostOne)]
    [InlineData("TYPE=\"SELECTATLEASTONE\"", FomodGroupType.SelectAtLeastOne)]
    [InlineData("type=\"SelectAll\"", FomodGroupType.SelectAll)]
    [InlineData("type=\"Bogus\"", FomodGroupType.SelectAny)]
    [InlineData("type=\"1\"", FomodGroupType.SelectAny)]
    [InlineData("type=\"\"", FomodGroupType.SelectAny)]
    [InlineData("", FomodGroupType.SelectAny)]
    public void The_group_type_is_read_in_any_case_and_falls_back_to_select_any(string attr, FomodGroupType expected)
    {
        var xml = $"""
            <config><moduleName>T</moduleName><installSteps><installStep name="S"><optionalFileGroups>
              <group name="G" {attr}><plugins><plugin name="P"><description /></plugin></plugins></group>
            </optionalFileGroups></installStep></installSteps></config>
            """;
        Assert.Equal(expected, Fomod.Parse(xml).Steps[0].Groups[0].Type);
    }
}
