namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>da-sdk-gen test: one line per check, exit 1 on a failure, and the company's own test project with the package.</summary>
public sealed class TestCommandTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Copy = [.. TestKit.Minimal, "help-url https://docs.northwind.example/sdk/codes.html"];

    string Generated(string name, params (string File, string Text)[] company)
    {
        var c = TestKit.Company(TestKit.Config(scratch, name, Copy), company);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    const string Good = "<Project>\n  <Target Name=\"Ours\" BeforeTargets=\"CoreCompile\">\n    <!-- NWBOWN001: never. -->\n    "
        + "<Error Condition=\"false\" Code=\"NWBOWN001\" HelpLink=\"$(NWB_CodesHelpBaseUrl)#nwbown001\" File=\"$(MSBuildProjectFullPath)\" Text=\"It is wrong. Fix: run git status. Cannot be switched off. Docs: $(NWB_CodesHelpBaseUrl)#nwbown001\" />\n  </Target>\n</Project>\n";

    [Fact]
    public void A_good_copy_passes_and_its_test_project_gets_the_package()
    {
        var c = Generated("c", ("after-sdk.targets", Good));
        var tests = Path.Combine(Path.GetDirectoryName(c)!, "tests", "Own");
        Directory.CreateDirectory(tests);
        File.WriteAllText(Path.Combine(tests, "Own.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <OutputType>Exe</OutputType>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        File.WriteAllText(Path.Combine(tests, "Program.cs"), "var p = System.Environment.GetEnvironmentVariable(\"DA_SDK_PACKAGE\");\nSystem.Console.WriteLine(p);\nreturn System.IO.Path.IsPathRooted(p) && System.IO.File.Exists(p) && p.EndsWith(System.Environment.GetEnvironmentVariable(\"DA_SDK_VERSION\") + \".nupkg\") ? 0 : 7;\n");
        var r = TestKit.Dasdk("test", c);
        Assert.True(r.Code == 0, r.All);
        Assert.DoesNotContain("FAIL", r.Output);
        foreach (var line in new[] { "gen/ is what sdk.yml generates", "it packs", "every check has the one shape", "every code has its docs section", "a repository restores it and gets each module's default",
                     "it imports company/after-sdk.targets", "stops with NWBCORE003", "tests/Own/Own.csproj passes" })
            Assert.Matches($"(?m)^ok:   .*{System.Text.RegularExpressions.Regex.Escape(line)}", r.Output);
        Assert.False(Directory.Exists(Path.Combine(Path.GetDirectoryName(c)!, "dist")));

        File.WriteAllText(Path.Combine(tests, "Program.cs"), "System.Console.WriteLine(\"the reason\");\nreturn 1;\n");
        var bad = TestKit.Dasdk("test", c);
        Assert.Equal(1, bad.Code);
        Assert.Contains("FAIL: tests/Own/Own.csproj passes\n      the reason", bad.Output.Replace("\r\n", "\n"));
        Assert.Contains("1 check(s) failed", bad.Output);
    }

    [Fact]
    public void A_package_of_another_state_and_an_edited_copy_fail()
    {
        var c = Generated("c", ("after-sdk.targets", Good));
        var package = TestKit.Dasdk("pack", c, "1.2.3").Output.Trim();
        File.AppendAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "after-sdk.targets"), "<!-- later -->\n");
        File.AppendAllText(Path.Combine(TestKit.Gen(c), "Sdk.props"), "<!-- edit -->\n");
        var r = TestKit.Dasdk("test", c, "--package", package);
        Assert.Equal(1, r.Code);
        Assert.Contains("FAIL: gen/ is what sdk.yml generates", r.Output);
        Assert.Contains("FAIL: it holds gen/ and the company's files, byte for byte", r.Output);
        Assert.Contains("Sdk/custom/company/after-sdk.targets", r.Output);
        Assert.DoesNotContain("it packs", r.Output);
        Assert.Equal(1, TestKit.Dasdk("test", c, "--package", "none.nupkg").Code);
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
        var c = Generated("c", ("after-sdk.targets", Good.Replace(from, to)));
        Assert.Contains(Shape.Problems(Config.Load(c)), p => p.StartsWith("company/after-sdk.targets", StringComparison.Ordinal) && p.Contains(problem));
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "after-sdk.targets"), Good);
        Assert.Empty(Shape.Problems(Config.Load(c)));
    }
}
