using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>The findings of the fifth company regeneration (M1..M8).</summary>
public sealed class Round7Tests : IDisposable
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

    static string Nuspec(string nupkg)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        using var reader = new StreamReader(zip.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public void M8_a_packed_analyzer_carries_the_projects_tags_and_the_kinds_as_separate_tags()
    {
        var c = Copy("c", "module Roslyn on");
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_DefaultPackageTags", "portal"), ("ManagePackageVersionsCentrally", "true")]);
        File.WriteAllText(Path.Combine(repo, "Directory.Packages.props"),
            "<Project>\n  <ItemGroup>\n    <PackageVersion Include=\"Microsoft.CodeAnalysis.Common\" Version=\"4.14.0\" />\n    <PackageVersion Include=\"Microsoft.CodeAnalysis.CSharp\" Version=\"4.14.0\" />\n  </ItemGroup>\n</Project>\n");
        File.WriteAllText(Path.Combine(repo, "My.Analyzers.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n  </PropertyGroup>\n  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n</Project>\n");
        File.Delete(Path.Combine(repo, "Probe.csproj"));
        var r = ConsumerWinsTests.Run(repo, null, "pack", "My.Analyzers.csproj", "-nologo", "-p:Version=1.0.0", "-o", Path.Combine(repo, "out"));
        Assert.True(r.Code == 0, r.Output);
        var nuspec = Nuspec(Path.Combine(repo, "out", "My.Analyzers.1.0.0.nupkg"));
        Assert.Contains("<tags>portal roslyn code-analysis analyzer</tags>", nuspec);
    }

    [Fact]
    public void M3_every_guard_reports_and_the_build_stops_before_it_writes_anything()
    {
        var c = Copy("c", "local-folder .northwind", "retired-folder .toolkit/.init .northwind/.init NWBREN008",
            "old-local-folder .msbuild/.local NWBREN009 Move {old-path} to {new-path}.");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        foreach (var d in new[] { ".toolkit/.init", ".toolkit/.local", ".msbuild/.local" }) Directory.CreateDirectory(Path.Combine(repo, d));
        File.WriteAllText(Path.Combine(repo, "Probe.csproj"), File.ReadAllText(Path.Combine(repo, "Probe.csproj"))
            .Replace("</TargetFramework>", "</TargetFramework>\n    <UserSecretsId>m3-probe</UserSecretsId>"));
        var r = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-p:NWB_IsDevEnv=True");
        Assert.NotEqual(0, r.Code);
        var root = repo.Replace('\\', '/').TrimEnd('/') + "/";
        foreach (var want in new[] { "error NWBREN008: The folder .toolkit/.init/", $"error NWBREN009: Move {root}.msbuild/.local/ to {root}.northwind/.local/.",
                     "error NWBCORE003:" })
            Assert.True(r.Output.Contains(want, StringComparison.OrdinalIgnoreCase), $"{want}\n{r.Output}");
        Assert.False(Directory.Exists(Path.Combine(repo, ".northwind")), r.Output);
        Assert.Equal(3, Regex.Matches(r.Output, @"error NWB[A-Z]+[0-9]{3}:").Select(m => m.Value).Distinct().Count());
    }

    [Fact]
    public void M1_removed_settings_are_listed_by_the_spelling_set_with_the_current_name_and_what_to_do()
    {
        var c = Copy("c", "retired NWB_Gone|NW_Gone - NWBREN002 set NWB_Branch instead", "retired NWB_Old - NWBREN002 drop it",
            "retired-text NWBREN002 Removed settings are set: {removed}. Remove each where it is set (Directory.Build.props, a csproj).");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        var r = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_ValidateRetiredNames", "-p:NW_Gone=1", "-p:NWB_Old=1");
        Assert.Contains("error NWBREN002: Removed settings are set: NW_Gone (NWB_Gone) (set NWB_Branch instead), NWB_Old (drop it). Remove each", r.Output);
        Assert.Single(Regex.Matches(r.Output, "error NWBREN002"));
    }

    [Fact]
    public void M5_a_target_of_the_copy_takes_the_name_the_companys_checks_use()
    {
        var c = Copy("c", "rename-target ValidateIsTestsProjectKnownInProps ValidateIsTestsProjectNotSetDirectly");
        var testing = TestKit.Read(c, "Northwind.Build.Testing/Testing.targets");
        Assert.Contains("<Target Name=\"ValidateIsTestsProjectNotSetDirectly\"", testing);
        Assert.DoesNotContain("ValidateIsTestsProjectKnownInProps", testing);
        Assert.NotEqual(0, TestKit.Dasdk("generate", TestKit.Config(scratch, "bad", [.. TestKit.Minimal, "rename-target NoSuchTarget Other"])).Code);
    }

    [Fact]
    public void M4_the_docs_root_gives_the_folder_README_link_and_the_codes_page()
    {
        var c = Copy("c", "docs-url https://sdk.northwind.example/");
        Assert.Contains(">https://sdk.northwind.example/codes.html<", TestKit.Read(c, "Northwind.Build.Core/Core.props"));
        Assert.Contains("Documentation: https://sdk.northwind.example/", TestKit.Read(c, "Northwind.Build.Core/Core.targets"));
        var both = Copy("d", "docs-url https://sdk.northwind.example", "help-url https://sdk.northwind.example/reference/codes.html");
        Assert.Contains(">https://sdk.northwind.example/reference/codes.html<", TestKit.Read(both, "Northwind.Build.Core/Core.props"));
    }

    [Fact]
    public void M6_several_variables_mark_a_deferred_build_and_its_check_takes_the_configurations_text()
    {
        var c = Copy("c", "deferred-variable CI_DeferredVersioning NWB_IsCIVersionDeferred", "deferred-version version-prefix",
            "deferred-text A deferred build packs {prefix}, not {version} ({project}): remove -p:Version (Directory.Build.props).");
        var repo = ConsumerWinsTests.Repo(c, "repo", [("VersionPrefix", "3.2.1")]);
        foreach (var env in new[] { new Dictionary<string, string> { ["CI_DeferredVersioning"] = "True" }, new Dictionary<string, string> { ["NWB_IsCIVersionDeferred"] = "true" } })
            Assert.Equal("true", ConsumerWinsTests.Evaluate(repo, env, ["NWB_DeferredVersion"])["NWB_DeferredVersion"]);
        var bad = ConsumerWinsTests.Run(repo, new Dictionary<string, string> { ["CI_DeferredVersioning"] = "True" }, "msbuild", "Probe.csproj", "-nologo", "-t:ValidateDeferredVersion", "-p:Version=9.9.9");
        Assert.Contains("error NWBVER008: A deferred build packs 3.2.1, not 9.9.9 (Probe): remove -p:Version (Directory.Build.props).", bad.Output);
    }

    [Fact]
    public void M7_dropping_a_code_a_company_file_reports_itself_needs_no_decision()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "retired-folder .init .msbuild/.init NWBCORE006", "custom targets-after company/guards.targets"]);
        var dir = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(dir, "company"));
        File.WriteAllText(Path.Combine(dir, "company", "guards.targets"),
            "<Project>\n  <Target Name=\"_NWBX_Own\" BeforeTargets=\"Build\">\n    <Error Condition=\"Exists('.old')\" Code=\"NWBCORE006\" Text=\"Move .old (Directory.Build.props).\" />\n  </Target>\n</Project>\n");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        File.WriteAllLines(c, File.ReadAllLines(c).Where(l => !l.StartsWith("retired-folder", StringComparison.Ordinal)));
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.DoesNotContain("DECIDE", r.Output);
    }
}
