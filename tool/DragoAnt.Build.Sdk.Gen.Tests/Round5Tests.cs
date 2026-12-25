using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>The configuration keys and defects of the independent review, and the two consumer bugs.</summary>
public sealed class Round5Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    /// <summary>A probe repository on a copy: Directory.Build.props/.targets import it, the csproj is given.</summary>
    static string Probe(string config, string csproj, string dbpBefore = "")
    {
        var gen = TestKit.Gen(config);
        var dir = Path.Combine(Path.GetDirectoryName(gen)!, "probe-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        var sdk = TestKit.Sdk(config).Replace('\\', '/');
        File.WriteAllText(Path.Combine(dir, "Directory.Build.props"), $"<Project>\n{dbpBefore}  <Import Project=\"{sdk}/Sdk.props\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.targets"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.targets\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Probe.csproj"), csproj);
        return dir;
    }

    static (int Code, string Output) MsBuild(string dir, params string[] args)
    {
        var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = dir };
        foreach (var a in new[] { "msbuild", "Probe.csproj", "-nologo", "-tl:off" }.Concat(args)) psi.ArgumentList.Add(a);
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        TestKit.CleanEnvironment(psi);
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o);
    }

    const string Sdk10 = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n{0}  </PropertyGroup>\n</Project>\n";

    [Fact]
    public void A_commented_out_TargetFramework_is_not_an_override_of_the_shared_one()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var shared = "  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n";
        var commented = Probe(c, string.Format(Sdk10, "    <!-- <TargetFramework>net10.0</TargetFramework> -->\n    <OutputType>Library</OutputType>\n"), shared);
        var (_, quiet) = MsBuild(commented, "-t:SharedPropertiesProjectAudit");
        Assert.DoesNotContain("NWBSHARED006", quiet);
        var set = Probe(c, string.Format(Sdk10, "    <TargetFramework>net10.0</TargetFramework>\n"), shared);
        var (code, loud) = MsBuild(set, "-t:SharedPropertiesProjectAudit");
        Assert.NotEqual(0, code);
        Assert.Contains("error NWBSHARED006", loud);
    }

    [Fact]
    public void CopySecretsToProject_adds_its_line_to_the_gitignore_and_keeps_every_line_it_had()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var dir = Probe(c, string.Format(Sdk10, "    <TargetFramework>net10.0</TargetFramework>\n"));
        var secrets = Path.Combine(dir, "local.secrets.json");
        File.WriteAllText(secrets, "{}\n");
        File.WriteAllText(Path.Combine(dir, ".gitignore"), "bin/\nobj/\n");
        string[] args = ["-t:NWB_CopySecretsToProject", "-p:NWB_IsDevEnv=True", "-p:NWB_CopySecretsToProject=true",
            "-p:CopySecretsToProjectFileName=appsettings.secrets.json", $"-p:LocalSecrets={secrets}"];
        var first = MsBuild(dir, args);
        Assert.True(first.Code == 0, first.Output);
        Assert.Equal(0, MsBuild(dir, args).Code);
        Assert.True(File.Exists(Path.Combine(dir, "appsettings.secrets.json")));
        Assert.Equal(["bin/", "obj/", "appsettings.secrets.json"], File.ReadAllLines(Path.Combine(dir, ".gitignore")));
    }

    [Fact]
    public void Copyright_ci_host_and_the_build_number_source_come_from_the_configuration()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "copyright (c) Northwind & partners", "ci-host git.northwind.example", "build-number id"]);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var props = TestKit.Read(c, "Sdk.props");
        Assert.Contains("<Copyright Condition=\"'$(Copyright)'==''\">(c) Northwind &amp; partners</Copyright>", props);
        Assert.Contains("<NWB_GitLabHost Condition=\"'$(NWB_GitLabHost)'==''\">git.northwind.example</NWB_GitLabHost>", props);
        var gitlab = TestKit.Read(c, "Northwind.Build.GitLab/GitLab.props");
        Assert.Contains(">$(CI_PIPELINE_ID)</NWB_BuildNumber>", gitlab);
        Assert.DoesNotContain("CI_PIPELINE_IID", gitlab);

        var d = TestKit.Config(scratch, "d", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", d).Code);
        Assert.DoesNotContain("<Copyright", TestKit.Read(d, "Sdk.props"));
        Assert.DoesNotContain("GitLabHost Condition=\"'$(NWB_GitLabHost)'==''\">", TestKit.Read(d, "Sdk.props"));
        Assert.Contains(">$(CI_PIPELINE_IID)</NWB_BuildNumber>", TestKit.Read(d, "Northwind.Build.GitLab/GitLab.props"));
        Assert.NotEqual(0, TestKit.Dasdk("generate", TestKit.Config(scratch, "bad", [.. TestKit.Minimal, "build-number serial"])).Code);
    }

    [Fact]
    public void The_package_metadata_and_the_build_only_list_come_from_the_configuration()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "package-url https://git.northwind.example/build/sdk", "package-description Northwind build defaults.",
            "package-tags msbuild sdk northwind", "build-only-packages Fody Northwind.Analyzers"]);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var csproj = TestKit.Read(c, "Northwind.Build.Sdk.csproj");
        Assert.Contains("<PackageProjectUrl>https://git.northwind.example/build/sdk</PackageProjectUrl>", csproj);
        Assert.Contains("<RepositoryUrl>https://git.northwind.example/build/sdk</RepositoryUrl>", csproj);
        Assert.Contains("<Description>Northwind build defaults.</Description>", csproj);
        Assert.Contains("<PackageTags>msbuild sdk northwind</PackageTags>", csproj);
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        Assert.Contains("<PackageReference Update=\"Fody\">\n      <PrivateAssets>all</PrivateAssets>\n      <IncludeAssets>all</IncludeAssets>", core.Replace("\r\n", "\n"));
        Assert.Contains("<PackageReference Update=\"Northwind.Analyzers\">", core);
        Assert.DoesNotContain("IgnoresAccessChecksToGenerator", core);
        Assert.Contains("IgnoresAccessChecksToGenerator", TestKit.Read(Gen(TestKit.Config(scratch, "d", TestKit.Minimal)), "Northwind.Build.Core/Core.targets"));
    }

    static string Gen(string config)
    {
        Assert.Equal(0, TestKit.Dasdk("generate", config).Code);
        return config;
    }

    [Fact]
    public void A_retired_folder_fails_the_build_while_it_is_still_there()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "retired-folder .init .msbuild/.init", "retired-folder .old-local .msbuild/.local NWBREN009"]);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var dir = Probe(c, string.Format(Sdk10, "    <TargetFramework>net10.0</TargetFramework>\n"));
        var (code0, clean) = MsBuild(dir, "-t:_NWB_ValidateRetiredFolders", $"-p:NWB_SlnFileDirectory={dir.Replace('\\', '/')}/");
        Assert.True(code0 == 0, clean);
        Directory.CreateDirectory(Path.Combine(dir, ".init"));
        Directory.CreateDirectory(Path.Combine(dir, ".old-local"));
        var (code, output) = MsBuild(dir, "-t:_NWB_ValidateRetiredFolders", $"-p:NWB_SlnFileDirectory={dir.Replace('\\', '/')}/");
        Assert.NotEqual(0, code);
        Assert.Contains("error NWBCORE006: The folder .init/ is still in this repository, but this SDK reads .msbuild/.init/ instead.", output);
        Assert.Contains("error NWBREN009: The folder .old-local/", output);
        var d = TestKit.Config(scratch, "d", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", d).Code);
        Assert.DoesNotContain("ValidateRetiredFolders", TestKit.Read(d, "Northwind.Build.Core/Core.targets"));
    }

    [Fact]
    public void Nothing_the_consumer_does_not_read_is_written_or_shipped()
    {
        var c = TestKit.Config(scratch, "c", ["prefix Northwind.Build", "manufacturer Northwind", "property-prefix NWB_", "code-prefix NWB", "ci github gitlab", "feature CiMetadata.Branch out", "feature CiMetadata.Commit out", "module Microsoft on", "module Families on",
            "family Northwind NWB_NorthwindVersion", "family-packages Northwind Northwind.A Northwind.B"]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var gen = TestKit.Gen(c);
        Assert.True(File.Exists(Path.Combine(gen, "modules.txt")));
        var cimeta = Path.Combine(gen, "Northwind.Build.CiMetadata", "CiMetadata.props");
        if (File.Exists(cimeta)) Assert.DoesNotMatch(new Regex(@"<PropertyGroup[^>]*>\s*</PropertyGroup>"), File.ReadAllText(cimeta));
        foreach (var f in Directory.EnumerateFiles(gen, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
        {
            var text = File.ReadAllText(f);
            Assert.DoesNotContain("VcsProvider", text);
            foreach (Match m in Regex.Matches(text, @"<PackageVersion Include=""[^""]+""[^>]*ControlledBy=""[^""]+""[^>]*/>"))
                Assert.Contains("VersionProperty=\"", m.Value);
        }
    }

    [Fact]
    public void GENERATED_json_says_whether_the_tool_was_a_release_or_a_local_build()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var tool = JsonNode.Parse(TestKit.Read(c, "GENERATED.json"))!["tool"]!;
        var build = (string)tool["build"]!;
        Assert.True(build == "release" || build.StartsWith("local:", StringComparison.Ordinal), build);
        Assert.Equal(Kit.ToolIsRelease, build == "release");
    }
}
