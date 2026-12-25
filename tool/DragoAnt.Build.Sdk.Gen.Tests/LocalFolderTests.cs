using System.Diagnostics;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>The repository's own folder is named by the configuration; earlier names are refused and moved; it gets a README.</summary>
public sealed class LocalFolderTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Copy = [.. TestKit.Minimal, "local-folder .northwind", "old-local-folder .msbuild", "old-local-folder .nw NWBREN007",
        "help-url https://docs.northwind.example/sdk/codes.html"];

    static string Probe(string config)
    {
        var gen = TestKit.Gen(config);
        var dir = Path.Combine(Path.GetDirectoryName(gen)!, "probe-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        var sdk = TestKit.Sdk(config).Replace('\\', '/');
        File.WriteAllText(Path.Combine(dir, "global.json"), "{}\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.props"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.props\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Directory.Build.targets"), $"<Project>\n  <Import Project=\"{sdk}/Sdk.targets\" />\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Probe.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        return dir;
    }

    static (int Code, string Output) MsBuild(string dir, params string[] args)
    {
        var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = dir };
        foreach (var a in new[] { "msbuild", "Probe.csproj", "-nologo", "-tl:off" }.Concat(args)) psi.ArgumentList.Add(a);
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        TestKit.CleanEnvironment(psi);
        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEndAsync();
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o + err.Result);
    }

    string Generated()
    {
        var c = TestKit.Config(scratch, "c", Copy);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    [Fact]
    public void Every_read_of_the_copy_and_its_docs_use_the_configured_folder()
    {
        var c = Generated();
        var sdk = TestKit.Gen(c);
        foreach (var f in Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories))
            Assert.DoesNotContain(".msbuild/.local", File.ReadAllText(f));
        var (code, output) = MsBuild(Probe(c), "-getProperty:NWB_Templates");
        Assert.True(code == 0, output);
        Assert.EndsWith(".northwind/.local/", output.Trim());
        var site = Path.Combine(Path.GetDirectoryName(c)!, "site");
        Assert.Equal(0, TestKit.Dasdk("docs", c, "--out", site).Code);
        var props = File.ReadAllText(Path.Combine(site, "properties.html"));
        Assert.Contains(".northwind/.local/", props);
        Assert.DoesNotContain(".msbuild/", props);
        Assert.NotEqual(0, TestKit.Dasdk("generate", TestKit.Config(scratch, "bad", [.. TestKit.Minimal, "local-folder a/b"])).Code);
    }

    [Fact]
    public void An_earlier_folder_name_fails_with_the_move_command_and_rename_moves_it()
    {
        var c = Generated();
        var dir = Probe(c);
        Directory.CreateDirectory(Path.Combine(dir, ".msbuild", ".local"));
        File.WriteAllText(Path.Combine(dir, ".msbuild", ".local", "a.json"), "{}");
        Directory.CreateDirectory(Path.Combine(dir, ".nw"));
        var (code, output) = MsBuild(dir, "-t:_NWB_ValidateRetiredFolders");
        Assert.NotEqual(0, code);
        Assert.Contains("error NWBCORE006: The folder .msbuild/ is this SDK's repository folder under an earlier name; it reads .northwind/ now. Fix: Move it at the repository root: git mv .msbuild .northwind.", output);
        Assert.Contains("error NWBREN007: The folder .nw/", output);

        var r = TestKit.Dasdk("rename", "--repo", dir, "--config", c);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("move: .msbuild/.local/a.json -> .northwind/.local/a.json", r.Output);
        Assert.True(File.Exists(Path.Combine(dir, ".northwind", ".local", "a.json")));
        Assert.False(Directory.Exists(Path.Combine(dir, ".msbuild")));
        Directory.CreateDirectory(Path.Combine(dir, ".nw"));
        var (both, quiet) = MsBuild(dir, "-t:_NWB_ValidateRetiredFolders");
        Assert.True(both == 0, quiet);
    }

    [Fact]
    public void The_folder_gets_a_README_once_never_overwritten_and_not_when_switched_off()
    {
        var c = Generated();
        var dir = Probe(c);
        var readme = Path.Combine(dir, ".northwind", "README.md");
        var (none, _) = MsBuild(dir, "-t:_NWB_WriteLocalFolderReadme", "-p:NWB_IsDevEnv=True");
        Assert.Equal(0, none);
        Assert.False(File.Exists(readme));

        Directory.CreateDirectory(Path.Combine(dir, ".northwind"));
        var (code, output) = MsBuild(dir, "-t:_NWB_WriteLocalFolderReadme", "-p:NWB_IsDevEnv=True");
        Assert.True(code == 0, output);
        var text = File.ReadAllText(readme);
        Assert.Contains("This folder holds what this repository customizes for the Northwind.Build.Sdk build SDK", text);
        Assert.Contains("Documentation: https://docs.northwind.example/sdk/index.html", text);

        File.WriteAllText(readme, "mine\n");
        Assert.Equal(0, MsBuild(dir, "-t:_NWB_WriteLocalFolderReadme", "-p:NWB_IsDevEnv=True").Code);
        Assert.Equal("mine\n", File.ReadAllText(readme));

        File.Delete(readme);
        Assert.Equal(0, MsBuild(dir, "-t:_NWB_WriteLocalFolderReadme", "-p:NWB_IsDevEnv=True", "-p:NWB_LocalFolderReadme=false").Code);
        Assert.False(File.Exists(readme));
        Assert.Equal(0, MsBuild(dir, "-t:_NWB_WriteLocalFolderReadme", "-p:NWB_IsDevEnv=False").Code);
        Assert.False(File.Exists(readme));
    }
}
