using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The checks of a project that a copy's own tests held before, each on the case that is easy to lose.</summary>
public sealed class ProjectCheckTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Net10 = "<TargetFramework>net10.0</TargetFramework>";

    string Copy()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        return c;
    }

    [Theory]
    [InlineData("<TargetFramework>net10.0</TargetFramework><TargetFrameworks>net10.0;net9.0</TargetFrameworks>", "error NWBSHARED010")]
    [InlineData("<TargetFramework Condition=\"'x'=='x'\">net10.0</TargetFramework><TargetFrameworks Condition=\"'x'=='y'\">net10.0;net9.0</TargetFrameworks>", "")]
    [InlineData("<TargetFramework /><TargetFrameworks>net10.0;net9.0</TargetFrameworks><Description>$(Nothing) @(Compile) %(Foo) a%3Bb</Description>", "error NWBSHARED010")]
    [InlineData("<TargetFrameworks>net10.0;net9.0</TargetFrameworks></PropertyGroup><Target Name=\"Mine\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Target><PropertyGroup>", "")]
    public void Two_framework_lines_need_a_condition_each(string frameworks, string code) =>
        Assert.Equal(code, RepositoryWinsTests.Codes(RepositoryWinsTests.Repo(Copy(), "repo", "App.csproj", "", "", frameworks), "App.csproj", "_NWB_CheckProject"));

    [Theory]
    [InlineData("", "")]
    [InlineData(" VersionOverride=\"1.1.0-rc.1\"", "warning NWBPRE001")]
    public void A_prerelease_VersionOverride_counts_on_a_stable_branch(string attribute, string code) =>
        Assert.Equal(code, RepositoryWinsTests.Codes(RepositoryWinsTests.Repo(Copy(), "repo", "App.csproj", Net10 + "<NWB_PrereleasePackagePrefix>Acme.</NWB_PrereleasePackagePrefix>", "", "", $"<PackageReference Include=\"Acme.Lib\"{attribute} />", "<PackageVersion Include=\"Acme.Lib\" Version=\"1.0.0\" />"),
            "App.csproj", "CheckPrereleasePackages", "-p:NWB_IsStableBranch=true"));

    /// <summary>Each framework compares on its own, with other packages that ask; the finding is the version's, so it is said once.</summary>
    [Fact]
    public void Two_frameworks_with_other_askers_of_one_version_give_one_finding()
    {
        var c = TestKit.Config(scratch, "p", [.. TestKit.Minimal, "module Parity on"]);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        static string Asks(string package, string id, string version) => $"\n      \"{package}\": {{\n        \"type\": \"package\",\n        \"dependencies\": {{\n          \"{id}\": \"{version}\"\n        }}\n      }}";
        static string Askers(string n) => string.Join(",", Asks($"First.{n}/8.10.1", "Par.Old", "2.0.0"), Asks("First.C/8.10.1", "Par.Ahead", "1.0.0"), Asks($"Second.{n}/21.0.0", "Par.Ahead", "2.0.0"), Asks($"Third.{n}/1.0.0", "Par.Old", "3.0.0"));
        var dir = scratch.Dir("two");
        Directory.CreateDirectory(Path.Combine(dir, "P", "obj"));
        File.WriteAllText(Path.Combine(dir, "Two.slnx"), "<Solution><Project Path=\"P/P.csproj\" /></Solution>");
        File.WriteAllText(Path.Combine(dir, "P", "obj", "project.assets.json"), $"{{\n  \"version\": 4,\n  \"targets\": {{\n    \"net10.0\": {{{Askers("A")}\n    }},\n    \"net8.0\": {{{Askers("B")}\n    }}\n  }},\n  \"libraries\": {{}}\n}}\n");
        File.WriteAllText(Path.Combine(dir, "Two.proj"), $"""
            <Project>
              <ItemGroup><Framework Include="net10.0;net8.0" /></ItemGroup>
              <Target Name="CompareBoth">
                <MSBuild Projects="{TestKit.Gen(c)}/Northwind.Build.Parity/res/Compare.targets" Targets="Compare"
                         Properties="ParityFramework=%(Framework.Identity);ParityMoniker=%(Framework.Identity);ParitySolution=$(MSBuildProjectDirectory)/Two.slnx;ParitySources=first:warn:First[.],second:warn:Second[.];ParityOwn=Par.Old/1.0.0/|Par.Ahead/2.0.0/;ParityFile=Directory.Packages.props" />
              </Target>
            </Project>
            """);
        var output = ConsumerWinsTests.Run(dir, null, "msbuild", "Two.proj", "-nologo", "-v:m").Output;
        Assert.Equal("First.A", Assert.Single(Regex.Matches(output, @"warning NWBPAR001: .* than the \S+ (\S+) ")).Groups[1].Value);
        Assert.Equal("Second.A", Assert.Single(Regex.Matches(output, @"warning NWBPAR002: (\S+) ")).Groups[1].Value);
    }

    static readonly Dictionary<string, string> Tagged = new() { ["GITLAB_CI"] = "true", ["CI_PIPELINE_ID"] = "777", ["CI_PIPELINE_IID"] = "7", ["CI_COMMIT_REF_NAME"] = "pkg/1.2.3", ["CI_COMMIT_TAG"] = "pkg/1.2.3" };

    [Fact]
    public void Only_a_strategy_with_a_release_template_reads_the_tag_and_a_pipeline_may_pass_warnings_as_errors()
    {
        var c = Copy();
        string Of(string name, string shared, string set, string target) =>
            string.Join(" ", Regex.Matches(ConsumerWinsTests.Run(RepositoryWinsTests.Repo(c, name, "App.csproj", Net10 + shared, "", set), Tagged, "msbuild", "App.csproj", "-nologo", "-t:" + target).Output, "(error|warning) NWB[A-Z]+[0-9]{3}").Select(m => m.Value).Distinct());
        Assert.Equal(["error NWBVER006", ""], [Of("tag", "<NWB_VersionStrategy>ReleaseTag</NWB_VersionStrategy>", "", "_NWB_CheckProject"), Of("date", "<NWB_VersionStrategy>DateBased</NWB_VersionStrategy>", "", "_NWB_CheckProject")]);
        Assert.Equal("", Of("twae", "<NWB_VersionStrategy>SemVer</NWB_VersionStrategy><TreatWarningsAsErrors>true</TreatWarningsAsErrors>", "<TreatWarningsAsErrors>False</TreatWarningsAsErrors>", "_NWB_CheckProject"));
    }

    /// <summary>A package may need the documentation file, and its build files come after the SDK's props.</summary>
    [Fact]
    public void A_package_turns_the_documentation_file_on_unless_the_repository_or_the_project_says_no()
    {
        var c = Copy();
        const string Off = "<GenerateDocumentationFile>false</GenerateDocumentationFile>";
        string Of(string name, string shared, string set)
        {
            var dir = RepositoryWinsTests.Repo(c, name, "App.csproj", Net10 + shared, "", set);
            Directory.CreateDirectory(Path.Combine(dir, "obj"));
            File.WriteAllText(Path.Combine(dir, "obj", "App.csproj.nuget.g.props"), "<Project><PropertyGroup><GenerateDocumentationFile Condition=\"'$(GenerateDocumentationFile)'==''\">true</GenerateDocumentationFile></PropertyGroup></Project>");
            return ConsumerWinsTests.Evaluate(dir, null, ["GenerateDocumentationFile"], "App.csproj")["GenerateDocumentationFile"];
        }
        Assert.Equal(["true", "false", "false"], [Of("package", "", ""), Of("repository", Off, ""), Of("project", "", Off)]);
    }

    [Fact]
    public void What_Directory_Packages_Metadata_targets_changes_stays()
    {
        var dir = RepositoryWinsTests.Repo(Copy(), "repo", "App.Tests.csproj", Net10, "", "");
        File.WriteAllText(Path.Combine(dir, "Directory.Packages.Metadata.targets"), "<Project>\n  <ItemGroup>\n    <PackageReference Update=\"NSubstitute\" PrivateAssets=\"all\" Version=\"5.0.0\" />\n  </ItemGroup>\n</Project>\n");
        var o = ConsumerWinsTests.Run(dir, null, "msbuild", "App.Tests.csproj", "-nologo", "-getItem:PackageReference").Output;
        var item = System.Text.Json.Nodes.JsonNode.Parse(o[o.IndexOf('{')..])!["Items"]!["PackageReference"]!.AsArray().Single(i => i!["Identity"]!.ToString() == "NSubstitute")!;
        Assert.Equal(("5.0.0", "all"), (item["Version"]?.ToString(), item["PrivateAssets"]?.ToString()));
    }
}
