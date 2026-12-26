namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>What the props phase takes from the csproj's text: known before the packages' props, the rest of Directory.Build.props and the csproj's body.</summary>
public sealed class CsprojTextTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Repo(string name, string shared, string seen, params string[] keys)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. keys]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        var props = Path.Combine(repo, "Directory.Build.props");
        File.WriteAllText(props, File.ReadAllText(props).Replace("<PropertyGroup>\n", $"<PropertyGroup>\n    {shared}\n")
            .Replace("</Project>", $"  <PropertyGroup>\n    <Seen>{seen}</Seen>\n  </PropertyGroup>\n</Project>"));
        return repo;
    }

    static string Project(string repo, string name, string body)
    {
        File.WriteAllText(Path.Combine(repo, name), $"<Project Sdk=\"Microsoft.NET.Sdk\">\n{body}\n</Project>\n");
        return name;
    }

    [Fact]
    public void A_csprojs_own_frameworks_and_test_switches_count_before_the_files_that_read_them()
    {
        var repo = Repo("one", "<TargetFramework>net10.0</TargetFramework>", "$(TargetFramework)|$(IsTestsProject)|$(IsTestsLibProject)|$(OutputType)");
        var multi = Project(repo, "Multi.csproj", "  <PropertyGroup>\n    <TargetFrameworks>net8.0;net10.0</TargetFrameworks>\n  </PropertyGroup>");
        Directory.CreateDirectory(Path.Combine(repo, "obj"));
        File.WriteAllText(Path.Combine(repo, "obj", "Multi.csproj.nuget.g.props"),
            "<Project>\n  <PropertyGroup Condition=\"'$(TargetFramework)'=='net10.0'\">\n    <PackageProps>imported</PackageProps>\n  </PropertyGroup>\n</Project>\n");
        var m = ConsumerWinsTests.Evaluate(repo, null, ["Seen", "PackageProps", "IsCrossTargetingBuild"], multi);
        Assert.Equal(["|||", "", "true"], [m["Seen"], m["PackageProps"], m["IsCrossTargetingBuild"]]);

        var lib = Project(repo, "Shared.Tests.csproj", "  <PropertyGroup>\n    <IsTestsLibProject>True</IsTestsLibProject>\n  </PropertyGroup>");
        var l = ConsumerWinsTests.Evaluate(repo, null, ["Seen", "OutputType", "UseMicrosoftTestingPlatformRunner"], lib);
        Assert.Equal(["net10.0|True|True|", "Library", ""], [l["Seen"], l["OutputType"], l["UseMicrosoftTestingPlatformRunner"]]);

        var test = Project(repo, "Checks.csproj", "  <PropertyGroup>\n    <IsTestsProject>True</IsTestsProject>\n  </PropertyGroup>");
        Assert.Equal("net10.0|True||Exe", ConsumerWinsTests.Evaluate(repo, null, ["Seen"], test)["Seen"]);

        var many = Repo("many", "<TargetFrameworks>net8.0;net10.0</TargetFrameworks>", "$(TargetFrameworks)");
        Assert.Equal("", ConsumerWinsTests.Evaluate(many, new Dictionary<string, string> { ["TargetFramework"] = "net10.0" }, ["TargetFrameworks"])["TargetFrameworks"]);
    }

    [Fact]
    public void An_XML_comment_of_the_csproj_declares_nothing()
    {
        var repo = Repo("c", "", "", "module Roslyn on");
        var analyzer = Project(repo, "My.Analyzers.csproj", "  <!-- $(CodeFixerCommonPropsPath) is the sibling's; <IsTestsProject>True</IsTestsProject> -->\n  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />");
        var a = ConsumerWinsTests.Evaluate(repo, null, ["IsCodeAnalyzer", "IsCodeFixer", "IsPackable", "IsTestsProject"], analyzer);
        Assert.Equal(["True", "", "True", ""], [a["IsCodeAnalyzer"], a["IsCodeFixer"], a["IsPackable"], a["IsTestsProject"]]);

        const string both = "    <TargetFramework>net10.0</TargetFramework>\n    {0}<TargetFrameworks>net8.0;net10.0</TargetFrameworks>{1}\n";
        string Audit(string name, string open, string close) => ConsumerWinsTests.Run(repo, null, "msbuild",
            Project(repo, name, "  <PropertyGroup>\n" + string.Format(both, open, close) + "  </PropertyGroup>"), "-nologo", "-t:SharedPropertiesProjectAudit").Output;
        Assert.Contains("error NWBSHARED010", Audit("Both.csproj", "", ""));
        Assert.DoesNotContain("SHARED010", Audit("Commented.csproj", "<!-- ", " -->"));
    }
}
