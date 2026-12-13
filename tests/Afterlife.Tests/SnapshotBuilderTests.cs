using Afterlife.Core;

namespace Afterlife.Tests;

/// <summary>
/// The snapshot reuses the path groups of the last exclusion round for its desired files. These tests compare the
/// result with the desired files grouped again from the included packages, the way the builder used to do it.
/// </summary>
public class SnapshotBuilderTests
{
    private const string CapA = "test.cap.a";
    private const string CapB = "test.cap.b";
    private const string CapExternal = "test.cap.external";
    private const string CapMissing = "test.cap.missing";
    private const string SharedArchiveKey = "ARCHIVE/PC/MOD/SHARED.ARCHIVE";
    private const string TweakKey = "R6/TWEAKS/G.YAML";
    private const string SharedTextKey = "SHARED/X.TXT";

    private static PackageFile F(string target, string hash, long size = 10) =>
        new("files/" + target, target, hash, size);

    private static PackageManifest Package(string id, PackageFile[] files, string[]? provides = null,
        string[]? requires = null, string? layerOf = null) =>
        new(id, "mod" + id, "Mod " + id, "1.0", PackageOrigin.Manual, layerOf, "d", files,
            provides ?? Array.Empty<string>(), (requires ?? Array.Empty<string>()).Select(c => new RequirementSpec(c, true, "test", "test")).ToList());

    /// <summary>
    /// A library with every case the exclusion loop knows: a conflict decided by the incumbent owner, an unresolved
    /// conflict with different letter case, a path rule, the same content from two mods, a layer whose mod falls out,
    /// a requirement that falls out with its provider, an override, an external capability, archives.
    /// </summary>
    private static Dictionary<string, PackageManifest> Library() => new[]
    {
        Package("A", [F("r6/scripts/a.reds", "hA"), F("archive/pc/mod/a.archive", "hA2")], provides: [CapA]),
        Package("B", [F("shared/x.txt", "hB"), F("archive/pc/mod/b.archive", "hB2")], provides: [CapB], requires: [CapA]),
        Package("C", [F("shared/X.TXT", "hC"), F("Archive/pc/mod/Zeta.archive", "hC2")]),
        Package("D", [F("r6/scripts/d.reds", "hD")], requires: [CapB]),
        Package("E", [F("bin/x64/same.dll", "hSame", 20)]),
        Package("F", [F("bin/x64/same.dll", "hSame", 20), F("archive/pc/mod/alpha.archive", "hF")]),
        Package("G", [F("r6/tweaks/g.yaml", "hG")]),
        Package("H", [F("r6/tweaks/g.yaml", "hH"), F("r6/tweaks/h.yaml", "hH2")]),
        Package("K", [F("archive/pc/mod/shared.archive", "hJ", 30)]),
        Package("I", [F("archive/pc/mod/shared.archive", "hI", 31)]),
        Package("J", [F("archive/pc/mod/shared.archive", "hJ", 30)]),
        Package("L", [F("shared/l.txt", "hL")], layerOf: "modC"),
        Package("M", [F("r6/scripts/m.reds", "hM")], layerOf: "modA"),
        Package("N", [F("red4ext/plugins/n.dll", "hN")], requires: [CapMissing]),
        Package("O", [F("r6/scripts/o.reds", "hO")], requires: [CapExternal]),
        Package("P", [F("shared/x.txt", "hP")]),
    }.ToDictionary(p => p.PackageId);

    private static ProfileState Profile()
    {
        var profile = ProfileState.Create("test", "Test");
        foreach (var id in new[] { "A", "B", "C", "D", "E", "F", "G", "H", "K", "I", "J", "L", "M", "N", "O" })
            profile = profile.WithEntry(id, true);
        return profile
            .WithEntry("P", false)
            .WithEntry("Q", true)
            .WithWinner(TweakKey, "G")
            .WithOverride("N", CapMissing);
    }

    private static SnapshotInputs Inputs(ProfileState profile, IReadOnlyDictionary<string, string>? incumbents = null) =>
        new(profile, Library(), new HashSet<string> { CapExternal },
            incumbents ?? new Dictionary<string, string> { [SharedArchiveKey] = "J" }, ["unmanaged.archive"]);

