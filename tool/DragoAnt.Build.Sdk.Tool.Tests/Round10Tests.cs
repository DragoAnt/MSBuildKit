namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Round 10: the owner's identity in the packages of a repository that uses the SDK, and the names a copy may carry.</summary>
public sealed class Round10Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Identity = ["Authors", "Company", "Copyright", "LegalTrademarks", "PackageLicenseExpression", "PackageIconPath"];

    string Owned(string name)
    {
        var c = TestKit.Company(TestKit.Config(scratch, name, TestKit.Minimal), ("init.props", TestKit.Values(("ManufacturerName", "Northwind"), ("FullManufacturerName", "Northwind Traders Ltd"), ("PackageLicenseExpression", "MIT"))));
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. extra]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static Dictionary<string, string> Eval(string config, string repo, params (string, string)[] set) =>
        ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(config, repo, set), null, Identity);

    [Fact]
    public void A_repository_that_sets_only_its_name_carries_no_name_of_the_owner()
    {
        var c = Owned("c");
        var owner = Eval(c, "owner");
        Assert.Equal("Northwind", owner["Authors"]);
        Assert.Contains("Northwind Traders Ltd", owner["Copyright"]);
        var mine = Eval(c, "mine", ("ManufacturerName", "Jane Doe"));
        Assert.All(["Authors", "Company", "Copyright", "LegalTrademarks"], (string n) => { Assert.Contains("Jane Doe", mine[n]); Assert.DoesNotContain("Northwind", mine[n]); });
    }

    [Fact]
    public void A_copy_without_company_files_builds_with_neutral_defaults()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.props", "<Project>\n  <PropertyGroup Condition=\"'$(Owned)'=='true'\">\n    <ManufacturerName>Northwind</ManufacturerName>\n  </PropertyGroup>\n</Project>\n"));
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        string[] names = [.. Identity, "TreatWarningsAsErrors", "IsPackable", "WarningsNotAsErrors", "NWB_IsStableBranchRegex", "NWB_VersionStrategy"];
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_IsDevEnv", "False")]);
        var got = ConsumerWinsTests.Evaluate(repo, null, names);
        Assert.Equal(["Probe", "Probe", "", "", "", "", "false", "false", "", "^main$", "ReleaseTag"], names.Select(n => got[n]));
        var built = ConsumerWinsTests.Run(repo, null, "build", "Probe.csproj", "-nologo");
        Assert.True(built.Code == 0, built.Output);
    }

    [Fact]
    public void The_first_run_writes_the_file_of_the_companys_values_and_no_run_writes_over_it()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        var values = Path.Combine(Path.GetDirectoryName(c)!, "company", "init.props");
        Assert.Equal(1, TestKit.DaSdk("generate", c, "--check").Code);
        Assert.False(File.Exists(values));
        Assert.Contains("added    company/init.props", TestKit.DaSdk("generate", c).Output);
        string[] names = ["Authors", "Company", "TreatWarningsAsErrors", "WarningsNotAsErrors"];
        var got = ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(c, "repo", []), null, names);
        Assert.Equal(["Northwind", "Northwind", "true", ";NU1901;NU1902;NU1903;NU1904"], names.Select(n => got[n]));

        const string mine = "<Project>\n  <PropertyGroup>\n    <ManufacturerName>Mine</ManufacturerName>\n  </PropertyGroup>\n</Project>\n";
        File.WriteAllText(values, mine);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        Assert.Equal(mine, File.ReadAllText(values));

        // Without an owner no run goes on: the file, or the name in it, is gone.
        void Refused(TestKit.Result r) { Assert.Equal(1, r.Code); Assert.Contains("company/init.props sets no ManufacturerName", r.Error); }
        File.WriteAllText(values, "<Project />\n");
        Refused(TestKit.DaSdk("generate", c));
        Refused(TestKit.DaSdk("generate", c, "--check"));
        File.Delete(values);
        Refused(TestKit.DaSdk("generate", c, "--force"));
        Assert.False(File.Exists(values));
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
        Assert.Equal("DragoAnt.Build.Sdk.Tool", Kit.ToolPackage);
    }
}
