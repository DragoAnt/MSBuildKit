using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The files of company/ the SDK knows by name: init.* for every repository, teams/&lt;team&gt;.* for those that name the team.</summary>
public sealed class CompanyFilesTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Copy(string name, params (string File, string Text)[] company)
    {
        var c = TestKit.Company(TestKit.Config(scratch, name, TestKit.Minimal), company);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static string Trace(string file) => $"<Project>\n  <PropertyGroup>\n    <Trace>$(Trace) {file}</Trace>\n  </PropertyGroup>\n</Project>\n";

    static string Eval(string repo, string name, string project = "Probe.csproj") => ConsumerWinsTests.Evaluate(repo, null, [name], project)[name];

    static string Validate(string repo, params string[] args) => ConsumerWinsTests.Run(repo, null, ["msbuild", "Probe.csproj", "-nologo", "-t:_NWB_ValidateTeam", .. args]).Output;

    [Fact]
    public void Each_file_is_imported_the_teams_before_the_companys()
    {
        var c = Copy("c", ("init.props", Trace("init.props")), ("init.targets", Trace("init.targets")), ("teams/payments.props", Trace("payments.props")), ("teams/payments.targets", Trace("payments.targets")),
            ("teams/web.targets", Trace("web.targets")), ("teams/ops.props", Trace("ops.props")));
        string Of(string team) => Eval(ConsumerWinsTests.Repo(c, "repo-" + team, team.Length > 0 ? [("NWB_Team", team)] : []), "Trace").Trim();
        Assert.Equal("init.props init.targets", Of(""));
        Assert.Equal("payments.props init.props payments.targets init.targets", Of("payments"));
        Assert.Equal("init.props web.targets init.targets", Of("web"));
        Assert.Equal("ops.props init.props init.targets", Of("ops"));
    }

    [Fact]
    public void The_first_that_sets_a_value_wins_repository_team_company_SDK()
    {
        var c = Copy("c", ("init.props", TestKit.Values(("A", "company"), ("B", "company"), ("C", "company"), ("LangVersion", "13"), ("Nullable", "disable"))),
            ("teams/payments.props", TestKit.Values(("A", "team"), ("B", "team"), ("LangVersion", "12"))));
        string[] names = ["A", "B", "C", "LangVersion", "Nullable", "ImplicitUsings"];
        string[] Of(string name, params (string, string)[] set)
        {
            var got = ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(c, name, set), null, names);
            return [.. names.Select(n => got[n])];
        }
        Assert.Equal(["repository", "team", "company", "12", "disable", "enable"], Of("team", ("NWB_Team", "payments"), ("A", "repository")));
        Assert.Equal(["repository", "company", "company", "13", "disable", "enable"], Of("none", ("A", "repository")));
    }

    [Fact]
    public void Lists_of_the_team_and_the_company_add_up()
    {
        static string Lists(string code, string package) => $"<Project>\n  <PropertyGroup>\n    <NoWarn>{code};$(NoWarn)</NoWarn>\n  </PropertyGroup>\n  <ItemGroup>\n    <NWB_RestrictPackageReference Include=\"{package}\" Type=\"Error\" Message=\"No.\" />\n  </ItemGroup>\n</Project>\n";
        var c = Copy("c", ("init.props", Lists("AA0001", "Bad.Company")), ("teams/payments.props", Lists("AA0002", "Bad.Team")));
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_Team", "payments")]);
        var warn = Eval(repo, "NoWarn");
        Assert.Contains("AA0001", warn);
        Assert.Contains("AA0002", warn);
        var bans = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-getItem:NWB_RestrictPackageReference").Output;
        Assert.Contains("Bad.Company", bans);
        Assert.Contains("Bad.Team", bans);
    }

    [Fact]
    public void A_team_adds_its_tags_to_the_companys_and_a_project_keeps_its_own()
    {
        var c = Copy("c", ("init.props", TestKit.Values(("NWB_DefaultPackageTags", "portal"), ("IsPackable", "true"))), ("teams/payments.props", TestKit.Values(("NWB_TeamPackageTags", "team:pay;money"))));
        Assert.Equal("portal", Eval(ConsumerWinsTests.Repo(c, "none", []), "PackageTags"));
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_Team", "payments")]);
        Assert.Equal("portal;team:pay;money", Eval(repo, "PackageTags"));
        Assert.Equal("portal;mine", Eval(ConsumerWinsTests.Repo(c, "other", [("NWB_Team", "payments"), ("NWB_TeamPackageTags", "mine")]), "PackageTags"));
        Assert.Equal("own", Eval(ConsumerWinsTests.Repo(c, "own", [("NWB_Team", "payments")], "    <PackageTags>own</PackageTags>\n"), "PackageTags"));
        var packed = ConsumerWinsTests.Run(repo, null, "pack", "Probe.csproj", "-nologo", "-p:GenerateNuspec=true", "-p:NuspecOutputPath=" + Path.Combine(repo, "spec") + Path.DirectorySeparatorChar);
        Assert.True(packed.Code == 0, packed.Output);
        Assert.Contains("<tags>portal team:pay money</tags>", File.ReadAllText(Directory.EnumerateFiles(Path.Combine(repo, "spec"), "*.nuspec").Single(f => !f.Contains(".symbols."))));
    }

    /// <summary>A level between team and company is an import at the end of the file below it: what the lower file set stays.</summary>
    [Fact]
    public void A_level_between_team_and_company_is_an_import_at_the_end_of_the_teams_file()
    {
        static string Level(string name, string import, params (string, string)[] values) => TestKit.Values(values).Replace("</Project>", $"  <PropertyGroup>\n    <NWB_TeamPackageTags>{name};$(NWB_TeamPackageTags)</NWB_TeamPackageTags>\n  </PropertyGroup>\n{import}</Project>");
        static string Up(string file) => $"  <Import Project=\"$(MSBuildThisFileDirectory)../{file}\" />\n";
        var c = Copy("c", ("init.props", TestKit.Values(("A", "company"), ("B", "company"), ("C", "company"), ("D", "company"), ("NWB_DefaultPackageTags", "nw"), ("IsPackable", "true"))),
            ("teams/payments.props", TestKit.Values(("A", "team"), ("NWB_TeamPackageTags", "team")).Replace("</Project>", Up("groups/money.props") + "</Project>")),
            ("groups/money.props", Level("group", Up("chapters/shop.props"), ("A", "group"), ("B", "group"))),
            ("chapters/shop.props", Level("chapter", "", ("A", "chapter"), ("B", "chapter"), ("C", "chapter"))));
        string[] names = ["A", "B", "C", "D", "PackageTags"];
        var got = ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(c, "repo", [("NWB_Team", "payments")]), null, names);
        Assert.Equal(["team", "group", "chapter", "company", "nw;chapter;group;team"], names.Select(n => got[n]));
        Assert.Equal("repository", Eval(ConsumerWinsTests.Repo(c, "own", [("NWB_Team", "payments"), ("B", "repository")]), "B"));
        Assert.Contains("its teams: payments.", Validate(ConsumerWinsTests.Repo(c, "group", [("NWB_Team", "money")])));
    }

    [Theory]
    [InlineData("Payments")]
    [InlineData("PAYMENTS")]
    public void The_name_of_a_team_is_read_in_any_case(string team)
    {
        // The files are lower case and so is the path the SDK builds, which a case-sensitive file system needs.
        var c = Copy("c", ("teams/payments.props", TestKit.Values(("FromTeam", "yes"))));
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_Team", team)]);
        Assert.Equal("yes", Eval(repo, "FromTeam"));
        Assert.EndsWith("/company/teams/payments", Config.Normal(Eval(repo, "_NWB_TeamFile")));
        Assert.DoesNotContain("NWBTEAM001", Validate(repo));
    }

    [Theory]
    [InlineData("nobody")]
    [InlineData("../init")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a%5cb")]
    [InlineData("pay ments")]
    [InlineData("pay'ments")]
    [InlineData("payments,web")]
    [InlineData("payments%3bweb")]
    [InlineData("*")]
    public void A_name_that_is_no_team_stops_the_build_and_loads_nothing(string team)
    {
        var c = Copy("c", ("init.props", TestKit.Values(("A", "company"))), ("teams/payments.props", TestKit.Values(("A", "team"))), ("teams/web.targets", "<Project />\n"), ("teams/web.globalconfig", "is_global = true\n"));
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_Team", team)]);
        var output = Validate(repo);
        Assert.Matches("error NWBTEAM001: NWB_Team='.+' loads no team of Northwind.Build.Sdk; its teams: payments, web\\. Fix: ", output);
        Assert.Equal("company", Eval(repo, "A"));
        Assert.Equal("", Eval(repo, "_NWB_LoadedTeam"));
        Assert.NotEqual(0, ConsumerWinsTests.Run(repo, null, "restore", "Probe.csproj", "-nologo").Code);
    }

    [Fact]
    public void A_team_set_too_late_or_in_an_SDK_without_teams_is_named_and_none_is_silent()
    {
        var c = Copy("c", ("teams/payments.props", "<Project />\n"));
        Assert.DoesNotContain("NWBTEAM001", Validate(ConsumerWinsTests.Repo(c, "none", [])));
        Assert.Contains("error NWBTEAM001", Validate(ConsumerWinsTests.Repo(c, "late", [], "    <NWB_Team>payments</NWB_Team>\n")));
        Assert.Contains("its teams: none.", Validate(ConsumerWinsTests.Repo(Copy("d"), "repo", [("NWB_Team", "payments")])));
    }

    [Fact]
    public void Rule_severities_go_company_team_editorconfig_each_over_the_one_before()
    {
        static string Rules(int level, params string[] rules) => $"is_global = true\nglobal_level = {level}\n" + string.Concat(rules.Select(r => $"dotnet_diagnostic.{r}\n"));
        var c = Copy("c", ("init.globalconfig", Rules(1, "CS0219.severity = error", "CS0168.severity = error", "CS0162.severity = error")),
            ("teams/payments.globalconfig", Rules(2, "CS0168.severity = none", "CS0162.severity = none")));
        string Built(string name, string team, string editorconfig = "")
        {
            var repo = ConsumerWinsTests.Repo(c, name, [("NWB_Team", team), ("TreatWarningsAsErrors", "false")]);
            File.WriteAllText(Path.Combine(repo, "Class1.cs"), "namespace Probe;\n\npublic static class Class1\n{\n    public static int Get()\n    {\n        int assigned = 1;\n        int declared;\n        return 1;\n        return 2;\n    }\n}\n");
            File.WriteAllText(Path.Combine(repo, ".editorconfig"), "root = true\n" + editorconfig);
            return string.Join(" ", Regex.Matches(ConsumerWinsTests.Run(repo, null, "build", "Probe.csproj", "-nologo").Output, "(error|warning) (CS0219|CS0168|CS0162)").Select(m => m.Value).Distinct().Order());
        }
        Assert.Equal("error CS0162 error CS0168 error CS0219", Built("company", ""));
        Assert.Equal("error CS0219", Built("team", "payments"));
        Assert.Equal("error CS0162 warning CS0219", Built("editor", "payments", "[*.cs]\ndotnet_diagnostic.CS0219.severity = warning\ndotnet_diagnostic.CS0162.severity = error\n"));
        var items = ConsumerWinsTests.Run(ConsumerWinsTests.Repo(c, "fs", [("NWB_Team", "payments")]), null, "msbuild", "Probe.csproj", "-nologo", "-getItem:GlobalAnalyzerConfigFiles", "-p:MSBuildProjectExtension=.fsproj").Output;
        Assert.DoesNotContain("company", items);
    }

    [Theory]
    [InlineData("teams/Payments.props", "<Project />\n", "company/teams/Payments.props: rename it to payments.props: the SDK looks for a team's files in lower case")]
    [InlineData("teams/payments.Targets", "<Project />\n", "company/teams/payments.Targets: rename it to payments.targets")]
    [InlineData("teams/pay ments.targets", "<Project />\n", "company/teams/pay ments.targets: name it with letters, digits and . _ - only")]
    [InlineData("teams/payments.globalconfig", "is_global = true\nglobal_level = 1\n", "company/teams/payments.globalconfig: its global_level 1 does not win over company/init.globalconfig; write 'global_level = 2'")]
    [InlineData("teams/payments.globalconfig", "global_level = 2\n", "company/teams/payments.globalconfig: no line 'is_global = true'")]
    [InlineData("teams/payments.targets", "<Project>\n  <Target Name=\"RenderVersionFromTemplate\" />\n</Project>\n", "redefines the SDK's target RenderVersionFromTemplate")]
    public void Generate_refuses_a_team_file_that_would_not_work(string file, string text, string reason)
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.globalconfig", "is_global = true\nglobal_level = 1\n"), (file, text));
        var r = TestKit.DaSdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains(reason, r.Error);
    }

    [Fact]
    public void A_check_of_one_team_leaves_the_SDKs_in_place()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("teams/payments.targets", "<Project>\n  <Target Name=\"Ours\">\n    <Error Code=\"NWBVER002\" Text=\"x\" />\n  </Target>\n</Project>\n"));
        var r = TestKit.DaSdk("generate", c);
        Assert.Equal(0, r.Code);
        Assert.Contains("NWBVER002: company/teams/payments.targets raises it too, but only one team loads that file: the SDK's check stays", r.Output);
    }
}
