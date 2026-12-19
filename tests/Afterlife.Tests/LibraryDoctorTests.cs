using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public class LibraryDoctorTests
{
    private const string A = "archive/pc/mod/a.archive";
    private const string B = "archive/pc/mod/b.archive";

    [Theory]
    [InlineData(null)]
    [InlineData("bad length")]
    [InlineData("z")]
    public void Damaged_last_source_blocks_every_write_and_reimport_preserves_the_original(string? damage)
    {
        using var t = new TestEnv();
        var original = t.ImportZip("Example", (A, "a"), (B, "b"));
        t.C.SetEnabled(original.PackageId, true);
        t.C.LibraryService.RenamePackage(original.PackageId, "Renamed");
        var profile = Json.Serialize(t.C.SelectedProfile);
        var bad = t.C.Library.PackageFile(original.PackageId, B);
        t.Fs.Delete(bad);
        if (damage is not null) File.WriteAllText(bad, damage);
        var before = t.Fs.MutationCount;
        if (damage?.Length != 1)
        {
            var o = OverviewBuilder.Build(t.C);
            Assert.False(o.Preview.CanApply);
            Assert.Equal("× LIBRARY DAMAGED", Assert.Single(o.Mods).StateLabel);
        }
        var result = t.C.Apply();
        Assert.False(result.Succeeded);
        Assert.Contains("Renamed", result.Message);
        Assert.Contains(B, result.Message);
        Assert.Null(result.Execution);
        Assert.Null(t.C.PendingRecovery);
        Assert.Equal(before, t.Fs.MutationCount);
        Assert.Null(t.Read(A));
        Assert.Null(t.Read(B));
        Assert.Single(LibraryDoctor.Check(t.C, [original.PackageId]));
        var again = t.C.Import(new ImportRequest(t.Zip("Again", (A, "a"), (B, "b"))));
        Assert.True(again.AlreadyInLibrary);
        Assert.Equal(1, again.RepairedFiles);
        Assert.Equal(original.PackageId, again.Package!.PackageId);
        Assert.Equal("Renamed", again.Package.ModName);
        Assert.Single(t.C.Store.GetPackages());
        Assert.Equal(profile, Json.Serialize(t.C.SelectedProfile));
        Assert.Empty(LibraryDoctor.Check(t.C, [original.PackageId]));
        t.ApplyOk();
        Assert.Equal("b", t.Read(B));
        t.Fs.Delete(bad);
        t.C.SetEnabled(original.PackageId, false);
        t.ApplyOk();
        Assert.Null(t.Read(B));
    }

    [Fact]
    public void Doctor_requires_exact_contents_and_can_restore_an_entire_folder_without_an_import()
    {
        using var t = new TestEnv();
        var zip = t.Zip("Example", (A, "a"), (B, "b"));
        var p = t.C.Import(new ImportRequest(zip, NexusModId: "123", NexusFileId: "777")).Package!;
        var source = LibraryDoctor.ExactDownload(p);
        Assert.Equal("123", source!.ModId);
        Assert.Equal("777", source.FileId);
        Assert.Null(LibraryDoctor.ExactDownload(p with { NexusFileId = null }));
        Assert.Null(LibraryDoctor.ExactDownload(p with { Origin = PackageOrigin.Manual }));
        Directory.Move(t.C.Library.PackageRoot(p.PackageId), Path.Combine(t.Root, "backup"));
        var report = Assert.Single(LibraryDoctor.Scan(t.C));
        Assert.Equal(2, report.Problems.Count);
        Assert.Equal("× LIBRARY DAMAGED", Assert.Single(OverviewBuilder.Build(t.C).Mods).StateLabel);
        Assert.Single(LibraryDoctor.Check(t.C, ["missing"]));
        var wrong = t.Zip("Wrong", (A, "a"), (B, "c"));
        Assert.Throws<ImportException>(() => LibraryDoctor.Repair(t.C, p.PackageId, wrong));
        Assert.False(Directory.Exists(t.C.Library.PackageRoot(p.PackageId)));
        Assert.Single(t.C.Store.GetPackages());
        var restored = LibraryDoctor.Repair(t.C, p.PackageId, zip);
        Assert.Equal(2, restored.RepairedFiles);
        Assert.Equal(ModState.Off, Assert.Single(OverviewBuilder.Build(t.C).Mods).State);
        Assert.Equal(0, LibraryDoctor.Repair(t.C, p.PackageId, zip).RepairedFiles);
        Assert.True(restored.AlreadyInLibrary);
        Assert.Empty(LibraryDoctor.Scan(t.C));
        Assert.Equal(Json.Serialize(p), Json.Serialize(Assert.Single(t.C.Store.GetPackages())));
        Assert.False(t.C.SelectedProfile.IsEnabled(p.PackageId));
        Assert.Null(t.Read(A));
        Assert.Empty(Directory.GetDirectories(t.C.Library.Staging));
    }

    [Fact]
    public void Repair_does_not_change_the_variant()
    {
        using var t = new TestEnv();
        var archive = t.Zip("Styles", ("Dark/" + A, "dark"), ("Light/" + A, "light"));
        var p = t.C.Import(new ImportRequest(archive, Options: new ImportOptions("Light"))).Package!;
        var target = t.C.Library.PackageFile(p.PackageId, A);
        t.Fs.Delete(target);
        var choose = LibraryDoctor.Repair(t.C, p.PackageId, archive);
        Assert.Equal(ImportStatus.NeedsChoice, choose.Analysis.Status);
        Assert.Throws<ImportException>(() => LibraryDoctor.Repair(t.C, p.PackageId, archive, "Dark"));
        Assert.False(File.Exists(target));
        Assert.True(LibraryDoctor.Repair(t.C, p.PackageId, archive, "Light").Succeeded);
        Assert.Equal("light", File.ReadAllText(target));
        Assert.Single(t.C.Store.GetPackages());
    }

    [Fact]
    public void Doctor_reuses_the_saved_installer_choice()
    {
        using var t = new TestEnv();
        const string xml = """
            <config><moduleName>Style</moduleName>
              <installSteps order="Explicit"><installStep name="Color">
                <optionalFileGroups order="Explicit"><group name="Shade" type="SelectExactlyOne"><plugins order="Explicit">
                  <plugin name="Light"><files><file source="light.archive" destination="archive/pc/mod/a.archive" /></files>
                    <typeDescriptor><type name="Recommended" /></typeDescriptor></plugin>
                  <plugin name="Dark"><files><file source="dark.archive" destination="archive/pc/mod/a.archive" /></files>
                    <typeDescriptor><type name="Optional" /></typeDescriptor></plugin>
                </plugins></group></optionalFileGroups>
              </installStep></installSteps>
            </config>
            """;
        var archive = t.Zip("Styles", ("fomod/ModuleConfig.xml", xml), ("dark.archive", "dark"), ("light.archive", "light"));
        var choices = new[] { new FomodChoice("Color", "Shade", ["Dark"]) };
        var files = Fomod.Parse(xml).Resolve(choices);
        var p = t.C.Import(new ImportRequest(archive, Options: new ImportOptions { FomodFiles = files }) { FomodChoices = choices }).Package!;
        var target = t.C.Library.PackageFile(p.PackageId, A);
        t.Fs.Delete(target);
        Assert.Equal(1, LibraryDoctor.Repair(t.C, p.PackageId, archive).RepairedFiles);
        Assert.Equal("dark", File.ReadAllText(target));
        Assert.Single(t.C.Store.GetPackages());
    }

    [Fact]
    public void Full_check_can_be_cancelled_without_changes()
    {
        using var t = new TestEnv();
        var p = t.ImportZip("Example", (A, "a"));
        using var stop = new CancellationTokenSource();
        Assert.Empty(LibraryDoctor.Scan(t.C, stop.Token));
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => LibraryDoctor.Scan(t.C, stop.Token));
        Assert.Empty(LibraryDoctor.Check(t.C, [p.PackageId]));
    }
}
