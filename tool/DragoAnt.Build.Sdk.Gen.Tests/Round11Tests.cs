namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>Round 11: renames in the deferred build, retired names the SDK sets, a PackageVersion taken from Version, and the CI build switch of a project that is not packed.</summary>
public sealed class Round11Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. extra]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    [Fact]
    public void A_deferred_variable_sets_the_renamed_switch()
    {
        var c = Copy("c", "rename DeferredVersion NWB_VersionLater", "deferred-variable CI_DeferredVersioning", "retired NWB_DeferredVersion NWB_VersionLater");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        string[] names = ["NWB_VersionLater", "NWB_IsDevEnv", "CI_DeferredVersioning"];
        var on = new Dictionary<string, string> { ["CI_DeferredVersioning"] = "true" };
        var got = ConsumerWinsTests.Evaluate(repo, on, names);
        Assert.Equal(["true", "False", "true"], names.Select(n => got[n]));
        var guard = ConsumerWinsTests.Run(repo, on, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_ValidateRetiredNames");
        Assert.True(guard.Code == 0, guard.Output);
        var back = ConsumerWinsTests.Evaluate(repo, new Dictionary<string, string> { ["NWB_VersionLater"] = "true" }, names);
        Assert.Equal(["true", "False", "True"], names.Select(n => back[n]));
        var off = ConsumerWinsTests.Evaluate(repo, null, names);
        Assert.Equal(["", "True", ""], names.Select(n => off[n]));
    }

    [Fact]
    public void A_retired_name_the_sdk_sets_itself_is_refused_with_the_rename_that_frees_it()
    {
        var r = TestKit.Dasdk("generate", TestKit.Config(scratch, "set", [.. TestKit.Minimal, "retired NWB_VersionStrategy NWB_Versioning"]));
        Assert.Equal(1, r.Code);
        Assert.Matches(@"retired NWB_VersionStrategy: the generated SDK sets it itself \(Northwind\.Build\.Core/Core\.props:[0-9]+\)", r.Error);
        Assert.Contains("rename VersionStrategy NWB_Versioning", r.Error);
        Assert.False(File.Exists(Path.Combine(scratch.Path, "set", "gen", "Sdk.props")));

        var removed = TestKit.Dasdk("generate", TestKit.Config(scratch, "removed", [.. TestKit.Minimal, "retired nwb_versionstrategy - NWBREN002 set nothing"]));
        Assert.Contains("rename VersionStrategy <new name>", removed.Error);
        var plain = TestKit.Dasdk("generate", TestKit.Config(scratch, "plain", [.. TestKit.Minimal, "retired LocalSecretsDir -"]));
        Assert.Equal(1, plain.Code);
        Assert.Contains("retired LocalSecretsDir: the generated SDK sets it itself", plain.Error);
        Assert.Contains("delete the retired line", plain.Error);
        var item = TestKit.Dasdk("generate", TestKit.Config(scratch, "item", [.. TestKit.Minimal, "retired @LocalCompileFile -"]));
        Assert.Contains("retired LocalCompileFile: the generated SDK sets it itself", item.Error);

        Copy("freed", "rename VersionStrategy NWB_Versioning", "retired NWB_VersionStrategy NWB_Versioning");
        Copy("read", "retired NWB_NeverSet -");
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

    static string Rendered(string repo)
    {
        var r = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:RenderVersionFromTemplate", "-getProperty:PackageVersion");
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
        var c = Copy("c", "packable true");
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
        foreach (var args in new[] { "init -q", "add Class1.cs", "commit -q -m source" }) Round5ToolTests.Git(repo, args.Split(' '));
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