    [Fact]
    public void Desired_files_match_the_files_grouped_again_from_the_included_mods()
    {
        var input = Inputs(Profile());
        var snapshot = SnapshotBuilder.Build(input, "s1");

        Assert.Equal(Describe(OldDesiredFiles(input, snapshot)), Describe(snapshot.Files));

        // The library really went through several rounds: incumbent conflict, case conflict, orphan layer, requirement.
        Assert.Equal(["I", "B", "C", "L", "D"], snapshot.ExcludedPackages);
        Assert.Equal(["A", "E", "F", "G", "H", "K", "J", "M", "N", "O"], snapshot.IncludedPackages);
        var expectedIssues = new List<(IssueKind Kind, string? PackageId)>
        {
            (IssueKind.MissingPackage, "Q"),
            (IssueKind.FileConflict, "I"),
            (IssueKind.FileConflict, "B"),
            (IssueKind.FileConflict, "C"),
            (IssueKind.MissingRequirement, "D"),
            (IssueKind.EnabledWithOverride, "N"),
            (IssueKind.ArchiveContentsNotAnalyzed, null),
        };
        Assert.Equal(expectedIssues, snapshot.Issues.Select(i => (i.Kind, i.PackageId)).ToList());

        var shared = snapshot.Files.Single(f => f.Path == "archive/pc/mod/shared.archive");
        Assert.Equal("J", shared.OwnerPackageId);
        Assert.Equal(["K", "J"], shared.Providers);
        Assert.Equal("G", snapshot.Files.Single(f => f.Path == "r6/tweaks/g.yaml").OwnerPackageId);
        Assert.Equal(["E", "F"], snapshot.Files.Single(f => f.Path == "bin/x64/same.dll").Providers);
    }

    [Fact]
    public void Desired_files_match_the_old_grouping_in_other_libraries()
    {
        var variants = new List<SnapshotInputs>
        {
            // The case conflict decided by a path rule: B, C, the layer of C and D stay in.
            Inputs(Profile().WithWinner(SharedTextKey, "C")),
            // No incumbent owner: the whole shared archive group falls out.
            Inputs(Profile(), new Dictionary<string, string>()),
            // A custom archive order, so the modlist is built from the reused files too.
            Inputs(Profile() with
            {
                ArchiveOrder = new ArchiveOrderSettings(true, ["Zeta.archive", "shared.archive", "a.archive"], true, false),
            }),
            // Nothing enabled.
            Inputs(ProfileState.Create("empty", "Empty")),
        };

        foreach (var input in variants)
        {
            var snapshot = SnapshotBuilder.Build(input, "s");
            Assert.Equal(Describe(OldDesiredFiles(input, snapshot)), Describe(snapshot.Files));
        }
    }

    private static ProfileState On(params string[] ids) =>
        ids.Aggregate(ProfileState.Create("test", "Test"), (p, id) => p.WithEntry(id, true));

    private const string SharedArchive = "archive/pc/mod/shared.archive";

    /// <summary>
    /// Two mods bring the same archive path with different content. The game folder holds one file per path, so the
    /// order of the mods and the archive order cannot decide it: both stay out until a winner is chosen.
    /// </summary>
    [Fact]
    public void The_order_does_not_decide_a_same_path_archive_conflict_and_a_winner_choice_does()
    {
        var none = new Dictionary<string, string>();
        foreach (var order in new[] { new[] { "K", "I" }, new[] { "I", "K" } })
        {
            var profile = On(order) with { ArchiveOrder = new ArchiveOrderSettings(true, ["shared.archive"], true, false) };

            var undecided = SnapshotBuilder.Build(Inputs(profile, none), "s");
            Assert.Empty(undecided.IncludedPackages);
            Assert.Equal(["I", "K"], undecided.ExcludedPackages.Order());
            Assert.Empty(undecided.Files);
            Assert.Equal(2, undecided.Issues.Count(i => i.Kind == IssueKind.FileConflict));

            foreach (var winner in order)
            {
                var decided = SnapshotBuilder.Build(Inputs(profile.WithWinner(SharedArchiveKey, winner), none), "s");
                Assert.Empty(decided.ExcludedPackages);
                Assert.Equal(winner, decided.Files.Single(f => f.Path == SharedArchive).OwnerPackageId);
            }
        }
    }

