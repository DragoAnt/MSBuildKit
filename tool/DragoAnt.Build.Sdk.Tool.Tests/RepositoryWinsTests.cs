using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>A value of the repository's replaces the SDK's with a warning, which NoWarn silences and WarningsAsErrors makes an error.</summary>
public sealed class RepositoryWinsTests : IDisposable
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

    const string Net10 = "<TargetFramework>net10.0</TargetFramework>";
    const string Microsoft = "<NWB_MicrosoftTestedVersions>true</NWB_MicrosoftTestedVersions>";
    const string Both = "<TargetFrameworks>net10.0;net8.0</TargetFrameworks>";
    const string Analyzer = "<Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />", CodeFixer = "<Import Project=\"$(CodeFixerCommonPropsPath)\" />";

    /// <summary>A repository with one project: shared properties above the import, what the csproj imports, sets and references.</summary>
    internal static string Repo(string c, string name, string project, string shared, string import, string properties, string items = "", string central = "")
    {
        var dir = ConsumerWinsTests.Repo(c, name, []);
        var props = Path.Combine(dir, "Directory.Build.props");
        File.WriteAllText(props, File.ReadAllText(props).Replace("<Project>", $"<Project>\n  <PropertyGroup>{shared}</PropertyGroup>"));
        File.WriteAllText(Path.Combine(dir, project), $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  {import}\n  <PropertyGroup>{properties}</PropertyGroup>\n  <ItemGroup>{items}</ItemGroup>\n</Project>\n");
        if (central.Length > 0) File.WriteAllText(Path.Combine(dir, "Directory.Packages.props"), $"<Project>\n  <PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>\n  <ItemGroup>{central}</ItemGroup>\n</Project>\n");
        return dir;
    }

    internal static string Codes(string dir, string project, string target, params string[] args) =>
        string.Join(", ", Regex.Matches(ConsumerWinsTests.Run(dir, null, ["msbuild", project, "-nologo", "-t:" + target, .. args]).Output, "(error|warning) NWB[A-Z]+[0-9]{3}").Select(m => m.Value).Distinct().Order());

    [Fact]
    public void A_value_of_the_repository_wins_with_a_warning_NoWarn_silences()
    {
        var c = Copy("c", "module Roslyn on");
        const string Jwt = "<PackageVersion Include=\"Microsoft.AspNetCore.Authentication.JwtBearer\" Version=\"9.0.0\" />";
        (string Code, string Project, string Shared, string Import, string Set, string Central, string Target)[] cases =
        [
            ("SHARED007", "App.csproj", Both, "", Both, "", "_NWB_CheckProject"),
            ("SHARED020", "App.csproj", Net10, "", "<TreatWarningsAsErrors>False</TreatWarningsAsErrors>", "", "_NWB_CheckProject"),
            ("OVR002", "App.Tests.csproj", Net10, "", "<IsPackable>true</IsPackable>", "", "_NWB_CheckProject"),
            ("OVR003", "App.CodeFixes.csproj", "", CodeFixer, "<IsPackable>true</IsPackable>", "", "_NWB_CheckProject"),
            ("ROSLYN002", "App.Analyzers.csproj", "", Analyzer, Net10, "", "_NWB_CheckBuild"),
            ("ROSLYN003", "App.Analyzers.csproj", "", Analyzer, "<IncludeBuildOutput>True</IncludeBuildOutput>", "", "_NWB_CheckBuild"),
            ("TEST014", "App.Tests.csproj", Net10, "<Import Project=\"$(TestsLibProjectCommonPropsPath)\" />", "", "", "_NWB_CheckBuild"),
            ("TEST041", "App.Tests.csproj", Net10, "", "<OutputType>Library</OutputType>", "", "_NWB_CheckBuild"),
            ("DUP001", "App.csproj", Net10 + Microsoft, "", "", Jwt, "NWB_CheckImplicitPackageDuplicates"),
        ];
        foreach (var (code, project, shared, import, set, central, target) in cases)
        {
            Assert.Equal((code, $"warning NWB{code}"), (code, Codes(Repo(c, code, project, shared, import, set, "", central), project, target, "-p:NWB_IsDevEnv=True", "-p:IsTestingPlatformApplication=true")));
            Assert.Equal((code, ""), (code, Codes(Repo(c, code + "-quiet", project, shared, import, $"{set}<NoWarn>$(NoWarn);NWB{code}</NoWarn>", "", central), project, target, "-p:NWB_IsDevEnv=True", "-p:IsTestingPlatformApplication=true")));
            Assert.Equal((code, $"error NWB{code}"), (code, Codes(Repo(c, code + "-strict", project, shared, import, $"{set}<WarningsAsErrors>NWB{code}</WarningsAsErrors>", "", central), project, target, "-p:NWB_IsDevEnv=True", "-p:IsTestingPlatformApplication=true")));
        }
    }

    [Fact]
    public void A_repository_wide_IsPackable_packs_no_test_or_code_fix_project_and_the_pinned_version_is_the_one_used()
    {
        var c = Copy("c", "module Roslyn on");
        foreach (var (project, import) in new[] { ("App.Tests.csproj", ""), ("App.CodeFixes.csproj", CodeFixer) })
        {
            var dir = Repo(c, project, project, Net10 + "<IsPackable>True</IsPackable>", import, "");
            Assert.Equal("false", ConsumerWinsTests.Evaluate(dir, null, ["IsPackable"], project)["IsPackable"].ToLowerInvariant());
            Assert.Equal("", Codes(dir, project, "_NWB_CheckProject"));
        }
        var pinned = Repo(c, "pinned", "App.csproj", Net10 + Microsoft, "", "", "", "<PackageVersion Include=\"Microsoft.AspNetCore.Authentication.JwtBearer\" Version=\"9.0.7\" />");
        var versions = ConsumerWinsTests.Run(pinned, null, "msbuild", "App.csproj", "-nologo", "-getItem:PackageVersion").Output;
        Assert.Contains("\"9.0.7\"", versions);
        Assert.Single(Regex.Matches(versions, "\"Identity\": \"Microsoft.AspNetCore.Authentication.JwtBearer\""));
    }

    [Fact]
    public void A_ban_is_skipped_by_its_code_on_the_reference_or_the_project()
    {
        var c = Copy("c");
        const string Rules = "<NWB_RestrictPackageReference Include=\"Bad\" Type=\"Error\" Message=\"Use Good.\" /><NWB_RestrictPackageReference Include=\"Old\" Type=\"Warning\" Message=\"Use New.\" />";
        string Of(string name, string properties, string items) => Codes(Repo(c, name, "App.csproj", Net10, "", properties, Rules + items), "App.csproj", "_NWB_CheckProject");
        const string Bad = "<PackageReference Include=\"Bad\" Version=\"1.0.0\" />", Old = "<PackageReference Include=\"Old\" Version=\"1.0.0\" />";

        Assert.Equal("error NWBRES001", Of("banned", "", Bad));
        Assert.Equal("warning NWBRES002", Of("discouraged", "", Old));
        Assert.Equal("", Of("on-reference", "", Bad.Replace(" />", " NWB_SkipErrors=\"NWBRES001\" />") + Old.Replace(" />", " NoWarn=\"NWBRES002\" />")));
        Assert.Equal("", Of("on-project", "<NWB_SkipErrors>NWBRES001</NWB_SkipErrors><NoWarn>NWBRES002</NoWarn>", Bad + Old));
        Assert.Equal("error NWBRES001", Of("one-of-two", "", Bad + "<PackageReference Include=\"Other\" Version=\"1.0.0\" NWB_SkipErrors=\"NWBRES001\" />"));
    }

    [Fact]
    public void A_test_suite_package_replaces_the_test_stack_and_a_project_no_package_makes_runnable_stops()
    {
        var c = Copy("c");
        const string Suite = Net10 + "<NWB_TestsSuitePackage>Acme.Suite</NWB_TestsSuitePackage>";
        string References(string dir) => ConsumerWinsTests.Run(dir, null, "msbuild", "App.Tests.csproj", "-nologo", "-getItem:PackageReference,PackageVersion", "-p:ManagePackageVersionsCentrally=true").Output;

        Assert.Contains("xunit.v3.mtp-v2", References(Repo(c, "kit", "App.Tests.csproj", Net10, "", "")));
        var dir = Repo(c, "suite", "App.Tests.csproj", Suite, "", "");
        Assert.DoesNotMatch("xunit\\.v3|NSubstitute|AwesomeAssertions", References(dir));
        var refused = ConsumerWinsTests.Run(dir, null, "msbuild", "App.Tests.csproj", "-nologo", "-t:_NWB_CheckBuild").Output;
        Assert.Contains("error NWBTEST042", refused);
        Assert.Contains("<PackageReference Include=\"Acme.Suite\" />", refused);
        Assert.Equal("", Codes(dir, "App.Tests.csproj", "_NWB_CheckBuild", "-p:DesignTimeBuild=true"));
        Assert.Equal("", Codes(dir, "App.Tests.csproj", "_NWB_CheckBuild", "-p:IsTestingPlatformApplication=true"));
    }

    [Fact]
    public void A_Version_of_the_csproj_is_the_package_version_with_a_warning_and_a_prefix_above_the_import_versions_the_build()
    {
        var c = Copy("c");
        const string SemVer = Net10 + "<NWB_VersionStrategy>SemVer</NWB_VersionStrategy>", DateBased = Net10 + "<NWB_VersionStrategy>DateBased</NWB_VersionStrategy>";
        (string Name, string Shared, string Set, string Dev, string Want, string Code)[] cases =
        [
            ("own", SemVer, "<Version>3.2.1</Version>", "False", "3.2.1 3.2.1", "warning NWBVER001"),
            ("off", SemVer, "<Version Condition=\"'x'=='y'\">3.2.1</Version>", "False", "1.0.0 1.0.0", ""),
            ("own-local", SemVer, "<Version>3.2.1</Version>", "True", "3.2.1 3.2.1", "warning NWBVER001"),
            ("csproj-prefix-local", SemVer, "<VersionPrefix>2.0.0</VersionPrefix>", "True", "2.0.0 2.0.0", "warning NWBOVR001"),
            ("csproj-prefix-date", DateBased, "<VersionPrefix>2.0.0</VersionPrefix>", "False", "2.0.0.7 2.0.0.7", "warning NWBOVR004"),
            ("local", SemVer, "", "True", "9999.0.0 9999.0.0", ""),
            ("literal", SemVer, "<VersionPrefix>2.0.0</VersionPrefix><PackageVersion>1.0.0</PackageVersion>", "False", "1.0.0 2.0.0", ""),
            ("conditional", SemVer, "<VersionPrefix>2.0.0</VersionPrefix><PackageVersion Condition=\"'$(Configuration)'!='x'\">1.0.0</PackageVersion>", "False", "1.0.0 2.0.0", ""),
            ("choose", SemVer, "<VersionPrefix>2.0.0</VersionPrefix><Version>$(VersionPrefix)</Version></PropertyGroup><Choose><When Condition=\"true\"><PropertyGroup><DefineConstants>X</DefineConstants></PropertyGroup></When></Choose><PropertyGroup>", "False", "2.0.0 2.0.0", "warning NWBVER001"),
            ("reference", SemVer, "</PropertyGroup><ItemGroup><PackageReference Include=\"X.Y\"><Version>9.9.9</Version></PackageReference></ItemGroup><PropertyGroup>", "False", "1.0.0 1.0.0", ""),
            ("group", SemVer, "</PropertyGroup><PropertyGroup Condition=\"'x'=='y'\"><Version>3.2.1</Version>", "False", "1.0.0 1.0.0", ""),
            ("prefix-local", SemVer + "<VersionPrefix>5.4.3</VersionPrefix>", "", "True", "5.4.3 5.4.3", "warning NWBOVR001"),
            ("prefix-date", DateBased + "<VersionPrefix>5.4.3</VersionPrefix>", "", "False", "5.4.3.7 5.4.3.7", "warning NWBOVR004"),
        ];
        foreach (var (name, shared, set, dev, want, code) in cases)
        {
            var dir = Repo(c, name, "App.csproj", shared, "", set);
            string[] args = [$"-p:NWB_IsDevEnv={dev}", "-p:NWB_IsStableBranch=true", "-p:NWB_CIPipelineId=7"];
            var got = System.Text.Json.Nodes.JsonNode.Parse(ConsumerWinsTests.Run(dir, null, ["msbuild", "App.csproj", "-nologo", "-getProperty:PackageVersion", "-getProperty:Version", .. args]).Output is { } o ? o[o.IndexOf('{')..(o.LastIndexOf('}') + 1)] : "")!["Properties"]!;
            Assert.Equal((name, want), (name, $"{got["PackageVersion"]} {got["Version"]}"));
            Assert.Equal((name, code), (name, Codes(dir, "App.csproj", "_NWB_CheckProject", args)));
        }
    }

    [Fact]
    public void A_packed_project_alone_gets_documentation_and_its_stubs_when_the_repository_asks()
    {
        var c = Copy("c");
        string Docs(string name, string shared, string set) => ConsumerWinsTests.Evaluate(Repo(c, name, "App.csproj", Net10 + shared, "", set), null, ["GenerateDocumentationFile"], "App.csproj")["GenerateDocumentationFile"].ToLowerInvariant();
        Assert.Equal(["false", "true", "true", "false"], [Docs("app", "", ""), Docs("packed", "<IsPackable>True</IsPackable>", ""), Docs("csproj", "", "<IsPackable>true</IsPackable>"), Docs("own", "<IsPackable>True</IsPackable><GenerateDocumentationFile>false</GenerateDocumentationFile>", "")]);
        Assert.Equal("false", ConsumerWinsTests.Evaluate(Repo(Copy("d", "feature Packaging.CsprojDocumentation off"), "csproj", "App.csproj", Net10, "", "<IsPackable>true</IsPackable>"), null, ["GenerateDocumentationFile"], "App.csproj")["GenerateDocumentationFile"].ToLowerInvariant());

        foreach (var scaffold in new[] { "", "True" })
        {
            var dir = Repo(c, "stubs" + scaffold, "App.csproj", Net10 + $"<IsPackable>True</IsPackable><PackageChangesFileEnabled>true</PackageChangesFileEnabled><NWB_ScaffoldPackageFiles>{scaffold}</NWB_ScaffoldPackageFiles>", "", "");
            foreach (var readme in Directory.GetFiles(dir, "README.md")) File.Delete(readme);
            ConsumerWinsTests.Run(dir, null, "msbuild", "App.csproj", "-nologo", "-t:_NWB_CheckProject", "-p:NWB_IsDevEnv=True");
            Assert.Equal((scaffold == "True", scaffold == "True"), (File.Exists(Path.Combine(dir, "package.readme.md")), File.Exists(Path.Combine(dir, "package.CHANGES.md"))));
        }
    }

    [Fact]
    public void DUP001_names_the_file_that_pins_and_the_file_of_the_SDK_once_per_pair()
    {
        var c = Copy("c");
        static string Pin(string id, string version) => $"<PackageVersion Include=\"{id}\" Version=\"{version}\" />";
        var dir = Repo(c, "pins", "App.csproj", Net10 + Microsoft, "", "", "", Pin("Mine.Too;\n Microsoft.EntityFrameworkCore ;Mine.Last", "9.0.1") + Pin("Microsoft.Extensions.Hosting", "9.0.2") + Pin("Mine", "1.0.0"));
        var central = Path.Combine(dir, "Directory.Packages.props");
        File.WriteAllText(central, File.ReadAllText(central).Replace("</Project>", "  <Import Project=\"build/../build/more.props\" />\n</Project>"));
        var more = Path.Combine(Directory.CreateDirectory(Path.Combine(dir, "build")).FullName, "more.props");
        File.WriteAllText(more, $"<Project>\n  <ItemGroup>{Pin("xunit.v3", "3.0.0")}</ItemGroup>\n</Project>\n");

        // The version of an item changes in a file that does not include it.
        File.WriteAllText(Path.Combine(dir, "Directory.Packages.Metadata.targets"), "<Project>\n  <ItemGroup><PackageVersion Update=\"Microsoft.Extensions.Hosting\" Version=\"9.0.9\" /></ItemGroup>\n</Project>\n");

        var lines = ConsumerWinsTests.Run(dir, null, "msbuild", "App.csproj", "-nologo", "-t:NWB_CheckImplicitPackageDuplicates").Output.ReplaceLineEndings("\n").Split('\n').Where(l => l.Contains("warning NWBDUP001:")).Distinct().ToList();
        Assert.Equal(3, lines.Count);
        const string Remark = "does not write these versions: a property or a <PackageVersion Update=\"...\" /> in another file sets them";
        foreach (var (file, pins, module, remark) in new[]
        {
            (central, "Microsoft.EntityFrameworkCore 9.0.1 (NWB_MicrosoftPackagesVersion),", "microsoft", false),
            (central, "Microsoft.Extensions.Hosting 9.0.9 (NWB_MicrosoftRuntimePackagesVersion),", "microsoft", true),
            (more, "xunit.v3 3.0.0 (NWB_PackageVersion_XunitV3),", "testing", false),
        })
        {
            var line = Assert.Single(lines, l => l.Contains($" pins {pins} and its versions win over those of "));
            // The file the line is about, for an editor, and the two paths of the text, each between spaces.
            var paths = Regex.Match(line, @"^\s*(?<at>.+?) ?: warning NWBDUP001: (?<pin>\S+) pins .* win over those of (?<sdk>\S+) in the SDK\.");
            Assert.True(paths.Success, line);
            Assert.Equal([file, file], [paths.Groups["at"].Value, paths.Groups["pin"].Value]);
            Assert.True(File.Exists(paths.Groups["pin"].Value), line);
            Assert.True(File.Exists(paths.Groups["sdk"].Value), line);
            Assert.EndsWith(module + ".targets", paths.Groups["sdk"].Value);
            Assert.DoesNotContain("..", paths.Groups["pin"].Value + paths.Groups["sdk"].Value);
            Assert.Equal((pins, remark), (pins, line.Contains(Remark)));
        }
    }
}
