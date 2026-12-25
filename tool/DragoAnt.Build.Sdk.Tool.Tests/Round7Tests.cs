using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The findings of the fifth company regeneration (M1..M8).</summary>
public sealed class Round7Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. extra]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static string Nuspec(string nupkg)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        using var reader = new StreamReader(zip.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public void M8_a_packed_analyzer_carries_the_projects_tags_and_the_kinds_as_separate_tags()
    {
        var c = Copy("c", "module Roslyn on");
        var repo = ConsumerWinsTests.Repo(c, "repo", [("NWB_DefaultPackageTags", "portal"), ("ManagePackageVersionsCentrally", "true")]);
        File.WriteAllText(Path.Combine(repo, "Directory.Packages.props"),
            "<Project>\n  <ItemGroup>\n    <PackageVersion Include=\"Microsoft.CodeAnalysis.Common\" Version=\"4.14.0\" />\n    <PackageVersion Include=\"Microsoft.CodeAnalysis.CSharp\" Version=\"4.14.0\" />\n  </ItemGroup>\n</Project>\n");
        File.WriteAllText(Path.Combine(repo, "My.Analyzers.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <IsCodeAnalyzer>True</IsCodeAnalyzer>\n  </PropertyGroup>\n  <Import Project=\"$(CodeAnalyzerCommonPropsPath)\" />\n</Project>\n");
        File.Delete(Path.Combine(repo, "Probe.csproj"));
        var r = ConsumerWinsTests.Run(repo, null, "pack", "My.Analyzers.csproj", "-nologo", "-p:Version=1.0.0", "-o", Path.Combine(repo, "out"));
        Assert.True(r.Code == 0, r.Output);
        var nuspec = Nuspec(Path.Combine(repo, "out", "My.Analyzers.1.0.0.nupkg"));
        Assert.Contains("<tags>portal roslyn code-analysis analyzer</tags>", nuspec);
    }

    [Fact]
    public void M4_the_docs_root_gives_the_folder_README_link_and_the_codes_page()
    {
        var c = Copy("c", "docs-url https://sdk.northwind.example/");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        Directory.CreateDirectory(Path.Combine(repo, ".msbuild"));
        Assert.Equal("https://sdk.northwind.example/codes.html", ConsumerWinsTests.Evaluate(repo, null, ["NWB_CodesHelpBaseUrl", "Version"])["NWB_CodesHelpBaseUrl"]);
        Assert.Equal(0, ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:_NWB_WriteLocalFolderReadme", "-p:NWB_IsDevEnv=True").Code);
        Assert.Contains("Documentation: https://sdk.northwind.example", File.ReadAllText(Path.Combine(repo, ".msbuild", "README.md")));
        var both = Copy("d", "docs-url https://sdk.northwind.example", "help-url https://sdk.northwind.example/reference/codes.html");
        Assert.Contains(">https://sdk.northwind.example/reference/codes.html<", TestKit.Read(both, "Northwind.Build.Core/Core.props"));
    }
}
