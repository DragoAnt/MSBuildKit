using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>A family of packages is an id list and a version property in a file; all else, for every family alike, is the ImplicitPackages module's.</summary>
public sealed class PackageFamilyTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    const string Net10 = "<TargetFramework>net10.0</TargetFramework>";
    const string Central = "<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>";

    static string Family(string property, params string[] ids) =>
        $"<Project>\n  <ItemGroup>\n    <PackageVersion Include=\"{string.Join(";\n                             ", ids)}\"\n                    Version=\"$({property})\" VersionProperty=\"{property}\" />\n  </ItemGroup>\n</Project>\n";

    /// <summary>Two families of the company, b following a.</summary>
    string Copy(params string[] extra)
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", [.. TestKit.Minimal, .. extra]), ("implicit-packages/a.targets", Family("AVersion", "Co.A", "Co.A.More")),
            ("implicit-packages/b.targets", Family("BVersion", "Co.B").Replace("<Project>\n", "<Project>\n  <PropertyGroup>\n    <BVersion Condition=\"'$(BVersion)'==''\">$(AVersion)</BVersion>\n  </PropertyGroup>\n")));
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static string Items(string repo, string type, params string[] args)
    {
        var o = ConsumerWinsTests.Run(repo, null, ["msbuild", "App.csproj", "-nologo", "-getItem:" + type, .. args]).Output;
        return string.Join(" ", System.Text.Json.Nodes.JsonNode.Parse(o[o.IndexOf('{')..])!["Items"]![type]!.AsArray().Select(i => (Id: i!["Identity"]!.ToString(), Version: i["Version"]?.ToString()))
            .Where(i => i.Id.StartsWith("Co.", StringComparison.Ordinal)).Select(i => i.Id + "=" + i.Version).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("<AVersion>1.0.0</AVersion>", "Co.A.More=1.0.0 Co.A=1.0.0 Co.B=1.0.0")]
    [InlineData("<AVersion>1.0.0</AVersion><BVersion>2.0.0</BVersion>", "Co.A.More=1.0.0 Co.A=1.0.0 Co.B=2.0.0")]
    [InlineData("<AVersion>1.0.0</AVersion><BVersion>off</BVersion>", "Co.A.More=1.0.0 Co.A=1.0.0")]
    [InlineData("<AVersion>off</AVersion>", "")]
    [InlineData("<AVersion>1.0.0</AVersion><NWB_ImplicitPackageVersions>False</NWB_ImplicitPackageVersions>", "")]
    public void A_family_is_on_with_its_version_and_off_without_or_with_the_word_off(string properties, string items)
    {
        var c = Copy();
        Assert.Equal(items, Items(RepositoryWinsTests.Repo(c, "central", "App.csproj", Net10 + Central + properties, "", ""), "PackageVersion"));
        // Without central versions the reference gets it, unless it has one.
        var repo = RepositoryWinsTests.Repo(c, "plain", "App.csproj", Net10 + properties, "", "", "<PackageReference Include=\"Co.A\" /><PackageReference Include=\"Co.B\" Version=\"9.0.0\" />");
        Assert.Equal(("", $"Co.A={(items.Length > 0 ? "1.0.0" : "")} Co.B=9.0.0"), (Items(repo, "PackageVersion"), Items(repo, "PackageReference")));
    }

    [Theory]
    [InlineData("", "", "")]
    [InlineData("", "<PackageReference Include=\"Co.A\" />", "Co.A (AVersion)")]
    [InlineData("<AVersion>off</AVersion>", "<PackageReference Include=\"co.a\" /><PackageReference Include=\"Co.B\" />", "Co.A (AVersion), Co.B (BVersion)")]
    [InlineData("<AVersion>1.0.0</AVersion>", "<PackageReference Include=\"Co.A\" />", "")]
    [InlineData("", "<PackageReference Include=\"Co.A\" VersionOverride=\"1.0.0\" />", "")]
    [InlineData("", "<PackageReference Include=\"Co.Pinned\" />", "")]
    [InlineData("", "<PackageReference Include=\"Microsoft.EntityFrameworkCore\" /><PackageReference Include=\"System.Text.Json\" />", "Microsoft.EntityFrameworkCore (NWB_MicrosoftPackagesVersion), System.Text.Json (NWB_MicrosoftRuntimePackagesVersion)")]
    public void A_reference_no_version_comes_for_is_one_error_with_every_package(string properties, string items, string named)
    {
        var c = Copy();
        var repo = RepositoryWinsTests.Repo(c, "repo", "App.csproj", Net10 + properties, "", "", items, "<PackageVersion Include=\"Co.Pinned\" Version=\"1.0.0\" />");
        var output = ConsumerWinsTests.Run(repo, null, "msbuild", "App.csproj", "-nologo", "-t:NWB_CheckPackageFamilies").Output;
        var found = Regex.Matches(output, "error NWBFAM001: No version for (.*?): the SDK").Select(m => m.Groups[1].Value);
        Assert.Equal(named.Length > 0 ? [named] : [], found);
        if (named.Length == 0) return;
        // A design-time build goes on, a restore stops there and not at NuGet's own message.
        var ide = ConsumerWinsTests.Run(repo, null, "msbuild", "App.csproj", "-nologo", "-t:CollectPackageReferences", "-p:DesignTimeBuild=true", "-getItem:PackageReference");
        Assert.True(ide.Code == 0 && ide.Output.Contains("\"Identity\"", StringComparison.Ordinal), ide.Output);
        Assert.Contains("warning NWBFAM001", ConsumerWinsTests.Run(repo, null, "msbuild", "App.csproj", "-nologo", "-t:CollectPackageReferences", "-p:DesignTimeBuild=true").Output);
        var restore = ConsumerWinsTests.Run(repo, null, "restore", "App.csproj", "-nologo");
        Assert.Contains("error NWBFAM001", restore.Output);
        Assert.DoesNotContain("NU1010:", restore.Output);
    }

    [Fact]
    public void With_every_family_off_the_error_names_the_switch_and_a_pin_helps()
    {
        var c = Copy();
        const string Off = Net10 + "<AVersion>1.0.0</AVersion><NWB_ImplicitPackageVersions>False</NWB_ImplicitPackageVersions>";
        string Errors(string name, string central)
        {
            var repo = RepositoryWinsTests.Repo(c, name, "App.csproj", Off, "", "", "<PackageReference Include=\"Co.A\" />", central);
            return string.Join("\n", ConsumerWinsTests.Run(repo, null, "msbuild", "App.csproj", "-nologo", "-t:NWB_CheckPackageFamilies").Output.Split('\n').Where(l => l.Contains("NWBFAM001")));
        }
        var said = Errors("off", " ");
        Assert.Contains("which is switched off with every family by <NWB_ImplicitPackageVersions>False</NWB_ImplicitPackageVersions> (NuGet", said);
        Assert.Contains("<AVersion>1.2.3</AVersion>, and delete the <NWB_ImplicitPackageVersions> line. Or: pin a package alone there", said);
        Assert.DoesNotContain("not set", said);
        Assert.Equal("", Errors("pinned", "<PackageVersion Include=\"Co.A\" Version=\"1.0.0\" />"));
    }

    [Fact]
    public void Each_framework_of_a_project_is_asked_for_and_a_package_without_an_11_release_names_the_property_it_needs()
    {
        var c = Copy();
        // An older .NET SDK does not know net11.0; the references are asked for all the same.
        const string Known = "-p:NETCoreAppMaximumVersion=11.0";
        const string Both = "<TargetFrameworks>net10.0;net11.0</TargetFrameworks>";
        const string Items = "<PackageReference Include=\"Microsoft.AspNetCore.ConcurrencyLimiter\" />";
        string[] Named(string name, string properties)
        {
            var repo = RepositoryWinsTests.Repo(c, name, "App.csproj", Both + properties, "", "", Items, " ");
            return [.. new[] { "net10.0", "net11.0" }.Select(f => Regex.Match(ConsumerWinsTests.Run(repo, null, "msbuild", "App.csproj", "-nologo", "-t:CollectPackageReferences", Known, "-p:TargetFramework=" + f).Output, @"NWBFAM001: No version for \S+ \((\w+)\):").Groups[1].Value)];
        }
        Assert.Equal(["NWB_MicrosoftPackagesVersion", "NWB_MicrosoftPackagesVersion_Net10"], Named("none", ""));
        Assert.Equal(["", "NWB_MicrosoftPackagesVersion_Net10"], Named("eleven", "<NWB_MicrosoftPackagesVersion>11.0.1</NWB_MicrosoftPackagesVersion>"));
        Assert.Equal(["", ""], Named("ten", "<NWB_MicrosoftPackagesVersion>10.0.16</NWB_MicrosoftPackagesVersion>"));
        // The outer build of a restore asks each framework.
        Assert.Contains("error NWBFAM001", ConsumerWinsTests.Run(Path.Combine(Path.GetDirectoryName(c)!, "eleven"), null, "restore", "App.csproj", "-nologo", Known).Output);
    }

    [Fact]
    public void Generate_refuses_a_family_file_of_another_name()
    {
        foreach (var (file, reason) in new[] { ("Toolkit.targets", "Toolkit.targets: name it <family>.targets, in lower case"), ("toolkit.props", "toolkit.props: name it <family>.targets") })
        {
            var r = TestKit.DaSdk("generate", TestKit.Company(TestKit.Config(scratch, file, TestKit.Minimal), ("implicit-packages/" + file, "<Project />\n")));
            Assert.Equal(1, r.Code);
            Assert.Contains("company/implicit-packages/" + reason, r.Error);
        }
    }

    [Fact]
    public void Without_its_versions_a_copy_holds_none()
    {
        var c = Copy("feature Testing.Stack off", "feature ImplicitPackages.MicrosoftVersions off");
        var text = string.Concat(TestKit.Files(TestKit.Gen(c)).Where(f => f.EndsWith(".targets", StringComparison.Ordinal) || f.EndsWith(".props", StringComparison.Ordinal)).Select(f => Inventory.StripComments(TestKit.Read(c, f))));
        Assert.DoesNotMatch("Version=\"[0-9\\[]|<_?NWB_(PackageVersion|Microsoft)\\w*( [^>]*)?>[0-9\\[]", text);
        var tests = RepositoryWinsTests.Repo(c, "repo", "App.Tests.csproj", Net10, "", "");
        Assert.DoesNotMatch("xunit|NSubstitute|AwesomeAssertions|Test.Sdk", ConsumerWinsTests.Run(tests, null, "msbuild", "App.Tests.csproj", "-nologo", "-getItem:PackageReference").Output);
    }
}