    [Fact]
    public void A_rule_naming_a_switched_off_winner_is_ignored()
    {
        var none = new Dictionary<string, string>();
        // J has the path too, but it is off: the rule that names it decides nothing between K and I
        var profile = On("K", "I").WithEntry("J", false).WithWinner(SharedArchiveKey, "J");

        var snapshot = SnapshotBuilder.Build(Inputs(profile, none), "s");

        Assert.Equal(["I", "K"], snapshot.ExcludedPackages.Order());
        Assert.Empty(snapshot.Files);

        // switched on again, the same rule counts: J wins, and K (same content as J) and I stay in
        var on = SnapshotBuilder.Build(Inputs(profile.WithEntry("J", true), none), "s");
        Assert.Empty(on.ExcludedPackages);
        Assert.Equal("J", on.Files.Single(f => f.Path == SharedArchive).OwnerPackageId);
    }

    [Fact]
    public void Keeping_the_incumbent_as_the_chosen_winner_lets_the_newcomer_in_and_changes_no_file()
    {
        // C has shared/x.txt in the game, P brings other content for it
        var incumbents = new Dictionary<string, string> { [SharedTextKey] = "C" };
        var profile = On("C", "P");

        var open = SnapshotBuilder.Build(Inputs(profile, incumbents), "s");
        Assert.Equal(["P"], open.ExcludedPackages);
        Assert.Contains(open.Issues, i => i.Kind == IssueKind.FileConflict && i.PackageId == "P");

        var kept = SnapshotBuilder.Build(Inputs(profile.WithWinner(SharedTextKey, "C"), incumbents), "s");
        Assert.Empty(kept.ExcludedPackages);
        Assert.DoesNotContain(kept.Issues, i => i.Kind == IssueKind.FileConflict);
        Assert.Equal(Describe(open.Files), Describe(kept.Files));
        Assert.Equal("C", kept.Files.Single(f => f.Path.ToUpperInvariant() == SharedTextKey).OwnerPackageId);
    }

    [Fact]
    public void With_three_mods_on_a_path_the_chosen_one_beats_the_incumbent_and_nobody_is_held_back()
    {
        var incumbents = new Dictionary<string, string> { [SharedTextKey] = "C" };
        // A only provides what B requires
        var profile = On("A", "B", "C", "P");

        var open = SnapshotBuilder.Build(Inputs(profile, incumbents), "s");
        Assert.Equal(["B", "P"], open.ExcludedPackages.Order());
        Assert.Equal("C", open.Files.Single(f => f.Path.ToUpperInvariant() == SharedTextKey).OwnerPackageId);

        var chosen = SnapshotBuilder.Build(Inputs(profile.WithWinner(SharedTextKey, "B"), incumbents), "s");
        Assert.Empty(chosen.ExcludedPackages);
        var file = chosen.Files.Single(f => f.Path.ToUpperInvariant() == SharedTextKey);
        Assert.Equal("B", file.OwnerPackageId);
        Assert.Equal("hB", file.Hash);
    }

    private static List<string> Describe(IEnumerable<DesiredFile> files) =>
        files.Select(f => $"{f.Path}|{f.Hash}|{f.Size}|{f.OwnerPackageId}|{f.StoredPath}|{string.Join(",", f.Providers)}").ToList();

    /// <summary>The desired files as the builder computed them before reusing the groups: grouped and sorted again.</summary>
    private static List<DesiredFile> OldDesiredFiles(SnapshotInputs input, DeploymentSnapshot snapshot)
    {
        var profile = input.Profile;
        var included = snapshot.IncludedPackages.Select(id => input.Packages[id]).ToList();
        var order = included.Select((p, i) => (p.PackageId, i)).ToDictionary(x => x.PackageId, x => x.i);
        var files = new List<DesiredFile>();
        foreach (var g in included
                     .SelectMany(p => p.Files.Select(f => (Pkg: p, File: f)))
                     .GroupBy(x => x.File.Target.ToUpperInvariant(), StringComparer.Ordinal)
                     .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            (PackageManifest Pkg, PackageFile File) winner;
            if (profile.PathWinners.TryGetValue(g.Key, out var w) && g.Any(x => x.Pkg.PackageId == w))
                winner = g.First(x => x.Pkg.PackageId == w);
            else if (input.IncumbentOwners.TryGetValue(g.Key, out var inc) && g.Any(x => x.Pkg.PackageId == inc))
                winner = g.First(x => x.Pkg.PackageId == inc);
            else
                winner = g.OrderBy(x => order[x.Pkg.PackageId]).First();
            var providers = g.Where(x => x.File.Hash == winner.File.Hash).Select(x => x.Pkg.PackageId).Distinct().ToList();
            files.Add(new DesiredFile(winner.File.Target, winner.File.Hash, winner.File.Size, winner.Pkg.PackageId, winner.File.StoredPath, providers));
        }
        return files;
    }
}
