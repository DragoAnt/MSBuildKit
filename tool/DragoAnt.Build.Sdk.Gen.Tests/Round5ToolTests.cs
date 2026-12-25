using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>da-sdk-gen docs, verify, pack, rename --config with the folder move, and the CI snippets of gen/ci/.</summary>
public sealed class Round5ToolTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Copy = [.. TestKit.Minimal, "help-url https://docs.northwind.example/sdk/codes.html", "module EF out",
        "retired NW_Old NWB_Branch NWBREN001", "retired-folder .init .msbuild/.init"];

    static string Generated(Scratch scratch, string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. Copy, .. extra]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    [Fact]
    public void Docs_have_an_anchor_for_every_code_and_property_no_left_out_module_and_no_kit_name()
    {
        var c = TestKit.Config(scratch, "c", [.. Copy, "docs-page company/guide.md", "custom props-before company/defaults.props"]);
        var dir = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(dir, "company"));
        File.WriteAllText(Path.Combine(dir, "company", "guide.md"), "# Our guide\n\nSee the [codes](codes.md) and the [properties](properties.md#nwbbranch).\n");
        File.WriteAllText(Path.Combine(dir, "company", "defaults.props"),
            "<Project>\n  <!-- doc: Northwind's defaults. -->\n  <PropertyGroup>\n    <!-- doc: The stable branches. -->\n    <NWB_StableBranchRegex Condition=\"'$(NWB_StableBranchRegex)'==''\">^main$</NWB_StableBranchRegex>\n  </PropertyGroup>\n</Project>\n");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var site = Path.Combine(dir, "site");
        var r = TestKit.Dasdk("docs", c, "--out", site);
        Assert.True(r.Code == 0, r.All);
        Assert.DoesNotContain("WARNING", r.Error);
        var codes = File.ReadAllText(Path.Combine(site, "codes.html"));
        var core = TestKit.Read(c, "Northwind.Build.Core/Core.targets");
        foreach (Match m in Regex.Matches(core, @"Code=""(NWB[A-Z]+[0-9]{3})"" HelpLink=""\$\(NWB_CodesHelpBaseUrl\)#([a-z0-9]+)"""))
        {
            Assert.Equal(m.Groups[1].Value.ToLowerInvariant(), m.Groups[2].Value);
            Assert.Contains($"<h2 id=\"{m.Groups[2].Value}\">", codes);
        }
        Assert.Contains("<h2 id=\"nwbren001\">", codes);
        Assert.Contains("<h2 id=\"nwbcore006\">", codes);
        Assert.Contains(">https://docs.northwind.example/sdk/codes.html<", TestKit.Read(c, "Northwind.Build.Core/Core.props"));
        var props = File.ReadAllText(Path.Combine(site, "properties.html"));
        Assert.Contains("id=\"nwbbranch\"", props);
        Assert.Contains("id=\"nwbmodulegitlab\"", props);
        Assert.Contains("<p>Northwind&#39;s defaults.</p>", File.ReadAllText(Path.Combine(site, "custom.html")));
        Assert.Contains("The stable branches.", File.ReadAllText(Path.Combine(site, "custom.html")));
        var guide = File.ReadAllText(Path.Combine(site, "pages", "guide.html"));
        Assert.Contains("href=\"../codes.html\"", guide);
        Assert.Contains("href=\"../properties.html#nwbbranch\"", guide);
        foreach (var f in Directory.EnumerateFiles(site, "*", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(f);
            Assert.DoesNotMatch(new Regex(@"Module_EF|id=""module-ef""|Northwind\.Build\.EF", RegexOptions.IgnoreCase), text);
            foreach (var n in TestKit.Kit.OwnNames()) Assert.DoesNotContain(n, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void The_kits_own_docs_site_is_written_the_same_way()
    {
        var c = TestKit.Config(scratch, "own", File.ReadAllLines(Path.Combine(TestKit.Root, "sdk.conf"))
            .Where(l => !l.StartsWith("custom", StringComparison.Ordinal) && !l.StartsWith("readme", StringComparison.Ordinal)).ToArray());
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var site = Path.Combine(Path.GetDirectoryName(c)!, "site");
        var r = TestKit.Dasdk("docs", c, "--out", site);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("<h2 id=\"dasdkver006\">", File.ReadAllText(Path.Combine(site, "codes.html")));
        Assert.True(File.Exists(Path.Combine(site, "pages", "versioning.html")));
    }

    [Fact]
    public void Pack_and_verify_pass_on_the_package_and_verify_catches_a_package_that_is_not_the_copy()
    {
        var c = Generated(scratch, "c", "family Northwind NWB_NorthwindVersion 1.0.0", "family-packages Northwind Northwind.A", "module Families on");
        var dir = Path.GetDirectoryName(c)!;
        File.WriteAllText(Path.Combine(dir, "Directory.Version.props"), "<Project><PropertyGroup><VersionPrefix>3.1.0</VersionPrefix></PropertyGroup></Project>\n");
        var p = TestKit.Dasdk("pack", c);
        Assert.True(p.Code == 0, p.All);
        var nupkg = p.Output.Trim();
        Assert.EndsWith("Northwind.Build.Sdk.3.1.0.nupkg", nupkg);
        var v = TestKit.Dasdk("verify", nupkg, "--config", c, "--expect-version", "3.1.0");
        Assert.True(v.Code == 0, v.All);
        Assert.Contains("ok:   retired NW_Old fails with NWBREN001", v.Output);
        Assert.Contains("ok:   the retired folder .init/ fails with NWBCORE006", v.Output);
        Assert.Contains("ok:   family Northwind: Northwind.A pinned by NWB_NorthwindVersion", v.Output);
        Assert.Contains("ok:   module EF out", v.Output);

        File.AppendAllText(Path.Combine(dir, "gen", "Sdk.props"), "\n");
        var bad = TestKit.Dasdk("verify", nupkg, "--config", c);
        Assert.Equal(1, bad.Code);
        Assert.Contains("FAIL: the package's Sdk/ is gen/ of the configuration and the company's files, byte for byte", bad.Output);
        Assert.Equal(1, TestKit.Dasdk("pack", TestKit.Config(scratch, "nov", Copy)).Code);
    }

    internal static void Git(string dir, params string[] args)
    {
        var psi = new ProcessStartInfo("git") { WorkingDirectory = dir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "-c", "user.email=t@example.test", "-c", "user.name=t", "-c", "core.autocrlf=false" }.Concat(args)) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.Equal(0, p.ExitCode);
    }

    [Fact]
    public void Rename_with_the_configuration_renames_its_retired_names_and_moves_the_folders()
    {
        var c = Generated(scratch, "c");
        var repo = Path.Combine(Path.GetDirectoryName(c)!, "repo");
        void Put(string rel, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(repo, rel))!);
            File.WriteAllText(Path.Combine(repo, rel), text);
        }
        Put("Directory.Build.props", "<Project>\n  <PropertyGroup>\n    <NW_Old>x</NW_Old>\n  </PropertyGroup>\n</Project>\n");
        Put(".init/a.txt", "a");
        Put(".toolkit/.local/same.json", "same");
        Put(".msbuild/.local/same.json", "same");
        Put(".toolkit/.local/other.json", "one");
        Put(".msbuild/.local/other.json", "two");
        Put("nested/global.json", "{}");
        Put("nested/.toolkit/.local/n.json", "n");
        Git(repo, "init", "-q");
        Git(repo, "add", "-A");
        Git(repo, "commit", "-qm", "init");

        var dry = TestKit.Dasdk("rename", "--repo", repo, "--config", c, "--dry-run");
        Assert.Equal(4, dry.Code);
        Assert.True(File.Exists(Path.Combine(repo, ".init", "a.txt")));
        var r = TestKit.Dasdk("rename", "--repo", repo, "--config", c);
        Assert.Equal(4, r.Code);
        Assert.Contains("conflict: .toolkit/.local/other.json differs from .msbuild/.local/other.json: left in place", r.Output);
        Assert.Contains("drop: .toolkit/.local/same.json (same as .msbuild/.local/same.json)", r.Output);
        Assert.Contains("move: .init/a.txt -> .msbuild/.init/a.txt", r.Output);
        Assert.Contains("move: nested/.toolkit/.local/n.json -> nested/.msbuild/.local/n.json", r.Output);
        Assert.Contains("<NWB_Branch>x</NWB_Branch>", File.ReadAllText(Path.Combine(repo, "Directory.Build.props")));
        Assert.False(Directory.Exists(Path.Combine(repo, ".init")));
        Assert.True(File.Exists(Path.Combine(repo, ".toolkit", ".local", "other.json")));
        Assert.False(File.Exists(Path.Combine(repo, ".toolkit", ".local", "same.json")));

        File.Delete(Path.Combine(repo, ".toolkit", ".local", "other.json"));
        var again = TestKit.Dasdk("rename", "--repo", repo, "--config", c);
        Assert.Equal(0, again.Code);
        Assert.Contains("0 change(s)", again.Output);
        Assert.Equal(1, TestKit.Dasdk("rename", "--repo", repo, "--config", TestKit.Config(scratch, "nogen", Copy)).Code);
    }

    [Fact]
    public void The_CI_snippets_follow_the_vendors_and_run_the_tool_only_when_it_is_restorable()
    {
        string[] both = [.. Copy.Where(l => !l.StartsWith("ci ", StringComparison.Ordinal)), "ci github gitlab"];
        var c = TestKit.Config(scratch, "c", both);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var action = TestKit.Read(c, "ci/github/action.yml");
        Assert.Contains("sh gen/pack.sh \"$VERSION\" dist", action);
        Assert.DoesNotContain("generate sdk.conf --check", action);
        Assert.False(File.Exists(Path.Combine(TestKit.Gen(c), "ci", "tool-command.sh")));
        var gitlab = TestKit.Read(c, "ci/gitlab-ci.yml");
        Assert.Contains("sh gen/pack.sh", gitlab);
        Assert.DoesNotContain("generate sdk.conf --check", gitlab);
        Assert.Contains("run the SDK\n# generator by hand: generate --check, verify and docs before a release", gitlab);

        var dir = Path.GetDirectoryName(c)!;
        Directory.CreateDirectory(Path.Combine(dir, ".config"));
        File.WriteAllText(Path.Combine(dir, ".config", "dotnet-tools.json"),
            $"{{\n  \"version\": 1,\n  \"isRoot\": true,\n  \"tools\": {{\n    \"{TestKit.Kit.ToolPackage.ToLowerInvariant()}\": {{ \"version\": \"1.0.0\", \"commands\": [\"{Kit.ToolCommand}\"] }}\n  }}\n}}\n");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        gitlab = TestKit.Read(c, "ci/gitlab-ci.yml");
        var steps = new[] { "    - dotnet tool restore", "    - dotnet tool run \"$(sh gen/ci/tool-command.sh)\" generate sdk.conf --check", "    - sh gen/pack.sh",
            "    - for p in dist/*.nupkg; do dotnet tool run \"$(sh gen/ci/tool-command.sh)\" verify \"$p\" --config sdk.conf || exit 1; done" };
        var at = steps.Select(s => gitlab.IndexOf(s, StringComparison.Ordinal)).ToList();
        Assert.True(at.All(i => i >= 0) && at.SequenceEqual(at.Order()), gitlab);
        Assert.Single(Regex.Matches(gitlab, @"^[a-z][a-z-]*:\s*$", RegexOptions.Multiline));
        action = TestKit.Read(c, "ci/github/action.yml");
        Assert.Contains("generate sdk.conf --check", action);
        Assert.Contains("verify \"$p\" --config sdk.conf", action);
        Assert.Equal(["action.yml"], Directory.EnumerateFiles(Path.Combine(TestKit.Gen(c), "ci", "github"), "*", SearchOption.AllDirectories).Select(Path.GetFileName));
        Assert.DoesNotContain(Kit.ToolCommand, gitlab + action);

        var only = Generated(scratch, "only");
        Assert.False(Directory.Exists(Path.Combine(TestKit.Gen(only), "ci", "github")));
    }
}
