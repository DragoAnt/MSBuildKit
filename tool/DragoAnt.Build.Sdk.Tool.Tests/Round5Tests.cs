using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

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
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var shared = "  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n";
        var commented = Probe(c, string.Format(Sdk10, "    <!-- <TargetFramework>net10.0</TargetFramework> -->\n    <OutputType>Library</OutputType>\n"), shared);
        var (_, quiet) = MsBuild(commented, "-t:SharedPropertiesProjectAudit");
        Assert.DoesNotContain("NWBSHARED006", quiet);
        var set = Probe(c, string.Format(Sdk10, "    <TargetFramework>net10.0</TargetFramework>\n"), shared);
        var (code, loud) = MsBuild(set, "-t:SharedPropertiesProjectAudit");
        Assert.Equal(0, code);
        Assert.Contains("warning NWBSHARED006", loud);
    }

    [Fact]
    public void CopySecretsToProject_adds_its_line_to_the_gitignore_and_keeps_every_line_it_had()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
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
    public void The_values_of_the_company_file_reach_the_modules_that_read_them()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("init.props", TestKit.Values(("Copyright", "(c) Northwind &amp; partners"), ("NWB_GitLabHost", "git.northwind.example"), ("NWB_BuildNumber", "$(CI_PIPELINE_ID)"))));
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var ci = new Dictionary<string, string> { ["CI_PIPELINE_ID"] = "777", ["CI_PIPELINE_IID"] = "7", ["CI_SERVER_HOST"] = "other.example" };
        string[] names = ["Copyright", "NWB_GitLabHost", "NWB_BuildNumber"];
        var got = ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(c, "repo", []), ci, names);
        Assert.Equal(["(c) Northwind & partners", "git.northwind.example", "777"], names.Select(n => got[n]));

        var d = TestKit.Config(scratch, "d", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", d).Code);
        var kits = ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(d, "repo", []), ci, names);
        Assert.Equal([$"Copyright (c) {DateTime.UtcNow.Year} Northwind", "other.example", "7"], names.Select(n => kits[n]));
    }

    static string Gen(string config)
    {
        Assert.Equal(0, TestKit.DaSdk("generate", config).Code);
        return config;
    }

    [Fact]
    public void Nothing_the_consumer_does_not_read_is_written_or_shipped()
    {
        var c = TestKit.Config(scratch, "c", ["prefix Northwind.Build", "property-prefix NWB_", "code-prefix NWB", "ci github", "ci gitlab", "feature CiMetadata.Branch out", "feature CiMetadata.Commit out", "module Microsoft on"]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var gen = TestKit.Gen(c);
        var cimeta = Path.Combine(gen, "Northwind.Build.CiMetadata", "CiMetadata.props");
        if (File.Exists(cimeta)) Assert.DoesNotMatch(new Regex(@"<PropertyGroup[^>]*>\s*</PropertyGroup>"), File.ReadAllText(cimeta));
        foreach (var f in Directory.EnumerateFiles(gen, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
        {
            var text = File.ReadAllText(f);
            Assert.DoesNotContain("VcsProvider", text);
            foreach (Match m in Regex.Matches(text, @"<PackageVersion Include=""[^""@]+""[^>]*/>"))
                Assert.Contains("VersionProperty=\"", m.Value);
        }
    }
}
