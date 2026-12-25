namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>Round 12: the name of the generated folder (generated-folder), a move from one name to another, and a folder that looks like sources.</summary>
public sealed class Round12Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Both = [.. TestKit.Minimal.Where(l => !l.StartsWith("ci ", StringComparison.Ordinal)), "ci github gitlab"];

    string Conf(string name, params string[] extra) => TestKit.Config(scratch, name, [.. Both, .. extra]);

    static string Dir(string config, string path) => Path.Combine(Path.GetDirectoryName(config)!, path);

    static TestKit.Result Ok(TestKit.Result r)
    {
        Assert.True(r.Code == 0, r.All);
        return r;
    }

    [Fact]
    public void A_copy_goes_into_the_folder_the_configuration_names_and_every_command_follows()
    {
        var c = Conf("c", "generated-folder src");
        Ok(TestKit.Dasdk("generate", c));
        Assert.False(Directory.Exists(Dir(c, "gen")));
        var src = Dir(c, "src");
        foreach (var f in TestKit.Files(src).Where(f => !f.EndsWith(".png", StringComparison.Ordinal)))
            Assert.False(File.ReadAllText(Path.Combine(src, f)).Contains("gen/", StringComparison.Ordinal), f + " names gen/");
        Assert.Contains("- local: src/ci/gitlab-ci.yml", File.ReadAllText(Path.Combine(src, "ci/gitlab-ci.yml")));
        Assert.Contains("- sh src/pack.sh", File.ReadAllText(Path.Combine(src, "ci/gitlab-ci.yml")));
        Assert.Contains("- uses: ./src/ci/github", File.ReadAllText(Path.Combine(src, "ci/github/action.yml")));
        Assert.Contains("run: sh src/pack.sh", File.ReadAllText(Path.Combine(src, "ci/github/action.yml")));
        Assert.Contains("usage: sh src/pack.sh <version>", File.ReadAllText(Path.Combine(src, "pack.sh")));

        Ok(TestKit.Dasdk("generate", c, "--check"));
        Assert.Contains("the same as in src/", Ok(TestKit.Dasdk("generate", c)).Output);
        Ok(TestKit.Dasdk("docs", c, "--out", Dir(c, "site")));
        var repo = scratch.Dir("repo");
        Ok(TestKit.Dasdk("rename", "--repo", repo, "--config", c));

        Assert.Equal(0, Pack.Run(c, "1.0.0", null, TextWriter.Null, TextWriter.Null));
        var verify = TestKit.Dasdk("verify", Dir(c, "dist/Northwind.Build.Sdk.1.0.0.nupkg"), "--config", c);
        Assert.True(verify.Code == 0, verify.All);
        Assert.Contains("the package's Sdk/ is src/ of the configuration", verify.Output);
    }

    [Fact]
    public void The_ci_of_a_repository_that_restores_the_tool_runs_it_from_the_folder()
    {
        var c = Conf("c", "generated-folder src");
        Directory.CreateDirectory(Dir(c, ".config"));
        File.WriteAllText(Dir(c, ".config/dotnet-tools.json"), ToolManifest.Set(null, TestKit.Kit.ToolPackage, "1.0.0", Kit.ToolCommand));
        Ok(TestKit.Dasdk("generate", c));
        foreach (var f in new[] { "ci/gitlab-ci.yml", "ci/github/action.yml" })
        {
            var text = File.ReadAllText(Path.Combine(Dir(c, "src"), f));
            Assert.Contains("$(sh src/ci/tool-command.sh)", text);
            Assert.Contains("hecks src/", text);
            Assert.DoesNotContain("gen/", text);
        }
    }

    [Theory]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("/abs")]
    [InlineData("C:/abs")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("a..b")]
    [InlineData("a--b")]
    [InlineData("src.")]
    [InlineData("two words")]
    [InlineData(".git")]
    [InlineData(".GIT")]
    [InlineData(".github")]
    [InlineData(".config")]
    [InlineData("company")]
    [InlineData("Company")]
    [InlineData("dist")]
    [InlineData("site")]
    [InlineData("bin")]
    [InlineData("obj")]
    [InlineData("nul")]
    [InlineData(".msbuild")]
    [InlineData("assets")]
    public void A_folder_name_that_is_no_plain_name_or_is_in_use_is_refused(string name)
    {
        var c = Conf("c", "generated-folder " + name, "package-props assets/package.props");
        Directory.CreateDirectory(Dir(c, "assets"));
        File.WriteAllText(Dir(c, "assets/package.props"), "<Project />\n");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains($"generated-folder '{name}'", r.Error);
        Assert.False(Directory.Exists(Dir(c, "gen")));
    }

    [Fact]
    public void A_folder_with_files_the_generator_did_not_write_is_refused_and_force_does_not_delete_them()
    {
        var c = Conf("c", "generated-folder src");
        Directory.CreateDirectory(Dir(c, "src/App"));
        File.WriteAllText(Dir(c, "src/App/Program.cs"), "// mine\n");
        foreach (var extra in new string[][] { [], ["--force"] })
        {
            var r = TestKit.Dasdk(["generate", c, .. extra]);
            Assert.Equal(1, r.Code);
            Assert.Contains("src/ holds files the generator did not write (App/Program.cs)", r.Error);
            Assert.Equal("// mine\n", File.ReadAllText(Dir(c, "src/App/Program.cs")));
            Assert.False(File.Exists(Dir(c, "src/Sdk.props")));
        }
    }

    [Fact]
    public void An_empty_folder_is_taken()
    {
        var c = Conf("c", "generated-folder src");
        Directory.CreateDirectory(Dir(c, "src"));
        Ok(TestKit.Dasdk("generate", c));
    }

    [Fact]
    public void Two_configurations_side_by_side_do_not_take_each_others_folder()
    {
        var c = Conf("c", "generated-folder one");
        Ok(TestKit.Dasdk("generate", c));
        var other = Dir(c, "other.conf");
        File.WriteAllLines(other, [.. Both, "generated-folder two"]);
        Ok(TestKit.Dasdk("generate", other));
        Assert.True(File.Exists(Dir(c, "one/Sdk.props")) && File.Exists(Dir(c, "two/Sdk.props")));
        TestKit.Edit(other, "generated-folder two", "generated-folder one");
        var r = TestKit.Dasdk("generate", other);
        Assert.Equal(1, r.Code);
        Assert.Contains("one/ was generated from sdk.conf, not from other.conf", r.Error);
    }

    [Theory]
    [InlineData("", "gen", "generated-folder src", "src")]
    [InlineData("generated-folder src", "src", "", "gen")]
    [InlineData("generated-folder src", "src", "generated-folder sdk", "sdk")]
    public void A_changed_name_moves_the_copy(string before, string from, string after, string to)
    {
        var c = Conf("c", before);
        Ok(TestKit.Dasdk("generate", c));
        File.WriteAllLines(c, [.. Both, after, "config-version 4"]);

        var check = TestKit.Dasdk("generate", c, "--check");
        Assert.Equal(1, check.Code);
        Assert.Contains($"--check: the generated copy is still in {from}/, but the configuration's folder is {to}/", check.Output);
        Assert.True(File.Exists(Dir(c, from + "/Sdk.props")));

        var r = Ok(TestKit.Dasdk("generate", c));
        Assert.Contains($"moved the generated copy from {from}/ to {to}/", r.Output);
        Assert.Contains($"change what still names {from}/", r.Output);
        Assert.DoesNotContain("its first generation", r.Output);
        Assert.False(Directory.Exists(Dir(c, from)));
        Ok(TestKit.Dasdk("generate", c, "--check"));
        Assert.DoesNotContain("moved", Ok(TestKit.Dasdk("generate", c)).Output);
    }

    [Fact]
    public void A_move_keeps_a_hand_written_file_and_says_so()
    {
        var c = Conf("c");
        Ok(TestKit.Dasdk("generate", c));
        File.WriteAllText(Dir(c, "gen/notes.md"), "mine\n");
        File.WriteAllText(Dir(c, "gen/ci/publish.yml"), "mine\n");
        File.AppendAllText(c, "generated-folder src\n");
        var r = Ok(TestKit.Dasdk("generate", c));
        Assert.Contains("gen/ keeps 2 file(s) the generator did not write: ci/publish.yml, notes.md", r.Output);
        Assert.Contains("move them out", r.Output);
        Assert.Equal(["ci/publish.yml", "notes.md"], TestKit.Files(Dir(c, "gen")));
        Ok(TestKit.Dasdk("generate", c, "--check"));
    }

    [Fact]
    public void A_move_stops_on_a_generated_file_changed_by_hand_until_force()
    {
        var c = Conf("c");
        Ok(TestKit.Dasdk("generate", c));
        File.AppendAllText(Dir(c, "gen/Sdk.props"), "<!-- local edit -->\n");
        File.WriteAllText(Dir(c, "gen/notes.md"), "mine\n");
        File.AppendAllText(c, "generated-folder src\n");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(3, r.Code);
        Assert.Contains("changed  gen/Sdk.props", r.Error);
        Assert.False(Directory.Exists(Dir(c, "src")));
        Assert.Contains("local edit", File.ReadAllText(Dir(c, "gen/Sdk.props")));
        Ok(TestKit.Dasdk("generate", c, "--force"));
        Assert.Equal(["notes.md"], TestKit.Files(Dir(c, "gen")));
    }

    [Fact]
    public void A_move_with_two_generated_copies_asks_which_one_is_current()
    {
        var c = Conf("c");
        Ok(TestKit.Dasdk("generate", c));
        TemplateRunner.CopyTree(Dir(c, "gen"), Dir(c, "gen-old"));
        Ok(TestKit.Dasdk("generate", c));
        Assert.True(File.Exists(Dir(c, "gen-old/Sdk.props")));
        File.AppendAllText(c, "generated-folder src\n");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("gen/, gen-old/", r.Error);
        Assert.True(File.Exists(Dir(c, "gen/Sdk.props")) && File.Exists(Dir(c, "gen-old/Sdk.props")));
    }

    [Fact]
    public void A_move_reports_the_upgrade_against_the_old_folder()
    {
        var c = Conf("c");
        Ok(TestKit.Dasdk("generate", c));
        File.WriteAllLines(c, [.. Both, "generated-folder src", "feature Packaging.ReleaseNotes out", "config-version 4"]);
        var r = Ok(TestKit.Dasdk("generate", c));
        Assert.Contains("upgrade report", r.Output);
        Assert.Contains("removed", r.Output);
        Assert.Contains("| Packaging |", File.ReadAllText(Dir(c, "src/changes.md")));
    }

    [Fact]
    public void Every_generated_file_of_a_named_folder_says_that_it_is_generated()
    {
        var c = Conf("c", "generated-folder src");
        Ok(TestKit.Dasdk("generate", c));
        var src = Dir(c, "src");
        // The licence is verbatim, an image has no text, and the dot files are the generator's own records.
        var silent = TestKit.Files(src).Where(f => f is not ("THIRD-PARTY-NOTICES.txt" or ".manifest" or ".features") && !f.EndsWith(".png", StringComparison.Ordinal))
            .Where(f => !File.ReadLines(Path.Combine(src, f)).Take(8).Any(l => l.Contains("Generated", StringComparison.Ordinal) && l.Contains("enerat", StringComparison.Ordinal))).ToList();
        Assert.True(silent.Count == 0, "no word that they are generated: " + string.Join(", ", silent));
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(src, "GENERATED.json")))!;
        Assert.Equal("src", json["folder"]!.GetValue<string>());
        Assert.Contains("do not edit", json["generated"]!.GetValue<string>());
        foreach (var f in TestKit.Files(src).Where(f => f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal) || f.EndsWith(".csproj", StringComparison.Ordinal)))
            System.Xml.Linq.XDocument.Load(Path.Combine(src, f));
        Assert.StartsWith("#!/bin/sh\n", File.ReadAllText(Path.Combine(src, "pack.sh")));
        // PowerShell reads a script's help only when a blank line parts it from the comment above.
        Assert.Matches(@"^# Generated [^\n]*\n\n", File.ReadAllText(Path.Combine(src, "Northwind.Build.EF/res/init.ps1")));
        Ok(TestKit.Dasdk("docs", c, "--out", Dir(c, "site")));
        Assert.DoesNotContain("[//]", File.ReadAllText(Dir(c, "site/changes.html")));
    }

    [Fact]
    public void Check_fails_on_an_edit_of_any_file_of_a_named_folder()
    {
        var c = Conf("c", "generated-folder src");
        Ok(TestKit.Dasdk("generate", c));
        var src = Dir(c, "src");
        foreach (var f in TestKit.Files(src).ToList())
        {
            var file = Path.Combine(src, f);
            var bytes = File.ReadAllBytes(file);
            File.WriteAllBytes(file, f == ".manifest" ? bytes[..^20] : [.. bytes, (byte)'\n']);
            var r = TestKit.Dasdk("generate", c, "--check");
            Assert.True(r.Code == 1, $"{f}: {r.All}");
            if (f != ".manifest") Assert.Contains($"src/{f} was changed by hand", r.Output);
            File.WriteAllBytes(file, bytes);
        }
        File.WriteAllText(Path.Combine(src, "Extra.cs"), "// mine\n");
        Assert.Contains("src/Extra.cs was added by hand", TestKit.Dasdk("generate", c, "--check").Output);
        Assert.Equal(3, TestKit.Dasdk("generate", c).Code);
        File.Delete(Path.Combine(src, "Extra.cs"));
        Ok(TestKit.Dasdk("generate", c, "--check"));
    }

    [Fact]
    public void The_default_folder_has_the_output_it_had()
    {
        var plain = Conf("plain");
        var named = Conf("named", "generated-folder gen");
        Ok(TestKit.Dasdk("generate", plain));
        Ok(TestKit.Dasdk("generate", named));
        Assert.Equal(File.ReadAllText(Dir(plain, "gen/.manifest")), File.ReadAllText(Dir(named, "gen/.manifest")));
        Assert.DoesNotContain("GENERATED.json", File.ReadAllText(Dir(plain, "gen/.manifest")));
        Assert.StartsWith("<Project>\n", File.ReadAllText(Dir(plain, "gen/Sdk.props")));
        Assert.DoesNotContain("\"folder\"", File.ReadAllText(Dir(plain, "gen/GENERATED.json")));
    }
}
