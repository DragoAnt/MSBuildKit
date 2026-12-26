using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The version a package asks a sibling for is the one the sibling is packed at, and a pull request is never stable.</summary>
public sealed class PackedVersionTests : IDisposable
{
    readonly Scratch scratch = new();
    public void Dispose() => scratch.Dispose();

    static readonly Dictionary<string, string> Pipeline = new()
    {
        ["GITLAB_CI"] = "true", ["CI_PIPELINE_ID"] = "777", ["CI_PIPELINE_IID"] = "7", ["CI_COMMIT_REF_NAME"] = "main", ["NWB_BuildDateTimeUtc"] = "2026-01-02T03:04:05Z", ["VersionTag"] = "7.8.9",
    };

    static string Nuspec(string dir, string id)
    {
        using var zip = ZipFile.OpenRead(Directory.EnumerateFiles(Path.Combine(dir, "out"), $"{id}.*.nupkg").Single());
        using var reader = new StreamReader(zip.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open());
        return reader.ReadToEnd();
    }

    [Theory]
    [InlineData("ReleaseTag")]
    [InlineData("SemVer")]
    [InlineData("SemVer4")]
    [InlineData("DateBased")]
    [InlineData("VersionTag")]
    [InlineData("Manual")]
    public void A_package_built_before_asks_for_its_sibling_at_the_version_it_is_packed_at(string strategy)
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var dir = ConsumerWinsTests.Repo(c, "repo", [("NWB_VersionStrategy", strategy), ("RepositoryUrl", "https://git.example/repo"), ("IsPackable", "True"), ("TreatWarningsAsErrors", "False"), ("EnablePackageValidation", "False"), ("IncludeSymbols", "False")]);
        File.WriteAllText(Path.Combine(dir, "Directory.Version.props"), "<Project>\n  <PropertyGroup>\n    <VersionPrefix>1.0.0</VersionPrefix>\n  </PropertyGroup>\n</Project>\n");
        void Project(string name, string body)
        {
            Directory.CreateDirectory(Path.Combine(dir, name));
            File.WriteAllText(Path.Combine(dir, name, name + ".csproj"), $"<Project Sdk=\"Microsoft.NET.Sdk\">\n{body}\n</Project>\n");
        }
        Project("One", "<PropertyGroup><TargetFramework>net10.0</TargetFramework><VersionPrefix>2.0.0</VersionPrefix></PropertyGroup>");
        Project("Many", "<PropertyGroup><TargetFrameworks>net10.0;netstandard2.0</TargetFrameworks><VersionPrefix>3.0.0</VersionPrefix></PropertyGroup>");
        Project("App", "<PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup><ProjectReference Include=\"../One/One.csproj\" /><ProjectReference Include=\"../Many/Many.csproj\" /></ItemGroup>");

        // Of itself App builds one framework of Many; the pack needs both.
        foreach (var name in new[] { "Many", "App" })
        {
            var built = ConsumerWinsTests.Run(dir, Pipeline, "build", $"{name}/{name}.csproj", "-nologo");
            Assert.True(built.Code == 0, built.Output);
        }
        foreach (var name in new[] { "One", "Many", "App" })
        {
            var packed = ConsumerWinsTests.Run(dir, Pipeline, "pack", $"{name}/{name}.csproj", "-nologo", "--no-build", "-c", "Debug", "-o", Path.Combine(dir, "out"));
            Assert.True(packed.Code == 0, packed.Output);
        }
        var app = Nuspec(dir, "App");
        foreach (var name in new[] { "One", "Many" })
            Assert.Equal((name, Regex.Match(Nuspec(dir, name), "<version>([^<]+)</version>").Groups[1].Value), (name, Regex.Match(app, $"<dependency id=\"{name}\" version=\"([^\"]+)\"").Groups[1].Value));
    }

    [Fact]
    public void A_merge_request_from_a_stable_branch_has_no_stable_version()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var dir = ConsumerWinsTests.Repo(c, "repo", [("NWB_VersionStrategy", "SemVer")]);
        string[] names = ["Version", "NWB_IsStableBranch"];
        Assert.Equal("1.0.0", ConsumerWinsTests.Evaluate(dir, Pipeline, names)["Version"]);
        var request = ConsumerWinsTests.Evaluate(dir, new Dictionary<string, string>(Pipeline) { ["CI_MERGE_REQUEST_IID"] = "15" }, names);
        Assert.Equal("false", request["NWB_IsStableBranch"]);
        Assert.Contains("-", request["Version"]);
    }
}
