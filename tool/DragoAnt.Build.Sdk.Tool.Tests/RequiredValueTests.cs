using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>What somebody has to have given: a strategy the version engine knows, on every machine; an owner, an address and more, where a package is published.</summary>
public sealed class RequiredValueTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly Dictionary<string, string> Ci = new() { ["GITLAB_CI"] = "true", ["CI_PIPELINE_ID"] = "777", ["CI_PIPELINE_IID"] = "7", ["CI_COMMIT_REF_NAME"] = "main" };

    string Copy(string values, params string[] extra)
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", [.. TestKit.Minimal, .. extra]), ("init.props", $"<Project>\n  <PropertyGroup Condition=\"'$(Owned)'=='true'\">\n    <ManufacturerName>Northwind</ManufacturerName>\n  </PropertyGroup>\n  <PropertyGroup>{values}</PropertyGroup>\n</Project>\n"),
            ("teams/pay.props", "<Project />\n"), ("teams/web.targets", "<Project />\n"));
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static string Pack(string repo, Dictionary<string, string>? env, string code)
    {
        var output = ConsumerWinsTests.Run(repo, env, "pack", "Probe.csproj", "-nologo", "-p:EnablePackageValidation=false").Output;
        return string.Join("; ", Regex.Matches(output, $"(error|warning) NWB{code}: Probe is packed without (.*?)\\. Fix: ").Select(m => m.Groups[1].Value + " " + m.Groups[2].Value).Distinct());
    }

    [Fact]
    public void An_unknown_version_strategy_stops_on_every_machine()
    {
        var c = Copy("");
        string Of(string name, string strategy, Dictionary<string, string>? env) =>
            Regex.Match(ConsumerWinsTests.Run(ConsumerWinsTests.Repo(c, name, [("NWB_VersionStrategy", strategy)]), env, "msbuild", "Probe.csproj", "-nologo", "-t:CollectPackageReferences").Output, "error NWBVER012: (.*?)\\. Fix").Groups[1].Value;
        const string Said = "NWB_VersionStrategy='SemVar' is no version strategy; the strategies: ReleaseTag, SemVer, SemVer4, DateBased, VersionTag, Manual, DevEnv";
        Assert.Equal((Said, Said), (Of("local", "SemVar", null), Of("ci", "SemVar", Ci)));
        foreach (var known in new[] { "ReleaseTag", "semver", "SemVer4", "DateBased", "VersionTag", "Manual", "DevEnv" }) Assert.Equal((known, ""), (known, Of(known, known, null)));
    }

    const string Owner = "an owner (ManufacturerName or Authors)", Address = "a repository or project URL (RepositoryUrl or PackageProjectUrl)", Team = "a team (NWB_Team, one of: pay, web)";

    [Fact]
    public void A_package_needs_an_owner_an_address_and_where_the_company_says_so_a_team()
    {
        var c = Copy("<NWB_TeamRequired>true</NWB_TeamRequired>");
        (string Name, (string, string)[] Set, Dictionary<string, string>? Env, string Missing)[] cases =
        [
            ("all", [], Ci, $"error {Owner}, {Address}, {Team}"),
            ("developer", [], null, ""),
            ("manufacturer", [("ManufacturerName", "Jane"), ("NWB_Team", "Web")], Ci, $"error {Address}"),
            ("authors", [("Authors", "Jane"), ("PackageProjectUrl", "https://jane.example"), ("NWB_Team", "pay")], Ci, ""),
            ("deferred", [("Authors", "Jane"), ("NWB_DeferredVersion", "true"), ("NWB_DeferredVersionMode", "version-prefix")], null, $"error {Team}"),
            ("pipeline", [("Authors", "Jane")], new(Ci) { ["CI_PROJECT_URL"] = "https://git.example/repo" }, $"error {Team}"),
        ];
        foreach (var (name, set, env, missing) in cases)
            Assert.Equal((name, missing), (name, Pack(ConsumerWinsTests.Repo(c, name, [("IsPackable", "True"), .. set]), env, "PACK001")));
        // The fix has the lines that are missing, no other.
        var fix = ConsumerWinsTests.Run(ConsumerWinsTests.Repo(c, "fix", [("IsPackable", "True"), ("Authors", "Jane"), ("NWB_Team", "pay")]), Ci, "pack", "Probe.csproj", "-nologo", "-p:EnablePackageValidation=false").Output;
        Assert.Contains("Fix: Set above the Sdk.props import in Directory.Build.props: <RepositoryUrl>https://example.com/repo</RepositoryUrl>. Cannot", fix);
        // Nothing is asked of a project that is not packed.
        var app = ConsumerWinsTests.Run(ConsumerWinsTests.Repo(c, "app", []), Ci, "build", "Probe.csproj", "-nologo");
        Assert.True(app.Code == 0, app.Output);
    }

    [Theory]
    [InlineData("a licence (PackageLicenseExpression or PackageLicenseFile), a description of its own (Description)")]
    [InlineData("a description of its own (Description)", "feature Packaging.LicenseCheck off")]
    [InlineData("a licence (PackageLicenseExpression or PackageLicenseFile)", "feature Packaging.DescriptionCheck off")]
    [InlineData("", "feature Packaging.LicenseCheck off", "feature Packaging.DescriptionCheck off")]
    public void A_licence_and_a_description_are_recommended_and_a_company_can_leave_that_out(string said, params string[] features)
    {
        var c = Copy("", features);
        (string, string)[] owned = [("IsPackable", "True"), ("Authors", "Jane"), ("RepositoryUrl", "https://git.example/repo")];
        Assert.Equal(said.Length > 0 ? "warning " + said : "", Pack(ConsumerWinsTests.Repo(c, "repo", owned), Ci, "PACK002"));
        Assert.Equal("", Pack(ConsumerWinsTests.Repo(c, "given", [.. owned, ("PackageLicenseExpression", "MIT"), ("Description", "What it does.")]), Ci, "PACK002"));
        Assert.Equal("", Pack(ConsumerWinsTests.Repo(c, "quiet", [.. owned, ("NoWarn", "NWBPACK002")]), Ci, "PACK002"));
    }

    [Fact]
    public void An_icon_that_is_not_there_stops_the_pack()
    {
        var c = Copy("");
        string Of(string name, params (string, string)[] set) => ConsumerWinsTests.Run(ConsumerWinsTests.Repo(c, name, [("IsPackable", "True"), .. set]), null, "pack", "Probe.csproj", "-nologo", "-p:EnablePackageValidation=false").Output;
        Assert.Contains("error NWBPACK003: Probe has PackageIconPath 'no/icon.png', and no such file exists", Of("missing", ("PackageIconPath", "no/icon.png")));
        Assert.DoesNotContain("PACK003", Of("none"));
        Assert.DoesNotContain("PACK003", Of("there", ("PackageIconPath", Path.Combine(TestKit.Root, "tests", "fixtures", "Generate", "icon.png"))));
    }
}
