using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>What company/init.props sets without a condition is fixed: who sets it again stops, whoever and wherever, but for the environment.</summary>
public sealed class CompanyValueTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Values = "<Project>\n  <PropertyGroup>\n    <_Help>x</_Help>\n    <ManufacturerName>Northwind</ManufacturerName>\n    <NWB_IsStableBranchRegex>^(trunk|release/.*)$</NWB_IsStableBranchRegex>\n    <Copyright>© $(ManufacturerName)</Copyright>\n"
        + "    <LangVersion Condition=\"'$(LangVersion)'==''\">13</LangVersion>\n    <NoWarn>CS1591;$(NoWarn)</NoWarn>\n  </PropertyGroup>\n  <PropertyGroup Condition=\"'$(OS)'=='none'\">\n    <Nullable>disable</Nullable>\n  </PropertyGroup>\n</Project>\n";

    string Copy()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.props", Values));
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    [Fact]
    public void A_value_without_a_condition_and_not_built_on_itself_is_fixed() =>
        Assert.Equal(["ManufacturerName", "NWB_IsStableBranchRegex", "Copyright"], CompanyValues.Fixed(Config.Load(Copy())));

    [Fact]
    public void Who_sets_a_fixed_value_again_stops_and_a_variable_of_the_environment_is_ignored()
    {
        var c = Copy();
        (string Name, (string, string)[] Above, string Csproj, string[] Arguments, string? Variable, string Named, string Value)[] cases =
        [
            ("nobody", [("LangVersion", "12"), ("NoWarn", "CS0168"), ("Nullable", "enable")], "    <LangVersion>11</LangVersion>\n", [], null, "", "Northwind"),
            ("repository", [("ManufacturerName", "Jane"), ("NWB_IsStableBranchRegex", "^main$")], "", [], null, "ManufacturerName, NWB_IsStableBranchRegex", "Northwind"),
            ("csproj", [], "    <ManufacturerName>Jane</ManufacturerName>\n", [], null, "ManufacturerName", "Jane"),
            ("argument", [], "", ["-p:ManufacturerName=Jane"], null, "ManufacturerName", "Jane"),
            ("environment", [], "", [], "Jane", "", "Northwind"),
            ("both", [("ManufacturerName", "Jim")], "", [], "Jane", "ManufacturerName", "Northwind"),
        ];
        foreach (var (name, above, csproj, arguments, variable, named, value) in cases)
        {
            var repo = ConsumerWinsTests.Repo(c, name, above, csproj);
            var env = variable == null ? null : new Dictionary<string, string> { ["ManufacturerName"] = variable };
            var output = ConsumerWinsTests.Run(repo, env, ["msbuild", "Probe.csproj", "-nologo", "-t:CollectPackageReferences", .. arguments]).Output;
            Assert.Equal((name, named), (name, string.Join("; ", Regex.Matches(output, @"error NWBFIX001: Probe sets (.*?), which company/init\.props of Northwind\.Build\.Sdk fixes").Select(m => m.Groups[1].Value))));
            Assert.Equal((name, value), (name, ConsumerWinsTests.Run(repo, env, ["msbuild", "Probe.csproj", "-nologo", "-getProperty:ManufacturerName", .. arguments]).Output.Trim()));
        }
    }

    [Theory]
    [InlineData("teams/web.props", "company/teams/web.props:4: sets ManufacturerName, which company/init.props fixes")]
    [InlineData("chapters/shop.props", "company/chapters/shop.props:4: sets ManufacturerName")]
    [InlineData("init.targets", "company/init.targets:4: sets ManufacturerName")]
    [InlineData("implicit-packages/a.targets", "company/implicit-packages/a.targets:4: sets ManufacturerName")]
    public void Generate_refuses_a_company_file_that_sets_a_fixed_name(string file, string reason)
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.props", Values), (file, "<Project>\n  <PropertyGroup>\n    <A>1</A>\n    <ManufacturerName Condition=\"'$(ManufacturerName)'==''\">Web</ManufacturerName>\n  </PropertyGroup>\n</Project>\n"));
        var r = TestKit.DaSdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains(reason, r.Error);
    }

    [Fact]
    public void A_package_of_the_SDK_itself_is_packed_whatever_the_company_fixes_and_the_page_says_fixed()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.props", Values.Replace("<_Help>x</_Help>", "<IncludeSymbols>true</IncludeSymbols>\n    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>")));
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var p = TestKit.DaSdk("pack", c, "1.2.3");
        Assert.True(p.Code == 0, p.All);
        Assert.Contains("`NWB_IsStableBranchRegex` | fixed | `^(trunk\\|release/.*)$` |", TestKit.Read(c, "docs/properties.md"));
    }
}
