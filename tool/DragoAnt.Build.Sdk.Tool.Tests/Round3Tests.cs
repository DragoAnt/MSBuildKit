using System.Diagnostics;
using System.Text.Json.Nodes;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The findings of regenerating a real company copy with the tool (H4).</summary>
public sealed class Round3Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();


    static JsonNode Evaluate(string gen, string tfm, params string[] properties)
    {
        var dir = Path.Combine(Path.GetDirectoryName(gen)!, "eval-" + tfm + "-" + properties.Length);
        Directory.CreateDirectory(dir);
        var sdk = TestKit.Sdk(Path.Combine(Path.GetDirectoryName(gen)!, "sdk.yml")).Replace('\\', '/');
        File.WriteAllText(Path.Combine(dir, "Directory.Build.props"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.props\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.targets"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.targets\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Probe.csproj"),
            $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>{tfm}</TargetFramework>\n    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>\n  </PropertyGroup>\n</Project>\n");
        var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = dir };
        foreach (var a in new[] { "msbuild", "Probe.csproj", "-nologo", "-getItem:PackageVersion" }.Concat(properties.Select(p => "-p:" + p))) psi.ArgumentList.Add(a);
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        TestKit.CleanEnvironment(psi);
        using var p = Process.Start(psi)!;
        var json = p.StandardOutput.ReadToEnd();
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, json + err);
        return JsonNode.Parse(json)!;
    }

    static string? VersionOf(JsonNode items, string id) =>
        items["Items"]!["PackageVersion"]!.AsArray().FirstOrDefault(i => i!["Identity"]!.GetValue<string>() == id)?["Version"]?.GetValue<string>();

    [Fact]
    public void H4_one_version_for_every_target_keeps_the_net10_line_for_the_packages_without_an_11_release()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var one = Evaluate(TestKit.Gen(c), "net11.0", "NWB_MicrosoftPackagesVersion=11.0.1;NWB_MicrosoftTestedVersions=true");
        Assert.Equal("11.0.1", VersionOf(one, "Microsoft.AspNetCore.Authentication.JwtBearer"));
        Assert.Equal("10.0.16", VersionOf(one, "Microsoft.AspNetCore.ConcurrencyLimiter"));
        Assert.Equal("10.0.16", VersionOf(one, "Microsoft.Extensions.ApiDescription.Client"));
        var perTarget = Evaluate(TestKit.Gen(c), "net11.0", "NWB_MicrosoftTestedVersions=true");
        Assert.Equal("10.0.16", VersionOf(perTarget, "Microsoft.AspNetCore.ConcurrencyLimiter"));
        Assert.Equal("11.0.1", VersionOf(perTarget, "Microsoft.Extensions.Caching.Memory"));
    }
}
