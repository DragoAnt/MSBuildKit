using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Microsoft's rules behind one property, the rule files of the levels, and an analyzer package a level brings.</summary>
public sealed class AnalyzerTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Net10 = "<TargetFramework>net10.0</TargetFramework>";
    const string Strict = "<TreatWarningsAsErrors>true</TreatWarningsAsErrors><GenerateDocumentationFile>false</GenerateDocumentationFile><NWB_TestsImplicitReferences>False</NWB_TestsImplicitReferences>";

    /// <summary>CA1305 (recommended), CA1707 (recommended, a name with an underscore), CA1031 and CA1307 (all), and a type a code-style rule has a word on.</summary>
    const string Code = """
        namespace Probe;

        internal static class Program
        {
            private static string Text(int number) => number.ToString();

            private static void Main()
            {
                int number = "abc".Contains("bc") ? 1 : 0;
                try { System.Console.WriteLine(Text(number)); }
                catch (System.Exception) { return; }
            }
        }

        public static class Under_score;
        """;

    static string Rules(int level, params string[] rules) => $"is_global = true\nglobal_level = {level}\n" + string.Concat(rules.Select(r => $"dotnet_diagnostic.{r}\n"));

    string Copy(string name, params (string File, string Text)[] company)
    {
        var c = TestKit.Company(TestKit.Config(scratch, name, TestKit.Minimal), company);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    /// <summary>What a build of the code reports, and whether it passes.</summary>
    static string Built(string c, string name, string shared, string project = "App.csproj", string editorconfig = "", string properties = "", string code = Code)
    {
        var repo = RepositoryWinsTests.Repo(c, name, project, Net10 + Strict + shared, "", properties);
        File.WriteAllText(Path.Combine(repo, "Class1.cs"), code);
        File.WriteAllText(Path.Combine(repo, ".editorconfig"), "root = true\n" + editorconfig);
        var (exit, output) = ConsumerWinsTests.Run(repo, null, "build", project, "-nologo");
        return string.Join(" ", Regex.Matches(output, "(error|warning) ([A-Z]+[0-9]+)").Select(m => m.Value).Distinct().Order(StringComparer.Ordinal).Prepend(exit == 0 ? "passes" : "fails"));
    }

    static string Set(string value) => $"<NWB_MicrosoftRules>{value}</NWB_MicrosoftRules>";

    [Fact]
    public void Microsofts_rules_are_warnings_when_a_repository_asks_for_them_and_nothing_when_it_does_not()
    {
        var c = Copy("c");
        Assert.Equal("passes", Built(c, "none", ""));
        Assert.Equal("passes", Built(c, "off", Set("off")));
        Assert.Equal("passes warning CA1305 warning CA1707", Built(c, "recommended", Set("recommended")));
        Assert.Matches("^passes warning CA1031 .*warning CA1305 .*warning CA1307 .*warning CA1707", Built(c, "all", Set("All")));
        Assert.DoesNotContain("IDE", Built(c, "all", Set("All")));
        // .NET Standard has no analysis level of its own.
        Assert.Equal("passes warning CA1305 warning CA1707", Built(c, "standard", Set("recommended"), properties: "<TargetFramework>netstandard2.0</TargetFramework><NoWarn>NWBSHARED008</NoWarn>"));
        Assert.Equal("passes warning CA1305", Built(c, "tests", Set("recommended"), "App.TestsSuite.csproj"));
        Assert.Equal("fails error CA1305 error CA1707", Built(c, "strict", Set("recommended") + "<CodeAnalysisTreatWarningsAsErrors>true</CodeAnalysisTreatWarningsAsErrors>"));
        Assert.Equal("fails error NWBRULE001", Built(c, "unknown", Set("strict")));
        Assert.Equal("fails error CA1707 warning CA1305", Built(c, "tests-editor", Set("recommended"), "App.TestsSuite.csproj", "[*.cs]\ndotnet_diagnostic.CA1707.severity = error\n"));
    }

    /// <summary>A set adds warnings; it takes nothing from what the .NET SDK reports without one.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("off")]
    [InlineData("recommended")]
    [InlineData("all")]
    public void A_rule_that_is_on_without_a_set_stays_the_error_it_was(string set) =>
        Assert.Contains("error CA2200", Built(Copy("c"), "repo", Set(set), code: Code.Replace("return; }", "throw e; }").Replace("System.Exception)", "System.Exception e)")));

    [Fact]
    public void A_repository_that_says_nothing_gets_no_property_and_no_file()
    {
        var repo = ConsumerWinsTests.Repo(Copy("c"), "none", []);
        var said = ConsumerWinsTests.Evaluate(repo, null, ["AnalysisMode", "AnalysisModeStyle", "AnalysisLevel", "CodeAnalysisTreatWarningsAsErrors"]);
        Assert.Equal(["", "", "latest", ""], [said["AnalysisMode"], said["AnalysisModeStyle"], said["AnalysisLevel"].Replace("10.0", "latest"), said["CodeAnalysisTreatWarningsAsErrors"]]);
        Assert.DoesNotContain("microsoft-rules", ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-getItem:GlobalAnalyzerConfigFiles").Output);
    }

    [Fact]
    public void A_level_switches_the_rules_on_and_makes_one_an_error_and_the_repository_has_the_last_word()
    {
        var c = Copy("c", ("teams/payments.props", TestKit.Values(("NWB_MicrosoftRules", "recommended"))), ("teams/payments.globalconfig", Rules(30, "CA1305.severity = error")));
        const string Team = "<NWB_Team>payments</NWB_Team>";
        Assert.Equal("passes", Built(c, "other", ""));
        Assert.Equal("fails error CA1305 warning CA1707", Built(c, "team", Team));
        Assert.Equal("passes", Built(c, "off", Team + Set("off"), editorconfig: "[*.cs]\ndotnet_diagnostic.CA1305.severity = none\n"));
        Assert.Equal("passes warning CA1305", Built(c, "editor", Team, editorconfig: "[*.cs]\ndotnet_diagnostic.CA1305.severity = warning\ndotnet_diagnostic.CA1707.severity = none\n"));
    }

    static string Level(string? imports, params string[] rules) =>
        "<Project>\n" + string.Concat(rules.Select(r => $"  <ItemGroup>\n    <GlobalAnalyzerConfigFiles Include=\"$(MSBuildThisFileDirectory){r}\" />\n  </ItemGroup>\n")) + (imports == null ? "" : $"  <Import Project=\"$(MSBuildThisFileDirectory){imports}\" />\n") + "</Project>\n";

    [Fact]
    public void A_rule_goes_to_the_nearest_level_company_chapter_part_team()
    {
        var c = Copy("c",
            ("init.globalconfig", Rules(0, "CS0219.severity = error", "CS0168.severity = error", "CS0162.severity = error", "CS0164.severity = error")),
            ("chapters/shop.props", Level(null, "shop.globalconfig")), ("chapters/shop.globalconfig", Rules(10, "CS0168.severity = none", "CS0162.severity = none", "CS0164.severity = none")),
            ("chapters/shop.checkout.props", Level("shop.props", "shop.checkout.globalconfig")), ("chapters/shop.checkout.globalconfig", Rules(20, "CS0162.severity = warning", "CS0164.severity = none")),
            ("teams/payments.props", Level("../chapters/shop.checkout.props")), ("teams/payments.globalconfig", Rules(30, "CS0164.severity = warning")));
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_Team", "payments"), ("TreatWarningsAsErrors", "false")]);
        File.WriteAllText(Path.Combine(repo, "Class1.cs"), "namespace Probe;\n\npublic static class Class1\n{\n    public static int Get()\n    {\n        int assigned = 1;\n        int declared;\n        label:\n        return 1;\n        return 2;\n    }\n}\n");
        Assert.Equal("error CS0219 warning CS0162 warning CS0164", string.Join(" ", Regex.Matches(ConsumerWinsTests.Run(repo, null, "build", "Probe.csproj", "-nologo").Output, "(error|warning) CS[0-9]+").Select(m => m.Value).Distinct().Order(StringComparer.Ordinal)));
    }

    [Theory]
    [InlineData(1, 1, 3, "company/chapters/shop.globalconfig: its global_level 1 does not win over company/init.globalconfig; write 'global_level = 2'")]
    [InlineData(1, 3, 3, "company/teams/payments.globalconfig: its global_level 3 does not win over company/chapters/shop.globalconfig; write 'global_level = 4'")]
    [InlineData(1, 5, 3, "company/teams/payments.globalconfig: its global_level 3 does not win over company/chapters/shop.globalconfig; write 'global_level = 6'")]
    [InlineData(1, 2, 100, "company/teams/payments.globalconfig: its global_level 100 is not between 0 and 99")]
    [InlineData(-100, 2, 3, "company/init.globalconfig: its global_level -100 is not between 0 and 99")]
    public void Generate_refuses_a_level_that_does_not_win_over_the_one_above_it(int company, int chapter, int team, string reason)
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.globalconfig", Rules(company)), ("chapters/shop.props", Level(null, "shop.globalconfig")), ("chapters/shop.globalconfig", Rules(chapter)),
            ("teams/payments.props", Level("../chapters/shop.props")), ("teams/payments.globalconfig", Rules(team)), ("teams/web.props", Level("../chapters/shop.props")));
        var r = TestKit.DaSdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Single(r.Error.Split('\n'), l => l.Contains(reason, StringComparison.Ordinal));
    }

    [Fact]
    public void Generate_refuses_two_rule_files_on_one_level_and_one_nothing_reads()
    {
        TestKit.Result Of(string name, params (string File, string Text)[] files) => TestKit.DaSdk("generate", TestKit.Company(TestKit.Config(scratch, name, TestKit.Minimal), files));
        var two = Of("two", ("chapters/a.props", Level(null, "a.globalconfig")), ("chapters/a.globalconfig", Rules(10)), ("chapters/b.props", Level(null, "b.globalconfig")), ("chapters/b.globalconfig", Rules(10)),
            ("teams/payments.props", Level("../chapters/a.props").Replace("</Project>", "  <Import Project=\"$(MSBuildThisFileDirectory)../chapters/b.props\" />\n</Project>")));
        Assert.Contains("company/chapters/a.globalconfig and company/chapters/b.globalconfig: both have global_level 10 and the team payments loads both, so the compiler drops a rule that both set", two.Error);
        var unread = Of("unread", ("chapters/a.props", "<Project />\n"), ("chapters/a.globalconfig", Rules(10)));
        Assert.Contains("company/chapters/a.globalconfig: no file of company/ includes it, so no build reads it; add <GlobalAnalyzerConfigFiles Include=\"$(MSBuildThisFileDirectory)a.globalconfig\" /> to company/chapters/a.props", unread.Error);
        Assert.Contains("company/chapters/a.props: includes b.globalconfig, and there is no such file", Of("missing", ("chapters/a.props", Level(null, "b.globalconfig"))).Error);
        Assert.Contains("company/teams/a.targets: includes b.globalconfig too late: the compiler's targets have read the list before a .targets file of company/; move the line to a .props file", Of("late", ("teams/a.targets", Level(null, "b.globalconfig")), ("teams/b.globalconfig", Rules(10))).Error);
        Assert.Equal((1, 1, 1), (two.Code, unread.Code, Of("again", ("chapters/a.props", Level(null, "b.globalconfig"))).Code));
        // Teams that never meet may share a level.
        Assert.Equal(0, Of("apart", ("teams/payments.globalconfig", Rules(30)), ("teams/web.globalconfig", Rules(30))).Code);
    }

    /// <summary>The pattern of docs/how-tos/analyzers.md: a family file with the reference, and the version in the file of the level.</summary>
    [Fact]
    public void An_analyzer_package_of_a_team_has_its_own_version_and_reaches_no_consumer()
    {
        var family = Regex.Match(File.ReadAllText(Path.Combine(TestKit.Root, "docs/how-tos/analyzers.md")), @"```xml\n<!-- company/implicit-packages/shop-analyzers\.targets -->\n(.*?)```", RegexOptions.Singleline).Groups[1].Value.Replace("DASDK_", "NWB_").Replace("ACME_", "NWB_");
        Assert.Contains("PrivateAssets=\"all\"", family);
        var c = Copy("c", ("implicit-packages/shop-analyzers.targets", family), ("teams/payments.props", TestKit.Values(("NWB_ShopAnalyzersVersion", "1.4.0"))));
        var feed = scratch.Dir("feed");
        foreach (var version in new[] { "1.4.0", "2.0.0" })
        {
            using var zip = ZipFile.Open(Path.Combine(feed, $"Acme.Shop.Analyzers.{version}.nupkg"), ZipArchiveMode.Create);
            void Add(string path, string text) { using var w = new StreamWriter(zip.CreateEntry(path).Open()); w.Write(text); }
            Add("Acme.Shop.Analyzers.nuspec", $"<?xml version=\"1.0\"?><package><metadata><id>Acme.Shop.Analyzers</id><version>{version}</version><authors>a</authors><description>d</description></metadata></package>");
            zip.CreateEntryFromFile(typeof(AnalyzerTests).Assembly.Location, "analyzers/dotnet/cs/Acme.Shop.Analyzers.dll");
        }
        string Of(string name, string shared, string central = " ")
        {
            var repo = RepositoryWinsTests.Repo(c, name, "App.csproj", Net10 + "<NWB_RestrictPackageReferences>True</NWB_RestrictPackageReferences><IsPackable>true</IsPackable>" + shared, "", "", "", central);
            File.WriteAllText(Path.Combine(repo, "nuget.config"), $"<configuration><packageSources><clear /><add key=\"feed\" value=\"{feed}\" /></packageSources></configuration>");
            var env = new Dictionary<string, string> { ["NUGET_PACKAGES"] = Path.Combine(scratch.Path, "packages") };
            var restore = ConsumerWinsTests.Run(repo, env, "restore", "App.csproj", "-nologo");
            Assert.True(restore.Code == 0, restore.Output);
            var pack = ConsumerWinsTests.Run(repo, env, "msbuild", "App.csproj", "-nologo", "-t:Build;GenerateNuspec", "-p:ContinuePackingAfterGeneratingNuspec=false");
            Assert.DoesNotContain("Acme.Shop", string.Concat(Directory.EnumerateFiles(Path.Combine(repo, "obj"), "*.nuspec", SearchOption.AllDirectories).Select(File.ReadAllText).DefaultIfEmpty("Acme.Shop: no nuspec: " + pack.Output)));
            return Regex.Match(ConsumerWinsTests.Run(repo, env, "msbuild", "App.csproj", "-nologo", "-t:ResolvePackageAssets;ResolveLockFileAnalyzers", "-getItem:Analyzer").Output, @"acme\.shop\.analyzers[\\/]+([0-9.]+)[\\/]").Groups[1].Value;
        }
        const string Team = "<NWB_Team>payments</NWB_Team>";
        Assert.Equal(["", "1.4.0", "2.0.0", "", "2.0.0"], [Of("none", ""), Of("team", Team), Of("own", Team + "<NWB_ShopAnalyzersVersion>2.0.0</NWB_ShopAnalyzersVersion>"), Of("off", Team + "<NWB_ShopAnalyzersVersion>off</NWB_ShopAnalyzersVersion>"), Of("no-team", "<NWB_ShopAnalyzersVersion>2.0.0</NWB_ShopAnalyzersVersion>")]);
    }
}
