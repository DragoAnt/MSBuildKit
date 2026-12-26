using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The findings of the fourth company regeneration (L1..L6).</summary>
public sealed class Round6Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Lib = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n{0}  </PropertyGroup>\n{1}</Project>\n";

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, "module Roslyn on", .. extra]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static string Project(string dir, string name, string props, string imports = "")
    {
        File.WriteAllText(Path.Combine(dir, name), string.Format(Lib, props, imports));
        return name;
    }

    static Dictionary<string, string> Eval(string dir, string project, params string[] names) =>
        ConsumerWinsTests.Evaluate(dir, null, names, project);

    [Fact]
    public void L1_a_Roslyn_kind_and_its_paths_yield_to_the_repository_and_an_analyzer_is_packable_by_default()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "module Roslyn on"]);
        var dir = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(dir, "company"));
        File.WriteAllText(Path.Combine(dir, "company", "init.props"),
            "<Project>\n  <PropertyGroup>\n    <ManufacturerName>Northwind</ManufacturerName>\n    <IsPackable Condition=\"'$(IsPackable)'==''\">False</IsPackable>\n  </PropertyGroup>\n</Project>\n");
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        (string, string)[] set = [("IncludeSymbols", "True"), ("NoPackageAnalysis", "False"), ("EnforceExtendedAnalyzerRules", "False"),
            ("DisableSharedGlobalUsings", "False"), ("IncludeBuildOutput", "True"), ("DevelopmentDependency", "False"), ("CopyLocalLockFileAssemblies", "false")];
        var repo = ConsumerWinsTests.Repo(c, "repo", set);
        var analyzer = Project(repo, "My.Analyzers.csproj", "    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n    <IsSourceGenerator>true</IsSourceGenerator>\n", "  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n");
        var got = Eval(repo, analyzer, [.. set.Select(s => s.Item1)]);
        Assert.All(set, s => Assert.Equal(s.Item2, got[s.Item1]));

        var plain = ConsumerWinsTests.Repo(c, "plain", []);
        var a2 = Project(plain, "My.Analyzers.csproj", "    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n", "  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n");
        Assert.Equal("True", Eval(plain, a2, "IsPackable")["IsPackable"]);
        var own = ConsumerWinsTests.Repo(c, "own", [("IsPackable", "False")]);
        var a3 = Project(own, "My.Analyzers.csproj", "    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n", "  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n");
        Assert.Equal("False", Eval(own, a3, "IsPackable")["IsPackable"]);

        string[] paths = ["RoslynComponentCommonPropsPath", "CodeAnalyzerCommonPropsPath", "CodeFixerCommonPropsPath", "SourceGeneratorCommonPropsPath"];
        var kinds = ConsumerWinsTests.Repo(c, "kinds", paths.Select(p => (p, $"/sentinel/{p}.props")));
        var k = Eval(kinds, "Probe.csproj", paths);
        Assert.All(paths, p => Assert.Equal($"/sentinel/{p}.props", k[p]));
    }

    [Fact]
    public void L1_the_local_secrets_paths_and_a_CI_build_number_yield_to_the_repository()
    {
        var c = Copy("c");
        (string, string)[] set = [("LocalSecrets", "/sentinel/secrets.json"), ("LocalSecretsTemplateDir", "/sentinel/templates"), ("LocalSecretsTemplate", "/sentinel/t.json")];
        var repo = ConsumerWinsTests.Repo(c, "repo", set);
        var secrets = Project(repo, "Secrets.csproj", "    <UserSecretsId>sentinel-id</UserSecretsId>\n");
        var got = Eval(repo, secrets, [.. set.Select(s => s.Item1)]);
        Assert.All(set, s => Assert.Equal(s.Item2, got[s.Item1]));

        var ci = ConsumerWinsTests.Repo(c, "ci", [("NWB_VersionStrategy", "DateBased"), ("NWB_BuildNumber", "4242")]);
        var env = new Dictionary<string, string> { ["GITLAB_CI"] = "true", ["CI_PIPELINE_ID"] = "123456", ["CI_PIPELINE_IID"] = "9" };
        Assert.Equal("4242", ConsumerWinsTests.Evaluate(ci, env, ["NWB_BuildNumber"])["NWB_BuildNumber"]);
    }

    [Fact]
    public void L2_the_secrets_copy_starts_a_line_of_its_own_in_a_gitignore_without_a_final_newline()
    {
        var c = Copy("c");
        var dir = ConsumerWinsTests.Repo(c, "repo", []);
        var secrets = Path.Combine(dir, "local.secrets.json");
        File.WriteAllText(secrets, "{}\n");
        File.WriteAllText(Path.Combine(dir, ".gitignore"), "keep-me");
        string[] args = ["msbuild", "Probe.csproj", "-nologo", "-t:NWB_CopySecretsToProject", "-p:NWB_IsDevEnv=True", "-p:NWB_CopySecretsToProject=true",
            "-p:CopySecretsToProjectFileName=appsettings.Local.json", $"-p:LocalSecrets={secrets}"];
        Assert.Equal(0, ConsumerWinsTests.Run(dir, null, args).Code);
        Assert.Equal(0, ConsumerWinsTests.Run(dir, null, args).Code);
        Assert.Equal(["keep-me", "appsettings.Local.json"], File.ReadAllLines(Path.Combine(dir, ".gitignore")));
    }

    [Fact]
    public void L3_the_folder_README_is_the_companys_text_and_the_test_endpoint_and_switch_work()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "help-url https://docs.northwind.example/sdk/codes.html"]);
        var dir = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(dir, "company"));
        File.WriteAllText(Path.Combine(dir, "company", "folder-readme.md"), "# Our {folder}\n\nThis repository's own settings for {package}; 100% ours; $(all) of @it.\n\nDocumentation: {docs-url}\n");
        Assert.True(TestKit.DaSdk("generate", c).Code == 0);
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        Directory.CreateDirectory(Path.Combine(repo, ".msbuild"));
        Assert.Equal(0, ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_WriteLocalFolderReadme", "-p:NWB_IsDevEnv=True").Code);
        Assert.Equal("# Our .msbuild\n\nThis repository's own settings for Northwind.Build.Sdk; 100% ours; $(all) of @it.\n\nDocumentation: https://docs.northwind.example/sdk/index.html\n",
            File.ReadAllText(Path.Combine(repo, ".msbuild", "README.md")).Replace("\r\n", "\n"));

        var endpoint = "Endpoint.csproj";
        File.WriteAllText(Path.Combine(repo, endpoint), "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <Import Project=\"$(TestsProjectCommonPropsPath)\" />\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        var e = Eval(repo, endpoint, "IsTestsProject", "OutputType", "UseMicrosoftTestingPlatformRunner");
        Assert.Equal(["True", "Exe", "true"], [e["IsTestsProject"], e["OutputType"], e["UseMicrosoftTestingPlatformRunner"]]);
        var t = ConsumerWinsTests.Run(repo, null, "msbuild", endpoint, "-nologo", "-t:_NWB_CheckBuild", "-p:IsTestingPlatformApplication=true");
        Assert.True(t.Code == 0, t.Output);

        var r = TestKit.Config(scratch, "refuse", [.. TestKit.Minimal, "tests-csproj-switch refuse"]);
        Assert.Equal(0, TestKit.DaSdk("generate", r).Code);
        var rr = ConsumerWinsTests.Repo(r, "repo", []);
        var repeat = Project(rr, "Repeat.Tests.csproj", "    <IsTestsProject>True</IsTestsProject>\n");
        var direct = Project(rr, "Direct.csproj", "    <IsTestsProject>True</IsTestsProject>\n");
        var ok = ConsumerWinsTests.Run(rr, null, "msbuild", repeat, "-nologo", "-t:_NWB_CheckBuild", "-p:IsTestingPlatformApplication=true");
        Assert.True(ok.Code == 0, ok.Output);
        var bad = ConsumerWinsTests.Run(rr, null, "msbuild", direct, "-nologo", "-t:_NWB_CheckBuild", "-p:IsTestingPlatformApplication=true");
        Assert.Contains("error NWBTEST013: 'Direct' sets <IsTestsProject>, which this SDK reads too late", bad.Output);
        var read = ConsumerWinsTests.Run(repo, null, "msbuild", Project(repo, "Direct.csproj", "    <IsTestsProject>True</IsTestsProject>\n"), "-nologo", "-t:_NWB_CheckBuild", "-p:IsTestingPlatformApplication=true");
        Assert.True(read.Code == 0, read.Output);
    }

    [Fact]
    public void L5_a_deferred_build_packs_VersionPrefix()
    {
        var c = TestKit.Company(Copy("c"), ("init.props", TestKit.Values(("NWB_DeferredVersionMode", "version-prefix"))));
        var repo = ConsumerWinsTests.Repo(c, "repo", [("VersionPrefix", "3.2.1")]);
        var env = new Dictionary<string, string> { ["NWB_DeferredVersion"] = "true", ["GITLAB_CI"] = "true", ["CI_PIPELINE_IID"] = "5" };
        var got = ConsumerWinsTests.Evaluate(repo, env, ["NWB_DeferredVersion", "Version", "NWB_IsDevEnv"]);
        Assert.Equal(["true", "3.2.1", "False"], [got["NWB_DeferredVersion"], got["Version"], got["NWB_IsDevEnv"]]);
        var bad = ConsumerWinsTests.Run(repo, env, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_CheckPackage", "-p:Version=9.9.9");
        Assert.Contains("error NWBVER010: A deferred build packs VersionPrefix '3.2.1' for a later job to version, but 'Probe' packs Version '9.9.9'.", bad.Output);
    }

    [Fact]
    public void L6_a_Roslyn_kind_adds_its_tags_unless_the_csproj_sets_its_own()
    {
        var c = Copy("c");
        var repo = ConsumerWinsTests.Repo(c, "repo", [("PackageTags", "shop")]);
        var analyzer = Project(repo, "My.Analyzers.csproj", "    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n", "  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n");
        Assert.Equal("shop;roslyn;code-analysis;analyzer", Eval(repo, analyzer, "PackageTags")["PackageTags"].Trim(';'));
        var own = ConsumerWinsTests.Repo(c, "own", []);
        var ownAnalyzer = Project(own, "My.Analyzers.csproj", "    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n    <PackageTags>shop</PackageTags>\n", "  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n");
        Assert.Equal("shop", Eval(own, ownAnalyzer, "PackageTags")["PackageTags"]);
        var bare = ConsumerWinsTests.Repo(c, "bare", []);
        var generator = Project(bare, "My.Generators.csproj", "    <IsSourceGenerator>true</IsSourceGenerator>\n", "  <Import Project=\"$(SourceGeneratorCommonPropsPath)\" />\n");
        Assert.Equal("roslyn;code-analysis;source-generator", Eval(bare, generator, "PackageTags")["PackageTags"].Trim(';'));
    }
}
