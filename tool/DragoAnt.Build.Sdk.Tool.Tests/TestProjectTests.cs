using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>What makes a project a test project, and the packages it gets.</summary>
public sealed class TestProjectTests : IDisposable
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
    [InlineData("")]
    [InlineData("<NWB_TestsSuitePackage>Acme.Suite</NWB_TestsSuitePackage>")]
    public void VSTest_gets_its_two_packages_once_with_their_versions(string suite)
    {
        var c = Copy();
        const string VSTest = Net10 + "<EnableMicrosoftTestingPlatform>False</EnableMicrosoftTestingPlatform>";
        string Pair(string name, string type, string shared, string items = "")
        {
            var o = ConsumerWinsTests.Run(RepositoryWinsTests.Repo(c, name, "App.Tests.csproj", VSTest + suite + shared, "", "", items), null, "msbuild", "App.Tests.csproj", "-nologo", "-getItem:" + type).Output;
            return string.Join(" ", System.Text.Json.Nodes.JsonNode.Parse(o[o.IndexOf('{')..])!["Items"]![type]!.AsArray().Select(i => $"{i!["Identity"]}={i["Version"]}").Where(i => i.StartsWith("Microsoft.NET.Test.Sdk", StringComparison.Ordinal) || i.StartsWith("xunit.runner", StringComparison.Ordinal)));
        }
        Assert.Matches(@"^Microsoft\.NET\.Test\.Sdk=[0-9.]+ xunit\.runner\.visualstudio=[0-9.]+$", Pair("plain", "PackageReference", ""));
        Assert.StartsWith("Microsoft.NET.Test.Sdk=17.0.0 xunit", Pair("own", "PackageReference", "", "<PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"17.0.0\" />"));
        Assert.StartsWith("Microsoft.NET.Test.Sdk=18.11.0 xunit", Pair("central", "PackageVersion", "<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally><NWB_PackageVersion_MicrosoftNetTestSdk>18.11.0</NWB_PackageVersion_MicrosoftNetTestSdk>"));
    }

    [Fact]
    public void The_name_makes_a_test_project_unless_the_repository_switches_that_off()
    {
        var c = Copy();
        string Of(string name, string project, string shared) => ConsumerWinsTests.Evaluate(RepositoryWinsTests.Repo(c, name, project + ".csproj", Net10 + shared, "", ""), null, ["IsTestsProject"], project + ".csproj")["IsTestsProject"];
        Assert.Equal(["True", "", "", "False"], [Of("on", "App.Tests", ""), Of("app", "App", ""), Of("off", "App.Tests", "<NWB_DisableTestsProjectAutoDetect>true</NWB_DisableTestsProjectAutoDetect>"), Of("own", "App.Tests", "<IsTestsProject>False</IsTestsProject>")]);
    }

    /// <summary>A package's build files, which come after the SDK's, say whether the project is an application of the test platform.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("<IsTestingPlatformApplication>false</IsTestingPlatformApplication>", "error NWBTEST042")]
    public void What_the_restored_packages_say_about_the_test_application_counts(string targets, string code)
    {
        var dir = RepositoryWinsTests.Repo(Copy(), "repo", "App.Tests.csproj", Net10, "", "");
        Directory.CreateDirectory(Path.Combine(dir, "obj"));
        File.WriteAllText(Path.Combine(dir, "obj", "App.Tests.csproj.nuget.g.props"), "<Project><PropertyGroup><IsTestingPlatformApplication Condition=\"'$(IsTestingPlatformApplication)'==''\">True</IsTestingPlatformApplication></PropertyGroup></Project>");
        File.WriteAllText(Path.Combine(dir, "obj", "App.Tests.csproj.nuget.g.targets"), $"<Project><PropertyGroup>{targets}</PropertyGroup></Project>");
        Assert.Equal(code, RepositoryWinsTests.Codes(dir, "App.Tests.csproj", "_NWB_CheckBuild"));
    }

    [Fact]
    public void Only_a_build_of_one_framework_is_checked_and_a_restore_passes()
    {
        var c = Copy();
        const string Suite = "<NWB_TestsSuitePackage>Acme.Suite</NWB_TestsSuitePackage>";
        var many = RepositoryWinsTests.Repo(c, "many", "App.Tests.csproj", "<TargetFrameworks>net10.0;net9.0</TargetFrameworks>" + Suite, "", "");
        Assert.Equal(("", "error NWBTEST042"), (RepositoryWinsTests.Codes(many, "App.Tests.csproj", "_NWB_CheckBuild"), RepositoryWinsTests.Codes(many, "App.Tests.csproj", "_NWB_CheckBuild", "-p:TargetFramework=net10.0")));
        var one = RepositoryWinsTests.Repo(c, "one", "App.Tests.csproj", Net10 + Suite + "<NWB_TestsImplicitReferences>False</NWB_TestsImplicitReferences>", "", "");
        Assert.Equal(("", "error NWBTEST042"), (RepositoryWinsTests.Codes(one, "App.Tests.csproj", "Restore"), RepositoryWinsTests.Codes(one, "App.Tests.csproj", "Build")));
    }

    [Fact]
    public void A_csproj_keeps_the_output_type_of_a_helper_library_and_a_condition_packs_a_test_project_with_a_warning()
    {
        var c = Copy();
        Assert.Equal("Exe", ConsumerWinsTests.Evaluate(RepositoryWinsTests.Repo(c, "lib", "App.Fixtures.csproj", Net10, "", "<OutputType>Exe</OutputType>"), null, ["OutputType"], "App.Fixtures.csproj")["OutputType"]);
        Assert.Equal("warning NWBOVR002", RepositoryWinsTests.Codes(RepositoryWinsTests.Repo(c, "packed", "App.Tests.csproj", Net10, "", "<IsPackable Condition=\"'1'=='1'\">true</IsPackable>"), "App.Tests.csproj", "_NWB_CheckProject"));
        var refuse = TestKit.Config(scratch, "r", [.. TestKit.Minimal, "tests-csproj-switch refuse"]);
        Assert.Equal(0, TestKit.DaSdk("generate", refuse).Code);
        const string Declared = "<IsTestsProject>True</IsTestsProject>";
        Assert.Equal(("", "error NWBTEST013"), (RepositoryWinsTests.Codes(RepositoryWinsTests.Repo(refuse, "named", "App.Tests.csproj", Net10, "", Declared), "App.Tests.csproj", "_NWB_CheckBuild", "-p:IsTestingPlatformApplication=true"),
            RepositoryWinsTests.Codes(RepositoryWinsTests.Repo(refuse, "other", "App.csproj", Net10, "", Declared), "App.csproj", "_NWB_CheckBuild", "-p:IsTestingPlatformApplication=true")));
    }
}
