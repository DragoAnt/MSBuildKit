using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Everything the generator writes is in Sdk/, the reference pages included; a module or feature is on, or off and nowhere in it.</summary>
public sealed class LayoutTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static string Dir(string config, string path) => Path.Combine(Path.GetDirectoryName(config)!, path);

    static TestKit.Result Ok(TestKit.Result r)
    {
        Assert.True(r.Code == 0, r.All);
        return r;
    }

    string Copy(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. extra]);
        Ok(TestKit.DaSdk("generate", c));
        return c;
    }

    static readonly string[] AllOn = [.. TestKit.Kit.Modules.Where(m => m.Kind == "optional").Select(m => $"module {m.Name} on")];

    [Fact]
    public void A_copy_is_generated_into_Sdk_and_no_key_names_another_folder()
    {
        var c = Copy("c");
        Assert.True(File.Exists(Dir(c, "Sdk/Sdk.props")));
        Assert.Equal(["Sdk"], Directory.EnumerateDirectories(Path.GetDirectoryName(c)!).Select(d => Path.GetFileName(d)).Where(d => d != "company"));
        Assert.Contains("no change in Sdk/", Ok(TestKit.DaSdk("generate", c, "--check")).Output);
        var r = TestKit.DaSdk("generate", TestKit.Config(scratch, "d", [.. TestKit.Minimal, "generated-folder src"]));
        Assert.Equal(1, r.Code);
        Assert.Contains("unknown key 'generated-folder'", r.Error);
    }

    [Fact]
    public void The_reference_pages_are_generated_with_the_rest_and_stay_out_of_the_package()
    {
        var c = Copy("c");
        Assert.Contains("\n### NWBVER001\n", File.ReadAllText(Dir(c, "Sdk/docs/codes.md")));
        Assert.Contains("`NWB_Branch`", File.ReadAllText(Dir(c, "Sdk/docs/properties.md")));
        Assert.Contains("  docs/codes.md: ", TestKit.Lock(c));
        using (var zip = System.IO.Compression.ZipFile.OpenRead(Ok(TestKit.DaSdk("pack", c, "1.2.3")).Output.Trim()))
            Assert.DoesNotContain(zip.Entries, e => e.FullName.EndsWith("codes.md", StringComparison.Ordinal) || e.FullName.EndsWith("properties.md", StringComparison.Ordinal));
        // A page follows the company's files, so the check says when it is behind them.
        TestKit.Company(c, ("init.props", TestKit.Values(("NWB_Feed", "https://feed"))));
        var stale = TestKit.DaSdk("generate", c, "--check");
        Assert.Equal(1, stale.Code);
        Assert.Contains("  changed  Sdk/docs/properties.md", stale.Output);
        Assert.Contains("unknown command 'docs'", TestKit.DaSdk("docs", c).Error);
    }

    [Theory]
    [InlineData("module EF out", "module EF: 'out' is 'off' now")]
    [InlineData("feature Core.InitHooks out", "feature Core.InitHooks: 'out' is 'off' now")]
    [InlineData("module EF maybe", "module EF: on, or off")]
    [InlineData("feature Core.InitHooks in", "feature Core.InitHooks: on, or off")]
    public void A_module_or_feature_is_on_or_off(string line, string reason)
    {
        var r = TestKit.DaSdk("generate", TestKit.Config(scratch, "c", [.. TestKit.Minimal, line]));
        Assert.Equal(1, r.Code);
        Assert.Contains(reason, r.Error);
        Assert.Single(r.Error.Trim().Split('\n'));
    }

    [Fact]
    public void An_optional_module_is_in_a_copy_that_switches_it_on_and_runs_unless_the_company_says_no()
    {
        Assert.False(Directory.Exists(Dir(Copy("plain"), "Sdk/Northwind.Build.EF")));
        Assert.False(Directory.Exists(Dir(Copy("off", "module EF off", "module Locals off"), "Sdk/Northwind.Build.Locals")));
        var on = Copy("on", "module EF on");
        Assert.Contains("<NWB_Module_EF Condition=\"'$(NWB_Module_EF)'==''\">true</NWB_Module_EF>", TestKit.Read(on, "Sdk.props"));

        Assert.Contains("`NWB_Module_EF` | set | `true` |", TestKit.Read(on, "docs/properties.md"));

        var c = TestKit.Company(TestKit.Config(scratch, "quiet", [.. TestKit.Minimal, "module EF on"]), ("init.props", TestKit.Values(("NWB_Module_EF", "false"))));
        Ok(TestKit.DaSdk("generate", c));
        Assert.Contains("`NWB_Module_EF` | set | `false` |", TestKit.Read(c, "docs/properties.md"));
        string Ef(string name, params (string, string)[] set) => ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(c, name, set), null, ["NWB_EFScriptsDir"])["NWB_EFScriptsDir"];
        Assert.Equal("", Ef("quiet-repo"));
        Assert.NotEqual("", Ef("loud-repo", ("NWB_Module_EF", "true")));
        Assert.Contains("ok:   a repository restores it; its modules run by default, but for EF, which company/init.props switches off", Ok(TestKit.DaSdk("test", c)).Output);
    }

    public static TheoryData<string> Parts() => [.. TestKit.Kit.Modules.Where(m => m.Kind != "required" && !Selection.Vendors.Contains(m.Name)).Select(m => "module " + m.Name), .. TestKit.Kit.Features.Select(f => "feature " + f.Name)];

    static readonly Lazy<(IReadOnlySet<string> Names, string Hashes)> Everything = new(() =>
    {
        using var all = new Scratch();
        var c = TestKit.Config(all, "all", [.. TestKit.Minimal, .. AllOn]);
        Ok(TestKit.DaSdk("generate", c));
        return (Names(c), Hashes(c));
    });

    static string Hashes(string config) => TestKit.Lock(config).Split("\nfiles:\n")[1];

    /// <summary>The names the MSBuild files and scripts of a copy hold: properties, items, targets, codes and files.</summary>
    static IReadOnlySet<string> Names(string config)
    {
        var gen = TestKit.Gen(config);
        var files = TestKit.Files(gen).Where(f => f.Contains('/') && !f.StartsWith("docs/", StringComparison.Ordinal) || f.StartsWith("Sdk.", StringComparison.Ordinal)).ToList();
        var text = string.Concat(files.Select(f => Path.GetExtension(f) == ".ps1" ? Regex.Replace(TestKit.Read(config, f), "(?m)^\\s*#.*$", "") : Inventory.StripComments(TestKit.Read(config, f))));
        return Regex.Matches(text, "(?:<|[$@]\\()(?<n>_?NWB_[A-Za-z0-9_]+)|<Target\\s[^>]*?Name=\"(?<n>[^\"]+)\"|(?<n>NWB[A-Z]+[0-9]{3})").Select(m => m.Groups["n"].Value)
            .Concat(files.Select(f => Path.GetFileName(f))).Concat(files.Where(f => f.Contains('/')).Select(f => f.Split('/')[0])).ToHashSet(StringComparer.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Parts))]
    public void Nothing_of_a_part_that_is_off_is_left_in_Sdk(string part)
    {
        var c = Copy("c", [.. AllOn.Where(m => m != part + " on"), part + " off"]);
        var gone = Everything.Value.Names.Except(Names(c)).ToList();
        Assert.NotEqual(Everything.Value.Hashes, Hashes(c));
        var left = from f in TestKit.Files(TestKit.Gen(c))
                   from l in File.ReadLines(Path.Combine(TestKit.Gen(c), f)).Select((text, i) => (Text: text, Line: i + 1))
                   from n in gone.Append(part.Split(' ')[1]).Append(part.StartsWith("module", StringComparison.Ordinal) ? "Northwind.Build." + part.Split(' ')[1] : part.Split(' ')[1])
                   where Regex.IsMatch(l.Text, $"(?<![A-Za-z0-9_]){Regex.Escape(n)}(?![A-Za-z0-9_])") && !(part.StartsWith("module", StringComparison.Ordinal) && n == part.Split(' ')[1])
                   select $"{f}:{l.Line}: {n}: {l.Text.Trim()}";
        var list = left.Distinct().Take(20).ToList();
        Assert.True(list.Count == 0, string.Join("\n", list));
    }

    [Fact]
    public void A_teams_packages_have_the_tags_its_file_writes_and_no_other()
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("teams/plain.props", "<Project />\n"));
        Ok(TestKit.DaSdk("generate", c));
        Assert.Equal("", ConsumerWinsTests.Evaluate(ConsumerWinsTests.Repo(c, "repo", [("NWB_Team", "plain")]), null, ["PackageTags"])["PackageTags"]);
        Assert.DoesNotContain("TeamNameTag", string.Concat(TestKit.Files(TestKit.Gen(c)).Select(f => TestKit.Read(c, f))));
    }

    [Fact]
    public void Migrate_reads_the_list_it_is_given()
    {
        var repo = scratch.Dir("repo");
        TestKit.Git(repo, "init", "-q");
        File.WriteAllText(Path.Combine(repo, "a.props"), "<Project><PropertyGroup><Old_X>1</Old_X></PropertyGroup></Project>\n");
        TestKit.Git(repo, "add", "-A");
        var list = Path.Combine(scratch.Dir("tools"), "migration.yml");
        File.WriteAllText(list, "old-prefixes:\n  - Old_\nnames:\n  Old_X: NWB_X\n");
        var r = TestKit.DaSdk("migrate", repo, "--migration", list, "--force");
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("<NWB_X>1</NWB_X>", File.ReadAllText(Path.Combine(repo, "a.props")));
    }
}
