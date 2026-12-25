namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>modules.yml: the configuration as YAML, with its lock modules.lock beside it.</summary>
public sealed class YamlTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Yaml(string name, string text)
    {
        var file = Path.Combine(scratch.Dir(name), "modules.yml");
        File.WriteAllText(file, text);
        return file;
    }

    const string Minimal = "prefix: Northwind.Build\nmanufacturer: Northwind\nproperty-prefix: NWB_\ncode-prefix: NWB\nci: gitlab\n";

    static List<(string Key, string Value, int Line)> Read(string text, out List<string> errors) => YamlLines.Read(text.Split('\n'), errors = []);

    [Fact]
    public void Values_lists_maps_and_maps_of_lists_are_the_lines_of_the_plain_configuration()
    {
        var lines = Read("""
            # a comment
            ci: gitlab   # another
            stable-branches: ^(master|release).*$

            docs-page:
              - docs/a.md
              - docs/b.md
            module:
              EF: out
              '@x': "a \"b\" \\ c"
            microsoft:
              # below a name
              framework:
                - A.One
                - A.Two   # last
              runtime:
                - B
            retired-text:
              NWBREN001: 'it''s gone: use {new} # now'
            """.Replace("\r\n", "\n"), out var errors);
        Assert.Empty(errors);
        Assert.Equal(["ci gitlab", "stable-branches ^(master|release).*$", "docs-page docs/a.md", "docs-page docs/b.md", "module EF out", "module @x a \"b\" \\ c",
            "microsoft framework A.One", "microsoft framework A.Two", "microsoft runtime B", "retired-text NWBREN001 it's gone: use {new} # now"], lines.Select(l => $"{l.Key} {l.Value}"));
        Assert.Equal(2, lines[0].Line);
    }

    [Theory]
    [InlineData("ci gitlab", "line 1: '<key>: <value>'")]
    [InlineData("ci:", "line 1: 'ci:' has no value")]
    [InlineData("module:\n  EF:\nci: gitlab", "line 2: 'module: EF:' has no value")]
    [InlineData("module:\n  EF:\n  Core: on", "line 2: 'module: EF:' has no value")]
    [InlineData("module:\n   EF: out", "line 2: indent with two spaces")]
    [InlineData("module:\n\tEF: out", "line 2: ")]
    [InlineData("module:\n  EF: out\n    - x", "line 3: only the items of a list")]
    [InlineData("module:\n  EF: out\n  - x", "line 3: 'module' has a value, a list or a map")]
    [InlineData("ci: gitlab\n  - github", "line 2: 'ci' has a value, a list or a map")]
    [InlineData("module:\n  EF: out\n  EF: on", "line 3: 'module: EF' is set more than once")]
    [InlineData("ci: gitlab\nci: github", "line 2: 'ci' is set more than once")]
    [InlineData("ci: [gitlab, github]", "line 1: a value that starts with '['")]
    [InlineData("ci: *x", "line 1: a value that starts with '*'")]
    [InlineData("copyright: a: b", "line 1: a value with ': ' in it")]
    [InlineData("packable # was: true", "line 1: '<key>: <value>'")]
    [InlineData("copyright: ~", "line 1: '~' is no value in YAML")]
    [InlineData("copyright: null", "line 1: 'null' is no value in YAML")]
    [InlineData("copyright: 'a", "line 1: a quote is not closed")]
    [InlineData("copyright: 'a' b", "line 1: text after the closing quote")]
    [InlineData("copyright: \"a\\n\"", "line 1: in double quotes only")]
    public void What_the_reader_does_not_take_is_named_with_its_line(string text, string error)
    {
        Read(text, out var errors);
        Assert.StartsWith(error, Assert.Single(errors));
    }

    [Fact]
    public void The_sample_as_yaml_generates_the_same_files_and_the_lock_beside_it()
    {
        var plain = TestKit.Sample(scratch, "plain");
        Assert.Equal(0, TestKit.Dasdk("generate", plain).Code);
        var text = new System.Text.StringBuilder();
        foreach (var group in Config.Load(plain).Lines.GroupBy(l => l.Key))
            if (group.Count() == 1) text.Append($"{group.Key}: '{group.First().Value.Replace("'", "''")}'\n");
            else text.Append($"{group.Key}:\n").AppendJoin("", group.Select(l => $"  - '{l.Value.Replace("'", "''")}'\n"));
        var yaml = Yaml("yaml", text.ToString());
        TemplateRunner.CopyTree(Path.Combine(Path.GetDirectoryName(plain)!, "company"), Path.Combine(Path.GetDirectoryName(yaml)!, "company"));
        var r = TestKit.Dasdk("generate", yaml);
        Assert.True(r.Code == 0, r.All);
        foreach (var f in TestKit.Files(TestKit.Gen(plain)))
            Assert.True(TestKit.Read(plain, f).Replace("sdk.conf", "modules.yml") == TestKit.Read(yaml, f), f);
        Assert.Equal(TestKit.Files(TestKit.Gen(plain)), TestKit.Files(TestKit.Gen(yaml)));
        Assert.Equal(["company", "gen", "modules.lock", "modules.yml"], Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(yaml)!).Select(Path.GetFileName).Where(f => f != ".config").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_version_of_the_keys_is_written_as_yaml_and_check_reads_the_lock()
    {
        var c = Yaml("c", Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        Assert.EndsWith($"\nconfig-version: {ConfigHistory.Current}\n", File.ReadAllText(c));
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--check").Code);
        File.AppendAllText(Path.Combine(TestKit.Gen(c), "Sdk.props"), "\n");
        Assert.Contains("gen/Sdk.props was changed by hand", TestKit.Dasdk("generate", c, "--check").Output);
    }

    [Fact]
    public void A_default_that_changes_is_answered_in_yaml()
    {
        var c = Yaml("c", Minimal + "stable-branches: ^x$\n");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        TestKit.Edit(c, "stable-branches: ^x$\n", "");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(4, r.Code);
        Assert.Contains("modules.yml does not say which; write 'stable-branches: ^x$' to keep the old one", r.Output);
    }

    [Fact]
    public void A_lock_that_is_not_whole_and_a_deleted_folder_are_told_apart()
    {
        var c = Yaml("c", Minimal);
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var file = Path.ChangeExtension(c, ".lock");
        var whole = File.ReadAllText(file);
        File.WriteAllText(file, whole[..whole.IndexOf("\nfiles:", StringComparison.Ordinal)]);
        var broken = TestKit.Dasdk("generate", c);
        Assert.Equal(1, broken.Code);
        Assert.Contains("modules.lock is not a lock this tool wrote", broken.Error);
        File.WriteAllText(file, whole);
        Directory.Delete(TestKit.Gen(c), true);
        Assert.Contains("its first generation", TestKit.Dasdk("generate", c).Output);
        Assert.Equal(whole, File.ReadAllText(file));
    }
}
