namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Round 10: the owner's identity in the packages of a repository that uses the SDK, and the names a copy may carry.</summary>
public sealed class Round10Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Identity = ["Authors", "Company", "Copyright", "LegalTrademarks", "PackageLicenseExpression", "PackageIconPath"];

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, "license MIT", .. extra]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static Dictionary<string, string> Eval(string config, string repo, params (string, string)[] set) =>
        ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(config, repo, set), null, Identity);

    [Fact]
    public void A_repository_that_sets_only_its_name_carries_no_name_of_the_owner()
    {
        var c = Copy("c", "full-manufacturer Northwind Traders Ltd");
        var owner = Eval(c, "owner");
        Assert.Equal("Northwind", owner["Authors"]);
        Assert.Contains("Northwind Traders Ltd", owner["Copyright"]);
        var mine = Eval(c, "mine", ("ManufacturerName", "Jane Doe"));
        Assert.All(["Authors", "Company", "Copyright", "LegalTrademarks"], (string n) => { Assert.Contains("Jane Doe", mine[n]); Assert.DoesNotContain("Northwind", mine[n]); });
        Assert.Equal("Northwind Traders Ltd", Eval(c, "same", ("ManufacturerName", "Northwind"))["Company"]);
    }

    [Fact]
    public void Owner_defaults_none_gives_a_package_nothing_of_the_owner_and_keeps_what_the_repository_sets()
    {
        var c = Copy("c", "owner-defaults none");
        Assert.DoesNotContain(">Northwind<", TestKit.Read(c, "Sdk.props"));
        var none = Eval(c, "none");
        Assert.All(Identity, n => Assert.DoesNotContain("Northwind", none[n]));
        Assert.All(["Copyright", "LegalTrademarks", "PackageLicenseExpression", "PackageIconPath"], (string n) => Assert.Equal("", none[n]));
        var mine = Eval(c, "mine", ("ManufacturerName", "Jane Doe"), ("PackageLicenseExpression", "Apache-2.0"));
        Assert.Equal(["Jane Doe", "Jane Doe", "Apache-2.0"], [mine["Authors"], mine["Company"], mine["PackageLicenseExpression"]]);
        Assert.EndsWith("Jane Doe", mine["Copyright"]);

        Assert.Contains("owner-defaults 'some': keep (the default) or none", TestKit.DaSdk("generate", TestKit.Config(scratch, "bad", [.. TestKit.Minimal, "owner-defaults some"])).Error);
        Assert.Contains("delete one of the two lines", TestKit.DaSdk("generate", TestKit.Config(scratch, "both", [.. TestKit.Minimal, "owner-defaults none", "copyright (c) Northwind"])).Error);
    }

    const string Advisories = ";NU1901;NU1902;NU1903;NU1904";

    [Fact]
    public void A_copy_treats_warnings_as_errors_and_packs_nothing_unless_its_configuration_says_otherwise()
    {
        string[] names = ["TreatWarningsAsErrors", "IsPackable", "NWB_IsStableBranchRegex", "NWB_VersionStrategy", "WarningsNotAsErrors"];
        string[] Of(string name, params string[] lines)
        {
            var got = ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(Copy(name, lines), "repo", [("NWB_IsDevEnv", "False")]), null, names);
            return [.. names.Select(n => got[n])];
        }
        Assert.Equal(["true", "false", "^main$", "ReleaseTag", Advisories], Of("plain"));
        Assert.Equal(["false", "true", "^(main|release/.+)$", "ReleaseTag", ""], Of("keys", "warnings-as-errors false", "packable true", "stable-branches ^(main|release/.+)$", "version-strategy ReleaseTag"));
        Assert.Equal("false", Of("unset", "warnings-as-errors unset")[0]);
        Assert.DoesNotContain("TreatWarningsAsErrors", TestKit.Read(Path.Combine(Path.GetDirectoryName(Copy("unset2", "warnings-as-errors unset"))!, "sdk.yml"), "Sdk.props"));
        var r = TestKit.DaSdk("generate", TestKit.Config(scratch, "bad", [.. TestKit.Minimal, "warnings-as-errors maybe", "packable yes", "stable-branches ^(main$", "version-strategy Calendar"]));
        Assert.Equal(1, r.Code);
        foreach (var want in new[] { "warnings-as-errors 'maybe': one of true, false, unset", "packable 'yes': one of true, false", "stable-branches '^(main$': not a regular expression", "version-strategy 'Calendar': one of ReleaseTag, SemVer," })
            Assert.Contains(want, r.Error);
    }

    [Fact]
    public void Each_CI_a_copy_names_is_on()
    {
        var c = TestKit.Config(scratch, "both", [.. TestKit.Minimal.Where(l => l != "ci gitlab"), "ci github", "ci gitlab"]);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var props = TestKit.Read(c, "Sdk.props");
        Assert.All(["GitHub", "GitLab"], (string m) => Assert.Contains($"<NWB_Module_{m} Condition=\"'$(NWB_Module_{m})'==''\">true</NWB_Module_{m}>", props));
    }

    [Fact]
    public void The_forbidden_names_are_the_owners_and_the_repositorys_never_the_word_Build()
    {
        var names = TestKit.Kit.OwnNames();
        Assert.Contains("dragoant", names);
        Assert.Contains("msbuildkit", names);
        Assert.DoesNotContain("build", names);
        Assert.Equal("DragoAnt.Build.Sdk", TestKit.Kit.OwnConfig.PackageId);
        Assert.Equal("DragoAnt.Build.Sdk.Tool", TestKit.Kit.ToolPackage);
    }
}
