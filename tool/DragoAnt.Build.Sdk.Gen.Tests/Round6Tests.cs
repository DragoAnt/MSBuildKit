using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>The findings of the fourth company regeneration (L1..L6) and package-url ci.</summary>
public sealed class Round6Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Lib = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n{0}  </PropertyGroup>\n{1}</Project>\n";

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, "module Roslyn on", .. extra]);
        var r = TestKit.Dasdk("generate", c);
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
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "module Roslyn on", "custom props-before company/defaults.props"]);
        var dir = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(dir, "company"));
        File.WriteAllText(Path.Combine(dir, "company", "defaults.props"),
            "<Project>\n  <PropertyGroup>\n    <IsPackable Condition=\"'$(IsPackable)'==''\">False</IsPackable>\n  </PropertyGroup>\n</Project>\n");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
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
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "help-url https://docs.northwind.example/sdk/codes.html", "local-folder-readme company/folder.md"]);
        var dir = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(dir, "company"));
        File.WriteAllText(Path.Combine(dir, "company", "folder.md"), "# Our {folder}\n\nThis repository's own settings for {package}; 100% ours.\n\nDocumentation: {docs-url}\n");
        Assert.True(TestKit.Dasdk("generate", c).Code == 0);
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        Directory.CreateDirectory(Path.Combine(repo, ".msbuild"));
        Assert.Equal(0, ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_WriteLocalFolderReadme", "-p:NWB_IsDevEnv=True").Code);
        Assert.Equal("# Our .msbuild\n\nThis repository's own settings for Northwind.Build.Sdk; 100% ours.\n\nDocumentation: https://docs.northwind.example/sdk/index.html\n",
            File.ReadAllText(Path.Combine(repo, ".msbuild", "README.md")).Replace("\r\n", "\n"));

        var endpoint = "Endpoint.csproj";
        File.WriteAllText(Path.Combine(repo, endpoint), "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <Import Project=\"$(TestsProjectCommonPropsPath)\" />\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        var e = Eval(repo, endpoint, "IsTestsProject", "OutputType", "UseMicrosoftTestingPlatformRunner");
        Assert.Equal(["True", "Exe", "true"], [e["IsTestsProject"], e["OutputType"], e["UseMicrosoftTestingPlatformRunner"]]);
        var t = ConsumerWinsTests.Run(repo, null, "msbuild", endpoint, "-nologo", "-t:ValidateIsTestsProjectKnownInProps");
        Assert.True(t.Code == 0, t.Output);

        var r = TestKit.Config(scratch, "refuse", [.. TestKit.Minimal, "tests-csproj-switch refuse"]);
        Assert.Equal(0, TestKit.Dasdk("generate", r).Code);
        var rr = ConsumerWinsTests.Repo(r, "repo", []);
        var repeat = Project(rr, "Repeat.Tests.csproj", "    <IsTestsProject>True</IsTestsProject>\n");
        var direct = Project(rr, "Direct.csproj", "    <IsTestsProject>True</IsTestsProject>\n");
        var ok = ConsumerWinsTests.Run(rr, null, "msbuild", repeat, "-nologo", "-t:ValidateIsTestsProjectKnownInProps");
        Assert.True(ok.Code == 0, ok.Output);
        var bad = ConsumerWinsTests.Run(rr, null, "msbuild", direct, "-nologo", "-t:ValidateIsTestsProjectKnownInProps");
        Assert.Contains("error NWBTEST013: 'Direct' sets <IsTestsProject>, which this SDK reads too late", bad.Output);
        var read = ConsumerWinsTests.Run(repo, null, "msbuild", Project(repo, "Direct.csproj", "    <IsTestsProject>True</IsTestsProject>\n"), "-nologo", "-t:ValidateIsTestsProjectKnownInProps");
        Assert.True(read.Code == 0, read.Output);
    }

    [Fact]
    public void L4_the_folder_guards_and_a_removed_name_take_the_configurations_text_and_condition()
    {
        var c = Copy("c", "retired-folder .init .msbuild/.init NWBREN008 if-new-missing Move {old}/ to {new}/ (git mv {old} {new}).",
            "retired NW_Gone - NWBREN002 set NWB_Branch to the branch instead", "retired NW_Plain -");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        Directory.CreateDirectory(Path.Combine(repo, ".init"));
        var only = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_ValidateRetiredFolders");
        Assert.Contains("error NWBREN008: Move .init/ to .msbuild/.init/ (git mv .init .msbuild/.init).", only.Output);
        Directory.CreateDirectory(Path.Combine(repo, ".msbuild", ".init"));
        var both = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_ValidateRetiredFolders");
        Assert.True(both.Code == 0, both.Output);
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        Assert.Contains("Now=\"nothing: set NWB_Branch to the branch instead\"", core);
        Assert.Contains("Now=\"nothing: it was removed\"", core);
        var guard = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_ValidateRetiredNames", "-p:NW_Gone=1");
        Assert.Contains("NW_Gone (now nothing: set NWB_Branch to the branch instead)", guard.Output);
    }

    [Fact]
    public void L5_a_configured_variable_marks_a_deferred_build_that_packs_VersionPrefix()
    {
        var c = Copy("c", "deferred-variable CI_DeferredVersioning", "deferred-version version-prefix");
        var repo = ConsumerWinsTests.Repo(c, "repo", [("VersionPrefix", "3.2.1")]);
        var env = new Dictionary<string, string> { ["CI_DeferredVersioning"] = "True", ["GITLAB_CI"] = "true", ["CI_PIPELINE_IID"] = "5" };
        var got = ConsumerWinsTests.Evaluate(repo, env, ["NWB_DeferredVersion", "Version", "NWB_IsDevEnv"]);
        Assert.Equal(["true", "3.2.1", "False"], [got["NWB_DeferredVersion"], got["Version"], got["NWB_IsDevEnv"]]);
        var bad = ConsumerWinsTests.Run(repo, env, "msbuild", "Probe.csproj", "-nologo", "-t:ValidateDeferredVersion", "-p:Version=9.9.9");
        Assert.Contains("error NWBVER008: A deferred build packs VersionPrefix '3.2.1' for a later job to version, but 'Probe' packs Version '9.9.9'.", bad.Output);
        var none = ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(Copy("d"), "repo", []), env, ["NWB_DeferredVersion"]);
        Assert.Equal("", none["NWB_DeferredVersion"]);
    }

    [Fact]
    public void L6_a_Roslyn_kind_adds_its_tags_after_the_projects_own()
    {
        var c = Copy("c");
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_DefaultPackageTags", "portal")]);
        var analyzer = Project(repo, "My.Analyzers.csproj", "    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n", "  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n");
        Assert.Equal("portal;roslyn;code-analysis;analyzer", Eval(repo, analyzer, "PackageTags")["PackageTags"]);
        var own = ConsumerWinsTests.Repo(c, "own", [("PackageTags", "portal")]);
        var ownAnalyzer = Project(own, "My.Analyzers.csproj", "    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n", "  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n");
        Assert.Equal("portal", Eval(own, ownAnalyzer, "PackageTags")["PackageTags"]);
        var bare = ConsumerWinsTests.Repo(c, "bare", []);
        var generator = Project(bare, "My.Generators.csproj", "    <IsSourceGenerator>true</IsSourceGenerator>\n", "  <Import Project=\"$(SourceGeneratorCommonPropsPath)\" />\n");
        Assert.Equal("roslyn;code-analysis;source-generator", Eval(bare, generator, "PackageTags")["PackageTags"]);
    }

    [Fact]
    public void Package_url_ci_takes_the_packing_runs_url_branch_and_commit()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal.Where(l => !l.StartsWith("ci ", StringComparison.Ordinal)), "ci github gitlab", "package-url ci"]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var gen = TestKit.Gen(c);
        Assert.DoesNotContain("<PackageProjectUrl>ci<", TestKit.Read(c, "Northwind.Build.Sdk.csproj"));
        var env = new Dictionary<string, string> { ["CI_PROJECT_URL"] = "https://git.example/group/sdk", ["CI_COMMIT_REF_NAME"] = "main", ["CI_COMMIT_SHA"] = "abc123" };
        var got = ConsumerWinsTests.Evaluate(gen, env, ["PackageProjectUrl", "RepositoryUrl", "RepositoryBranch", "RepositoryCommit"], "Northwind.Build.Sdk.csproj");
        Assert.Equal(["", "https://git.example/group/sdk.git", "main", "abc123"],
            [got["PackageProjectUrl"], got["RepositoryUrl"], got["RepositoryBranch"], got["RepositoryCommit"]]);
        var gh = new Dictionary<string, string> { ["GITHUB_SERVER_URL"] = "https://github.com", ["GITHUB_REPOSITORY"] = "o/sdk", ["GITHUB_REF_NAME"] = "dev", ["GITHUB_SHA"] = "def456" };
        Assert.Equal("https://github.com/o/sdk.git", ConsumerWinsTests.Evaluate(gen, gh, ["RepositoryUrl"], "Northwind.Build.Sdk.csproj")["RepositoryUrl"]);
        Assert.NotEqual(0, TestKit.Dasdk("generate", TestKit.Config(scratch, "none", [.. TestKit.Minimal.Where(l => !l.StartsWith("ci ", StringComparison.Ordinal)), "ci none", "package-url ci"])).Code);
    }
}
