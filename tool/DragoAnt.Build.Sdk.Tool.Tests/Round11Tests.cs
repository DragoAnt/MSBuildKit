namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Round 11: a PackageVersion taken from Version, and the CI build switch of a project that is not packed.</summary>
public sealed class Round11Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. extra]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    [Theory]
    [InlineData("SemVer", "<VersionPrefix>2.0.0</VersionPrefix><PackageVersion>$(Version)</PackageVersion>", "2.0.0")]
    [InlineData("SemVer", "<PackageVersion>$(Version)</PackageVersion><VersionPrefix>2.0.0</VersionPrefix>", "2.0.0")]
    [InlineData("ReleaseTag", "<VersionPrefix>2.0.0</VersionPrefix><PackageVersion>$(Version)</PackageVersion>", "2.0.0-ci.77")]
    [InlineData("SemVer", "<VersionPrefix>2.0.0</VersionPrefix><PackageVersion>1.2.3</PackageVersion>", "1.2.3")]
    [InlineData("SemVer", "<VersionPrefix>2.0.0</VersionPrefix>", "2.0.0")]
    public void A_PackageVersion_taken_from_Version_follows_the_projects_VersionPrefix(string strategy, string csproj, string expected)
    {
        var repo = ConsumerWinsTests.Repo(Copy("c"), "repo", [("NWB_VersionStrategy", strategy), ("NWB_IsDevEnv", "False"), ("NWB_Branch", "main"), ("NWB_IsStableBranch", "true"), ("NWB_BuildNumber", "77")], $"    {csproj}\n");
        Assert.Equal(expected, Rendered(repo));
    }

    [Fact]
    public void A_PackageVersion_set_above_the_import_stays_when_it_equals_the_first_version()
    {
        var repo = ConsumerWinsTests.Repo(Copy("c"), "repo", [("NWB_VersionStrategy", "SemVer"), ("NWB_IsDevEnv", "False"), ("NWB_IsStableBranch", "true"), ("PackageVersion", "1.0.0")], "    <VersionPrefix>2.0.0</VersionPrefix>\n");
        Assert.Equal("1.0.0", Rendered(repo));
    }

    [Theory]
    [InlineData("VersionTag", "", "CoreCompile", "NWBVER004")]
    [InlineData("VersionTag", "", "_GetProjectVersion", "NWBVER004")]
    [InlineData("SemVer", "<NWB_VersionTemplate>{prefix}-{nope}</NWB_VersionTemplate>", "CoreCompile", "NWBVER002")]
    public void A_template_that_gives_no_version_stops_the_build_and_the_version_a_pack_asks_for(string strategy, string csproj, string target, string code)
    {
        var repo = ConsumerWinsTests.Repo(Copy("c"), "repo", [("NWB_VersionStrategy", strategy), ("NWB_IsDevEnv", "False"), ("IsPackable", "true")], $"    {csproj}\n");
        Assert.Contains($"error {code}", ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-restore", $"-t:{target}").Output);
    }

    static string Rendered(string repo)
    {
        var r = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-getProperty:PackageVersion");
        Assert.True(r.Code == 0, r.Output);
        return r.Output.Trim();
    }

    [Fact]
    public void On_a_CI_only_a_packed_project_gets_the_CI_build_switch_and_deterministic_source_paths()
    {
        var c = Copy("c");
        (string, string)[] ci = [("NWB_IsDevEnv", "False")];
        Assert.Equal("true,true", CiBuild(c, "packed", ci, "<IsPackable>true</IsPackable>"));
        Assert.Equal(",", CiBuild(c, "app", ci, ""));
        Assert.Equal(",", CiBuild(c, "tests", ci, "<IsTestsProject>True</IsTestsProject>"));
        Assert.Equal(",", CiBuild(c, "developer", [], "<IsPackable>true</IsPackable>"));

        Assert.Equal("true,true", CiBuild(c, "own", [.. ci, ("ContinuousIntegrationBuild", "true")], ""));
        Assert.Equal("true,true", CiBuild(c, "own-developer", [("ContinuousIntegrationBuild", "true")], ""));
        Assert.Equal("false,", CiBuild(c, "off", [.. ci, ("ContinuousIntegrationBuild", "false")], "<IsPackable>true</IsPackable>"));
        Assert.Equal(",true", CiBuild(c, "own-paths", [.. ci, ("DeterministicSourcePaths", "true")], ""));
        Assert.Equal("true,false", CiBuild(c, "no-paths", [.. ci, ("DeterministicSourcePaths", "false")], "<IsPackable>true</IsPackable>"));
        Assert.Equal(",true", CiBuild(c, "project-paths", ci, "<DeterministicSourcePaths>true</DeterministicSourcePaths>"));
        Assert.Equal("true,", CiBuild(c, "not-deterministic", ci, "<IsPackable>true</IsPackable><Deterministic>false</Deterministic>"));
    }

    [Fact]
    public void A_project_that_loses_IsPackable_late_keeps_real_source_paths_on_a_CI()
    {
        var c = TestKit.Company(Copy("c"), ("init.props", TestKit.Values(("IsPackable", "true"))));
        (string, string)[] ci = [("NWB_IsDevEnv", "False")];
        Assert.Equal("true,true", CiBuild(c, "packed", ci, ""));
        Assert.Equal(",", CiBuild(c, "tests", ci, "<IsTestsProject>True</IsTestsProject>"));
        var late = Path.Combine(scratch.Dir("late-file"), "late.targets");
        File.WriteAllText(late, "<Project>\n  <PropertyGroup>\n    <IsPackable>false</IsPackable>\n  </PropertyGroup>\n</Project>\n");
        Assert.Equal(",", CiBuild(c, "late", [.. ci, ("NWB_AfterInitTargets", late)], ""));
    }

    [Theory]
    [InlineData("<IsPackable>true</IsPackable>", true)]
    [InlineData("<IsPackable>false</IsPackable>", false)]
    public void On_a_CI_the_PDB_of_a_packed_project_alone_has_mapped_source_paths(string csproj, bool mapped)
    {
        var repo = ConsumerWinsTests.Repo(Copy("c"), "repo", [("NWB_IsDevEnv", "False")], $"    {csproj}\n");
        foreach (var args in new[] { "init -q", "add Class1.cs", "commit -q -m source" }) TestKit.Git(repo, args.Split(' '));
        var r = ConsumerWinsTests.Run(repo, null, "build", "Probe.csproj", "-nologo", "-o", Path.Combine(repo, "out"));
        Assert.True(r.Code == 0, r.Output);
        using var pdb = System.Reflection.Metadata.MetadataReaderProvider.FromPortablePdbStream(File.OpenRead(Path.Combine(repo, "out", "Probe.pdb")));
        var reader = pdb.GetMetadataReader();
        var source = reader.Documents.Select(d => reader.GetString(reader.GetDocument(d).Name)).Single(n => n.EndsWith("Class1.cs", StringComparison.Ordinal));
        Assert.Equal(mapped ? "/_/Class1.cs" : Path.Combine(repo, "Class1.cs"), source);
    }

    static string CiBuild(string config, string repo, (string, string)[] set, string csproj)
    {
        var got = ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(config, repo, set, $"    {csproj}\n"), null, ["ContinuousIntegrationBuild", "DeterministicSourcePaths"]);
        return $"{got["ContinuousIntegrationBuild"]},{got["DeterministicSourcePaths"]}".ToLowerInvariant();
    }
}
