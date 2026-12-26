namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>da-sdk test: one line per check, exit 1 on a failure, and the company's own test project with the package.</summary>
public sealed class TestCommandTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Copy = [.. TestKit.Minimal, "help-url https://docs.northwind.example/sdk/codes.html"];

    string Generated(string name, params (string File, string Text)[] company)
    {
        var c = TestKit.Company(TestKit.Config(scratch, name, Copy), company);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    const string Good = "<Project>\n  <Target Name=\"Ours\" BeforeTargets=\"CoreCompile\">\n    <!-- NWBOWN001: never. -->\n    "
        + "<Error Condition=\"false\" Code=\"NWBOWN001\" HelpLink=\"$(NWB_CodesHelpBaseUrl)#nwbown001\" File=\"$(MSBuildProjectFullPath)\" Text=\"It is wrong. Fix: run git status. Cannot be switched off. Docs: $(NWB_CodesHelpBaseUrl)#nwbown001\" />\n  </Target>\n</Project>\n";

    [Fact]
    public void A_good_copy_passes_and_its_test_project_gets_the_package()
    {
        var c = Generated("c", ("init.targets", Good));
        var tests = Path.Combine(Path.GetDirectoryName(c)!, "tests", "Own");
        Directory.CreateDirectory(tests);
        File.WriteAllText(Path.Combine(tests, "Own.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <OutputType>Exe</OutputType>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        File.WriteAllText(Path.Combine(tests, "Program.cs"), "var p = System.Environment.GetEnvironmentVariable(\"DA_SDK_PACKAGE\");\nSystem.Console.WriteLine(p);\nreturn System.IO.Path.IsPathRooted(p) && System.IO.File.Exists(p) && p.EndsWith(System.Environment.GetEnvironmentVariable(\"DA_SDK_VERSION\") + \".nupkg\") ? 0 : 7;\n");
        var r = TestKit.DaSdk("test", c);
        Assert.True(r.Code == 0, r.All);
        Assert.DoesNotContain("FAIL", r.Output);
        foreach (var line in new[] { "Sdk/ is what sdk.yml generates", "it packs", "every check has the one shape", "every code has its docs section", "a repository restores it; its modules run by default",
                     "it imports company/init.props, company/init.targets", "stops with NWBCORE003", "tests/Own/Own.csproj passes" })
            Assert.Matches($"(?m)^ok:   .*{System.Text.RegularExpressions.Regex.Escape(line)}", r.Output);
        Assert.False(Directory.Exists(Path.Combine(Path.GetDirectoryName(c)!, "dist")));

        File.WriteAllText(Path.Combine(tests, "Program.cs"), "System.Console.WriteLine(\"the reason\");\nreturn 1;\n");
        var bad = TestKit.DaSdk("test", c);
        Assert.Equal(1, bad.Code);
        Assert.Contains("FAIL: tests/Own/Own.csproj passes\n      the reason", bad.Output.Replace("\r\n", "\n"));
        Assert.Contains("1 check(s) failed", bad.Output);
    }

    static string Props(string properties, string items = "") => $"<Project>\n  <PropertyGroup>{properties}</PropertyGroup>\n  <ItemGroup>{items}</ItemGroup>\n</Project>\n";

    /// <summary>What a company adds is checked with no test of its own: a good company passes, and each line here that does not arrive is named.</summary>
    [Fact]
    public void What_company_holds_is_checked_by_convention()
    {
        const string Ban = "<NWB_RestrictPackageReference Include=\"Bad\" Type=\"Error\" Message=\"No.\" /><NWB_RestrictPackageReference Include=\"Old\" Type=\"Warning\" Message=\"No.\" />", Up = "<Import Project=\"$(MSBuildThisFileDirectory)../chapters/shop.props\" />\n</Project>";
        (string, string)[] good =
        [
            ("init.props", Props("<ManufacturerName>Northwind</ManufacturerName><LangVersion Condition=\"'$(LangVersion)'==''\">13</LangVersion><NoWarn>AB0001;$(NoWarn)</NoWarn>", Ban)),
            ("teams/web.props", Props("<PackageTags>$(PackageTags);team:web</PackageTags><LangVersion Condition=\"'$(LangVersion)'==''\">12</LangVersion>").Replace("</Project>", Up)),
            ("chapters/shop.props", Props("<PackageTags>$(PackageTags);shop</PackageTags><LangVersion Condition=\"'$(LangVersion)'==''\">11</LangVersion>")),
            ("implicit-packages/platform.targets", Props("", "<PackageVersion Include=\"Northwind.A;Northwind.B\" Version=\"$(PlatformVersion)\" VersionProperty=\"PlatformVersion\" />")),
        ];
        var c = Generated("good", good);
        var r = TestKit.DaSdk("test", c);
        Assert.True(r.Code == 0, r.All);
        foreach (var line in new[] { "a repository has the values of company/init.props", "a repository of each team loads it, with the values its files write (web)", "every chapter belongs to a team", "each package list is on with its version and off without (PlatformVersion)",
                     "a reference to each banned package is reported (Bad, Old)", "no package is in two lists", "no value of company/init.props is written in Sdk/", "a pipeline's package names its owner, repository, branch and commit" })
            Assert.Contains("ok:   " + line, r.Output);

        var bad = Generated("bad", [.. good, ("chapters/lost.props", "<Project />\n"), ("implicit-packages/more.targets", Props("", "<PackageVersion Include=\"northwind.a\" Version=\"$(MoreVersion)\" VersionProperty=\"MoreVersion\" /><PackageVersion Include=\"Northwind.C\" Version=\"3.0.0\" VersionProperty=\"MoreVersion\" />")),
            ("init.targets", Props("<LangVersion>10</LangVersion><PackageTags>$(PackageTags.Replace('shop', ''))</PackageTags><Authors>Someone</Authors><RepositoryCommit>0</RepositoryCommit><NWB_SkipErrors>NWBRES001</NWB_SkipErrors>"))]);
        File.AppendAllText(Path.Combine(TestKit.Gen(bad), "Sdk.targets"), "<!-- AB0001 of Northwind -->\n");
        r = TestKit.DaSdk("test", bad);
        Assert.Equal(1, r.Code);
        foreach (var line in new[] { "LangVersion is '10', without the '13' of company/init.props", "LangVersion is '10', without the '12' of company/teams/web.props", "without the 'shop' of company/chapters/shop.props", "company/chapters/lost.props: no team's file imports it",
                     "Northwind.A: company/implicit-packages/more.targets and company/implicit-packages/platform.targets", "Northwind.C has a version with MoreVersion=off", "Bad: no error NWBRES001",
                     "no <authors>Northwind</authors> in the nuspec", "Sdk/Sdk.targets: 'Northwind', the ManufacturerName of company/init.props" })
            Assert.Contains(line, r.Output, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Old: no warning", r.Output);
    }

    [Fact]
    public void A_package_of_another_state_and_an_edited_copy_fail()
    {
        var c = Generated("c", ("init.targets", Good));
        var package = TestKit.DaSdk("pack", c, "1.2.3").Output.Trim();
        File.AppendAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "init.targets"), "<!-- later -->\n");
        File.AppendAllText(Path.Combine(TestKit.Gen(c), "Sdk.props"), "<!-- edit -->\n");
        var r = TestKit.DaSdk("test", c, "--package", package);
        Assert.Equal(1, r.Code);
        Assert.Contains("FAIL: Sdk/ is what sdk.yml generates", r.Output);
        Assert.Contains("FAIL: it holds Sdk/ and the company's files, byte for byte", r.Output);
        Assert.Contains("company/init.targets", r.Output);
        Assert.DoesNotContain("it packs", r.Output);
        Assert.Equal(1, TestKit.DaSdk("test", c, "--package", "none.nupkg").Code);
    }

    [Theory]
    [InlineData("Code=\"NWBOWN001\"", "Code=\"OWN1\"", "the code is NWB<AREA><nnn>")]
    [InlineData(" Fix: run git status.", "", "no \" Fix: \"")]
    [InlineData("run git status", "mend it", "the fix shows no line to write")]
    [InlineData(" Cannot be switched off.", "", "an error says either")]
    [InlineData("HelpLink=\"$(NWB_CodesHelpBaseUrl)#nwbown001\"", "", "the HelpLink does not end with the code")]
    [InlineData(" Docs: $(NWB_CodesHelpBaseUrl)#nwbown001\"", "\"", "the text does not end with \"Docs: \"")]
    [InlineData(" File=\"$(MSBuildProjectFullPath)\"", "", "no File")]
    [InlineData("It is wrong", "It is $(NoWarn)", "write %24(...)")]
    [InlineData("It is wrong", "It is\nwrong", "the text spans lines")]
    [InlineData("<!-- NWBOWN001: never. -->", "", "no comment \"NWBOWN001: <when it fires>\" above it")]
    [InlineData("<Error Condition", "<Warning Condition", "a warning says \"Silence: \"")]
    public void A_check_of_the_company_out_of_shape_is_named(string from, string to, string problem)
    {
        Assert.Contains(from, Good);
        var c = Generated("c", ("init.targets", Good.Replace(from, to)));
        Assert.Contains(Shape.Problems(Config.Load(c)), p => p.StartsWith("company/init.targets", StringComparison.Ordinal) && p.Contains(problem));
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "init.targets"), Good);
        Assert.Empty(Shape.Problems(Config.Load(c)));
    }
}
