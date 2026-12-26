using System.IO.Compression;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Defects a review found in the SDK itself, each in a repository of its own on the kit's copy.</summary>
public sealed class ReviewTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly Dictionary<string, string> Tag = new(ConsumerWinsTests.Ci) { ["GITHUB_REF"] = "refs/tags/v1.4.0", ["GITHUB_REF_NAME"] = "v1.4.0", ["GITHUB_REF_TYPE"] = "tag" };

    [Theory]
    [InlineData("net10.0-windows", "True,True,,,10")]
    [InlineData("net15.0", ",True,True,,15")]
    [InlineData("netstandard2.0", ",,,True,")]
    [InlineData("net472", ",,,,")]
    public void The_framework_constants_follow_the_framework_of_the_project(string framework, string expected)
    {
        var dir = ConsumerWinsTests.Repo(TestKit.OwnCopy(scratch), "repo", []);
        TestKit.Edit(Path.Combine(dir, "Probe.csproj"), "net10.0", framework);
        string[] names = ["IsNET10", "IsNET8_OR_GREATER", "IsNET11_OR_GREATER", "IsNETFRAMEWORK_OR_STANDARD", "TargetFrameworkVersionMajor"];
        var got = ConsumerWinsTests.Evaluate(dir, null, names);
        Assert.Equal(expected, string.Join(",", names.Select(n => got[n])));
    }

    [Fact]
    public void A_design_time_build_writes_no_file()
    {
        var dir = ConsumerWinsTests.Repo(TestKit.OwnCopy(scratch), "repo", [], "    <UserSecretsId>Probe.DesignTime</UserSecretsId>\n");
        Directory.CreateDirectory(Path.Combine(dir, ".msbuild"));
        var secrets = Path.Combine(TestKit.SecretsRoot, "Probe.DesignTime");
        string[] Written() => [.. Directory.EnumerateFiles(Path.Combine(dir, ".msbuild"), "*", SearchOption.AllDirectories), .. Directory.Exists(secrets) ? Directory.EnumerateFiles(secrets) : []];
        Assert.Equal(0, ConsumerWinsTests.Run(dir, null, "msbuild", "Probe.csproj", "-nologo", "-t:GetTargetPath", "-p:DesignTimeBuild=true").Code);
        Assert.Empty(Written());
        Assert.Equal(0, ConsumerWinsTests.Run(dir, null, "msbuild", "Probe.csproj", "-nologo", "-t:GetTargetPath").Code);
        Assert.Contains(Written(), f => f.EndsWith("secrets.json", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("auto", "https://github.com/owner/repo/releases/tag/v1.4.0")]
    [InlineData("https://notes.example/all/", "https://notes.example/all/v1.4.0")]
    [InlineData("", "")]
    public void The_releases_page_is_what_the_property_says(string value, string notes)
    {
        var dir = ConsumerWinsTests.Repo(TestKit.OwnCopy(scratch), "repo", [("IsPackable", "true")], $"    <DASDK_ReleasesUrl>{value}</DASDK_ReleasesUrl>\n");
        var r = ConsumerWinsTests.Run(dir, Tag, "msbuild", "Probe.csproj", "-nologo", "-t:DASDK_ResolvePackageUrls", "-getProperty:PackageReleaseNotes", "-p:RepositoryUrl=https://github.com/owner/repo");
        Assert.True(r.Code == 0, r.Output);
        Assert.Equal(notes, r.Output.Trim());
    }

    [Theory]
    [InlineData("True")]
    [InlineData("true")]
    [InlineData("TRUE")]
    public void Source_paths_the_repository_asks_for_stay_on_a_project_that_is_not_packed(string value)
    {
        var dir = ConsumerWinsTests.Repo(TestKit.OwnCopy(scratch), "repo", [("DeterministicSourcePaths", value)]);
        Assert.Equal(value, ConsumerWinsTests.Evaluate(dir, ConsumerWinsTests.Ci, ["DeterministicSourcePaths"])["DeterministicSourcePaths"]);
    }

    [Fact]
    public void A_comment_that_names_the_property_does_not_set_it()
    {
        var dir = ConsumerWinsTests.Repo(TestKit.OwnCopy(scratch), "repo", [], "    <!-- <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild> breaks coverage -->\n");
        Assert.Equal("", ConsumerWinsTests.Evaluate(dir, ConsumerWinsTests.Ci, ["ContinuousIntegrationBuild"])["ContinuousIntegrationBuild"]);
    }

    [Fact]
    public void Two_framework_lines_under_conditions_of_their_own_pass()
    {
        var dir = ConsumerWinsTests.Repo(TestKit.OwnCopy(scratch), "repo", []);
        TestKit.Edit(Path.Combine(dir, "Probe.csproj"), "<TargetFramework>net10.0</TargetFramework>",
            "<TargetFramework Condition=\"'x'=='x'\">net10.0</TargetFramework>\n    <TargetFrameworks Condition=\"'x'=='y'\">net10.0;net9.0</TargetFrameworks>");
        var r = ConsumerWinsTests.Run(dir, null, "msbuild", "Probe.csproj", "-nologo", "-t:SharedPropertiesProjectAudit");
        Assert.True(r.Code == 0, r.Output);
    }

    [Theory]
    [InlineData("pack", "Probe.Analyzers/Probe.Analyzers.csproj", "-p:PackageId=My.Pkg")]
    [InlineData("pack", "Probe.slnx", "-p:Any=1")]
    [InlineData("pack", "Alone.slnx", "-p:Any=1")]
    [InlineData("build", "Probe.Analyzers/Probe.Analyzers.csproj", "-p:Any=1")]
    public void Packing_an_analyzer_on_a_clean_checkout_builds_its_code_fixes(string verb, string what, string argument)
    {
        var dir = ConsumerWinsTests.Repo(TestKit.OwnCopy(scratch), "repo", [("IsPackable", "true"), ("DASDK_Module_Roslyn", "true")]);
        foreach (var (name, kind) in new[] { ("Probe.Analyzers", "CodeAnalyzer"), ("Probe.CodeFixes", "CodeFixer") })
        {
            Directory.CreateDirectory(Path.Combine(dir, name));
            File.WriteAllText(Path.Combine(dir, name, name + ".csproj"), $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <Import Project=\"$({kind}CommonPropsPath)\" />\n  <ItemGroup>\n    <PackageReference Update=\"Microsoft.CodeAnalysis.Common;Microsoft.CodeAnalysis.CSharp;Microsoft.CodeAnalysis.Workspaces.Common\" Version=\"4.14.0\" />\n    <PackageReference Update=\"Microsoft.CodeAnalysis.Analyzers\" Version=\"3.11.0\" />\n  </ItemGroup>\n</Project>\n");
            File.WriteAllText(Path.Combine(dir, name, "A.cs"), $"namespace {name};\n\n/// <summary>A type.</summary>\npublic static class A;\n");
        }
        // The code-fix project references its analyzer, and a build with GeneratePackageOnBuild packs.
        TestKit.Edit(Path.Combine(dir, "Probe.CodeFixes/Probe.CodeFixes.csproj"), "  <ItemGroup>\n", "  <ItemGroup>\n    <ProjectReference Include=\"../Probe.Analyzers/Probe.Analyzers.csproj\" />\n");
        TestKit.Edit(Path.Combine(dir, "Probe.Analyzers/Probe.Analyzers.csproj"), "  <ItemGroup>\n",
            $"  <PropertyGroup>\n    <PackageOutputPath>../out</PackageOutputPath>\n    <GeneratePackageOnBuild>{(verb == "build" ? "true" : "false")}</GeneratePackageOnBuild>\n  </PropertyGroup>\n  <ItemGroup>\n");
        File.WriteAllText(Path.Combine(dir, "Probe.slnx"), "<Solution>\n  <Project Path=\"Probe.Analyzers/Probe.Analyzers.csproj\" />\n  <Project Path=\"Probe.CodeFixes/Probe.CodeFixes.csproj\" />\n</Solution>\n");
        File.WriteAllText(Path.Combine(dir, "Alone.slnx"), "<Solution>\n  <Project Path=\"Probe.Analyzers/Probe.Analyzers.csproj\" />\n</Solution>\n");
        var r = ConsumerWinsTests.Run(dir, null, verb, what, argument, "-nologo", "-p:TreatWarningsAsErrors=false");

        Assert.True(r.Code == 0, r.Output);
        if (what.EndsWith(".csproj", StringComparison.Ordinal))
        {
            // A package the code-fix project gains later is restored too.
            TestKit.Edit(Path.Combine(dir, "Probe.CodeFixes/Probe.CodeFixes.csproj"), "  <ItemGroup>\n", "  <ItemGroup>\n    <PackageReference Include=\"Microsoft.Bcl.HashCode\" Version=\"6.0.0\" />\n");
            File.WriteAllText(Path.Combine(dir, "Probe.CodeFixes/B.cs"), "namespace Probe.CodeFixes;\n\n/// <summary>A type.</summary>\npublic static class B\n{\n    /// <summary>A hash.</summary>\n    public static int Of(int x) => System.HashCode.Combine(x);\n}\n");
            r = ConsumerWinsTests.Run(dir, null, verb, what, argument, "-nologo", "-p:TreatWarningsAsErrors=false");
            Assert.True(r.Code == 0, r.Output);
            // A restore that is switched off stays off: without its assets the code-fix project does not build.
            File.Delete(Path.Combine(dir, "Probe.CodeFixes/obj/project.assets.json"));
            r = ConsumerWinsTests.Run(dir, null, verb, what, argument, "--no-restore", "-nologo", "-p:TreatWarningsAsErrors=false");
            Assert.Contains("NETSDK1004", r.Output);
        }
        using var zip = ZipFile.OpenRead(Directory.EnumerateFiles(Path.Combine(dir, "out"), "*.nupkg").Single(f => !f.Contains("CodeFixes", StringComparison.Ordinal)));
        Assert.Equal(["analyzers/dotnet/cs/Probe.Analyzers.dll", "analyzers/dotnet/cs/Probe.CodeFixes.dll"],
            zip.Entries.Select(e => e.FullName).Where(e => e.EndsWith(".dll", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }
}
